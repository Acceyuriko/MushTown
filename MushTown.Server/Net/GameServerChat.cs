using MushTown.Shared;

namespace MushTown.Server;

// The chat line, the name tags and the looks of the clients: what the server stores for each client (name and plate, look) so a newcomer and a map entry can replay them, and what it relays
// (a chat line to every client, a look and the pets to the same map; the pets are not stored).
public sealed partial class GameServer
{
    private readonly Dictionary<int, (string name, int plate)> _names = new(); // name tags per client (missing = CLI session)
    private readonly Dictionary<int, AppearanceEvent> _appearances = new(); // latest look per client (missing = plain beginner)
    private readonly Dictionary<int, int> _chairs = new(); // current chair item id per client (missing = standing)

    private void OnChair(int id, byte[] payload)
    {
        int chairId = BitConverter.ToInt32(payload, 1);
        if (chairId != 0 && !ItemData.IsChairId(chairId)) return;
        lock (_mobLock)
        {
            if (chairId != 0 && WorldOf(id).Players.IsDead(id)) return;
            if (chairId != 0 && _mobs.Players.TryGetPos(id, out var curPos) && WorldOf(id).IsNoChairMap(curPos.map)) return;
            if (chairId == 0) _chairs.Remove(id);
            else _chairs[id] = chairId;
            if (_mobs.Players.TryGetPos(id, out var p))
                SendToMap(p.map, Net.ChairFrame(id, chairId), id);
        }
    }

    private void SyncChairs(int id, int map)
    {
        var client = _clients[id];
        lock (_mobLock)
        {
            foreach (var kv in _chairs)
                if (kv.Key != id && _mobs.Players.TryGetPos(kv.Key, out var p) && p.map == map && WorldOf(kv.Key) == client.World)
                    Send(client, Net.ChairFrame(kv.Key, kv.Value));
            if (_chairs.TryGetValue(id, out int myChair))
                SendToMap(map, Net.ChairFrame(id, myChair), id);
        }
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
            if (_mobs.Players.TryGetPos(id, out var p)) SendToMap(p.map, frame, id);
        }
    }

    // A client's pets (T-20261212142743): the list is relayed with the sender's id to the others on its map, and stored nowhere, so a client that
    // leaves, switches map or drops needs nothing cleaned here (the others clear its pets with the peer). A client that has not sent a State yet has
    // no map: its list is dropped, and the next one (it resends every PetStateSync.KeepAliveMs) arrives after the State. A body that is not exactly
    // the layout (a bad count, a cut or a longer body) is a foreign client or another version: the connection is dropped, like a bad look.
    private void OnPetState(int id, byte[] payload)
    {
        PetStateEvent state;
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            state = Net.ReadPetState(r, id);
            if (ms.Position != ms.Length) throw new FormatException("bytes left after the pets");
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad pet state from {id} ({ex.Message})");
        }
        byte[] frame = Net.PetStateFrame(state);
        lock (_mobLock)
        {
            if (_mobs.Players.TryGetPos(id, out var p)) SendToMap(p.map, frame, id);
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
                if (kv.Key != id && _mobs.Players.TryGetPos(kv.Key, out var p) && p.map == map && WorldOf(kv.Key) == client.World)
                    Send(client, Net.AppearanceFrame(kv.Value));
            if (_appearances.TryGetValue(id, out var mine))
                SendToMap(map, Net.AppearanceFrame(mine), id);
        }
    }

    // One frame to every client on the sender's map and in his world, except the sender. Caller holds _mobLock.
    private void SendToMap(int map, byte[] frame, int senderId)
    {
        var world = WorldOf(senderId);
        foreach (var p in _mobs.Players.Placed())
            if (p.id != senderId && p.map == map && _clients.TryGetValue(p.id, out var client) && client.World == world)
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
        {
            _names[id] = (name, plate);
        }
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
}
