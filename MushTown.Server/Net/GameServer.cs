using System.Collections.Concurrent;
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
    private readonly object _mobLock = new(); // guards _names/_questLogs and the MobWorld, which holds the players too (their place, away flag and combat stats per client: missing = beginner default) (read loops run per client)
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

    // What the world raised, sent type by type, each to its audience (a client on another map drops what is not its map's). Each place that sends has its own order of the types (the order its sends had
    // when each type had its own method; the tick sends the most):
    // the tick: a Megiddo Flame that landed makes flames (ball), a hit that landed now may have started Ignite's wall (zone), rolled a meteor of Meteor Shower's passive (meteor), or a Mist Eruption blast may have reset Flame Haze (cooldown); the summons,
    // where Ifrit went and what it does now, the blasts the chain and the fire hits of this tick set off, the kill drops, the stack and DoT changes and the Elemental Drain layers.
    private static readonly Type[] TickEvents =
    {
        typeof(BallEvent), typeof(ZoneEvent), typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(MobWorld.Drop), typeof(MarkEvent),
        typeof(MobDotEvent), typeof(DrainEvent),
    };

    // A skill cast: the ball is thrown (everyone sees it fly, the damage comes on arrival), a ground zone is started (the poison comes from the tick loop), a Mist Eruption cast picked its mists (everyone sees
    // the explosion wind up and show on the attack frame), a skill that hit at once may have rolled a meteor, a cooldown ended, a summon is put down.
    private static readonly Type[] CastEvents =
    {
        typeof(BallEvent), typeof(ZoneEvent), typeof(ZoneBlastEvent), typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(SummonEvent), typeof(PoolBlastEvent), typeof(MarkEvent),
        typeof(MobWorld.Drop),
    };

    // A swing: the marks it put on, the drops it made (kill drops land right after the judging that made them, same lock, so the take race starts after every screen could see the drop).
    private static readonly Type[] SwingEvents = { typeof(MarkEvent), typeof(MobWorld.Drop) };

    // A player's things leave the map (it left, died, switched map or went to the cash shop): the zones, summons and pool blasts that came of it.
    private static readonly Type[] CancelEvents = { typeof(ZoneEvent), typeof(SummonEvent), typeof(PoolBlastEvent) };

    private static readonly Type[] DropEvents = { typeof(MobWorld.Drop) };

    private async Task TickLoop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TickMs, ct);
                lock (_mobLock)
                {
                    var players = _mobs.Players.Snapshot();
                    var ev = _mobs.Tick(TickMs, players);
                    foreach (var s in ev.Strikes) // the balls that arrived: their damage lands now
                        BroadcastHit(s.hit, s.attacker);
                    RaiseDrainLayers(players);
                    SendEvents(TickEvents);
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
            SendEvents(CancelEvents);
            _mobs.Players.Remove(id);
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
            _mobs.Players.SetAway(id, true);
            _mobs.CancelBalls(id); // a cash-shop entry leaves the map (it counts as leaving): its balls, DoTs and zones go
            _mobs.CancelDoTs(id);
            _mobs.CancelSummons(id);
            _mobs.CancelZones(id);
            SendEvents(CancelEvents);
            had = _mobs.Players.ClearPos(id);
        }
        if (had) Broadcast(Net.Encode(Net.Leave, w => w.Write(id)));
    }

    // Clients send State, Attack, Build, SkillCast, Pickup, Name, Appearance,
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
                _mobs.SetDead(id, true); // the totems (and their pools) go for good; Ifrit hides on the next tick
                SendEvents(CancelEvents);
            }
            return;
        }
        if (payload[0] == Net.Revived && payload.Length == 1)
        {
            lock (_mobLock) _mobs.SetDead(id, false); // Ifrit comes back on the next tick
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
        if (payload[0] == Net.Build)
        {
            OnBuild(id, payload);
            return;
        }
        if (payload[0] != Net.State || payload.Length != 20)
            throw new InvalidDataException($"bad message type {payload[0]}");
        int map = BitConverter.ToInt32(payload, 5);
        float x = BitConverter.ToSingle(payload, 9);
        float y = BitConverter.ToSingle(payload, 13);
        bool facing = payload[19] != 0;
        bool first, switched;
        // The map sync must finish before the next entrant writes its place:
        // otherwise that entrant's State can see the first player and replay
        // its look twice, once in the sync and once when the look changes.
        lock (_mobLock)
        {
            _mobs.Players.SetAway(id, false); // a State after the shop returns to the saved map
            first = !_mobs.Players.TryGetPos(id, out var old);
            switched = !first && old.map != map;
            _mobs.Players.SetPos(id, map, x, y, facing);
            if (switched)
            {
                _mobs.CancelBalls(id); // the balls it threw on the old map do not land
                _mobs.CancelDoTs(id); // and the DoTs it left there do not tick
                _mobs.CancelSummons(id, keepFollowers: true); // and so do its summons (with their pools), except the ones that follow it: the tick carries those to the new map (IfritBrain)
                _mobs.CancelZones(id); // and its zones there go away
                SendEvents(CancelEvents);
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
            if (!_mobs.Players.TryGetPos(id, out var p)) return; // no State yet: nothing to judge from
            if (!_mobs.Players.TryGetBuild(id, out var build)) build = Progression.Beginner;
            if (build.WeaponAtk <= 0) return; // empty hand: the swing was a client bug or a foreign client
            foreach (var h in _mobs.Strike(p.map, p.x, p.y, p.facing, Random.Shared, build, id))
                BroadcastHit(h, id);
            SendEvents(SwingEvents);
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
            if (!_mobs.Players.TryGetPos(id, out var p)) return; // no State yet: nothing to judge from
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
            if (!_mobs.Players.TryGetBuild(id, out var build)) build = Progression.Beginner;
            foreach (var h in _mobs.SkillStrike(p.map, p.x, p.y, p.facing, Random.Shared, build, skill, pct, id))
                BroadcastHit(h, id);
            SendEvents(CastEvents);
        }
    }

    // The events the world raised of these types since the last call, each to its audience. Call it under the mob lock.
    private void SendEvents(Type[] order)
    {
        foreach (var type in order)
            foreach (var e in _mobs.Events.Take(type))
            {
                var frame = Net.Frame(e);
                if (e.Audience == IWorldEvent.Everyone) Broadcast(frame);
                else if (_clients.TryGetValue(e.Audience, out var client)) Send(client, frame);
            }
    }

    // Elemental Drain layers: once a tick, each player who has the skill gets the count near him (the caster's own DoT skills on the nearby mobs); the client draws the buff icon and the two stat rows from it.
    // Caller holds _mobLock (players is that tick's snapshot of the players' places). The events go out with the others (TickEvents).
    private void RaiseDrainLayers(List<(int id, int map, float x, float y)> players)
    {
        foreach (var p in players)
        {
            if (!_mobs.Players.TryGetBuild(p.id, out var build) || build.Passive(ElementalDrain.Max) <= 0) continue;
            _mobs.Events.Raise(new DrainEvent(_mobs.DrainLayers(p.map, p.x, p.y, build.Passive(ElementalDrain.Max), p.id), p.id));
        }
    }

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
                Send(client, Net.Frame(d));
            foreach (var z in _mobs.ZonesOn(map))
                Send(client, Net.Frame(z));
            foreach (var e in _mobs.SummonsOn(map))
                Send(client, Net.Frame(e));
            foreach (var (uid, skill) in _mobs.DotsOn(map)) // the poisoned mobs of the map keep their head icons
                Send(client, Net.Frame(new MobDotEvent(uid, skill, true)));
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
