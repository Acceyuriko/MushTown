using MushTown.Shared;

namespace MushTown.Client;

// One map's json, sorted and checked. Nothing of the game is touched here: a bad map throws before MushTownGame.LoadMapData
// changes anything, so the old map stays and the menu can retry cleanly.
internal static class MapLoader
{
    internal sealed record LoadedMap(MapData Map, List<int> Layers, FootholdItem SpawnGround, List<List<int>> PortalDelays,
        List<List<int>> ReactorDelays, Dictionary<string, SpineData> Spines);

    internal static LoadedMap Load(string assetsDir, int mapId)
    {
        var map = MushTownGame.LoadJson<MapData>(Path.Combine(assetsDir, "maps", $"{mapId}.json"));
        // hidden objects are not drawn in the default map state; visible objects
        // come before tiles, inside a layer, then by z, then by file order
        // (OrderBy is stable, so the file index stays the tiebreak) (FrmMapRender.cs:1353-1412)
        map.Objs = map.Objs.Where(o => !o.Hide).OrderBy(o => o.Layer).ThenBy(o => o.Z).ToList();
        map.Tiles = map.Tiles.OrderBy(t => t.Layer).ThenBy(t => t.Z).ToList();
        var layers = map.Tiles.Select(t => t.Layer).Concat(map.Objs.Select(o => o.Layer)).Distinct().OrderBy(l => l).ToList();
        var spawnGround = SceneMath.GroundBelow(map.Footholds, map.Info.SpawnX, map.Info.SpawnY)
            ?? throw new InvalidDataException($"map {mapId}: no foothold under spawn ({map.Info.SpawnX},{map.Info.SpawnY})");
        var portalDelays = map.Portals.Select(p => p.Frames.Select(f => f.Delay).ToList()).ToList();
        for (int i = 0; i < portalDelays.Count; i++)
            if (portalDelays[i].Any(x => x <= 0))
                throw new InvalidDataException($"map {mapId} portal {i} has a bad delay");
        var reactorDelays = map.Reactors.Select(r => r.Frames.Select(f => f.Delay).ToList()).ToList();
        for (int i = 0; i < reactorDelays.Count; i++)
            if (map.Reactors[i].Frames.Count == 0 || reactorDelays[i].Any(x => x <= 0))
                throw new InvalidDataException($"map {mapId} reactor {i} has no frames or a bad delay");
        // stale maps predate bgm/minimap: an empty image with a minimap missing
        // from the WZ is allowed (the minimap window skips drawing it); an image
        // with zero width/height would divide by zero in ToDot, and a map written
        // before the minimap export has no ArtW/ArtH, so the well would not match
        // the picture. Not a map this build can draw.
        if (map.Info.Bgm == "" || (map.MiniMap.Image != "" && (map.MiniMap.Width <= 0 || map.MiniMap.Height <= 0
            || map.MiniMap.ArtW <= 0 || map.MiniMap.ArtH <= 0)))
            throw new InvalidDataException($"map {mapId} is stale: re-run export");
        // Map Spine clips are read and checked before the map commits. The
        // client shares these parsed clips with its per-map page cache.
        var spines = new Dictionary<string, SpineData>();
        foreach (string rel in map.Backs.Select(b => b.Spine).Concat(map.Objs.Select(o => o.Spine))
                     .OfType<string>().Distinct())
        {
            string path = Path.Combine(assetsDir, rel);
            if (!File.Exists(path)) throw new InvalidDataException($"map {mapId}: missing spine {rel}");
            var data = MushTownGame.LoadJson<SpineData>(path);
            if (data.Fps <= 0 || data.Slots.Count == 0 || data.Slots[0].Frames.Count == 0)
                throw new InvalidDataException($"map {mapId}: bad spine {rel}");
            string dir = Path.GetDirectoryName(path)!;
            foreach (string page in data.Pages)
                if (!File.Exists(Path.Combine(dir, page)))
                    throw new InvalidDataException($"map {mapId}: missing spine page {page} for {rel}");
            spines[rel] = data;
        }
        return new LoadedMap(map, layers, spawnGround, portalDelays, reactorDelays, spines);
    }
}
