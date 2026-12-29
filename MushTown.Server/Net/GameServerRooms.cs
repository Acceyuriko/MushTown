using MushTown.Shared;

namespace MushTown.Server;

// The boss rooms of a net game (T-20261220213452). Every entry to a boss battle map runs in a world of its own: its mobs, drops, fight, clock and death counts. The one who
// goes in gets a new room; when he leads a party, the members who stand where he came from (the lobby) are called into it (BossCall), and each says so when he goes (BossJoin).
// All other maps are in _mobs. A player is in a room while he is on its map; a room nobody is in is forgotten, with all that was in it. The frames of a world go to its own
// players only, so two rooms of one map do not see each other.
public sealed partial class GameServer
{
    private const long Out00NoticeThrottleMs = 2000;
    private int _roomNumber;
    private readonly Dictionary<int, MobWorld> _golluxRooms = new(); // partyId (or -playerId when solo) -> live Gollux room (shared by 863010500 heart and 863010600 head)
    private readonly Dictionary<int, MobWorld> _golluxRewardRooms = new(); // partyId (or -playerId) -> isolated reward map 863010700 instance
    private readonly Dictionary<int, int> _rewardTickets = new(); // playerId -> one-shot authorized reward map (issued on P3 clear)
    private readonly Dictionary<int, long> _golluxOut00NoticeAt = new(); // playerId -> last TickCount64 we sent Out00BlockedText

    private int GolluxKey(int playerId)
    {
        var (party, _) = _party.PartyAndMembers(playerId);
        return party != 0 ? party : -playerId;
    }

    private void SendOut00BlockedNotice(Client client, int playerId)
    {
        long now = Environment.TickCount64;
        if (_golluxOut00NoticeAt.TryGetValue(playerId, out long last) && now - last < Out00NoticeThrottleMs)
            return;
        _golluxOut00NoticeAt[playerId] = now;
        Send(client, Net.Encode(Net.Chat, w => { w.Write(""); w.Write(GolluxData.Out00BlockedText); }));
    }

    private bool IsGolluxRoomActive(MobWorld world) =>
        _clients.Values.Any(c => c.World == world)
        && world.GolluxOf(GolluxData.HeadMap) is not ({ Cleared: true } or { Failed: true });

    // The world a player is in.
    private MobWorld WorldOf(int id) => _clients.TryGetValue(id, out var c) ? c.World : _mobs;

    // The world of all other maps and every room that somebody is in.
    private IEnumerable<MobWorld> Worlds() => _clients.Values.Select(c => c.World).Concat(_golluxRooms.Values).Concat(_golluxRewardRooms.Values).Prepend(_mobs).Distinct();

    private void DropAwaitingFromAllWorlds(int playerId, MobWorld? except = null)
    {
        foreach (var world in Worlds().ToList())
            if (world != except) world.DropAwaitingPlayer(playerId);
    }

    internal void RecordGolluxRewardExit(int playerId, MobWorld from, int map)
    {
        if (map != GolluxData.RewardMap) return;
        _rewardTickets.Remove(playerId);
        foreach (var (key, world) in _golluxRewardRooms.ToList())
        {
            if (world != from) continue;
            bool anyoneLeft = _clients.Any(kv => kv.Key != playerId && kv.Value.World == world);
            if (!anyoneLeft) _golluxRewardRooms.Remove(key);
        }
    }

    internal void IssueRewardTicket(int playerId, int rewardMap)
    {
        if (rewardMap == GolluxData.RewardMap)
            _rewardTickets[playerId] = rewardMap;
    }

    internal bool HasRewardTicket(int playerId, int rewardMap) =>
        _rewardTickets.TryGetValue(playerId, out int allowed) && allowed == rewardMap;

    private bool ConsumeRewardTicket(int playerId, int rewardMap)
    {
        if (!HasRewardTicket(playerId, rewardMap)) return false;
        _rewardTickets.Remove(playerId);
        return true;
    }

