using System.Collections.Concurrent;
using System.Net.Sockets;
using MushTown.Shared;

namespace MushTown.Server;

// One connection to a GameServer. Sends our state, queues peer events for the
// game loop to drain with TryTake. Reading runs on a background task; when the
// link dies Connected flips false, queued events stay drained, game goes solo.
public sealed class NetClient : IDisposable
{
    // The events of the world the client understands: the message number and the decoder of the event (the Decode of its type). A frame of one of these numbers that does not decode to exactly its length is
    // dropped with a log line, like any other bad frame.
    private static readonly Dictionary<byte, Func<BinaryReader, IWorldEvent>> WorldEventDecoders = new()
    {
        [Net.Ball] = r => BallEvent.Decode(r),
        [Net.OrbSpawn] = r => OrbSpawnEvent.Decode(r),
        [Net.Orb] = r => OrbEvent.Decode(r),
        [Net.Zone] = r => ZoneEvent.Decode(r),
        [Net.Summon] = r => SummonEvent.Decode(r),
        [Net.SummonAct] = r => SummonActEvent.Decode(r),
        [Net.PoolBlast] = r => PoolBlastEvent.Decode(r),
        [Net.ZoneBlast] = r => ZoneBlastEvent.Decode(r),
        [Net.MeteorDrop] = r => MeteorDropEvent.Decode(r),
        [Net.CooldownReset] = r => CooldownResetEvent.Decode(r),
        [Net.CooldownCut] = r => CooldownCutEvent.Decode(r),
        [Net.MarkStack] = r => MarkEvent.Decode(r),
        [Net.MobDot] = r => MobDotEvent.Decode(r),
        [Net.PoisonChain] = r => ChainPoisonEvent.Decode(r),
        [Net.PoisonCrystal] = r => ChainCrystalEvent.Decode(r),
        [Net.DrainStacks] = r => DrainEvent.Decode(r),
        [Net.BossState] = r => BossStateEvent.Decode(r),
        [Net.BossPlatforms] = r => BossPlatformsEvent.Decode(r),
        [Net.MobAction] = r => MobActionEvent.Decode(r),
        [Net.MobPower] = r => MobPowerEvent.Decode(r),
        [Net.AreaWarning] = r => AreaWarningEvent.Decode(r),
        [Net.FixedHurt] = r => FixedHurtEvent.Decode(r),
        [Net.BossLeave] = r => BossLeaveEvent.Decode(r),
        [Net.GolluxBomb] = r => GolluxBombEvent.Decode(r),
        [Net.Grab] = r => GrabEvent.Decode(r),
        [Net.HazardSpawn] = r => HazardSpawnEvent.Decode(r),
        [Net.HazardClear] = r => HazardClearEvent.Decode(r),
        [Net.PlayerDebuff] = r => PlayerDebuffEvent.Decode(r),
        [Net.UserEffect] = r => UserEffectEvent.Decode(r),
        [Net.PnoTrigram] = r => PnoTrigramEvent.Decode(r),
        [Net.PapulatusRoom] = r => PapulatusRoomEvent.Decode(r),
    };

    private readonly Action<string> _log;
    private readonly ConcurrentQueue<RemoteEvent> _events = new();
    private readonly ConcurrentQueue<MobEvent> _mobEvents = new();
    private readonly ConcurrentQueue<SkillFxEvent> _fxEvents = new();
    private readonly List<IWorldEvent> _worldEvents = new(); // the events of the world (see WorldEventDecoders), oldest first; the read task adds, the game loop takes (under its own lock)
    private readonly ConcurrentQueue<MoveEvent> _moveEvents = new();
    private readonly ConcurrentQueue<HurtEvent> _hurtEvents = new();
    private readonly ConcurrentQueue<DropEvent> _dropEvents = new();
    private readonly ConcurrentQueue<NameEvent> _nameEvents = new();
    private readonly ConcurrentQueue<AppearanceEvent> _appearanceEvents = new();
    private readonly ConcurrentQueue<PetStateEvent> _petStateEvents = new();
    private readonly ConcurrentQueue<ChairEvent> _chairEvents = new();
    private readonly ConcurrentQueue<QuestEvent> _questEvents = new();
    private readonly ConcurrentQueue<ChatEvent> _chatEvents = new();
    private readonly ConcurrentQueue<PartyEvent> _partyEvents = new();
    private readonly ConcurrentQueue<PartyPlayersEvent> _partyPlayersEvents = new();
    private readonly ConcurrentQueue<PartyAskEvent> _partyAskEvents = new();
    private readonly ConcurrentQueue<BossCallEvent> _bossCallEvents = new();
    private readonly ConcurrentQueue<long> _expEvents = new();
    private readonly object _sendLock = new();
    private TcpClient? _tcp;
    private CancellationTokenSource? _cts;

