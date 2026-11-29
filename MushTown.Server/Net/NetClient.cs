using System.Collections.Concurrent;
using System.Net.Sockets;
using MushTown.Shared;

namespace MushTown.Server;

// One connection to a GameServer. Sends our state, queues peer events for the
// game loop to drain with TryTake. Reading runs on a background task; when the
// link dies Connected flips false, queued events stay drained, game goes solo.
public sealed class NetClient : IDisposable
{
    private readonly Action<string> _log;
    private readonly ConcurrentQueue<RemoteEvent> _events = new();
    private readonly ConcurrentQueue<MobEvent> _mobEvents = new();
    private readonly ConcurrentQueue<SkillFxEvent> _fxEvents = new();
    private readonly ConcurrentQueue<BallEvent> _ballEvents = new();
    private readonly ConcurrentQueue<ZoneEvent> _zoneEvents = new();
    private readonly ConcurrentQueue<SummonEvent> _summonEvents = new();
    private readonly ConcurrentQueue<SummonActEvent> _summonActEvents = new();
    private readonly ConcurrentQueue<PoolBlastEvent> _poolBlastEvents = new();
    private readonly ConcurrentQueue<ZoneBlastEvent> _zoneBlastEvents = new();
    private readonly ConcurrentQueue<MeteorDropEvent> _meteorDropEvents = new();
    private readonly ConcurrentQueue<CooldownResetEvent> _cooldownResetEvents = new();
    private readonly ConcurrentQueue<MoveEvent> _moveEvents = new();
    private readonly ConcurrentQueue<MarkEvent> _markEvents = new();
    private readonly ConcurrentQueue<MobDotEvent> _dotEvents = new();
    private readonly ConcurrentQueue<DrainEvent> _drainEvents = new();
    private readonly ConcurrentQueue<HurtEvent> _hurtEvents = new();
    private readonly ConcurrentQueue<DropEvent> _dropEvents = new();
    private readonly ConcurrentQueue<NameEvent> _nameEvents = new();
    private readonly ConcurrentQueue<AppearanceEvent> _appearanceEvents = new();
    private readonly ConcurrentQueue<QuestEvent> _questEvents = new();
    private readonly ConcurrentQueue<ChatEvent> _chatEvents = new();
    private readonly ConcurrentQueue<PartyEvent> _partyEvents = new();
    private readonly ConcurrentQueue<PartyPlayersEvent> _partyPlayersEvents = new();
    private readonly ConcurrentQueue<PartyAskEvent> _partyAskEvents = new();
    private readonly ConcurrentQueue<long> _expEvents = new();
    private readonly object _sendLock = new();
    private TcpClient? _tcp;
    private CancellationTokenSource? _cts;

    public int PlayerId { get; private set; }
    private volatile bool _connected; // written by the read task, read by the game loop
    public bool Connected { get => _connected; private set => _connected = value; }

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