    // Remove empty or finished Gollux rooms immediately (no 30m lobby lockout).
    internal void PruneGolluxRooms()
    {
        foreach (var (key, world) in _golluxRooms.ToList())
        {
            bool occupied = _clients.Values.Any(c => c.World == world);
            if (!occupied)
            {
                world.ClearGolluxRoom();
                if (_golluxRooms.TryGetValue(key, out var cur) && cur == world)
                    _golluxRooms.Remove(key);
                continue;
            }
            var gf = world.GolluxOf(GolluxData.HeadMap);
            if (gf != null && (gf.Cleared || gf.Failed) && _golluxRooms.TryGetValue(key, out var done) && done == world)
                _golluxRooms.Remove(key);
        }
    }

    private void ToWorld(MobWorld world, byte[] frame, int exceptId = -1)
    {
        foreach (var kv in _clients)
            if (kv.Value.World == world && kv.Key != exceptId) Send(kv.Value, frame);
    }

    // The world of the map a player comes to. On a boss battle map: the room he was called into while somebody is in it, else a new one (a called member gets it under the
    // same number, so the others called with him still meet him there). Opened: he made a room of his own, not called, so his party is to be called.
    // Gollux heart (863010500) and head (863010600) share one MobWorld instance; moving between them never recreates the room or re-calls the party.
    private (MobWorld World, bool Opened) WorldFor(Client client, int clientId, int map)
    {
        int? joined = client.Joined;
        client.Joined = null;
        if (map == GolluxData.RewardMap)
        {
            if (client.World != _mobs && _golluxRewardRooms.Values.Contains(client.World))
                return (client.World, false);
            if (!ConsumeRewardTicket(clientId, map))
                return (_mobs, false);
            int rkey = GolluxKey(clientId);
            if (_golluxRooms.TryGetValue(rkey, out var rw) && rw == client.World)
                _golluxRooms.Remove(rkey);
            if (!_golluxRewardRooms.TryGetValue(rkey, out var rewardWorld))
            {
                rewardWorld = _mobs.NewRoom(++_roomNumber);
                rewardWorld.EnterMap(map);
                _golluxRewardRooms[rkey] = rewardWorld;
            }
            return (rewardWorld, false); // reward map never triggers CallParty (players transition via BossLeaveEvent)
        }
        if (!_mobs.IsBossBattleMap(map)) return (_mobs, false);
        if (map is GolluxData.HeartMap or GolluxData.HeadMap)
        {
            int key = GolluxKey(clientId);
            // Already inside a Gollux room (Heart <-> Head): ALWAYS keep the exact same instance, never cross into another room.
            if (joined == null && client.World != _mobs && client.World.IsGolluxRoom)
                return (client.World, false);
            if (joined is { } joinNum)
            {
                var found = Worlds().FirstOrDefault(w => w.Number == joinNum) ?? _mobs.NewRoom(joinNum);
                found.IsGolluxRoom = true;
                if (!_golluxRooms.TryGetValue(key, out var curJoin) || !IsGolluxRoomActive(curJoin))
                    _golluxRooms[key] = found;
                return (found, false);
            }
            var created = _mobs.NewRoom(++_roomNumber);
            created.IsGolluxRoom = true;
            if (!_golluxRooms.TryGetValue(key, out var active) || !IsGolluxRoomActive(active))
                _golluxRooms[key] = created;
            return (created, true);
        }
        if (map is CraData.VonBonMap or CraData.VonBonRealmMap)
        {
            if (joined == null && client.World != _mobs && client.World.IsVonBonRoom)
                return (client.World, false);
            if (joined is { } joinVb)
            {
                var found = Worlds().FirstOrDefault(w => w.Number == joinVb) ?? _mobs.NewRoom(joinVb);
                found.IsVonBonRoom = true;
                return (found, false);
            }
            var created = _mobs.NewRoom(++_roomNumber);
            created.IsVonBonRoom = true;
            return (created, map == CraData.VonBonMap);
        }
        if (map is CygnusData.BattleMap or CygnusData.BanishMap)
        {
            if (joined == null && client.World != _mobs && client.World.IsCygnusRoom)
                return (client.World, false);
            if (joined is { } joinCyg)
            {
                var found = Worlds().FirstOrDefault(w => w.Number == joinCyg) ?? _mobs.NewRoom(joinCyg);
                found.IsCygnusRoom = true;
                return (found, false);
            }
            var created = _mobs.NewRoom(++_roomNumber);
            created.IsCygnusRoom = true;
            return (created, map == CygnusData.BattleMap);
        }
        if (map is PrincessNoData.WaitingMap or PrincessNoData.BattleMap)
        {
            if (joined == null && client.World != _mobs && client.World.IsPrincessNoRoom)
                return (client.World, false);
            if (joined is { } joinPno)
            {
                var found = Worlds().FirstOrDefault(w => w.Number == joinPno) ?? _mobs.NewRoom(joinPno);
                found.IsPrincessNoRoom = true;
                return (found, false);
            }
            var created = _mobs.NewRoom(++_roomNumber);
            created.IsPrincessNoRoom = true;
            return (created, map == PrincessNoData.WaitingMap);
        }
        if (map is PinkBeanData.BattleMap or PinkBeanData.BanishMap)
        {
            if (joined == null && client.World != _mobs && client.World.IsPinkBeanRoom)
                return (client.World, false);
            if (joined is { } joinCpb)
            {
                var found = Worlds().FirstOrDefault(w => w.Number == joinCpb) ?? _mobs.NewRoom(joinCpb);
                found.IsPinkBeanRoom = true;
                return (found, false);
            }
            var created = _mobs.NewRoom(++_roomNumber);
            created.IsPinkBeanRoom = true;
            return (created, map == PinkBeanData.BattleMap);
        }
        if (map == PapulatusData.BattleMap)
        {
            if (joined == null && client.World != _mobs && client.World.IsPapulatusRoom)
                return (client.World, false);
            if (joined is { } joinCpap)
            {
                var found = Worlds().FirstOrDefault(w => w.Number == joinCpap) ?? _mobs.NewRoom(joinCpap);
                found.IsPapulatusRoom = true;
                return (found, false);
            }
            var created = _mobs.NewRoom(++_roomNumber);
            created.IsPapulatusRoom = true;
            return (created, true);
        }
        if (joined is not { } number) return (_mobs.NewRoom(++_roomNumber), true);
        return (Worlds().FirstOrDefault(w => w.Number == number) ?? _mobs.NewRoom(number), false);
    }

