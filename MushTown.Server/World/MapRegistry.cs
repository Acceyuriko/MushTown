using MushTown.Shared;

namespace MushTown.Server;

// The map data the world has loaded, and which maps have their mobs spawned. A map is data here, not an object: every body carries its Map id (the mobs stay in one list in the order they
// were spawned, and the events come out in that order).
internal sealed class MapRegistry : Component
{
    private readonly string _assetsDir;
    private readonly Dictionary<int, MapData> _maps = new();
    private readonly HashSet<int> _spawned = new();

    public MapRegistry(string assetsDir) => _assetsDir = assetsDir;

    public MapData this[int map] => _maps[map]; // a map is there once EnterMap loaded it

    public MapData Load(int map)
    {
        if (!_maps.TryGetValue(map, out var data))
        {
            data = ServerAssets.LoadJson<MapData>(Path.Combine(_assetsDir, "maps", $"{map}.json"));
            _maps[map] = data;
        }
        return data;
    }

    public bool IsSpawned(int map) => _spawned.Contains(map);

    public void MarkSpawned(int map) => _spawned.Add(map);

    public void ClearSpawned(int map) => _spawned.Remove(map);
}
