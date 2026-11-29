using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Server;

// Listen server: assigns ids and relays State frames to every other client;
// a map switch sends Leave to all, a disconnect too. Clients filter states
// by their own map (the server cannot: a newcomer has no map yet, so a
// server-side filter would leave it hearing nothing).
// The server also owns the mobs (a MobWorld): clients entering a map get its
// spawns, and each Attack is judged from the sender's last State and
// broadcast as MobHit (clients drop hits for other maps, like states).
// All socket work runs on background tasks; the host only calls Start/Dispose.
public sealed partial class GameServer : IDisposable
{
    private sealed class Client
    {
        public required TcpClient Tcp;
        public readonly object SendLock = new();
    }

    private readonly Action<string> _log;
    private readonly int _port;
    private readonly Action<Exception> _onFatal;
    private readonly MobWorld _mobs;
    private readonly object _mobLock = new(); // guards _pos/_builds/_names/_questLogs and the MobWorld (read loops run per client)
    private readonly Dictionary<int, (int map, float x, float y, bool facing)> _pos = new();
    private readonly HashSet<int> _away = new(); // in the cash shop: out of _pos, no attacks/pickups/party invites
    private readonly Dictionary<int, Build> _builds = new(); // combat stats per client (missing = beginner default)
    private readonly Dictionary<int, (string name, int plate)> _names = new(); // name tags per client (missing = CLI session)
    private readonly Dictionary<int, AppearanceEvent> _appearances = new(); // latest look per client (missing = plain beginner)
    private readonly Dictionary<int, QuestData> _questDefs = new(); // quest defs (shared ref: one log per client over these)
    private readonly Dictionary<int, (QuestLog log, CharaSlot chara)> _questLogs = new(); // quest copies per client (missing = CLI or pre-Sync)
    private readonly Dictionary<int, HashSet<int>> _questDropped = new(); // quests whose complete/forfeit already landed: a trailing Sync must not restore them
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private DiscoverResponder? _responder; // answers LAN scans while we run (same lifetime as the listener)
    private int _nextId;
    private readonly ConcurrentDictionary<int, Client> _clients = new();

    // onFatal: what to do when a tick throws (the loop has ended by then: the server stops ticking). The host passes "write a crash log, then exit". The default throws the exception again, so
    // the tick task fails with it and nothing is swallowed.
    public GameServer(Action<string> log, string assetsDir, int port = Net.Port, Action<Exception>? onFatal = null)
    {
        _log = log;
        _onFatal = onFatal ?? (ex => ExceptionDispatchInfo.Capture(ex).Throw());
        _port = port;
        _mobs = new MobWorld(assetsDir);
        LoadQuestDefs(assetsDir);
    }

    // Quest defs the server judges against: official plus customs (same
    // files, same clash rule as the client). No validation here: the host's
    // client already fails loud on bad customs at boot; a joiner's foreign
    // customs simply match no def and its intents go unanswered.
    private void LoadQuestDefs(string assetsDir)
    {
        string questDir = Path.Combine(assetsDir, "quest");
        if (Directory.Exists(questDir))
            foreach (string f in Directory.GetFiles(questDir, "*.json"))
            {
                var q = LoadJson<QuestData>(f);
                _questDefs[q.QuestId] = q;
            }
        string custom = Path.Combine(Path.GetDirectoryName(assetsDir)!, "quests");
        if (Directory.Exists(custom))
            foreach (string f in Directory.GetFiles(custom, "*.json"))
            {
                var q = LoadJson<QuestData>(f);
                _questDefs[q.QuestId] = q;
            }
    }

