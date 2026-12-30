using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Server;

// Listen server: assigns ids and relays State frames to every other client;
// a map switch sends Leave to all, a disconnect too. Clients filter states
// by their own map (the server cannot: a newcomer has no map yet, so a
// server-side filter would leave it hearing nothing).
// The server also owns the mobs (a MobWorld): clients entering a map get its
// spawns, and each Attack is judged from the sender's last State and
// broadcast as MobHit (clients drop hits for other maps, like states).
// Accepting peers, reading packets and ticking run on background tasks.
public sealed partial class GameServer : IDisposable
{
    private sealed class Client
    {
        public required TcpClient Tcp;
        public readonly object SendLock = new();
        public required MobWorld World; // the world he is in (GameServerRooms); set under _mobLock
        public int? Joined; // the number of the room he was called into and said he goes to, until his State is there
        public bool ResyncMobs; // true after server forces client back to HeadMap on a 1-frame out00 race
    }

    private readonly Action<string> _log;
    private int _port; // 0 = any free port: Start puts the real one here (Port)
    private readonly Action<Exception> _onFatal;
    private readonly MobWorld _mobs;
    private readonly string _settingsPath;
    private readonly object _rateSaveLock = new(); // saves and publishes rates without waiting for any socket
    private volatile WorldRates _savedRates; // host display; the world applies this only under _mobLock
    private readonly object _mobLock = new(); // guards _names/_questLogs and the MobWorld, which holds the players too (their place, away flag and combat stats per client: missing = beginner default) (read loops run per client)
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private DiscoverResponder? _responder; // answers LAN scans while we run (same lifetime as the listener)
    private int _nextId;
    private readonly ConcurrentDictionary<int, Client> _clients = new();

    // onFatal: what to do when a tick throws (the loop has ended by then: the server stops ticking). The host passes "write a crash log, then exit". The default throws the exception again, so
    // the tick task fails with it and nothing is swallowed.
    // finalRatio: the host's --final-ratio (1 = off): the final damage multiplier of every hit this server judges.
    public GameServer(Action<string> log, string assetsDir, int port = Net.Port, Action<Exception>? onFatal = null, double finalRatio = 1)
    {
        _log = log;
        _onFatal = onFatal ?? (ex => ExceptionDispatchInfo.Capture(ex).Throw());
        _port = port;
        _settingsPath = Path.Combine(Path.GetDirectoryName(assetsDir)!, "data", "settings.json");
        _mobs = new MobWorld(assetsDir, GameSettings.Load(_settingsPath).Rates);
        _mobs.FinalRatio = finalRatio;
        _mobs.RequireBossReady = true;
        _savedRates = _mobs.Rates;
        LoadQuestDefs(assetsDir);
    }

    public WorldRates Rates => _savedRates;

    // The port the server listens on: the one asked for, or after Start the free one the system gave for port 0.
    public int Port => _port;

    // Only the client that owns this in-process server can call this. There is no peer message to set rates.
    public void SetWorldRates(WorldRates rates)
    {
        lock (_rateSaveLock)
        {
            if (rates == _savedRates) return;
            GameSettings.Save(_settingsPath, settings => settings.Rates = rates);
            _savedRates = rates;
        }
    }

    // Called at world boundaries under _mobLock. A kill and its rewards use the same rates.
    private void ApplySavedRates()
    {
        var rates = _savedRates;
        if (rates == _mobs.Rates) return;
        foreach (var world in Worlds()) world.Rates = rates;
        Broadcast(RatesFrame(rates));
    }

