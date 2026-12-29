using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Arcane River raw WZ export (T-20261229222811): the plan maps and mobs that are
// not open yet, exported as data + art only. A full `export` re-exports the
// arcane mobs that are in the Mobs table with includeMeta (same file shape);
// the 55 table-outside registered kinds (AFK/wild-boss/death-spawned/summon)
// are written only here. The writers never fight over one mob, and the maps
// stay out of lists/maps.json either way, so the
// world map gains no node and no map becomes enterable - opening stays with the
// per-region connecting tickets. The two lists are the export set, derived from
// plans/arcane-river-maps.csv (scope=450 minus the 7 five-turn boundary maps =
// 492 plan maps; lists/arcane-maps.json keeps the 473 not yet exported: 8 are
// already in lists/maps.json, 11 are the composed Vanishing maps of
// T-20261229204608/T-20261229214935 and are never overwritten from WZ here) and
// plans/arcane-river-mobs.csv + the maps' mob_id_counts (lists/arcane-mobs.json:
// the 155 static-life ids plus the CSV-registered kinds without static points:
// 24 AFK flying, 24 AFK control, 3 wild bosses, 3 death-spawned, 1 Arma summon).
// Rerun `arcane` after changing either list or the map/mob workers; every listed
// mob is re-exported on every run (the list ascends, so 8641000 lands before its
// recolor variants 8641001-8641006 read it; those six stay in the arcane list only
// so a rerun rewrites them in sync with 8641000, and they are recolor clones, not
// counted in the true-exported mob count - see the ticket inventory), and rerunning
// rewrites the same bytes. Per-item failures are
// logged and collected, never silent: this bulk pass reports gaps instead of
// stopping at the first one. VerifyLinks is not run here (a raw plan map may
// return to a map outside the set); door/target checks live in the export tests.
public static partial class Export
{
    // The Arcane River mobs exported raw by `arcane` (lists/arcane-mobs.json).
    // FillMobMeta exports their attack effect/hit/ball frames like the boss
    // families' mobs.
    public static readonly int[] ArcaneMobIds = ExportList.Load("arcane-mobs");

    private static readonly int[] ArcaneMapIds = ExportList.Load("arcane-maps");

    // The plan maps and mobs as data + art only (T-20261229222811).
    public static bool RunArcaneRiver(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var saved = new HashSet<string>();
        // Doors stay when they land on an open map or on a plan map exported raw
        // here; doors to anything else are dropped by ExportMap and logged.
        var keepDoors = new HashSet<int>(MapIds.Concat(ArcaneMapIds));
        var maps = new Dictionary<int, MapData>();
        var failedMaps = new List<int>();
        foreach (int mapId in ArcaneMapIds)
        {
            if (IsGeneratedMap(mapId) || MapIds.Contains(mapId))
            {
                Console.WriteLine($"map {mapId}: already in the open/composed set, skipped");
                continue;
            }
            var map = ExportMap(baseRoot, mapId, outDir, saved, keepDoors);
            if (map == null)
            {
                failedMaps.Add(mapId);
                Console.WriteLine($"map {mapId}: export FAILED (reason above)");
                continue;
            }
            maps[mapId] = map;
        }
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
        {
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs))
            {
                skippedNpcs.Add(npcId);
                Console.WriteLine($"npc {npcId}: export FAILED (reason above), maps drop it");
            }
        }
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        Console.WriteLine($"arcane maps: {maps.Count} exported, {failedMaps.Count} failed" +
            (failedMaps.Count > 0 ? $" [{string.Join(", ", failedMaps)}]" : ""));

        bool sounds = maps.Count == 0 || SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir);
        Console.WriteLine($"arcane bgm: {(sounds ? "ok" : "FAILED (reason above)")}");

        int mobOk = 0;
        var failedMobs = new List<int>();
        foreach (int mobId in ArcaneMobIds)
        {
            bool ok;
            try
            {
                ok = ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"mob {mobId}: export FAILED ({ex.GetType().Name}: {ex.Message})");
                ok = false;
            }
            if (ok) mobOk++;
            else failedMobs.Add(mobId);
        }
        Console.WriteLine($"arcane mobs: {mobOk} exported, {failedMobs.Count} failed" +
            (failedMobs.Count > 0 ? $" [{string.Join(", ", failedMobs)}]" : ""));
        Console.WriteLine($"arcane npcs skipped: {skippedNpcs.Count}" +
            (skippedNpcs.Count > 0 ? $" [{string.Join(", ", skippedNpcs.OrderBy(id => id))}]" : ""));
        return failedMaps.Count == 0 && failedMobs.Count == 0 && sounds;
    }
}