    public void SendState(int map, float x, float y, byte action, byte frame, bool facingRight)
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
            w.Write(facingRight ? (byte)1 : (byte)0);
        }));
    }

    // We stepped into the cash shop: leave the map until the next State.
    public void SendCashShop()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.CashShop, w => { }));
    }

    // We died: our summons go (the server tells everyone).
    public void SendDied()
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Died, w => { }));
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
        SendFrame(Net.Encode(Net.Build, w =>
        {
            w.Write(build.Str);
            w.Write(build.Dex);
            w.Write(build.WeaponAtk);
            w.Write(build.DmgPct);
            w.Write(build.CritPct);
            w.Write(build.FinalPct);
            w.Write(build.BossPct);
            w.Write(build.NormalPct);
            w.Write(build.FinalDamagePct);
            w.Write(build.CritDamage);
            w.Write(build.IedPct);
            w.Write(build.Level);
            w.Write(build.WeaponType);
            w.Write(build.WeaknessProp);
            w.Write(build.SkillMasteryPct);
            w.Write(build.MpEaterProp);
            w.Write(build.MpEaterPct);
            w.Write(build.MpEaterBossPct);
            w.Write(build.DrainPct);
            w.Write(build.DrainMax);
            w.Write(build.MarkProp);
            w.Write(build.IgnoreElemPct);
            w.Write(build.MagicDmgPct);
            w.Write(build.DotTimePct);
            w.Write(build.DotFinalPct);
            w.Write(build.IgniteProp);
            w.Write(build.FerventPct);
            w.Write(build.PoisonMistDotPct);
            w.Write(build.MeteorProp);
        }));
    }

    // One skill cast: skill id plus the cast-time damage pct (skill level
    // and combo orbs folded in; buffs send 0, a blocked status of a shield sends Net.BlockPct). The server judges damage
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

    // Drop one bag stack at our feet. The server uses our last State for the
    // map and position, then broadcasts the spawn. Tab is the bag it came from.
    public bool SendDropItem(int itemId, int count, string tab)
    {
        if (!Connected) return false;
        return SendFrame(Net.Encode(Net.DropItem, w => { w.Write(itemId); w.Write(count); w.Write(DropBagRule.Code(tab)); }));
    }

    // Drop mesos at our feet: the empty bag tab tells the server the two ints
    // are the amount's high and low halves.
    public bool SendDropMesos(long amount)
    {
        if (!Connected) return false;
        var (high, low) = Net.SplitDropAmount(amount);
        return SendFrame(Net.Encode(Net.DropItem, w => { w.Write(high); w.Write(low); w.Write(DropBagRule.Code("")); }));
    }

    // Our look, so peers draw our skin, hair, face and worn pieces (sent on
    // connect, re-sent after every look change).
    public void SendAppearance(CharaSlot chara)
    {
        if (!Connected) return;
        SendFrame(Net.Encode(Net.Appearance, w =>
            Net.WriteAppearance(w, chara.Skin, chara.Hair, chara.Face,
                chara.CashWorn ?? new List<int>(), chara.Equips ?? new List<int>())));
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

    public bool TryTakeBall(out BallEvent e) => _ballEvents.TryDequeue(out e);
    public bool TryTakeZone(out ZoneEvent e) => _zoneEvents.TryDequeue(out e);
    public bool TryTakeSummon(out SummonEvent e) => _summonEvents.TryDequeue(out e);
    public bool TryTakeSummonAct(out SummonActEvent e) => _summonActEvents.TryDequeue(out e);
    public bool TryTakePoolBlast(out PoolBlastEvent e) => _poolBlastEvents.TryDequeue(out e);
    public bool TryTakeZoneBlast(out ZoneBlastEvent e) => _zoneBlastEvents.TryDequeue(out e);
    public bool TryTakeMeteorDrop(out MeteorDropEvent e) => _meteorDropEvents.TryDequeue(out e);
    public bool TryTakeCooldownReset(out CooldownResetEvent e) => _cooldownResetEvents.TryDequeue(out e);

    public bool TryTakeMove(out MoveEvent e) => _moveEvents.TryDequeue(out e);

    public bool TryTakeMark(out MarkEvent e) => _markEvents.TryDequeue(out e);

    public bool TryTakeDot(out MobDotEvent e) => _dotEvents.TryDequeue(out e);

    public bool TryTakeDrain(out DrainEvent e) => _drainEvents.TryDequeue(out e);

    public bool TryTakeHurt(out HurtEvent e) => _hurtEvents.TryDequeue(out e);

    public bool TryTakeDrop(out DropEvent e) => _dropEvents.TryDequeue(out e);

    public bool TryTakeName(out NameEvent e) => _nameEvents.TryDequeue(out e);

    public bool TryTakeAppearance(out AppearanceEvent e) => _appearanceEvents.TryDequeue(out e);

    public bool TryTakeQuest(out QuestEvent e) => _questEvents.TryDequeue(out e);

    public bool TryTakeChat(out ChatEvent e) => _chatEvents.TryDequeue(out e);

    public bool TryTakeParty(out PartyEvent e) => _partyEvents.TryDequeue(out e);

    public bool TryTakePartyPlayers(out PartyPlayersEvent e) => _partyPlayersEvents.TryDequeue(out e);

    public bool TryTakePartyAsk(out PartyAskEvent e) => _partyAskEvents.TryDequeue(out e);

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
        if (p[0] == Net.State && p.Length == 20 && p[17] < Net.Actions.Length)
            _events.Enqueue(new RemoteEvent(false,
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13),
                p[17], p[18], p[19] != 0));
        else if (p[0] == Net.Leave && p.Length == 5)
            _events.Enqueue(new RemoteEvent(true, BitConverter.ToInt32(p, 1), 0, 0, 0, 0, 0, false));
        else if (p[0] == Net.MobSpawn && p.Length == 37)
            _mobEvents.Enqueue(new MobEvent(true,
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToSingle(p, 13), BitConverter.ToSingle(p, 17),
                BitConverter.ToInt64(p, 21), 0, BitConverter.ToInt64(p, 29), 0, 0, 0));
        else if (p[0] == Net.MobHit && p.Length == 48)
            _mobEvents.Enqueue(new MobEvent(false,
                BitConverter.ToInt32(p, 1), 0, BitConverter.ToInt32(p, 5), 0, 0, 0,
                BitConverter.ToInt64(p, 9), BitConverter.ToInt64(p, 17),
                BitConverter.ToInt32(p, 25), BitConverter.ToInt64(p, 29), BitConverter.ToInt32(p, 37), p[41] != 0, p[42] != 0, BitConverter.ToInt32(p, 43), p[47] != 0));
        else if (p[0] == Net.SkillFx && p.Length == 23)
            _fxEvents.Enqueue(new SkillFxEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToSingle(p, 13), BitConverter.ToSingle(p, 17), p[21] != 0, p[22] != 0));
        else if (p[0] == Net.Ball && p.Length == 29)
            _ballEvents.Enqueue(new BallEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13), BitConverter.ToSingle(p, 17), BitConverter.ToSingle(p, 21),
                BitConverter.ToInt32(p, 25)));
        else if (p[0] == Net.Zone && p.Length == 46)
            _zoneEvents.Enqueue(new ZoneEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToSingle(p, 13), BitConverter.ToSingle(p, 17), BitConverter.ToSingle(p, 21),
                BitConverter.ToInt32(p, 25), BitConverter.ToInt32(p, 29), p[33] != 0,
                BitConverter.ToSingle(p, 34), BitConverter.ToInt32(p, 38), BitConverter.ToInt32(p, 42)));
        else if (p[0] == Net.Summon && p.Length == 38)
            _summonEvents.Enqueue(new SummonEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToSingle(p, 13), BitConverter.ToSingle(p, 17),
                BitConverter.ToInt32(p, 21), BitConverter.ToInt32(p, 25), p[29] != 0,
                BitConverter.ToInt32(p, 30), BitConverter.ToInt32(p, 34)));
        else if (p[0] == Net.SummonAct && p.Length == 15)
            _summonActEvents.Enqueue(new SummonActEvent(
                BitConverter.ToInt32(p, 1),
                BitConverter.ToSingle(p, 5), BitConverter.ToSingle(p, 9), p[13] != 0, p[14]));
        else if (p[0] == Net.PoolBlast && p.Length == 15)
            _poolBlastEvents.Enqueue(new PoolBlastEvent(
                BitConverter.ToInt32(p, 1), p[5], BitConverter.ToInt32(p, 6), BitConverter.ToInt32(p, 10), p[14] != 0));
        else if (p[0] == Net.ZoneBlast && p.Length == 17)
            _zoneBlastEvents.Enqueue(new ZoneBlastEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13)));
        else if (p[0] == Net.MeteorDrop && p.Length == 14)
            _meteorDropEvents.Enqueue(new MeteorDropEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToSingle(p, 5), BitConverter.ToSingle(p, 9), p[13]));
        else if (p[0] == Net.CooldownReset && p.Length == 5)
            _cooldownResetEvents.Enqueue(new CooldownResetEvent(BitConverter.ToInt32(p, 1)));
        else if (p[0] == Net.MobMove && p.Length == 18)
            _moveEvents.Enqueue(new MoveEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13), p[17] != 0));
        else if (p[0] == Net.MarkStack && p.Length == 9)
            _markEvents.Enqueue(new MarkEvent(BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5)));
        else if (p[0] == Net.MobDot && p.Length == 10)
            _dotEvents.Enqueue(new MobDotEvent(BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), p[9] != 0));
        else if (p[0] == Net.DrainStacks && p.Length == 2)
            _drainEvents.Enqueue(new DrainEvent(p[1]));
        else if (p[0] == Net.Hurt && p.Length == 21)
            _hurtEvents.Enqueue(new HurtEvent(
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5), BitConverter.ToInt32(p, 9),
                BitConverter.ToInt64(p, 13)));
        else if (p[0] == Net.DropSpawn && p.Length == 47)
            _dropEvents.Enqueue(new DropEvent(true,
                BitConverter.ToInt32(p, 1), BitConverter.ToInt32(p, 5),
                BitConverter.ToSingle(p, 9), BitConverter.ToSingle(p, 13),
                BitConverter.ToSingle(p, 17), BitConverter.ToSingle(p, 21),
                BitConverter.ToInt32(p, 25), BitConverter.ToInt32(p, 29), BitConverter.ToInt32(p, 33),
                BitConverter.ToInt64(p, 37), 0, p[45] != 0, DropBagRule.Name(p[46])));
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