    // The leader of a party made a new room: every member who stands on the map he came from is told to go in with him. Caller holds _mobLock.
    // Do NOT add members to AwaitingCall here: a member who declines (e.g. full ETC bag) sends no BossJoin and must not stall the team 15s.
    private void CallParty(int id, int fromMap, int map, int room)
    {
        var (party, members) = _party.PartyAndMembers(id);
        if (party == 0 || members[0] != id) return;
        var frame = Net.Encode(Net.BossCall, w => { w.Write(map); w.Write(room); });
        foreach (int m in members.Skip(1))
            if (_clients.TryGetValue(m, out var c) && _mobs.Players.TryGetPos(m, out var p) && p.map == fromMap)
                Send(c, frame);
    }

    // A called member goes: his next State, on the room's map, puts him into it (see WorldFor: the room may be empty by then).
    // Register AwaitingCall only once the member actually accepts the call via BossJoin and is not already inside the room.
    private void OnBossJoin(int id, int room)
    {
        lock (_mobLock)
        {
            var client = _clients[id];
            client.Joined = room;
            if (Worlds().FirstOrDefault(w => w.Number == room) is { } target)
            {
                bool alreadyInRoom = client.World == target
                    && _mobs.Players.TryGetPos(id, out var pos)
                    && target.HasRoomMap(pos.map);
                if (!alreadyInRoom)
                    target.ExpectBossCallInRoom(id);
            }
        }
    }

    // A client rendered the first real frame of a boss battle map (after preload).
    private void OnBossReady(int id, int map)
    {
        lock (_mobLock)
        {
            if (!_mobs.Players.TryGetPos(id, out var pos) || pos.map != map) return;
            WorldOf(id).MarkBossReady(map, id);
        }
    }
}