    private static T LoadJson<T>(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream)
            ?? throw new InvalidDataException($"{path} is empty or broken");
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        _responder = new DiscoverResponder(tcpPort: _port);
        _log($"server listening on port {_port}");
        _ = Task.Run(() => AcceptLoop(_cts.Token));
        _ = Task.Run(() => TickLoop(_cts.Token));
    }

    // The AI clock: 10Hz ticks drive mob steps, touches, respawns, and drop
    // expiry. Judge and tick share the mob lock, so a swing and a step never
    // interleave mid-list.
    private const int TickMs = MobWorld.TickMs;

    private async Task TickLoop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TickMs, ct);
                lock (_mobLock)
                {
                    var players = new List<(int id, int map, float x, float y)>();
                    foreach (var kv in _pos) players.Add((kv.Key, kv.Value.map, kv.Value.x, kv.Value.y));
                    var ev = _mobs.Tick(TickMs, players);
                    foreach (var s in ev.Strikes) // the balls that arrived: their damage lands now
                        BroadcastHit(s.hit, s.attacker);
                    BroadcastZones(); // a hit that landed now may have started Ignite's wall
                    BroadcastMeteorDrops(); // and a hit may have rolled a meteor of Meteor Shower's passive
                    BroadcastCooldownResets(); // or a Mist Eruption blast of this tick may have reset Flame Haze
                    BroadcastSummons();
                    BroadcastSummonActs(); // where Ifrit went and what it does now
                    BroadcastPoolBlasts(); // the blasts the chain and the fire hits of this tick set off
                    BroadcastFreshDrops();
                    BroadcastMarkChanges();
                    BroadcastDotChanges();
                    BroadcastDrainLayers(players);
                    foreach (var mv in ev.Moves)
                        Broadcast(Net.Encode(Net.MobMove, w =>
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
                            }));
                    foreach (var s in ev.Spawns)
                        Broadcast(MobSpawnFrame(s));
                    foreach (var t in ev.Takes)
                        BroadcastDropTake(t.uid, t.map, 0, 0, 0, 0, 0);
                }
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
            int id = Interlocked.Increment(ref _nextId);
            var client = new Client { Tcp = tcp };
            _clients[id] = client;
            _log($"client {id} connected");
            Send(client, Net.Encode(Net.Welcome, w => w.Write(id)));
            lock (_mobLock) // the newcomer needs its peers' tags (states carry no names)
                foreach (var kv in _names)
                    Send(client, NameFrame(kv.Key, kv.Value.name, kv.Value.plate));
            // the newcomer's map is unknown until its first State; live states
            // fill peers in within a frame, so no history is sent here
            _ = Task.Run(() => ReadLoop(id, client, ct), ct);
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
            _clients.TryRemove(id, out _);
            _mobs.CancelBalls(id);
            _mobs.CancelDoTs(id);
            _mobs.CancelSummons(id);
            _mobs.CancelZones(id);
            BroadcastZones();
            BroadcastSummons();
            BroadcastPoolBlasts();
            _pos.Remove(id);
            _away.Remove(id);
            _builds.Remove(id);
            _names.Remove(id);
            _appearances.Remove(id);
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
        bool had;
        lock (_mobLock)
        {
            _away.Add(id);
            _mobs.CancelBalls(id); // a cash-shop entry leaves the map (it counts as leaving): its balls, DoTs and zones go
            _mobs.CancelDoTs(id);
            _mobs.CancelSummons(id);
            _mobs.CancelZones(id);
            BroadcastZones();
            BroadcastSummons();
            BroadcastPoolBlasts();
            had = _pos.Remove(id);
        }
        if (had) Broadcast(Net.Encode(Net.Leave, w => w.Write(id)));
    }

    // Clients send State, Attack, Build, SkillCast, Pickup, Name, Appearance,
    // Chat, CashShop, Died, the quest trio (Sync/Accept/Complete) and the party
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
                _mobs.CancelSummons(id); // the summons (and the pools of a totem) die with the player
                BroadcastZones();
                BroadcastSummons();
                BroadcastPoolBlasts();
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
        if (payload[0] == Net.DropItem && payload.Length == 10)
        {
            OnDropItem(id, BitConverter.ToInt32(payload, 1), BitConverter.ToInt32(payload, 5), DropBagRule.Name(payload[9]));
            return;
        }
        if (payload[0] == Net.SkillCast && payload.Length == 9)
        {
            OnSkill(id, BitConverter.ToInt32(payload, 1), BitConverter.ToInt32(payload, 5));
            return;
        }
        if (payload[0] == Net.Build && payload.Length == 129)
        {
            lock (_mobLock)
                _builds[id] = new Build(
                    BitConverter.ToInt64(payload, 1),
                    BitConverter.ToInt64(payload, 9),
                    BitConverter.ToInt64(payload, 17),
                    BitConverter.ToInt32(payload, 25),
                    BitConverter.ToInt32(payload, 29),
                    BitConverter.ToInt32(payload, 33),
                    BitConverter.ToInt32(payload, 37),
                    BitConverter.ToInt32(payload, 41),
                    BitConverter.ToInt32(payload, 45),
                    BitConverter.ToInt32(payload, 49),
                    BitConverter.ToInt32(payload, 53),
                    BitConverter.ToInt32(payload, 57),
                    BitConverter.ToInt32(payload, 61),
                    BitConverter.ToInt32(payload, 65),
                    BitConverter.ToInt32(payload, 69),
                    BitConverter.ToInt32(payload, 73),
                    BitConverter.ToInt32(payload, 77),
                    BitConverter.ToInt32(payload, 81),
                    BitConverter.ToInt32(payload, 85),
                    BitConverter.ToInt32(payload, 89),
                    BitConverter.ToInt32(payload, 93),
                    BitConverter.ToInt32(payload, 97),
                    BitConverter.ToInt32(payload, 101),
                    BitConverter.ToInt32(payload, 105),
                    BitConverter.ToInt32(payload, 109),
                    BitConverter.ToInt32(payload, 113),
                    BitConverter.ToInt32(payload, 117),
                    BitConverter.ToInt32(payload, 121),
                    BitConverter.ToInt32(payload, 125));
            return;
        }
        if (payload[0] != Net.State || payload.Length != 20)
            throw new InvalidDataException($"bad message type {payload[0]}");
        int map = BitConverter.ToInt32(payload, 5);
        float x = BitConverter.ToSingle(payload, 9);
        float y = BitConverter.ToSingle(payload, 13);
        bool facing = payload[19] != 0;
        bool first, switched;
        // The map sync must finish before the next entrant writes _pos:
        // otherwise that entrant's State can see the first player and replay
        // its look twice, once in the sync and once when the look changes.
        lock (_mobLock)
        {
            _away.Remove(id); // a State after the shop returns to the saved map
            first = !_pos.TryGetValue(id, out var old);
            switched = !first && old.map != map;
            _pos[id] = (map, x, y, facing);
            if (switched)
            {
                _mobs.CancelBalls(id); // the balls it threw on the old map do not land
                _mobs.CancelDoTs(id); // and the DoTs it left there do not tick
                _mobs.CancelSummons(id, keepFollowers: true); // and so do its summons (with their pools), except the ones that follow it: the tick carries those to the new map (MobWorld.CarryTo)
                _mobs.CancelZones(id); // and its zones there go away
                BroadcastZones();
                BroadcastSummons();
                BroadcastPoolBlasts();
                Broadcast(Net.Encode(Net.Leave, w => w.Write(id)));
            }
            if (first || switched)
            {
                PushMobs(id, map);
                SyncAppearances(id, map);
            }
        }
        Broadcast(Net.Frame(payload), id);
    }

    // A client's look: stored so a map entry can replay it, and relayed to the
    // same map when the client is already there. It can beat the first State
    // (the client sends it on connect); the map sync then carries it.
    private void OnAppearance(int id, byte[] payload)
    {
        AppearanceEvent look;
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            look = Net.ReadAppearance(r, id);
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad appearance from {id} ({ex.Message})");
        }
        byte[] frame = Net.AppearanceFrame(look);
        lock (_mobLock)
        {
            _appearances[id] = look;
            if (_pos.TryGetValue(id, out var p)) SendToMap(p.map, frame, id);
        }
    }

    // A player entering a map: send it every look on that map, and send its
    // own look to them. The client stores a look before the matching State,
    // so either order is safe.
    private void SyncAppearances(int id, int map)
    {
        var client = _clients[id]; // our own read loop: this id is always present
        lock (_mobLock)
        {
            foreach (var kv in _appearances)
                if (kv.Key != id && _pos.TryGetValue(kv.Key, out var p) && p.map == map)
                    Send(client, Net.AppearanceFrame(kv.Value));
            if (_appearances.TryGetValue(id, out var mine))
                SendToMap(map, Net.AppearanceFrame(mine), id);
        }
    }

    // One frame to every client on a map except the sender. Caller holds _mobLock.
    private void SendToMap(int map, byte[] frame, int exceptId)
    {
        foreach (var kv in _pos)
            if (kv.Key != exceptId && kv.Value.map == map && _clients.TryGetValue(kv.Key, out var client))
                Send(client, frame);
    }

    // A client's name + plate: stored and relayed to every other client (a
    // re-send after a ring change overwrites). Malformed means a foreign client.
    private void OnName(int id, byte[] payload)
    {
        string name;
        int plate;
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            name = r.ReadString();
            plate = r.ReadInt32();
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad name from {id} ({ex.Message})");
        }
        lock (_mobLock)
            _names[id] = (name, plate);
        Broadcast(NameFrame(id, name, plate), id);
    }

    private static byte[] NameFrame(int id, string name, int plate) =>
        Net.Encode(Net.Name, w =>
        {
            w.Write(id);
            w.Write(name);
            w.Write(plate);
        });

    // One chat line: the client sends only the text, the server adds the
    // sender name and relays the line to every client (the sender too: it
    // sees its own line like the others do).
    private void OnChat(int id, byte[] payload)
    {
        string text;
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            text = r.ReadString();
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad chat from {id} ({ex.Message})");
        }
        string name = PlayerName(id);
        Broadcast(Net.Encode(Net.Chat, w =>
        {
            w.Write(name);
            w.Write(text);
        }));
    }

    // A client's quest state: level plus taken/done ids plus kill counters.
    // Adopted as the authoritative copy (it is the player's save); from here
    // the server evolves it through judged kills and confirmed intents, and
    // the client re-syncs on level-up to carry the mirror. Malformed means a
    // foreign client. One log per client over the shared defs: states are
    // per-log, so a shared log would tangle clients.
    private void OnQuestSync(int id, byte[] payload)
    {
        var chara = new CharaSlot();
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            chara.Level = r.ReadInt32();
            for (int n = r.ReadInt32(); n > 0; n--) chara.Quests.Add(r.ReadInt32());
            for (int n = r.ReadInt32(); n > 0; n--) chara.QuestsDone.Add(r.ReadInt32());
            for (int n = r.ReadInt32(); n > 0; n--) chara.QuestKills[r.ReadString()] = r.ReadInt32();
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad quest sync from {id} ({ex.Message})");
        }
        int oldLevel = 0;
        lock (_mobLock)
        {
            // Re-syncs merge, never clobber: a level-up Sync can trail an
            // intent or a kill push still in flight, so membership unions
            // and counters take the max (a Sync racing its QuestOk re-grows
            // then re-shrinks: harmless, payouts stay client-guarded).
            if (_questLogs.TryGetValue(id, out var old))
            {
                oldLevel = old.chara.Level;
                foreach (int q in old.chara.Quests) if (!chara.Quests.Contains(q)) chara.Quests.Add(q);
                foreach (int q in old.chara.QuestsDone) if (!chara.QuestsDone.Contains(q)) chara.QuestsDone.Add(q);
                foreach (var kv in old.chara.QuestKills)
                    chara.QuestKills[kv.Key] = Math.Max(kv.Value, chara.QuestKills.TryGetValue(kv.Key, out int n) ? n : 0);
            }
            // A Sync can trail a complete/forfeit: the client has not seen the
            // answer yet, so its snapshot still names the quest. The server
            // already removed it; do not let the union take it back.
            if (_questDropped.TryGetValue(id, out var dropped))
                foreach (int q in dropped)
                {
                    chara.Quests.Remove(q);
                    if (_questDefs.TryGetValue(q, out var def))
                        for (int i = 0; i < def.Kills.Count; i++) chara.QuestKills.Remove($"{q}:{i}");
                }
            var log = new QuestLog(_questDefs);
            log.Sync(chara);
            _questLogs[id] = (log, chara);
        }
        if (oldLevel != chara.Level) // a level-up: the party list shows the level
        {
            lock (_partyOps)
            {
                int party = _party.PartyOf(id);
                if (party != 0) PushParty(party);
            }
        }
    }

    // An accept/turn-in/forfeit intent: the server runs the same act on its
    // copy and confirms, so a client can only take what it may, turn in what
    // it finished, and drop what it holds. A failed act answers nothing (the
    // client pre-checks on the same state, so only a hacked client hears
    // silence). Unknown quests (joiner customs the host lacks) and missing
    // copies (CLI, pre-Sync) also answer nothing: logged, never fatal.
    private void OnQuestIntent(int id, bool complete, bool abandon, int quest)
    {
        lock (_mobLock)
        {
            if (!_questLogs.TryGetValue(id, out var q) || !_questDefs.ContainsKey(quest))
            {
                _log($"client {id} asked about untracked quest {quest}");
                return;
            }
            bool ok = abandon ? q.log.Abandon(q.chara, quest)
                : complete ? q.log.Complete(q.chara, quest) : q.log.Accept(q.chara, quest);
            if (!ok) return;
            if (complete || abandon)
            {
                if (!_questDropped.TryGetValue(id, out var dropped))
                    _questDropped[id] = dropped = new HashSet<int>();
                dropped.Add(quest);
            }
            else if (_questDropped.TryGetValue(id, out var accepted))
                accepted.Remove(quest);
            if (abandon) Send(_clients[id], Net.Encode(Net.QuestGone, w => w.Write(quest)));
            else Send(_clients[id], Net.Encode(Net.QuestOk, w => { w.Write(quest); w.Write(complete); }));
        }
    }

    // One of the attacker's kills: its quests tick on the server's copy and
    // each bumped counter is pushed back (the client sets, never bumps, in
    // net play). No copy means nothing hunts (CLI, pre-Sync): skip quietly.
    private void PushQuestKills(int attacker, int mob)
    {
        if (!_questLogs.TryGetValue(attacker, out var q)) return;
        var client = _clients[attacker]; // our own read loop: this id is always present
        foreach (var b in q.log.BumpKills(q.chara, mob))
            Send(client, Net.Encode(Net.QuestKill, w =>
            {
                w.Write(b.quest);
                w.Write(b.index);
                w.Write(b.count);
            }));
    }

    // The Attack carries no body: the swing is judged from the sender's last
    // State (its position and facing) and its Build (combat stats; CLI
    // clients never send one, so they swing as beginners). Every mob in
    // reach takes one hit. Judge and broadcast under one lock: two swings
    // landing together must reach every screen in the order they were judged,
    // or HP would jump back up.
    // No swing cooldown on purpose: LAN self-play trusts the client (like movement).
    private void OnAttack(int id)
    {
        lock (_mobLock)
        {
            if (!_pos.TryGetValue(id, out var p)) return; // no State yet: nothing to judge from
            if (!_builds.TryGetValue(id, out var build)) build = Progression.Beginner;
            if (build.WeaponAtk <= 0) return; // empty hand: the swing was a client bug or a foreign client
            foreach (var h in _mobs.Strike(p.map, p.x, p.y, p.facing, Random.Shared, build, id))
                BroadcastHit(h, id);
            BroadcastMarkChanges();
            BroadcastFreshDrops();
        }
    }

    // A skill cast: damaging actives are judged from the sender's last State
    // and Build like a swing (their hits carry the skill id for hit sparks); a
    // skill that throws a ball (Energy Bolt) only sends the ball here, and the
    // hits come from the tick loop when it arrives;
    // buffs and other non-damage casts move on the caster's own screen, so the
    // server only relays the effect. The caster plays its own effect live
    // and skips this echo. Unknown skill ids mean a foreign client. No
    // MP/cooldown/level checks: LAN self-play trusts the client (the
    // Character data lives client-side; pct arrives cast-ready).
    private void OnSkill(int id, int skill, int pct)
    {
        lock (_mobLock)
        {
            if (!_pos.TryGetValue(id, out var p)) return; // no State yet: nothing to judge from
            bool damage = _mobs.IsDamageSkill(skill); // unknown id throws: a foreign client
            Broadcast(Net.Encode(Net.SkillFx, w =>
            {
                w.Write(id);
                w.Write(skill);
                w.Write(p.map);
                w.Write(p.x);
                w.Write(p.y);
                w.Write(p.facing);
                w.Write((byte)(skill == WzSkillData.ElementalAdaptation && pct == Net.BlockPct ? 1 : 0)); // only the shield reports a blocked status this way
            }), id);
            if (!damage) return; // utility/buff: the effect is the whole message
            if (!_builds.TryGetValue(id, out var build)) build = Progression.Beginner;
            foreach (var h in _mobs.SkillStrike(p.map, p.x, p.y, p.facing, Random.Shared, build, skill, pct, id))
                BroadcastHit(h, id);
            foreach (var b in _mobs.TakeLaunches()) // a ball is thrown: everyone sees it fly, the damage comes on arrival
                Broadcast(Net.Encode(Net.Ball, w =>
                {
                    w.Write(b.Skill);
                    w.Write(b.Map);
                    w.Write(b.FromX);
                    w.Write(b.FromY);
                    w.Write(b.ToX);
                    w.Write(b.ToY);
                    w.Write(b.DelayMs);
                }));
            BroadcastZones(); // a ground zone is started: everyone sees it, the poison comes from the tick loop
            BroadcastZoneBlasts(); // a Mist Eruption cast picked its mists: everyone sees the explosion wind up and show on the attack frame
            BroadcastMeteorDrops(); // a skill that hit at once may have rolled a meteor of Meteor Shower's passive
            BroadcastCooldownResets();
            BroadcastSummons();
            BroadcastPoolBlasts(); // a summon is put down: everyone sees it
            BroadcastMarkChanges();
            BroadcastFreshDrops();
        }
    }

    // The zones started or taken away since the last call, to everyone (clients drop the ones of other maps). Call it under the mob lock.
    private void BroadcastZones()
    {
        foreach (var z in _mobs.TakeZones())
            Broadcast(ZoneFrame(z));
    }

    // The mists a Mist Eruption cast will blow up since the last call, to everyone (clients drop the ones of other maps). Call it under the mob lock.
    private void BroadcastZoneBlasts()
    {
        foreach (var e in _mobs.TakeZoneBlasts())
            Broadcast(Net.Encode(Net.ZoneBlast, w =>
            {
                w.Write(e.Skill);
                w.Write(e.Map);
                w.Write(e.X);
                w.Write(e.Y);
            }));
    }

    // The meteors of Meteor Shower's passive that started to fall since the last call, to everyone (clients drop the ones of other maps). Call it under the mob lock.
    private void BroadcastMeteorDrops()
    {
        foreach (var e in _mobs.TakeMeteorDrops())
            Broadcast(Net.Encode(Net.MeteorDrop, w =>
            {
                w.Write(e.Map);
                w.Write(e.X);
                w.Write(e.Y);
                w.Write((byte)e.Variant);
            }));
    }

    // The cooldowns a cast ended early (Mist Eruption's blast ends Flame Haze's) since the last call: each goes only to its owner, whose client keeps the cooldowns. Call it under the mob lock.
    private void BroadcastCooldownResets()
    {
        foreach (var (attacker, skill) in _mobs.TakeCooldownResets())
            if (_clients.TryGetValue(attacker, out var client))
                Send(client, Net.Encode(Net.CooldownReset, w => w.Write(skill)));
    }

    // The summons started or taken away since the last call, to everyone (clients drop the ones of other maps). Call it under the mob lock.
    private void BroadcastSummons()
    {
        foreach (var e in _mobs.TakeSummons())
            Broadcast(SummonFrame(e));
    }

    // Where Ifrit is and what it does, when that changed in this tick, to everyone (clients drop the ones of other maps). Call it under the mob lock.
    private void BroadcastSummonActs()
    {
        foreach (var e in _mobs.TakeSummonActs())
            Broadcast(Net.Encode(Net.SummonAct, w =>
            {
                w.Write(e.Uid);
                w.Write(e.X);
                w.Write(e.Y);
                w.Write(e.FacingRight);
                w.Write(e.Mode);
            }));
    }

    // The pools that blew up since the last call, to everyone (clients drop the ones of other maps). Call it under the mob lock.
    private void BroadcastPoolBlasts()
    {
        foreach (var e in _mobs.TakePoolBlasts())
            Broadcast(Net.Encode(Net.PoolBlast, w =>
            {
                w.Write(e.Zone);
                w.Write((byte)e.Index);
                w.Write(e.Map);
                w.Write(e.Attacker);
                w.Write(e.Paid);
            }));
    }

    private static byte[] SummonFrame(SummonEvent e) =>
        Net.Encode(Net.Summon, w =>
        {
            w.Write(e.Uid);
            w.Write(e.Skill);
            w.Write(e.Map);
            w.Write(e.X);
            w.Write(e.Y);
            w.Write(e.LifeMs);
            w.Write(e.DelayMs);
            w.Write(e.Gone);
            w.Write(e.Attacker);
            w.Write(e.AgeMs);
        });

    private static byte[] ZoneFrame(ZoneEvent z) =>
        Net.Encode(Net.Zone, w =>
        {
            w.Write(z.Uid);
            w.Write(z.Skill);
            w.Write(z.Map);
            w.Write(z.Left);
            w.Write(z.Right);
            w.Write(z.Y);
            w.Write(z.LifeMs);
            w.Write(z.DelayMs);
            w.Write(z.Gone);
            w.Write(z.OriginX);
            w.Write(z.StepMs);
            w.Write(z.AgeMs);
        });

    // One pickup: the drop must exist on the taker's map within reach. The
    // take carries the loot, so the taker's client claims it and every other
    // client just clears the view. A miss sends nothing (the client retries).
    private void OnPickup(int id, int uid)
    {
        lock (_mobLock)
        {
            if (!_pos.TryGetValue(id, out var p)) return; // no State yet: nothing to judge from
            var d = _mobs.Pickup(uid, p.map, p.x, p.y);
            if (d == null) return;
            BroadcastDropTake(d.Uid, d.Map, id, d.Kind, d.Id, d.Count, d.Amount);
        }
    }

    // Kill drops land right after the judging that made them (same lock, so
    // the take race starts after every screen could see the drop).
    private void BroadcastFreshDrops()
    {
        foreach (var d in _mobs.TakeDrops())
            Broadcast(DropSpawnFrame(d));
    }

    // Empirical Knowledge stack changes after a judging or a tick: each goes only to its own attacker's client (nobody else
    // sees these marks). A change names the mob uid and the new stack count (0 = the marks are gone).
    private void BroadcastMarkChanges()
    {
        foreach (var (attacker, uid, stacks) in _mobs.TakeMarkChanges())
            if (_clients.TryGetValue(attacker, out var client))
                Send(client, Net.Encode(Net.MarkStack, w => { w.Write(uid); w.Write(stacks); }));
    }

    // The DoT skills that came on a mob or left it, to everyone (each client draws one head icon per skill on the mob). Call it under the mob lock.
    private void BroadcastDotChanges()
    {
        foreach (var (uid, skill, on) in _mobs.TakeDotChanges())
            Broadcast(DotFrame(uid, skill, on));
    }

    private static byte[] DotFrame(int uid, int skill, bool on) =>
        Net.Encode(Net.MobDot, w =>
        {
            w.Write(uid);
            w.Write(skill);
            w.Write(on);
        });

    // Elemental Drain layers: once a tick, each player who has the skill gets the count near him (the caster's own DoT skills on the nearby mobs),
    // sent to that player every tick; the client draws the buff icon and the two stat rows from it. Caller holds
    // _mobLock (players is that tick's _pos snapshot).
    private void BroadcastDrainLayers(List<(int id, int map, float x, float y)> players)
    {
        foreach (var p in players)
        {
            if (!_builds.TryGetValue(p.id, out var build) || build.DrainMax <= 0) continue;
            int layers = _mobs.DrainLayers(p.map, p.x, p.y, build.DrainMax, p.id);
            if (_clients.TryGetValue(p.id, out var client))
                Send(client, Net.Encode(Net.DrainStacks, w => w.Write((byte)layers)));
        }
    }

    // A player drop: the mesos or item leave that client, the server makes the
    // ground drop from the sender's last State and broadcasts it.
    private void OnDropItem(int id, int itemId, int count, string tab)
    {
        long amount = tab == "" ? Net.JoinDropAmount(itemId, count) : 0;
        if (tab == "")
        {
            if (amount <= 0) return;
        }
        else if (itemId <= 0 || count <= 0) return;
        lock (_mobLock)
        {
            if (!_pos.TryGetValue(id, out var p)) return; // no State yet: nothing to drop from
            if (tab == "") _mobs.DropItem(p.map, p.x, p.y, "", DropKind.Mesos, 0, 0, amount);
            else _mobs.DropItem(p.map, p.x, p.y, tab, DropKind.Item, itemId, count);
            BroadcastFreshDrops();
        }
    }

    // One drop gone: claimed (taker + loot) or expired (taker 0, no loot).
    private void BroadcastDropTake(int uid, int map, int taker, int kind, int id, int count, long amount) =>
        Broadcast(Net.Encode(Net.DropTake, w =>
        {
            w.Write(uid);
            w.Write(map);
            w.Write(taker);
            w.Write(kind);
            w.Write(id);
            w.Write(count);
            w.Write(amount);
        }));

    // One judged hit to every client (basic swings and skills share this wire shape).
    // A killing blow also ticks the attacker's quests (serverside copy) and
    // pushes the bumped counters back to the killer only. The exp in the frame
    // is the attacker's share: a party kill splits it (GameServerParty).
    private void BroadcastHit(MobWorld.Hit h, int attacker)
    {
        bool kill = h.Settle && h.HpLeft == 0; // the other segments of a cast only show a number: no EXP share, no quest kill
        long exp = kill ? ShareKillExp(h.Exp, attacker, h.Map) : h.Exp;
        Broadcast(Net.Encode(Net.MobHit, w =>
        {
            w.Write(h.Uid);
            w.Write(h.Map);
            w.Write(h.Damage);
            w.Write(h.HpLeft);
            w.Write(attacker);
            w.Write(exp);
            w.Write(h.Skill);
            w.Write(h.Crit);
            w.Write(h.Settle);
            w.Write(h.MpGain);
            w.Write(h.Dot);
        }));
        if (kill)
            PushQuestKills(attacker, h.Mob);
    }

    // A client entering a map (first State or switch) gets its live mobs. The
    // snapshot and the sends stay under one lock: a kill slipping between
    // them would plant an unkillable ghost on the newcomer.
    private void PushMobs(int id, int map)
    {
        var client = _clients[id]; // our own read loop: this id is always present
        lock (_mobLock)
        {
            _mobs.EnterMap(map);
            foreach (var s in _mobs.MobsOn(map))
                Send(client, MobSpawnFrame(s));
            foreach (var d in _mobs.DropsOn(map))
                Send(client, DropSpawnFrame(d));
            foreach (var z in _mobs.ZonesOn(map))
                Send(client, ZoneFrame(z));
            foreach (var e in _mobs.SummonsOn(map))
                Send(client, SummonFrame(e));
            foreach (var (uid, skill) in _mobs.DotsOn(map)) // the poisoned mobs of the map keep their head icons
                Send(client, DotFrame(uid, skill, true));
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
        });

    private static byte[] DropSpawnFrame(MobWorld.Drop d) =>
        Net.Encode(Net.DropSpawn, w =>
        {
            w.Write(d.Uid);
            w.Write(d.Map);
            w.Write(d.X);
            w.Write(d.Y);
            w.Write(d.FromX);
            w.Write(d.FromY);
            w.Write(d.Kind);
            w.Write(d.Id);
            w.Write(d.Count);
            w.Write(d.Amount);
            w.Write(d.Fresh);
            w.Write(DropBagRule.Code(d.Tab));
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
