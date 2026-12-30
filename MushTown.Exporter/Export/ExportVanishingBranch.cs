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
        // V2 preset: open 219's exits automatically once 230/240 join the open map list.
        if (maps.ContainsKey(450001230)) Open(450001219, "PS00", 450001230, "PV00");
        if (maps.ContainsKey(450001240)) Open(450001219, "PS01", 450001240, "PV00");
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
