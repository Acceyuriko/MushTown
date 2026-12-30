using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

public static partial class Export
{
    // Script destinations follow plans/arcane-river-portals.csv. Keep PI00 and
    // PI01 for arrival. The wide PCS triggers need ordinary, walkable exits.
    private static void ConnectVanishingPassages(Dictionary<int, MapData> maps)
    {
        var frames = maps[450001005].Portals.Single(p => p.Pn == "PV00").Frames;
        void Open(int id, string name, int target, string landing, int? x = null)
        {
            var map = maps[id];
            var door = map.Portals.Single(p => p.Pn == name);
            door.Tm = target;
            door.Tn = landing;
            door.Pt = PortalRules.Visible;
            door.Frames = frames;
            if (x.HasValue)
            {
                door.X = x.Value;
                door.Y = SceneMath.FootholdY(SceneMath.GroundBelow(map.Footholds, door.X, map.Info.VrTop)!, door.X);
            }
        }

        Open(450001005, "PS00", 450001007, "PI00");
        Open(450001007, "PCS00", 450001005, "PS00", -403);
        Open(450001007, "PCS011", 450001105, "PS00", 1173);
        Open(450001105, "PS00", 450001007, "PI01");
        Open(450001105, "PS01", 450001107, "PI00");
        // 107 has no ladder to its upper landing. Both exits sit on the
        // bottom floor, reachable by dropping from either PI platform.
        Open(450001107, "PCS00", 450001105, "PS01", -1581);
        Open(450001107, "PCS01", 450001100, "PV00", -1260);
        // Cave segment (T-20261230002427): single-candidate script doors from portals.csv.
        Open(450001100, "PS00", 450001200, "PV01");
        Open(450001210, "PS00", 450001215, "PV00");
        Open(450001215, "PS00", 450001218, "PV00");
        Open(450001218, "PS00", 450001219, "PV00");
        // V2 (T-20261230002428): 219's exits open now that 230/240 are open, plus 240 PS00 -> 250 PV00.
        if (maps.ContainsKey(450001230)) Open(450001219, "PS00", 450001230, "PV00");
        if (maps.ContainsKey(450001240)) Open(450001219, "PS01", 450001240, "PV00");
        Open(450001240, "PS00", 450001250, "PV00");
        // CC1 preset: 250 PCS00 picks 450002015 (not 450001250/450002203); enabled now that CC1 opens it.
        // Move off WZ (8,456), which sits floating below VrBottom=230, onto the reachable cliff at x=-630 (y~68),
        // well clear of PV00 (-438) and NPC 3003143 (-323) and free of the upper Layer-2 island (starts at x=-299).
        if (maps.ContainsKey(450002015)) Open(450001250, "PCS00", 450002015, "pt_BackToArc1", -630);
        // RC1 (T-20261230002429): single-candidate script doors into and inside Reverse City.
        Open(450001000, "north00", 450001002, "west00");
        Open(450001002, "east00", 450014010, "west00");
        Open(450014090, "east00", 450014100, "west00");
        // RC2 (T-20261230002430): skip story-map candidates (993176009/993176013);
        // target fixed return portals confirm 140/210. Preset 200 -> 210 opens automatically in RC3.
        Open(450014130, "east00", 450014140, "west00");
        if (maps.ContainsKey(450014210)) Open(450014200, "east00", 450014210, "west00");
        // RC3 (T-20261230002431): the 16 corner pt=10 portals on 450014210-230/320
        // carry tm=999999999 in WZ with tn pointing to the opposite corner on the same
        // map. Point tm at the map itself and attach ph/default frames so they work
        // like 450001010 PH00/PH01 and VerifyLinks validates every landing.
        var phFrames = maps[450001010].Portals.Single(p => p.Pn == "PH00").Frames;
        foreach (int id in new[] { 450014210, 450014220, 450014230, 450014320 })
            if (maps.TryGetValue(id, out var map))
                foreach (var p in map.Portals)
                    if (p.Pt == 10 && p.Tm == PortalRules.NoTarget && !string.IsNullOrEmpty(p.Tn))
                    {
                        p.Tm = id;
                        p.Frames = phFrames;
                    }
        // CC1 (T-20261230002432): main return from Chu Chu back to Vanishing Journey,
        // single-candidate 021 pt_muto -> 023 out00, and preset 025 out00 -> 450015020
        // (stays closed until YY1 opens 450015020). 021/023 do not link 000 (L1 scope).
        Open(450002015, "pt_BackToArc1", 450001250, "PCS00");
        Open(450002021, "pt_muto", 450002023, "out00");
        if (maps.ContainsKey(450015020)) Open(450002025, "out00", 450015020, "west00");
        // YY2 (T-20261230002435): skip story-map candidate 993176803; target fixed return
        // portal 450015180 west00 confirms 170 east00 -> 180 west00.
        Open(450015170, "east00", 450015180, "west00");
        // L1 (T-20261230002437): add the missing return portal on CC1 450002021 to Lachelein
        // Main Street (450003000 out00, picking 450002021 over 270000000). Place it on the
        // reachable flat floor at x=120 (y=155), well clear of pt_muto (-380) and sp (-216).
        // Open single-candidate in01 -> 3300 and in04 -> 3010; preset in02 -> 3400 for L2.
        // Leave 450003010 inv00 (A1) untouched.
        var muto = maps[450002021];
        if (!muto.Portals.Any(p => p.Pn == "toLach"))
        {
            muto.Portals.Add(new PortalItem
            {
                Pn = "toLach",
                Pt = PortalRules.Visible,
                X = 120,
                Y = SceneMath.FootholdY(SceneMath.GroundBelow(muto.Footholds, 120, muto.Info.VrTop)!, 120),
                Tm = 450003000,
                Tn = "out00",
                Frames = frames
            });
        }
        Open(450003000, "out00", 450002021, "toLach");
        Open(450003000, "in01", 450003300, "east00");
        Open(450003000, "in04", 450003010, "out00");
        if (maps.ContainsKey(450003400)) Open(450003000, "in02", 450003400, "west00");
        // L2 (T-20261230002438): open 3000 in03 -> 3500 bottom00 and single-candidate
        // Nightmare Clocktower top00 exits (3530 top00 -> 3540 bottom00 is already fixed;
        // 3540 top00 -> 450004000 stays closed as Lucid entry).
        Open(450003000, "in03", 450003500, "bottom00");
        Open(450003500, "top00", 450003510, "bottom00");
        Open(450003510, "top00", 450003520, "bottom00");
        Open(450003520, "top00", 450003530, "bottom00");
    }

    public static bool RunVanishingBranch(string outDir)
    {
        var dataDir = ExporterPaths.DataDir;
        var root = WzRoot.LoadBase(dataDir, packs: true);
        var str = WzRoot.LoadCategory(dataDir, "String");
        var ids = MapIds.Where(id => id / 1000 == 450001);
        if (!ExportOpenMaps(root, str, dataDir, outDir, new HashSet<string>(), ids)) return false;

        var ui = WzRoot.LoadCategory(dataDir, "UI");
        var mapRoot = WzRoot.LoadCategory(dataDir, "Map");
        return ExportMapUi(ui, mapRoot, str, outDir) && ExportWorldMap(ui, mapRoot, str, outDir);
    }
}