    private static byte[] RatesFrame(WorldRates rates) => Net.Encode(Net.WorldRates, w =>
    {
        w.Write((byte)rates.Meso);
        w.Write((byte)rates.Exp);
        w.Write((byte)rates.Drop);
    });

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _responder = new DiscoverResponder(tcpPort: _port);
        _log($"server listening on port {_port}");
        _ = Task.Run(() => AcceptLoop(_cts.Token));
        _ = Task.Run(() => TickLoop(_cts.Token));
    }

    // The AI clock: 10Hz ticks drive mob steps, touches, respawns, and drop
    // expiry. Judge and tick share the mob lock, so a swing and a step never
    // interleave mid-list.
    private const int TickMs = MobWorld.TickMs;
    private const int RoundLogCount = 100;

    private async Task TickLoop(CancellationToken ct)
    {
        try
        {
            var clock = Stopwatch.StartNew();
            long roomClock = 0; // the real time the boss rooms have been given: two steps are not always TickMs apart (a late one, then the ones that catch up)
            var pacer = new RoundPacer(); // when each round starts
            int rounds = 0, lateRounds = 0; // what the work of the rounds took, logged every RoundLogCount rounds
            double workSumMs = 0, workMaxMs = 0;
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(pacer.NextWaitMs(clock.ElapsedMilliseconds), ct);
                double startMs = clock.Elapsed.TotalMilliseconds;
                lock (_mobLock)
                {
                    ApplySavedRates();
                    var all = _mobs.Players.Snapshot();
                    int roomMs = (int)(clock.ElapsedMilliseconds - roomClock);
                    roomClock += roomMs;
                    foreach (var world in Worlds().ToList())
                        TickWorld(world, all.Where(p => WorldOf(p.id) == world).ToList(), roomMs);
                    PruneGolluxRooms();
                }
                double workMs = clock.Elapsed.TotalMilliseconds - startMs; // the wait for the mob lock, the step and the sends
                rounds++;
                workSumMs += workMs;
                workMaxMs = Math.Max(workMaxMs, workMs);
                if (workMs > TickMs) lateRounds++;
                if (rounds < RoundLogCount) continue;
                _log($"server rounds: {rounds}, work avg {workSumMs / rounds:F1} ms, max {workMaxMs:F1} ms, over {TickMs} ms: {lateRounds}");
                rounds = lateRounds = 0;
                workSumMs = workMaxMs = 0;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) // any other exception ends the loop; the host decides what that means (nobody awaits this task)
        {
            _onFatal(ex);
        }
    }

    // One step of one world, with its players, and what it has to tell them. Caller holds _mobLock.
    private void TickWorld(MobWorld world, List<(int id, int map, float x, float y)> players, int roomMs)
    {
        var ev = world.Tick(TickMs, players, roomMs);
        foreach (var s in ev.Strikes) // the balls that arrived: their damage lands now
            BroadcastHit(world, s.hit, s.attacker);
        RaiseDrainLayers(world, players);
        SendEvents(world, TickEvents);
        foreach (var mv in ev.Moves)
            ToWorld(world, Net.Encode(Net.MobMove, w =>
            {
                w.Write(mv.Uid);
                w.Write(mv.Map);
                w.Write(mv.X);
                w.Write(mv.Y);
                w.Write(mv.FacingRight);
            }));
        foreach (var h in ev.Hurts)
            if (_clients.TryGetValue(h.Victim, out var victim))
                Send(victim, Net.Encode(Net.Hurt, w =>
                {
                    w.Write(h.Uid);
                    w.Write(h.Mob);
                    w.Write(h.Map);
                    w.Write(h.Damage);
                    w.Write((byte)(h.Status is { } status ? (int)status + 1 : 0));
                    w.Write(h.StatusMs);
                }));
        foreach (var s in ev.Spawns)
            ToWorld(world, MobSpawnFrame(s));
        foreach (var t in ev.Takes)
            BroadcastDropTake(world, t.uid, t.map, 0, 0, 0, 0, 0);
        foreach (var t in ev.MobTakes) // a mob leaving without dying: its own frame, never a drop take (T-20261222110325)
            ToWorld(world, Net.Encode(Net.MobTake, w =>
            {
                w.Write(t.uid);
                w.Write(t.map);
            }));
    }

    private async Task AcceptLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await _listener!.AcceptTcpClientAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                // a failed accept must not end accepting (shutdown arrives as cancel)
                _log($"accept failed: {ex.Message}");
                continue;
            }
            tcp.NoDelay = true;
            using var closeWhenCancelled = ct.Register(tcp.Close);
            int id = Interlocked.Increment(ref _nextId);
            var client = new Client { Tcp = tcp, World = _mobs };
            _log($"client {id} connected");
            lock (_mobLock) // the new peer gets its initial rates before a later change can broadcast
            {
                if (ct.IsCancellationRequested) break;
                ApplySavedRates();
                if (ct.IsCancellationRequested) break;
                if (!Send(client, Net.Encode(Net.Welcome, w => w.Write(id))) ||
                    !Send(client, RatesFrame(_mobs.Rates)))
                {
                    tcp.Close();
                    continue;
                }
                _clients[id] = client;
                foreach (var kv in _names)
                    Send(client, NameFrame(kv.Key, kv.Value.name, kv.Value.plate));
            }
            // the newcomer's map is unknown until its first State; live states
            // fill peers in within a frame, so no history is sent here
            // Run cleanup even if shutdown happened while the reader was being handed off.
            _ = Task.Run(() => ReadLoop(id, client, ct));
        }
    }

    private async Task ReadLoop(int id, Client client, CancellationToken ct)
    {
        try
        {
            var reader = new NetReader();
            var stream = client.Tcp.GetStream();
            var chunk = new byte[1024];
            while (!ct.IsCancellationRequested)
            {
                int n = await stream.ReadAsync(chunk, ct);
                if (n == 0) break; // peer closed
                foreach (byte[] payload in reader.Feed(chunk, n))
                    OnMessage(id, payload);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log($"client {id} error: {ex.Message}");
        }
        lock (_mobLock) // the client leaves the table; the balls it threw leave the air and its DoTs leave the mobs together: a late hit has no one to credit
        {
            var world = client.World;
            if (_mobs.Players.TryGetPos(id, out var lastPos))
            {
                RecordGolluxRewardExit(id, world, lastPos.map);
                if (lastPos.map == GolluxData.HeadMap) world.ClearGolluxBomb(id, lastPos.map);
            }
            DropAwaitingFromAllWorlds(id);
            _clients.TryRemove(id, out _);
            _rewardTickets.Remove(id);
            _golluxOut00NoticeAt.Remove(id);
            PruneGolluxRooms();
            world.SetPnoHold(PrincessNoData.BattleMap, id, false);
            world.CancelBalls(id);
            world.CancelDoTs(id);
            world.CancelSummons(id);
            world.CancelZones(id);
            SendEvents(world, CancelEvents);
            _mobs.Players.Remove(id);
            _names.Remove(id);
            _appearances.Remove(id);
            _chairs.Remove(id);
            _questLogs.Remove(id);
            _questDropped.Remove(id);
        }
        int party;
        lock (_partyOps) // the party change and its list go together
        {
            _partyHp.Remove(id);
            party = _party.PartyOf(id);
            _party.Leave(id);
            if (party != 0) PushParty(party); // the party sees the member leave
        }
        client.Tcp.Close();
        Broadcast(Net.Encode(Net.Leave, w => w.Write(id)));
        _log($"client {id} left");
    }

    // The player stepped into the cash shop: leave the map (the world keeps
    // ticking) and tell the others. Its next State is a first entry, so the
    // server pushes the live mobs/drops and everyone sees it again.
    private void OnCashShop(int id)
    {
        lock (_mobLock)
        {
            var world = WorldOf(id);
            _chairs.Remove(id);
            DropAwaitingFromAllWorlds(id);
            world.SetPnoHold(PrincessNoData.BattleMap, id, false);
            _mobs.Players.SetAway(id, true);
            world.CancelBalls(id); // a cash-shop entry leaves the map (it counts as leaving): its balls, DoTs and zones go
            world.CancelDoTs(id);
            world.CancelSummons(id);
            world.CancelZones(id);
            SendEvents(world, CancelEvents);
            if (_mobs.Players.ClearPos(id)) ToWorld(world, Net.Encode(Net.Leave, w => w.Write(id)));
        }
    }

    // Clients send State, Attack, Build, SkillCast, Pickup, Name, Appearance, PetState,
    // Chat, CashShop, Died, Revived, the quest trio (Sync/Accept/Complete) and the party
    // messages; anything else means a foreign client.
    // The map id only detects switches (each client filters by its own map).
    private void OnMessage(int id, byte[] payload)
    {
        if (payload[0] == Net.PartyMake && payload.Length == 1)
        {
            OnPartyMake(id);
            return;
        }
        if (payload[0] == Net.PartyInvite && payload.Length == 5)
        {
            OnPartyInvite(id, BitConverter.ToInt32(payload, 1));
            return;
        }
        if (payload[0] == Net.PartyAnswer && payload.Length == 2)
        {
            OnPartyAnswer(id, payload[1] != 0);
            return;
        }
        if (payload[0] == Net.PartyLeave && payload.Length == 1)
        {
            OnPartyLeave(id);
            return;
        }
        if (payload[0] == Net.PartyChat)
        {
            OnPartyChat(id, payload);
            return;
        }
        if (payload[0] == Net.PartyList && payload.Length == 1)
        {
            OnPartyList(id);
            return;
        }
        if (payload[0] == Net.PartyHp && payload.Length == 2)
        {
            OnPartyHp(id, payload[1]);
            return;
        }
        if (payload[0] == Net.Died && payload.Length == 1)
        {
            lock (_mobLock)
            {
                var world = WorldOf(id);
                world.SetDead(id, true); // the totems (and their pools) go for good; Ifrit hides on the next tick
                if (_mobs.Players.TryGetPos(id, out var at))
                {
                    if (_chairs.Remove(id))
                        SendToMap(at.map, Net.ChairFrame(id, 0), id);
                    world.SetPnoHold(at.map, id, false);
                    world.CountDeath(at.map, id); // a boss room takes one of his death counts
                }
                else _chairs.Remove(id);
                SendEvents(world, CancelEvents);
            }
            return;
        }
        if (payload[0] == Net.Revived && payload.Length == 1)
        {
            lock (_mobLock) WorldOf(id).SetDead(id, false); // Ifrit comes back on the next tick
            return;
        }
        if (payload[0] == Net.BossJoin && payload.Length == 5)
        {
            OnBossJoin(id, BitConverter.ToInt32(payload, 1));
            return;
        }
        if (payload[0] == Net.BossReady && payload.Length == 5)
        {
            OnBossReady(id, BitConverter.ToInt32(payload, 1));
            return;
        }
        if (payload[0] == Net.ReactorClick && payload.Length == 5)
        {
            int reactorId = BitConverter.ToInt32(payload, 1);
            lock (_mobLock)
            {
                if (_mobs.Players.TryGetPos(id, out var pos))
                    WorldOf(id).TryClickReactor(pos.map, reactorId);
            }
            return;
        }
        if (payload[0] == Net.UserEffect && payload.Length == 2)
        {
            byte kind = payload[1];
            if (kind is Net.EffectLevelUp or Net.EffectEnchantSuccess or Net.EffectEnchantFailure)
            {
                lock (_mobLock)
                {
                    if (_mobs.Players.TryGetPos(id, out var pos))
                        ToWorld(WorldOf(id), Net.Frame(new UserEffectEvent(id, pos.map, kind)));
                }
            }
            return;
        }
        if (payload[0] == Net.PnoHold && payload.Length == 2)
        {
            bool holding = payload[1] != 0;
            lock (_mobLock)
            {
                if (_mobs.Players.TryGetPos(id, out var pos) && pos.map == PrincessNoData.BattleMap)
                    WorldOf(id).SetPnoHold(pos.map, id, holding);
            }
            return;
        }
        if (payload[0] == Net.PapulatusSeal && payload.Length == 1)
        {
            lock (_mobLock)
            {
                if (_mobs.Players.TryGetPos(id, out var pos) && pos.map == PapulatusData.BattleMap)
                    WorldOf(id).TrySealPapulatusSector(pos.map, id, pos.x, pos.y);
            }
            return;
        }
        if (payload[0] == Net.CashShop && payload.Length == 1)
        {
            OnCashShop(id);
            return;
        }
        if (payload[0] == Net.Name)
        {
            OnName(id, payload);
            return;
        }
        if (payload[0] == Net.Appearance)
        {
            OnAppearance(id, payload);
            return;
        }
        if (payload[0] == Net.PetState)
        {
            OnPetState(id, payload);
            return;
        }
        if (payload[0] == Net.Chair && payload.Length == 5)
        {
            OnChair(id, payload);
            return;
        }
        if (payload[0] == Net.Chat)
        {
            OnChat(id, payload);
            return;
        }
        if (payload[0] == Net.QuestSync)
        {
            OnQuestSync(id, payload);
            return;
        }
        if ((payload[0] == Net.QuestAccept || payload[0] == Net.QuestComplete || payload[0] == Net.QuestAbandon) && payload.Length == 5)
        {
            OnQuestIntent(id, payload[0] == Net.QuestComplete, payload[0] == Net.QuestAbandon, BitConverter.ToInt32(payload, 1));
            return;
        }
        if (payload[0] == Net.Attack && payload.Length == 1)
        {
            OnAttack(id);
            return;
        }
        if (payload[0] == Net.Pickup && payload.Length == 5)
        {
            OnPickup(id, BitConverter.ToInt32(payload, 1));
            return;
        }
        if (payload[0] == Net.PetPickup && payload.Length == 13)
        {
            OnPetPickup(id, BitConverter.ToInt32(payload, 1), BitConverter.ToSingle(payload, 5), BitConverter.ToSingle(payload, 9));
            return;
        }
        if (payload[0] == Net.DropItem && payload.Length >= 20 && payload.Length == 20 + payload[10]) // the old DropItem without the sacrifice flag and the price is not accepted: host and joiners run one build
        {
            OnDropItem(id, BitConverter.ToInt32(payload, 1), BitConverter.ToInt32(payload, 5), DropBagRule.Name(payload[9]), payload[10] == 0 ? null : payload[11..(11 + payload[10])], payload[11 + payload[10]] != 0, BitConverter.ToInt64(payload, 12 + payload[10]));
            return;
        }
        if (payload[0] == Net.SkillCast && payload.Length == 9)
        {
            OnSkill(id, BitConverter.ToInt32(payload, 1), BitConverter.ToInt32(payload, 5));
            return;
        }
        if (payload[0] == Net.Build)
        {
            OnBuild(id, payload);
            return;
        }
        if (payload[0] != Net.State || (payload.Length != 21 && payload.Length != 22))
            throw new InvalidDataException($"bad message type {payload[0]}");
        int map = BitConverter.ToInt32(payload, 5);
        float x = BitConverter.ToSingle(payload, 9);
        float y = BitConverter.ToSingle(payload, 13);
        bool facing = (payload[19] & Net.StateFacing) != 0;
        var client = _clients[id]; // our own read loop: this id is always present
        // The map sync must finish before the next entrant writes its place:
        // otherwise that entrant's State can see the first player and replay
        // its look twice, once in the sync and once when the look changes.
        lock (_mobLock)
        {
            _mobs.Players.SetAway(id, false); // a State after the shop returns to the saved map
            bool first = !_mobs.Players.TryGetPos(id, out var old);
            bool switched = !first && old.map != map;
            var from = client.World;
            // Enforce rule 5-A: >=1 Veilstone stack seals 863010600 out00 -> cannot return to heart 863010500.
            // Pull client back to HeadMap out00 (next State(Head) triggers resync with full BossStateEvent) and throttle chat notice (2s per player).
            if (switched && old.map == GolluxData.HeadMap && map == GolluxData.HeartMap
                && from.GolluxOf(GolluxData.HeadMap) is { AllowReentry: false, Phase: >= 1 and <= 3 })
            {
                client.ResyncMobs = true;
                Send(client, Net.Frame(new BossLeaveEvent(old.map, id, TargetMap: GolluxData.HeadMap)));
                SendOut00BlockedNotice(client, id);
                return;
            }
            // Reward map 863010700 requires a one-shot ticket issued on P3 clear (prevents repeat/exploit farming).
            if (map == GolluxData.RewardMap
                && !(client.World != _mobs && _golluxRewardRooms.Values.Contains(client.World))
                && !HasRewardTicket(id, map))
            {
                Send(client, Net.Frame(new BossLeaveEvent(map, id, TargetMap: GolluxData.LobbyMap)));
                return;
            }
            // Enforce Cygnus banish map lock: cannot exit 271040300 back to 271040100 while Advanced Knights remain alive.
            if (switched && old.map == CygnusData.BanishMap && map == CygnusData.BattleMap
                && from.CygnusFightOf(CygnusData.BattleMap) is { BanishKnightUids.Count: > 0 })
            {
                Send(client, Net.Frame(new BossLeaveEvent(old.map, id, TargetMap: CygnusData.BanishMap)));
                Send(client, Net.Frame(from.StateFor(new BossStateEvent(old.map, CygnusData.BossMob, 1, BossFlags: CygnusData.FlagBanishLocked), id)));
                return;
            }
            var (to, opened) = first || switched ? WorldFor(client, id, map) : (from, false);
            bool resync = client.ResyncMobs && map == GolluxData.HeadMap;
            if (resync) client.ResyncMobs = false;
            _mobs.Players.SetPos(id, map, x, y, facing);
            _mobs.Players.SetInvincible(id, (payload[19] & Net.StateInvincible) != 0);
            _mobs.Players.SetProne(id, payload[17] == Net.ActProne);
            if ((payload[19] & Net.StateDead) != 0 && _chairs.Remove(id))
                SendToMap(map, Net.ChairFrame(id, 0), id);
            bool ccBlocked = (payload[19] & (Net.StateDead | Net.StateStun)) != 0
                || (payload.Length >= 22 && (payload[21] & (Net.StateSeduce | Net.StatePetrify)) != 0);
            if (ccBlocked && map == PrincessNoData.BattleMap)
                to.SetPnoHold(map, id, false);
            if (switched)
            {
                _chairs.Remove(id);
                if (old.map == PrincessNoData.BattleMap) from.SetPnoHold(old.map, id, false);
                // Entering Gollux Heart completes a BossCall(Heart) response; clear AwaitingCall across all rooms (incl. this one)
                // so a member lingering in Heart never stalls the leader in Head for 15s.
                DropAwaitingFromAllWorlds(id, except: map == GolluxData.HeartMap ? null : to);
                RecordGolluxRewardExit(id, from, old.map);
                if (old.map == GolluxData.HeadMap) from.ClearGolluxBomb(id, old.map);
                if (old.map == CraData.PierreMap)
                {
                    _mobs.Players.SetPierreHat(id, BossRules.HatNone);
                    from.Players.SetPierreHat(id, BossRules.HatNone);
                }
                from.CancelBalls(id); // the balls it threw on the old map do not land
                from.CancelDoTs(id); // and the DoTs it left there do not tick
                from.CancelSummons(id, keepFollowers: true); // and so do its summons (with their pools), except the ones that follow it: the tick carries those to the new map (IfritBrain)
                from.CancelZones(id); // and its zones there go away
                if (to != from) from.HandOverFollowers(id, to);
                SendEvents(from, CancelEvents);
                ToWorld(from, Net.Encode(Net.Leave, w => w.Write(id)));
            }
            client.World = to;
            if (switched && to != from) PruneGolluxRooms();
            if (first || switched || resync)
            {
                PushMobs(id, map);
                SyncAppearances(id, map);
                SyncChairs(id, map);
            }
            if (switched && opened) CallParty(id, old.map, map, to.Number);
        }
        ToWorld(client.World, Net.Frame(payload), id);
    }

    // A client's combat stats. Malformed (a bad count, a cut or a longer body) means a foreign client or another version: the connection is dropped.
    private void OnBuild(int id, byte[] payload)
    {
        Build build;
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            build = Net.ReadBuild(r);
            if (ms.Position != ms.Length) throw new FormatException("bytes left after the build");
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad build from {id} ({ex.Message})");
        }
        lock (_mobLock)
            _mobs.Players.SetBuild(id, build);
    }

    // A client entering a map (first State or switch) gets its live mobs. The
    // snapshot and the sends stay under one lock: a kill slipping between
    // them would plant an unkillable ghost on the newcomer.
    private void PushMobs(int id, int map)
    {
        var client = _clients[id]; // our own read loop: this id is always present
        lock (_mobLock)
        {
            var world = client.World;
            world.EnterMap(map);
            var room = world.JoinRoom(map, id); // open/join boss room before MobsOn so the first entrant immediately receives spawned bosses (e.g. 8850011)
            if (map == CraData.VonBonRealmMap && world.VonBonFightOf(CraData.VonBonMap) is { CollapseActive: true, SoulUid: 0 } activeVb)
                world.EnsureVonBonRealmSoul(activeVb);
            foreach (var s in world.MobsOn(map))
                Send(client, MobSpawnFrame(s));
            foreach (var d in world.DropsOn(map))
                Send(client, Net.Frame(d));
            foreach (var z in world.ZonesOn(map))
                Send(client, Net.Frame(z));
            foreach (var e in world.SummonsOn(map))
                Send(client, Net.Frame(e));
            foreach (var (uid, skill) in world.DotsOn(map)) // the poisoned mobs of the map keep their head icons
                Send(client, Net.Frame(new MobDotEvent(uid, skill, true)));
            if (room != null) // a boss battle map: the newcomer is told its time and his deaths
            {
                var fight = world.FightOf(map); // a fight already running: he also sees the body's phase (and whether its platforms stand)
                var gollux = world.GolluxOf(GolluxData.HeadMap);
                var pierre = world.PierreFightOf(map);
                var vonBon = world.VonBonFightOf(map);
                var queen = world.QueenFightOf(map);
                var vellum = world.VellumFightOf(map);
                if (map != GolluxData.HeartMap || gollux != null)
                {
                    bool cygnusAlive = CygnusData.IsBattleOrBanishMap(map) && world.IsCygnusBossAlive;
                    bool pnoAlive = PrincessNoData.IsWaitingOrBattleMap(map) && world.IsPrincessNoBossAlive;
                    var cpb = PinkBeanData.IsBattleOrBanishMap(map) ? world.PinkBeanFightOf(map) : null;
                    bool cpbAlive = cpb != null && cpb.BossMobId != 0;
                    var cpap = map == PapulatusData.BattleMap ? world.PapulatusFightOf(map) : null;
                    bool cpapAlive = cpap != null && cpap.BossMobId != 0;
                    int bossMob = pierre?.PrimaryMobId ?? (vonBon != null ? CraData.VonBonBossMob : queen?.FaceMobId ?? (vellum != null ? CraData.VellumBossMob : gollux?.BossMobId ?? (cygnusAlive ? CygnusData.BossMob : pnoAlive ? PrincessNoData.BossMob : cpbAlive ? cpb!.BossMobId : cpapAlive ? cpap!.BossMobId : fight?.MobId ?? 0)));
                    int stage = pierre?.Phase ?? vonBon?.Phase ?? queen?.Phase ?? vellum?.Phase ?? gollux?.Phase ?? (cygnusAlive || pnoAlive ? 1 : cpbAlive ? cpb!.BossStage : cpapAlive ? cpap!.BossStage : fight?.Stage ?? 0);
                    Send(client, Net.Frame(world.StateFor(new BossStateEvent(map, bossMob, stage), id)));
                }
                if (fight != null) Send(client, Net.Frame(new BossPlatformsEvent(map, fight.PlatformsUp)));
                if (map == PrincessNoData.BattleMap && world.PrincessNoFightOf(map) is { } pnoFight)
                    Send(client, Net.Frame(pnoFight.ToTrigramEvent()));
            }
        }
    }

    // Spawn frames, built once: the tick loop and map entry share them.
    private static byte[] MobSpawnFrame(MobWorld.Spawn s) =>
        Net.Encode(Net.MobSpawn, w =>
        {
            w.Write(s.Uid);
            w.Write(s.Mob);
            w.Write(s.Map);
            w.Write(s.X);
            w.Write(s.Y);
            w.Write(s.MaxHp);
            w.Write(s.Hp);
            w.Write((byte)(s.FacingRight ? 1 : 0));
            w.Write(s.FirstAction);
            w.Write(s.RegenElapsedMs);
        });

    private void Broadcast(byte[] frame, int exceptId = -1)
    {
        foreach (var kv in _clients)
            if (kv.Key != exceptId) Send(kv.Value, frame);
    }

    // One send must never break the rest of a broadcast; the dead client's
    // own read loop notices and cleans up. The result says if the frame went
    // out: a caller that owes the client something (the exp share) needs it.
    private bool Send(Client client, byte[] frame)
    {
        try
        {
            lock (client.SendLock)
                client.Tcp.GetStream().Write(frame);
            return true;
        }
        catch (Exception ex)
        {
            _log($"send failed: {ex.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _listener?.Stop();
        _responder?.Dispose();
        foreach (var kv in _clients) kv.Value.Tcp.Close();
    }
}
