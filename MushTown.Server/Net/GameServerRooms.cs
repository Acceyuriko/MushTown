using MushTown.Shared;

namespace MushTown.Server;

// The boss rooms of a net game (T-20261220213452). Every entry to a boss battle map runs in a world of its own: its mobs, drops, fight, clock and death counts. The one who
// goes in gets a new room; when he leads a party, the members who stand where he came from (the lobby) are called into it (BossCall), and each says so when he goes (BossJoin).
// All other maps are in _mobs. A player is in a room while he is on its map; a room nobody is in is forgotten, with all that was in it. The frames of a world go to its own
// players only, so two rooms of one map do not see each other.
public sealed partial class GameServer
{
    private int _roomNumber;
    private readonly Dictionary<int, MobWorld> _golluxRooms = new(); // partyId (or -playerId when solo) -> live Gollux room for out00 re-entry
    private readonly Dictionary<int, int> _golluxBlockedLeftMs = new(); // partyId (or -playerId) -> remaining ms of 30m attempt blocking re-entry after leaving with stacks >= 1
    private readonly Dictionary<int, MobWorld> _golluxRewardRooms = new(); // partyId (or -playerId) -> isolated reward map 863010700 instance

    private int GolluxKey(int playerId)
    {
        var (party, _) = _party.PartyAndMembers(playerId);
        return party != 0 ? party : -playerId;
    }

    // The world a player is in.
    private MobWorld WorldOf(int id) => _clients.TryGetValue(id, out var c) ? c.World : _mobs;

    // The world of all other maps, every room that somebody is in, and any preserved empty Gollux rooms (so 30m / P3 90s clocks keep ticking).
    private IEnumerable<MobWorld> Worlds() => _clients.Values.Select(c => c.World).Concat(_golluxRooms.Values).Concat(_golluxRewardRooms.Values).Prepend(_mobs).Distinct();

    internal void RecordGolluxRewardExit(int playerId, MobWorld from, int map)
    {
        if (map != GolluxData.RewardMap) return;
        foreach (var (key, world) in _golluxRewardRooms.ToList())
        {
            if (world != from) continue;
            bool anyoneLeft = _clients.Any(kv => kv.Key != playerId && kv.Value.World == world);
            if (!anyoneLeft) _golluxRewardRooms.Remove(key);
        }
    }

    internal void RecordGolluxExit(int playerId, MobWorld from, int map)
    {
        if (map != GolluxData.HeadMap) return;
        var gf = from.GolluxOf(map);
        if (gf is not { Phase: >= 1 and <= 3 } || gf.AllowReentry) return;
        int left = from.RoomLeftMs(map);
        if (left > 0) _golluxBlockedLeftMs[GolluxKey(playerId)] = left;
    }

    internal void PruneGolluxRooms(int elapsedMs)
    {
        foreach (int key in _golluxBlockedLeftMs.Keys.ToList())
        {
            int left = _golluxBlockedLeftMs[key] - elapsedMs;
            if (left <= 0) _golluxBlockedLeftMs.Remove(key);
            else _golluxBlockedLeftMs[key] = left;
        }
        foreach (var (key, world) in _golluxRooms.ToList())
        {
            var gf = world.GolluxOf(GolluxData.HeadMap);
            int left = world.RoomLeftMs(GolluxData.HeadMap);
            if (gf != null && (gf.Cleared || gf.Failed))
            {
                _golluxBlockedLeftMs.Remove(key);
                _golluxRooms.Remove(key);
            }
            else if (gf == null || gf.Phase is < 1 or > 3 || left <= 0)
            {
                _golluxRooms.Remove(key);
            }
        }
    }

    private void ToWorld(MobWorld world, byte[] frame, int exceptId = -1)
    {
        foreach (var kv in _clients)
            if (kv.Value.World == world && kv.Key != exceptId) Send(kv.Value, frame);
    }

    // The world of the map a player comes to. On a boss battle map: the room he was called into while somebody is in it, else a new one (a called member gets it under the
    // same number, so the others called with him still meet him there). Opened: he made a room of his own, not called, so his party is to be called.
    // Blocked: Gollux re-entry refused (player left with stacks >= 1 during this attempt's 30m window). Caller holds _mobLock.
    private (MobWorld World, bool Opened, bool Blocked) WorldFor(Client client, int clientId, int map)
    {
        int? joined = client.Joined;
        client.Joined = null;
        if (map == GolluxData.RewardMap)
        {
            int rkey = GolluxKey(clientId);
            _golluxRooms.Remove(rkey);
            _golluxBlockedLeftMs.Remove(rkey);
            if (!_golluxRewardRooms.TryGetValue(rkey, out var rewardWorld))
            {
                rewardWorld = _mobs.NewRoom(++_roomNumber);
                rewardWorld.EnterMap(map);
                _golluxRewardRooms[rkey] = rewardWorld;
            }
            return (rewardWorld, false, false); // reward map never triggers CallParty (players transition via BossLeaveEvent)
        }
        if (!_mobs.IsBossBattleMap(map)) return (_mobs, false, false);
        if (map == GolluxData.HeadMap && joined == null)
        {
            int key = GolluxKey(clientId);
            if (_golluxRooms.TryGetValue(key, out var existing))
            {
                var gf = existing.GolluxOf(map);
                if (gf != null && gf.Phase is >= 1 and <= 3)
                {
                    if (gf.AllowReentry) return (existing, false, false); // resume same instance (stacks == 0)
                    return (client.World, false, true);
                }
                _golluxRooms.Remove(key);
            }
            if (_golluxBlockedLeftMs.TryGetValue(key, out int blockedLeft) && blockedLeft > 0)
                return (client.World, false, true);
            var created = _mobs.NewRoom(++_roomNumber);
            _golluxRooms[key] = created;
            return (created, true, false);
        }
        if (joined is not { } number) return (_mobs.NewRoom(++_roomNumber), true, false);
        return (Worlds().FirstOrDefault(w => w.Number == number) ?? _mobs.NewRoom(number), false, false);
    }

    // The leader of a party made a new room: every member who stands on the map he came from is told to go in with him. Caller holds _mobLock.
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
    private void OnBossJoin(int id, int room)
    {
        lock (_mobLock) _clients[id].Joined = room;
    }
}