    public int PlayerId { get; private set; }
    private volatile bool _connected; // written by the read task, read by the game loop
    private volatile WorldRates? _rates;
    public bool Connected { get => _connected; private set => _connected = value; }
    public WorldRates? Rates => _rates;

    public NetClient(Action<string> log)
    {
        _log = log;
    }

    // Blocks until the server welcomes us (its first message); loud on failure.
    public void Connect(string host, int port = Net.Port)
    {
        _tcp = new TcpClient { NoDelay = true };
        try
        {
            ConnectInner(host, port);
        }
        catch
        {
            _tcp.Close();
            throw;
        }
    }

    private void ConnectInner(string host, int port)
    {
        try
        {
            _tcp!.Connect(host, port);
        }
        catch (Exception ex)
        {
            throw new IOException($"cannot reach {host}:{port} ({ex.Message})", ex);
        }
        var reader = new NetReader();
        var stream = _tcp.GetStream();
        stream.ReadTimeout = 5000;
        try
        {
            var chunk = new byte[1024];
            while (PlayerId == 0)
            {
                int n = stream.Read(chunk, 0, chunk.Length);
                if (n == 0) throw new IOException($"host {host} closed the connection");
                foreach (byte[] p in reader.Feed(chunk, n))
                    if (p[0] == Net.Welcome && p.Length == 5 && PlayerId == 0)
                        PlayerId = BitConverter.ToInt32(p, 1);
                    else
                        Enqueue(p);
            }
        }
        catch (IOException ex)
        {
            throw new IOException($"host {host} did not welcome us ({ex.Message})", ex);
        }
        stream.ReadTimeout = Timeout.Infinite;
        Connected = true;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ReadLoop(reader, _cts.Token));
        _log($"connected to {host}:{port} as player {PlayerId}");
    }

    public void SendState(int map, float x, float y, byte action, byte frame, bool facingRight, bool faded = false, bool dead = false, bool stunned = false, bool slowed = false, bool blasted = false, bool invincible = false, bool reversed = false, byte more = 0, byte extra = 0)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.State, w =>
        {
            w.Write(PlayerId);
            w.Write(map);
            w.Write(x);
            w.Write(y);
            w.Write(action);
            w.Write(frame);
            w.Write((byte)((facingRight ? Net.StateFacing : 0) | (faded ? Net.StateFaded : 0) | (dead ? Net.StateDead : 0)
                | (stunned ? Net.StateStun : 0) | (slowed ? Net.StateSlow : 0) | (blasted ? Net.StateBlast : 0) | (invincible ? Net.StateInvincible : 0) | (reversed ? Net.StateReverse : 0)));
            w.Write(more);
            w.Write(extra);
        }));
    }

    // We stepped into the cash shop: leave the map until the next State.
    public void SendCashShop()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.CashShop, w => { }));
    }

    // We died: our totems go and our Ifrit hides (the server tells everyone).
    public void SendDied()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Died, w => { }));
    }

    // We live again: our Ifrit comes back.
    public void SendRevived()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Revived, w => { }));
    }

    // One basic-attack swing: the body is empty, the server judges from our last State.
    public void SendAttack()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Attack, w => { }));
    }

    // Our combat stats, so the server judges our swings on the real attacker.
    // Sent on connect and resent whenever they change (level-up, learn, buff).
    public void SendBuild(Build build)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Build, w => Net.WriteBuild(w, build)));
    }

    // One skill cast: skill id plus the cast-time damage pct (skill level
    // folded in; buffs send 0, a blocked status of a shield sends Net.BlockPct). The server judges damage
    // skills and relays every cast's effect.
    public void SendSkillCast(int skill, int pct)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.SkillCast, w => { w.Write(skill); w.Write(pct); }));
    }

    // One pickup: the drop uid under our Z key. The server checks map +
    // reach and answers with a DropTake (a miss answers nothing).
    public void SendPickup(int uid)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Pickup, w => w.Write(uid)));
    }

    // One pet's pickup: the drop uid and the pet's view. The server checks the drop, its owner and the widest legal box;
    // a miss answers nothing, a take comes back as the usual DropTake.
    public void SendPetPickup(int uid, float petX, float petY)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PetPickup, w => { w.Write(uid); w.Write(petX); w.Write(petY); }));
    }

    // Drop one bag stack at our feet. The server uses our last State for the
    // map and position, then broadcasts the spawn. Tab is the bag it came from.
    // enhance is the enhancement of the piece when it is a piece of equipment that has one (it rides on the ground drop and comes back to whoever picks it up).
    // sacrifice marks the player's own bag drop: only a flagged drop may feed the altar
    // judge on the server. A put-back (a pickup the bag could not take, sent back to the
    // ground) leaves it false, so it lands as an ordinary drop even inside the altar box.
    // price is the sell price an item carries (Intense Power Crystal; 0 = none): it stays with the drop.
    public bool SendDropItem(int itemId, int count, string tab, EquipEnhance? enhance = null, bool sacrifice = false, long price = 0)
    {
        if (!Connected) return false;
        var state = enhance?.Encode();
        return SendFrame(Net.Encode(Net.DropItem, w =>
        {
            w.Write(itemId);
            w.Write(count);
            w.Write(DropBagRule.Code(tab));
            w.Write((byte)(state?.Length ?? 0));
            if (state != null) w.Write(state);
            w.Write((byte)(sacrifice ? 1 : 0));
            w.Write(price);
        }));
    }

    // Drop mesos at our feet: the empty bag tab tells the server the two ints
    // are the amount's high and low halves. The trailing 0 flag byte is the
    // sacrifice flag (mesos never judge), kept so every DropItem has one length rule.
    public bool SendDropMesos(long amount)
    {
        if (!Connected) return false;
        var (high, low) = Net.SplitDropAmount(amount);
        return SendFrame(Net.Encode(Net.DropItem, w => { w.Write(high); w.Write(low); w.Write(DropBagRule.Code("")); w.Write((byte)0); w.Write((byte)0); w.Write(0L); }));
    }

    // Our look, so peers draw our skin, hair, face and worn pieces (sent on
    // connect, re-sent after every look change).
    public void SendAppearance(CharaSlot chara)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Appearance, w =>
            Net.WriteAppearance(w, chara.Skin, chara.Hair, chara.Face,
                chara.CashWorn ?? new List<int>(), chara.WornIds())));
    }

    // Our pets (T-20261212142743): which ones are out and what they wear, in the order they went on; warp counts our teleports of them. The peers
    // run the follow rules themselves, so no place goes with it (see PetStateSync for when it is sent).
    public void SendPetState(int warp, IReadOnlyList<PetStateEntry> pets)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PetState, w => Net.WritePetState(w, warp, pets)));
    }

    public void SendChair(int chairId)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Chair, w => w.Write(chairId)));
    }

    // Our name + plate, so peers draw our tag (sent on connect, re-sent on ring change).
    public void SendName(string name, int plate)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Name, w => { w.Write(name); w.Write(plate); }));
    }

    // Our quest state, so the server judges from its own copy (sent on
    // connect, re-sent on level-up: level is the only field the server
    // cannot evolve itself). Small: a dozen quests fit the 1024 frame.
    public void SendQuestSync(CharaSlot chara)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.QuestSync, w =>
        {
            w.Write(chara.Level);
            w.Write(chara.Quests.Count);
            foreach (int q in chara.Quests) w.Write(q);
            w.Write(chara.QuestsDone.Count);
            foreach (int q in chara.QuestsDone) w.Write(q);
            w.Write(chara.QuestKills.Count);
            foreach (var kv in chara.QuestKills) { w.Write(kv.Key); w.Write(kv.Value); }
        }));
    }

    // Accept/turn-in intents: the server runs the act on its copy and
    // answers QuestOk (silence means the act failed there).
    public void SendQuestAccept(int quest)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.QuestAccept, w => w.Write(quest)));
    }

    public void SendQuestComplete(int quest)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.QuestComplete, w => w.Write(quest)));
    }

    public void SendQuestAbandon(int quest)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.QuestAbandon, w => w.Write(quest)));
    }

    // One chat line: only the text goes out. The server adds the player id
    // and the name and relays the line to every client.
    public void SendChat(string text)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Chat, w => w.Write(text)));
    }

    // Make a party (we lead it).
    public void SendPartyMake()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyMake, w => { }));
    }

    // Ask another player to join our party.
    public void SendPartyInvite(int target)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyInvite, w => w.Write(target)));
    }

    // The answer to an invite we got.
    public void SendPartyAnswer(bool accept)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyAnswer, w => w.Write((byte)(accept ? 1 : 0))));
    }

    // Leave the party.
    public void SendPartyLeave()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyLeave, w => { }));
    }

    // We go in after our party leader: the next State we send is on the room's map (see Net.BossCall).
    public void SendBossJoin(int room)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.BossJoin, w => w.Write(room)));
    }

    // First real frame of a boss battle map has rendered (stops waiting for preload / upload).
    public void SendBossReady(int map)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.BossReady, w => w.Write(map)));
    }

    public void SendReactorClick(int reactorId)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.ReactorClick, w => w.Write(reactorId)));
    }

    public void SendUserEffect(byte kind)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.UserEffect, w => w.Write(kind)));
    }

    public void SendPnoHold(bool holding)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PnoHold, w => w.Write((byte)(holding ? 1 : 0))));
    }

    public void SendPapulatusSeal()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PapulatusSeal, _ => { }));
    }

    // One party chat line: the server relays it to the party only.
    public void SendPartyChat(string text)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyChat, w => w.Write(text)));
    }

    // Ask for the players of our map (the invite list).
    public void SendPartyList()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyList, w => { }));
    }

    // Report our HP percent to the party (the client sends only big changes).
    public void SendPartyHp(int pct)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.PartyHp, w => w.Write((byte)pct)));
    }

    private bool SendFrame(byte[] frame)
    {
        try
        {
            lock (_sendLock)
                _tcp!.GetStream().Write(frame);
            return true;
        }
        catch (Exception ex)
        {
            _log($"send failed: {ex.Message}");
            Connected = false;
            return false;
        }
    }

    public bool TryTake(out RemoteEvent e) => _events.TryDequeue(out e);

    public bool TryTakeMob(out MobEvent e) => _mobEvents.TryDequeue(out e);

    public bool TryTakeFx(out SkillFxEvent e) => _fxEvents.TryDequeue(out e);

    // The events of the world that came of these types, type by type in the order given (oldest first inside a type); the other types stay queued.
    public List<IWorldEvent> TakeWorldEvents(IEnumerable<Type> order)
    {
        var taken = new List<IWorldEvent>();
        lock (_worldEvents)
            foreach (var type in order)
            {
                taken.AddRange(_worldEvents.Where(e => e.GetType() == type));
                _worldEvents.RemoveAll(e => e.GetType() == type);
            }
        return taken;
    }

    // The oldest event of one type, if one came.
    public bool TryTake<T>(out T e) where T : IWorldEvent
    {
        lock (_worldEvents)
        {
            int at = _worldEvents.FindIndex(w => w is T);
            if (at < 0)
            {
                e = default!;
                return false;
            }
            e = (T)_worldEvents[at];
            _worldEvents.RemoveAt(at);
            return true;
        }
    }

    public bool TryTakeMove(out MoveEvent e) => _moveEvents.TryDequeue(out e);

    public bool TryTakeHurt(out HurtEvent e) => _hurtEvents.TryDequeue(out e);

    public bool TryTakeDrop(out DropEvent e) => _dropEvents.TryDequeue(out e);

    public bool TryTakeName(out NameEvent e) => _nameEvents.TryDequeue(out e);

    public bool TryTakeAppearance(out AppearanceEvent e) => _appearanceEvents.TryDequeue(out e);

    public bool TryTakePetState(out PetStateEvent e) => _petStateEvents.TryDequeue(out e);

    public bool TryTakeChair(out ChairEvent e) => _chairEvents.TryDequeue(out e);

    public bool TryTakeQuest(out QuestEvent e) => _questEvents.TryDequeue(out e);

    public bool TryTakeChat(out ChatEvent e) => _chatEvents.TryDequeue(out e);

    public bool TryTakeParty(out PartyEvent e) => _partyEvents.TryDequeue(out e);

    public bool TryTakePartyPlayers(out PartyPlayersEvent e) => _partyPlayersEvents.TryDequeue(out e);

    public bool TryTakePartyAsk(out PartyAskEvent e) => _partyAskEvents.TryDequeue(out e);

    public bool TryTakeBossCall(out BossCallEvent e) => _bossCallEvents.TryDequeue(out e);

    // The party share of a kill (the exp the server split off for us).
    public bool TryTakeExp(out long exp) => _expEvents.TryDequeue(out exp);

    private async Task ReadLoop(NetReader reader, CancellationToken ct)
    {
        var chunk = new byte[1024];
        var stream = _tcp!.GetStream();
        try
        {
            while (!ct.IsCancellationRequested)
            {
                int n = await stream.ReadAsync(chunk, ct);
                if (n == 0) break;
                foreach (byte[] p in reader.Feed(chunk, n)) Enqueue(p);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log($"connection lost: {ex.Message}");
        }
        Connected = false;
    }

    private void Enqueue(byte[] p)
    {
        if (p[0] == Net.WorldRates && p.Length == 4)
        {
            _rates = new WorldRates(p[1], p[2], p[3]);
            return;
        }
        if (p[0] == Net.State && (p.Length == 21 || p.Length == 22) && p[17] < Net.Actions.Length)
            _events.Enqueue(new RemoteEvent(false,
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13),
                p[17], p[18], (p[19] & Net.StateFacing) != 0, (p[19] & Net.StateFaded) != 0, (p[19] & Net.StateDead) != 0,
                (p[19] & Net.StateStun) != 0, (p[19] & Net.StateSlow) != 0, (p[19] & Net.StateBlast) != 0,
                (p[19] & Net.StateReverse) != 0, (p[20] & Net.StatePoison) != 0, (p[20] & Net.StateBlind) != 0,
                p[20] >> Net.StateHitShift is var hit and > 0 ? Net.StateHitBase + hit : 0,
                p.Length == 22 ? p[21] : (byte)0));
        else if (p[0] == Net.Leave && p.Length == 5)
            _events.Enqueue(new RemoteEvent(true, BitConverter.ToInt32(p, 1), 0, 0, 0, 0, 0, false));
        else if (p[0] == Net.MobSpawn && p.Length >= 38)
        {
            using var ms = new MemoryStream(p, 1, p.Length - 1);
            using var r = new BinaryReader(ms);
            int uid = r.ReadInt32(), mob = r.ReadInt32(), map = r.ReadInt32();
            float x = r.ReadSingle(), y = r.ReadSingle();
            long maxHp = r.ReadInt64(), hp = r.ReadInt64();
            bool facing = r.ReadByte() != 0;
            string first = r.ReadString();
            int regenMs = ms.Position + 4 <= ms.Length ? r.ReadInt32() : 0; // hosts before T-20261222174839 end the frame at the string
            _mobEvents.Enqueue(new MobEvent(true, uid, mob, map, x, y, maxHp, 0, hp, 0, 0, 0, false, true, 0, false, facing, first, false, regenMs));
        }
        else if (p[0] == Net.MobHit && p.Length == 48)
            _mobEvents.Enqueue(new MobEvent(false,
                BitConverter.ToInt32(p, 1), 0, BitConverter.ToInt32(p, 5), 0, 0, 0,
                BitConverter.ToInt64(p, 9), BitConverter.ToInt64(p, 17),
                BitConverter.ToInt32(p, 25), BitConverter.ToInt64(p, 29), BitConverter.ToInt32(p, 37), p[41] != 0, p[42] != 0, BitConverter.ToInt32(p, 43), p[47] != 0));
        else if (p[0] == Net.MobTake && p.Length == 9) // a mob leaving without dying (T-20261222110325): rides the mob queue, marked Take
            _mobEvents.Enqueue(new MobEvent(false,
                BitConverter.ToInt32(p, 1), 0, BitConverter.ToInt32(p, 5), 0, 0, 0, 0, 0, 0, 0, 0, Take: true));
        else if (p[0] == Net.SkillFx && p.Length == 27)
            _fxEvents.Enqueue(new SkillFxEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToSingle(p, 13), BitConverter.ToSingle(p, 17), p[21] != 0, p[22] != 0, BitConverter.ToInt32(p, 23)));
        else if (WorldEventDecoders.TryGetValue(p[0], out var decode))
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                var e = decode(r);
                if (ms.Position != ms.Length) throw new FormatException("bytes left after the event");
                lock (_worldEvents) _worldEvents.Add(e);
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.MobMove && p.Length == 18)
            _moveEvents.Enqueue(new MoveEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13), p[17] != 0));
        else if (p[0] == Net.Hurt && p.Length == 26)
            _hurtEvents.Enqueue(new HurtEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToInt64(p, 13), p[21] == 0 ? null : (PlayerStatus)(p[21] - 1), BitConverter.ToInt32(p, 22)));
        else if (p[0] == Net.DropSpawn && p.Length >= 52 && p.Length == 52 + p[51]) // the old 48-byte DropSpawn (no owner) is not accepted: host and joiners run one build
        {
            try
            {
                _dropEvents.Enqueue(new DropEvent(true,
                    BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                    BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13),
                    BitConverter.ToSingle(p, 17), BitConverter.ToSingle(p, 21),
                    BitConverter.ToInt32(p, 25), BitConverter.ToInt32(p, 29), BitConverter.ToInt32(p, 33),
                    BitConverter.ToInt64(p, 37), 0, p[45] != 0, DropBagRule.Name(p[46]),
                    p[51] == 0 ? null : EquipEnhance.Decode(p[52..]), BitConverter.ToInt32(p, 47)));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.DropTake && p.Length == 33)
            _dropEvents.Enqueue(new DropEvent(false,
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), 0, 0, 0, 0,
                BitConverter.ToInt32(p, 13), BitConverter.ToInt32(p, 17), BitConverter.ToInt32(p, 21),
                BitConverter.ToInt64(p, 25), BitConverter.ToInt32(p, 9), false, ""));
        else if (p[0] == Net.QuestOk && p.Length == 6)
            _questEvents.Enqueue(new QuestEvent(false,
                BitConverter.ToInt32(p, 1), 0, 0, p[5] != 0));
        else if (p[0] == Net.QuestKill && p.Length == 13)
            _questEvents.Enqueue(new QuestEvent(true,
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9), false));
        else if (p[0] == Net.QuestGone && p.Length == 5)
            _questEvents.Enqueue(new QuestEvent(false, BitConverter.ToInt32(p, 1), 0, 0, false, true));
        else if (p[0] == Net.Name && p.Length > 9)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                _nameEvents.Enqueue(new NameEvent(r.ReadInt32(), r.ReadString(), r.ReadInt32()));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.Appearance)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                int id = r.ReadInt32();
                _appearanceEvents.Enqueue(Net.ReadAppearance(r, id));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.PetState)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                int id = r.ReadInt32();
                var state = Net.ReadPetState(r, id);
                if (ms.Position != ms.Length) throw new FormatException("bytes left after the pets");
                _petStateEvents.Enqueue(state);
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.Chair && p.Length == 9)
        {
            _chairEvents.Enqueue(new ChairEvent(BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5)));
        }
        else if (p[0] == Net.Chat)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                _chatEvents.Enqueue(new ChatEvent(r.ReadString(), r.ReadString()));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.PartyAsk)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                _partyAskEvents.Enqueue(new PartyAskEvent(r.ReadInt32(), r.ReadString()));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.BossCall && p.Length == 9)
            _bossCallEvents.Enqueue(new BossCallEvent(BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5)));
        else if (p[0] == Net.PartyInfo)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                int n = r.ReadInt32();
                if (n < 0 || n > 64) throw new FormatException("bad party count");
                var members = new PartyMember[n];
                for (int i = 0; i < n; i++) members[i] = new PartyMember(r.ReadInt32(), r.ReadString(), r.ReadInt32(), r.ReadInt32());
                _partyEvents.Enqueue(new PartyEvent(members));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.PartyPlayers)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                int n = r.ReadInt32();
                if (n < 0 || n > 64) throw new FormatException("bad player count");
                var players = new PartyMember[n];
                for (int i = 0; i < n; i++) players[i] = new PartyMember(r.ReadInt32(), r.ReadString(), r.ReadInt32(), r.ReadInt32());
                _partyPlayersEvents.Enqueue(new PartyPlayersEvent(players));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.PartyChat)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                // a party line is a normal chat line: the log shows it in the
                // All tab, next to the lines of the world
                _chatEvents.Enqueue(new ChatEvent(r.ReadString(), r.ReadString()));
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else if (p[0] == Net.ExpShare)
        {
            try
            {
                using var ms = new MemoryStream(p, 1, p.Length - 1);
                using var r = new BinaryReader(ms);
                _expEvents.Enqueue(r.ReadInt64());
            }
            catch (Exception ex) when (ex is IOException or FormatException) // malformed frames are ignored, never fatal
            {
                _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
            }
        }
        else
            _log($"bad message (type {p[0]}, {p.Length} bytes), ignored");
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _tcp?.Close();
    }
}
