using MushTown.Shared;

namespace MushTown.Server;

// The boss rooms of a net game (T-20261220213452). Every entry to a boss battle map runs in a world of its own: its mobs, drops, fight, clock and death counts. The one who
// goes in gets a new room; when he leads a party, the members who stand where he came from (the lobby) are called into it (BossCall), and each says so when he goes (BossJoin).
// All other maps are in _mobs. A player is in a room while he is on its map; a room nobody is in is forgotten, with all that was in it. The frames of a world go to its own
// players only, so two rooms of one map do not see each other.
public sealed partial class GameServer
{
    private int _roomNumber;

    // The world a player is in.
    private MobWorld WorldOf(int id) => _clients.TryGetValue(id, out var c) ? c.World : _mobs;

    // The world of all other maps, then every room that somebody is in.
    private IEnumerable<MobWorld> Worlds() => _clients.Values.Select(c => c.World).Prepend(_mobs).Distinct();

    private void ToWorld(MobWorld world, byte[] frame, int exceptId = -1)
    {
        foreach (var kv in _clients)
            if (kv.Value.World == world && kv.Key != exceptId) Send(kv.Value, frame);
    }

    // The world of the map a player comes to. On a boss battle map: the room he was called into while somebody is in it, else a new one (a called member gets it under the
    // same number, so the others called with him still meet him there). Opened: he made a room of his own, not called, so his party is to be called. Caller holds _mobLock.
    private (MobWorld World, bool Opened) WorldFor(Client client, int map)
    {
        int? joined = client.Joined;
        client.Joined = null;
        if (!_mobs.IsBossBattleMap(map)) return (_mobs, false);
        if (joined is not { } number) return (_mobs.NewRoom(++_roomNumber), true);
        return (Worlds().FirstOrDefault(w => w.Number == number) ?? _mobs.NewRoom(number), false);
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
