using System.Text.Json;
using System.Text.RegularExpressions;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The Arcane River raw export (T-20261229222811): plans 492 maps / 210 mobs, the
// not-yet-open ones exported by `dotnet run --project MushTown.Exporter -- arcane`
// as data + art only. These tests pin the export's two promises: nothing opened
// (the arcane lists stay disjoint from the open list and off the world map), and
// every exported file matches the plan CSVs (doors kept/dropped, mob numbers).
// T-20261230002256 fills the 23 maps that were missing; every arcane map file
// must exist now, and the 22 contact-portal maps carry their pt=3 hRange/vRange.
[TestClass]
public sealed class ArcaneRiverExportTests
{
    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static int[] ListIds(string name) =>
        JsonSerializer.Deserialize<int[]>(File.ReadAllText(
            Path.Combine(Root, "MushTown.Exporter", "Export", "lists", $"{name}.json")))!;

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static bool MapExists(int id) =>
        File.Exists(Path.Combine(Root, "assets", "maps", $"{id}.json"));

    // The 23 plan maps filled by T-20261230002256: 22 carry a pt=3 contact portal
    // (Laqceln dream + Arcana + Moonbridge pairs), 450002019's 2 px platform could
    // not spread its 8642013 spawn. All 23 must exist and match the plan CSV.
    private static readonly int[] FilledMaps =
    {
        450002019, 450003500, 450003510, 450003520, 450003530, 450003540, 450003560,
        450005400, 450005410, 450005411, 450005412, 450005420, 450005430, 450005431,
        450005432, 450005440, 450005500, 450005510, 450005520, 450005530, 450005550,
        450009101, 450009201
    };

    // Minimal CSV reader for the plans tables (quoted fields may hold commas).
    private static List<Dictionary<string, string>> ReadCsv(string relPath)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new System.Text.StringBuilder();
        bool quoted = false;
        foreach (char c in File.ReadAllText(Path.Combine(Root, relPath)))
        {
            if (quoted)
            {
                if (c == '"') quoted = false;
                else field.Append(c);
                continue;
            }
            if (c == '"') { quoted = true; continue; }
            if (c == ',') { row.Add(field.ToString()); field.Clear(); continue; }
            if (c == '\n') { row.Add(field.ToString()); field.Clear(); rows.Add(row); row = new List<string>(); continue; }
            if (c != '\r') field.Append(c);
        }
        row.Add(field.ToString());
        rows.Add(row);
        var header = rows[0];
        var result = new List<Dictionary<string, string>>();
        for (int i = 1; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.All(f => f == "")) continue; // the blank tail row from the final newline
            // A row whose column count drifts from the header fails here on its own
            // line instead of being silently skipped (line = record index + header,
            // exact for these tables: no field carries an embedded newline).
            Assert.IsTrue(r.Count == header.Count, $"{relPath} line {i + 1}: {r.Count} columns, header has {header.Count}");
            result.Add(header.Zip(r, (h, v) => new KeyValuePair<string, string>(h, v)).ToDictionary(kv => kv.Key, kv => kv.Value));
        }
        return result;
    }

    [TestMethod]
    public void ArcaneLists_StayOffTheOpenListAndTheWorldMap()
    {
        var open = ListIds("maps").ToHashSet();
        var arcaneMaps = ListIds("arcane-maps");
        Assert.IsTrue(arcaneMaps.All(id => !open.Contains(id)), "an arcane raw map is in the open list");
        Assert.AreEqual(346, arcaneMaps.Length);
        // Both lists stay strictly ascending: the mob loop relies on it.
        foreach (var (ids, name) in new[] { (arcaneMaps, "arcane-maps"), (ListIds("arcane-mobs"), "arcane-mobs") })
            for (int i = 1; i < ids.Length; i++)
                Assert.IsTrue(ids[i - 1] < ids[i], $"{name}.json not strictly ascending at index {i} ({ids[i - 1]} then {ids[i]})");

        // No world-map node travels to a raw arcane map: PickMap takes the first
        // id the map index holds (lists/maps.json), so every Ours node must carry
        // an open-list id (raw ids may share the node, they never win the pick).
        string wmPath = Path.Combine(Root, "assets", "ui", "worldmap.json");
        Assert.IsTrue(File.Exists(wmPath), $"needs exported assets: {wmPath}");
        using var doc = JsonDocument.Parse(File.ReadAllText(wmPath));
        foreach (var page in doc.RootElement.GetProperty("Maps").EnumerateArray())
            foreach (var node in page.GetProperty("Nodes").EnumerateArray())
                if (node.GetProperty("Ours").GetBoolean())
                    Assert.IsTrue(node.GetProperty("Maps").EnumerateArray().Any(id => open.Contains(id.GetInt32())),
                        $"world map page {page.GetProperty("Name")} node {node.GetProperty("Name")} opens with no open-list map");
    }

    // Each open field must retain its own WZ spawn and door positions, even
    // when it shares a tileset with 010. A copied scene with relabelled doors
    // would also have the same footholds as 010.
    [TestMethod]
    public void VanishingFields_KeepOwnWzPortalsAndTerrain()
    {
        var open = ListIds("maps").ToHashSet();
        var field = JsonSerializer.Serialize(LoadMap(450001010).Footholds);
        var rows = ReadCsv("plans/arcane-river-portals.csv").ToLookup(r => int.Parse(r["map_id"]));
        // Twenty-eight maps (the five passages in T-20261229222628, four cave maps in
        // T-20261230002427, 450001240/450001250 in T-20261230002428, town north00 plus
        // 450001002/450014090 east00 in T-20261230002429, 450014130/450014200 in
        // T-20261230002430, 450014240 in T-20261230002431, 450002015/450002021/
        // 450002025 in T-20261230002432, 450002010 in T-20261230002433, 450015060 in
        // T-20261230002434, 450015170 in T-20261230002435, 450003000 in
        // T-20261230002437, and 450003500/3510/3520/3540 in T-20261230002438) carry
        // opened/preset CSV script gates; thirty-two are opened into ordinary, walkable
        // doors, while 450003540 top00 (Lucid entry), 450002010 pt_out00 (no target),
        // 450014240 east00 (no target), 450015060 pt_regionMove (no target),
        // 450002011-015 pt_StreamUp*, and the town's unrelated scripts stay closed.
        var added = new[] { 450001000, 450001002, 450001005, 450001007, 450001100, 450001105, 450001107, 450001210, 450001215, 450001218, 450001219, 450001240, 450001250, 450002010, 450002015, 450002021, 450002025, 450003000, 450003500, 450003510, 450003520, 450003540, 450014090, 450014130, 450014200, 450014240, 450015060, 450015170 };
        // Four gates take the ground under x: 007 PCS00/PCS011 keep their WZ x
        // but snap y; 107 PCS00/PCS01 move x to the bottom floor and snap y.
        // The others keep their WZ x and y.
        // Open snaps y whenever it is given an x, even when x equals the WZ value.
        var links = new Dictionary<(int, string), (int Target, string Landing, int X, int? WzY)>
        {
            [(450001000, "north00")] = (450001002, "west00", 222, 57),
            [(450001002, "east00")] = (450014010, "west00", 820, 62),
            [(450001005, "PS00")] = (450001007, "PI00", 128, 65),
            [(450001007, "PCS00")] = (450001005, "PS00", -403, null),
            [(450001007, "PCS011")] = (450001105, "PS00", 1173, null),
            [(450001105, "PS00")] = (450001007, "PI01", 552, 71),
            [(450001105, "PS01")] = (450001107, "PI00", 1348, 64),
            [(450001107, "PCS00")] = (450001105, "PS01", -1581, null),
            [(450001107, "PCS01")] = (450001100, "PV00", -1260, null),
            [(450001100, "PS00")] = (450001200, "PV01", 264, 223),
            [(450001210, "PS00")] = (450001215, "PV00", 1260, -30),
            [(450001215, "PS00")] = (450001218, "PV00", 1578, -36),
            [(450001218, "PS00")] = (450001219, "PV00", 1570, 176),
            [(450001219, "PS00")] = (450001230, "PV00", 607, 176),
            [(450001219, "PS01")] = (450001240, "PV00", 607, -69),
            [(450001240, "PS00")] = (450001250, "PV00", 952, 176),
            [(450001250, "PCS00")] = (450002015, "pt_BackToArc1", -630, null),
            [(450002015, "pt_BackToArc1")] = (450001250, "PCS00", -715, 146),
            [(450002021, "pt_muto")] = (450002023, "out00", -380, 153),
            [(450002025, "out00")] = (450015020, "west00", 1095, 138),
            [(450003000, "out00")] = (450002021, "toLach", -930, 80),
            [(450003000, "in01")] = (450003300, "east00", -386, 82),
            [(450003000, "in02")] = (450003400, "west00", 2012, 77),
            [(450003000, "in03")] = (450003500, "bottom00", 2779, 78),
            [(450003000, "in04")] = (450003010, "out00", 1197, 79),
            [(450003500, "top00")] = (450003510, "bottom00", 1011, -2601),
            [(450003510, "top00")] = (450003520, "bottom00", 1015, -2598),
            [(450003520, "top00")] = (450003530, "bottom00", 935, -2596),
            [(450014090, "east00")] = (450014100, "west00", 1152, -219),
            [(450014130, "east00")] = (450014140, "west00", 1002, -209),
            [(450014200, "east00")] = (450014210, "west00", 1584, -2090),
            [(450015170, "east00")] = (450015180, "west00", 1584, 101),
        };
        foreach (int id in added.Concat(Enumerable.Range(450001011, 6)).Concat(Enumerable.Range(450001110, 5))
                     .Concat(new[] { 450001003, 450001200, 450001211, 450001212, 450001213, 450001214, 450001216, 450001217, 450001230, 450001260, 450001261, 450001262 })
                     .Concat(new[] { 450002000, 450002001, 450002002, 450002003, 450002004, 450002005, 450002006, 450002007, 450002008, 450002009, 450002011, 450002012, 450002013, 450002014, 450002016, 450002017, 450002018, 450002019, 450002020, 450002023 })
                     .Concat(new[] { 450003010, 450003100, 450003200, 450003210, 450003220, 450003300, 450003310, 450003320, 450003330, 450003340, 450003350 })
                     .Concat(new[] { 450003400, 450003410, 450003420, 450003430, 450003440, 450003450, 450003530 })
                     .Concat(new[] { 450014010, 450014020, 450014030, 450014040, 450014050, 450014060, 450014070, 450014080, 450014100, 450014110, 450014120 })
                     .Concat(new[] { 450014140, 450014150, 450014160, 450014170, 450014180, 450014190, 450014300, 450014310 })
                     .Concat(new[] { 450014210, 450014220, 450014230, 450014320 })
                     .Concat(new[] { 450015020, 450015030, 450015040, 450015050, 450015070, 450015080, 450015090, 450015100, 450015110, 450015120, 450015130, 450015140 })
                     .Concat(new[] { 450015150, 450015160, 450015180, 450015190, 450015200, 450015210, 450015220, 450015230 })
                     .Concat(new[] { 450015240, 450015250, 450015260, 450015270, 450015280, 450015290, 450015300 }))
        {
            Assert.IsTrue(open.Contains(id));
            var map = LoadMap(id);
            Assert.AreNotEqual(field, JsonSerializer.Serialize(map.Footholds), $"map {id} copies 010 terrain");
            foreach (var row in rows[id])
            {
                if (added.Contains(id) && row["script"] != "")
                {
                    var scriptDoor = map.Portals.Single(p => p.Pn == row["pn"]);
                    if (links.TryGetValue((id, scriptDoor.Pn), out var link))
                    {
                        Assert.AreEqual(link.Target, scriptDoor.Tm, $"map {id} door {scriptDoor.Pn} target");
                        Assert.AreEqual(link.Landing, scriptDoor.Tn, $"map {id} door {scriptDoor.Pn} landing");
                        Assert.AreEqual(PortalRules.Visible, scriptDoor.Pt, $"map {id} door {scriptDoor.Pn} pt");
                        Assert.IsTrue(scriptDoor.Frames.Count > 0, $"map {id} door {scriptDoor.Pn} has no frames");
                        Assert.AreEqual(link.X, scriptDoor.X, $"map {id} door {scriptDoor.Pn} x");
                        var ground = SceneMath.GroundBelow(map.Footholds, scriptDoor.X, map.Info.VrTop)!;
                        Assert.AreEqual(link.WzY ?? SceneMath.FootholdY(ground, scriptDoor.X), scriptDoor.Y,
                            $"map {id} door {scriptDoor.Pn} y");
                        var to = LoadMap(link.Target);
                        var landing = to.Portals.Single(p => p.Pn == link.Landing);
                        Assert.IsNotNull(SceneMath.ArrivalGround(to.Footholds, landing.X, landing.Y),
                            $"map {id} door {scriptDoor.Pn} landing {link.Target}/{link.Landing} has no ground");
                    }
                    else
                    {
                        Assert.AreEqual(PortalRules.NoTarget, scriptDoor.Tm, $"map {id} door {scriptDoor.Pn} tm");
                        Assert.AreEqual((int.Parse(row["x"]), int.Parse(row["y"])), (scriptDoor.X, scriptDoor.Y),
                            $"map {id} door {scriptDoor.Pn}");
                    }
                    continue;
                }
                int target = int.Parse(row["tm"]);
                if (target != PortalRules.NoTarget && !open.Contains(target)) continue;
                if (target == id && !rows[id].Any(r => r["pn"] == row["tn"])) continue; // dropped by ExportMap (450001000 PH00 -> missing PH01)
                if (row["pt"] is "0" or "6") continue; // multi-spawn towns share "sp"; town/refuge tp pads share "tp" (6 rows per map)
                var door = map.Portals.Single(p => p.Pn == row["pn"]);
                // RC3 corner pt=10 portals carry tm=999999999 in WZ with tn on the same map;
                // ConnectVanishingPassages points tm at the map itself and attaches ph art.
                if (row["pt"] == "10" && target == PortalRules.NoTarget && row["tn"] != "")
                {
                    Assert.AreEqual((int.Parse(row["x"]), int.Parse(row["y"]), id, row["tn"]),
                        (door.X, door.Y, door.Tm, door.Tn), $"map {id} same-map pt=10 door {door.Pn}");
                    Assert.IsTrue(door.Frames.Count > 0, $"map {id} same-map pt=10 door {door.Pn} has ph art");
                    continue;
                }
                Assert.AreEqual((int.Parse(row["x"]), int.Parse(row["y"]), target, row["tn"]),
                    (door.X, door.Y, door.Tm, door.Tn), $"map {id} door {door.Pn}");
            }
        }
    }

    // Doors: every exported portal row of portals.csv survives except the two
    // exporter drops (target outside the keep set; same-map target name missing).
    // Script doors (portals.csv `script` non-empty; their tm is always the
    // no-target sentinel) are counted separately so a dropped script gate cannot
    // hide inside the total.
    [TestMethod]
    public void ExportedArcaneMaps_PortalCountsMatchPortalsCsv()
    {
        var keep = ListIds("maps").Concat(ListIds("arcane-maps")).ToHashSet();
        var rows = ReadCsv("plans/arcane-river-portals.csv");
        var byMap = rows.GroupBy(r => r["map_id"]).ToDictionary(g => g.Key, g => g.ToList());
        var missing = ListIds("arcane-maps").Where(id => !MapExists(id)).OrderBy(id => id).ToArray();
        Assert.AreEqual(0, missing.Length, "arcane maps missing: " + string.Join(", ", missing));
        foreach (int mapId in ListIds("arcane-maps"))
        {
            var csv = byMap[$"{mapId}"];
            var pnSet = csv.Select(r => r["pn"]).ToHashSet();
            int expected = csv.Count(r =>
            {
                int tm = int.Parse(r["tm"]);
                if (tm != PortalRules.NoTarget && !keep.Contains(tm)) return false;
                if (tm == mapId && !pnSet.Contains(r["tn"])) return false;
                return true;
            });
            var map = LoadMap(mapId);
            Assert.AreEqual(expected, map.Portals.Count, $"map {mapId} portal count");
            var scriptPns = csv.Where(r => r["script"] != "").Select(r => r["pn"]).ToHashSet();
            int expectedScripts = csv.Count(r => r["script"] != "");
            int scriptDoors = map.Portals.Count(p => p.Tm == PortalRules.NoTarget && scriptPns.Contains(p.Pn));
            Assert.AreEqual(expectedScripts, scriptDoors, $"map {mapId} script portal count");
        }
    }

    // Links resolve where the target exported, return maps exist, and no static
    // life point carries a kind that must never spawn from Life (wild bosses,
    // AFK flying/control, death-spawned children, Arma's summon).
    [TestMethod]
    public void ExportedArcaneMaps_LinksResolveAndLifeStaysPlanMobs()
    {
        var planMobs = ListIds("arcane-mobs").ToHashSet();
        var forbidden = ReadCsv("plans/arcane-river-mobs.csv")
            .Where(r => r["role"] is "野外Boss" or "防挂机" or "AFK控制" or "死亡生成" or "召唤")
            .Select(r => int.Parse(r["mob_id"])).ToHashSet();
        Assert.AreEqual(55, forbidden.Count);
        var maps = new Dictionary<int, MapData>();
        foreach (int id in ListIds("maps").Concat(ListIds("arcane-maps")))
            if (MapExists(id)) maps[id] = LoadMap(id);
        foreach (int mapId in ListIds("arcane-maps"))
        {
            var map = maps[mapId]; // every arcane map file must exist
            Assert.IsTrue(maps.ContainsKey(map.Info.ReturnMap), $"map {mapId} return map {map.Info.ReturnMap} has no file");
            foreach (var life in map.Life)
            {
                Assert.IsTrue(planMobs.Contains(life.MobId), $"map {mapId} life mob {life.MobId} is not a plan mob");
                Assert.IsFalse(forbidden.Contains(life.MobId), $"map {mapId} life carries forbidden mob {life.MobId}");
            }
            foreach (var p in map.Portals)
            {
                if (p.Tm == PortalRules.NoTarget) continue;
                if (!maps.TryGetValue(p.Tm, out var target))
                {
                    Assert.Fail($"map {mapId} door {p.Pn} -> {p.Tm}: target file missing");
                    continue;
                }
                bool lands = target.Portals.Any(q => q.Pn == p.Tn);
                // Limina has one missing landing (450012310 west00 -> est00 typo).
                bool known = (mapId, p.Pn) is (450012310, "west00");
                Assert.IsTrue(lands || known, $"map {mapId} door {p.Pn} -> {p.Tm}/{p.Tn} has no landing portal");
            }
        }
    }

    // The 23 filled maps: every surviving portal matches the plan CSV (name, pt,
    // position, target) and every pt=3 contact door carries the WZ hRange/vRange
    // (the rectangle the client triggers on entering).
    [TestMethod]
    public void FilledMaps_PortalsMatchCsv_ContactDoorsCarryRanges()
    {
        var keep = ListIds("maps").Concat(ListIds("arcane-maps")).ToHashSet();
        var rows = ReadCsv("plans/arcane-river-portals.csv").ToLookup(r => int.Parse(r["map_id"]));
        var contactRanges = new Dictionary<(int Map, string Pn), (int H, int V)>
        {
            [(450003500, "base")] = (1200, 300),
            [(450003510, "base")] = (1200, 330),
            [(450003520, "base")] = (1200, 320),
            [(450003530, "base")] = (1200, 270),
            [(450003540, "base")] = (1200, 270),
            [(450003560, "base")] = (1200, 230),
            [(450005400, "col00")] = (120, 200),
            [(450005400, "col01")] = (2500, 100),
            [(450005410, "col00")] = (800, 350),
            [(450005410, "col01")] = (1100, 350),
            [(450005410, "col02")] = (1450, 350),
            [(450005411, "col00")] = (1450, 350),
            [(450005411, "col01")] = (950, 350),
            [(450005411, "col02")] = (1450, 350),
            [(450005412, "col00")] = (1100, 350),
            [(450005412, "col01")] = (950, 350),
            [(450005412, "col02")] = (1450, 350),
            [(450005420, "col01")] = (1500, 350),
            [(450005420, "col00")] = (1500, 350),
            [(450005430, "col00")] = (2080, 350),
            [(450005431, "col00")] = (2650, 350),
            [(450005432, "col00")] = (1325, 350),
            [(450005432, "col01")] = (1325, 350),
            [(450005440, "col00")] = (2550, 350),
            [(450005500, "col00")] = (1450, 350),
            [(450005500, "col01")] = (1450, 350),
            [(450005510, "col00")] = (2600, 350),
            [(450005520, "col00")] = (3500, 350),
            [(450005530, "col01")] = (1350, 350),
            [(450005530, "col00")] = (1350, 350),
            [(450005550, "col01")] = (1350, 350),
            [(450005550, "col00")] = (1800, 350),
            [(450009101, "down00")] = (100, 1500),
            [(450009101, "up00")] = (100, 1500),
            [(450009201, "down00")] = (100, 1500),
            [(450009201, "up00")] = (100, 1500),
        };
        foreach (int mapId in FilledMaps)
        {
            Assert.IsTrue(MapExists(mapId), $"filled map {mapId} has no file");
            var map = LoadMap(mapId);
            var csv = rows[mapId].ToList();
            var pnSet = csv.Select(r => r["pn"]).ToHashSet();
            var expected = csv.Where(r =>
            {
                int tm = int.Parse(r["tm"]);
                if (tm != PortalRules.NoTarget && !keep.Contains(tm)) return false;
                if (tm == mapId && !pnSet.Contains(r["tn"])) return false;
                return true;
            }).ToList();
            Assert.AreEqual(expected.Count, map.Portals.Count, $"map {mapId} portal count");
            foreach (var row in expected)
            {
                var door = map.Portals.Single(p => p.Pn == row["pn"]);
                // L2 (T-20261230002438) opens 3500/3510/3520 top00 into walkable pt=2 doors;
                // VanishingFields_KeepOwnWzPortalsAndTerrain checks their exact links and art.
                if (row["pn"] == "top00" && mapId is 450003500 or 450003510 or 450003520)
                {
                    Assert.AreEqual(PortalRules.Visible, door.Pt, $"map {mapId} door {door.Pn} pt");
                    Assert.AreEqual((int.Parse(row["x"]), int.Parse(row["y"]), mapId + 10, "bottom00"),
                        (door.X, door.Y, door.Tm, door.Tn), $"map {mapId} door {door.Pn}");
                    Assert.IsTrue(door.Frames.Count > 0, $"map {mapId} door {door.Pn} has art");
                    continue;
                }
                int pt = int.Parse(row["pt"]);
                Assert.AreEqual(pt, door.Pt, $"map {mapId} door {door.Pn} pt");
                Assert.AreEqual((int.Parse(row["x"]), int.Parse(row["y"]), int.Parse(row["tm"]), row["tn"]),
                    (door.X, door.Y, door.Tm, door.Tn), $"map {mapId} door {door.Pn}");
                if (pt != PortalRules.Contact) continue;
                Assert.IsTrue(contactRanges.TryGetValue((mapId, door.Pn), out var range),
                    $"map {mapId} door {door.Pn}: no expected hRange/vRange");
                Assert.AreEqual(range, (door.HRange, door.VRange), $"map {mapId} door {door.Pn} hRange/vRange");
                Assert.AreEqual(0, door.Frames.Count, $"map {mapId} contact door {door.Pn} must have no art");
            }
            Assert.AreEqual(csv.Count(r => int.Parse(r["pt"]) == PortalRules.Contact),
                map.Portals.Count(p => p.Pt == PortalRules.Contact), $"map {mapId} contact door count");
        }
    }

    // 450002019 keeps its 28 WZ spawns single (the 2 px platform cannot hold the x3
    // spread; the map is decided single-point), including (368,-21).
    [TestMethod]
    public void FilledMap019_KeepsIts28SingleLifePoints()
    {
        var map = LoadMap(450002019);
        Assert.AreEqual(28, map.Life.Count);
        Assert.IsTrue(map.Life.All(l => l.MobId == 8642013));
        Assert.IsTrue(map.Life.Any(l => l.X == 368 && l.Cy == -21), "the (368,-21) spawn is kept");
    }

    // The five no-target pt=3 doors of 450006420/430/440 stay data-only: no art and no
    // contact rectangle added (T-20261230002256).
    [TestMethod]
    public void MorasNoTargetContactDoors_StayWithoutArtOrRanges()
    {
        foreach (var (id, pn) in new[]
        {
            (450006420, "col_1"), (450006420, "col_2"),
            (450006430, "col_01"), (450006430, "col_00"),
            (450006440, "col_00")
        })
        {
            var p = LoadMap(id).Portals.Single(q => q.Pn == pn);
            Assert.AreEqual(PortalRules.Contact, p.Pt, $"map {id} {pn} pt");
            Assert.AreEqual(PortalRules.NoTarget, p.Tm, $"map {id} {pn} tm");
            Assert.AreEqual(0, p.Frames.Count, $"map {id} {pn} frames");
            Assert.AreEqual(0, p.HRange, $"map {id} {pn} hRange");
            Assert.AreEqual(0, p.VRange, $"map {id} {pn} vRange");
        }
    }

    // Numbers: every exported plan mob matches arcane-river-mobs.csv (level, HP
    // from finalmaxHP else maxHP, EXP, both defenses, touch, speed, attack slots).
    // The seven Erda are asserted like every other mob (measured equal on MDef and
    // attack slots, R2): 8641001-8641006 read their own WZ art and numbers since
    // T-20261229222629.
    [TestMethod]
    public void ExportedArcaneMobs_MatchMobsCsvNumbers()
    {
        var csv = ReadCsv("plans/arcane-river-mobs.csv").ToDictionary(r => int.Parse(r["mob_id"]));
        long Num(string s) => string.IsNullOrWhiteSpace(s) ? 0 : long.Parse(s.Split('.')[0]);
        // Attack-extra frame kinds are pinned by count (measured on the exported
        // files, R3): if the meta export loses a kind, the counts drop and this reddens.
        int withBalls = 0, withEffects = 0, withHits = 0;
        foreach (int mobId in ListIds("arcane-mobs"))
        {
            string path = Path.Combine(Root, "assets", "mob", $"{mobId}.json");
            Assert.IsTrue(File.Exists(path), $"plan mob {mobId} has no exported file (mob gaps are not allowed)");
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
            if ((mob.AttackBalls?.Count ?? 0) > 0) withBalls++;
            if ((mob.AttackEffects?.Count ?? 0) > 0) withEffects++;
            if ((mob.AttackHits?.Count ?? 0) > 0) withHits++;
            var row = csv[mobId];
            Assert.AreEqual(Num(row["level"]), mob.Level, $"mob {mobId} level");
            long hp = Num(row["finalmaxHP"]) > 0 ? Num(row["finalmaxHP"]) : Num(row["maxHP"]);
            Assert.AreEqual(hp, mob.MaxHp, $"mob {mobId} hp");
            Assert.AreEqual(Num(row["exp"]), mob.Exp, $"mob {mobId} exp");
            Assert.AreEqual(Num(row["PADamage"]), mob.Touch, $"mob {mobId} touch");
            Assert.AreEqual(Num(row["PDRate"]) / 100.0, mob.Def, 1e-9, $"mob {mobId} def");
            // Flying is judged from the CSV columns, not the exported file's own
            // fly action: flySpeed present, or `fly` among the listed actions.
            bool flies = !string.IsNullOrWhiteSpace(row["flySpeed"])
                || row["actions"].Split(',').Contains("fly");
            long speed = flies ? 100 + Num(row["flySpeed"]) : 100 + Num(row["speed"]);
            Assert.AreEqual(speed, mob.Speed, $"mob {mobId} speed (csv flies={flies})");
            Assert.AreEqual(Num(row["MDRate"]) / 100.0, mob.MDef, 1e-9, $"mob {mobId} mdef");
            var slots = row["attacks"].Split(';', StringSplitOptions.RemoveEmptyEntries);
            var attacks = mob.Attacks ?? new List<MobAttackDef>();
            Assert.AreEqual(slots.Length, attacks.Count, $"mob {mobId} attack slots");
            for (int i = 0; i < slots.Length; i++)
            {
                Assert.AreEqual(int.Parse(Regex.Match(slots[i], @"type=(\d+)").Groups[1].Value), attacks[i].Type, $"mob {mobId} slot {i} type");
                Assert.AreEqual(int.Parse(Regex.Match(slots[i], @"attackRatio=(\d+)").Groups[1].Value), attacks[i].AttackRatio, $"mob {mobId} slot {i} ratio");
            }
        }
        Assert.AreEqual(20, withBalls, "mobs carrying AttackBalls");
        Assert.AreEqual(12, withEffects, "mobs carrying AttackEffects");
        Assert.AreEqual(161, withHits, "mobs carrying AttackHits");
    }

    // Every regular mob with one type-0 attack (the X3 melee set) carries the
    // attackAfter, lt/rb range and attack1 hit frames the server AI reads. The
    // linked mobs (info/link) take them from the linked image; before the
    // exporter fix they were missing, which silently disabled their attack.
    [TestMethod]
    public void ExportedArcaneMeleeAttacks_MatchCsvAttackAfterAndRange()
    {
        var csv = ReadCsv("plans/arcane-river-mobs.csv").ToDictionary(r => int.Parse(r["mob_id"]));
        int batch = 0, all = 0;
        foreach (var row in csv.Values)
        {
            if (row["role"] != "常规" || row["attacks"].Contains(';') || !row["attacks"].Contains("type=0")) continue;
            int mobId = int.Parse(row["mob_id"]);
            if (mobId is >= 8641000 and <= 8641006) continue; // the already-open Erda set still gets the same AI
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{mobId}.json")))!;
            Assert.AreEqual(1, mob.Attacks!.Count, $"mob {mobId} attack slots");
            var attack = mob.Attacks[0];
            Assert.AreEqual(0, attack.Type, $"mob {mobId} type");
            Assert.AreEqual(100, attack.AttackRatio, $"mob {mobId} ratio");
            int after = int.Parse(Regex.Match(row["attacks"], @"attackAfter=(\d+)").Groups[1].Value);
            Assert.AreEqual(after, attack.AttackAfter, $"mob {mobId} attackAfter");
            var lt = Regex.Match(row["attacks"], @"range/lt=(-?\d+),(-?\d+)");
            var rb = Regex.Match(row["attacks"], @"range/rb=(-?\d+),(-?\d+)");
            Assert.AreEqual(int.Parse(lt.Groups[1].Value), attack.Range!.LtX, $"mob {mobId} range lt x");
            Assert.AreEqual(int.Parse(lt.Groups[2].Value), attack.Range.LtY, $"mob {mobId} range lt y");
            Assert.AreEqual(int.Parse(rb.Groups[1].Value), attack.Range.RbX, $"mob {mobId} range rb x");
            Assert.AreEqual(int.Parse(rb.Groups[2].Value), attack.Range.RbY, $"mob {mobId} range rb y");
            var frames = mob.Actions.FirstOrDefault(a => a.Name == "attack1")?.Frames;
            Assert.IsTrue(frames is { Count: > 0 }, $"mob {mobId} attack1 frames");
            Assert.IsTrue(frames!.Sum(f => f.Delay) > attack.AttackAfter, $"mob {mobId} attackAfter inside attack1");
            Assert.IsTrue(mob.AttackHits?.Any(h => h.Name == "attack1") == true, $"mob {mobId} attack1 hit frames");
            batch++;
        }
        Assert.AreEqual(100, batch, "type-0 melee mobs of this batch");
        foreach (var row in csv.Values)
        {
            if (row["role"] != "常规" || row["attacks"].Contains(';') || !row["attacks"].Contains("type=0")) continue;
            all++;
        }
        Assert.AreEqual(106, all, "all regular single-slot type-0 mobs (100 in this batch + 6 already open)");

        var parent = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", "8641007.json")))!;
        var child = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", "8641008.json")))!;
        CollectionAssert.AreEqual(new[] { 8641008 }, parent.Revive, "8641007 revive");
        Assert.AreEqual(8641008, child.MobId);
        Assert.AreEqual(208, child.Level, "8641008 level");
        Assert.AreEqual(121453, child.Exp, "8641008 exp");
        Assert.AreEqual(2, child.Attacks![0].Type, "8641008 attack type (X4)");
    }

    // T-20261230002331: the 100 batch mobs (the CSV's regular single-slot type-0
    // mobs less the six Erda already open).
    private static int[] MeleeBatchIds()
    {
        var csv = ReadCsv("plans/arcane-river-mobs.csv");
        return csv.Where(r => r["role"] == "常规" && !r["attacks"].Contains(';') && r["attacks"].Contains("type=0"))
            .Select(r => int.Parse(r["mob_id"]))
            .Where(id => id is < 8641000 or > 8641006)
            .OrderBy(id => id)
            .ToArray();
    }

    // Every one of the 100 batch mobs gets a melee kit from its exported file:
    // the generic rule really covers the batch, not just the CSV numbers.
    [TestMethod]
    public void ExportedArcaneMeleeBatch_AllReadAMeleeKit()
    {
        var batch = MeleeBatchIds();
        Assert.AreEqual(100, batch.Length, "the type-0 batch");
        foreach (int mobId in batch)
        {
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{mobId}.json")))!;
            Assert.IsNotNull(MobAttackKit.Read(mob), $"mob {mobId} has no attack kit");
        }
    }

    // Every frame the 100 batch mobs and the six open Erda reference (actions,
    // hit, ball, effect) has its picture under assets/.
    [TestMethod]
    public void ExportedArcaneMeleeFrames_AllExist()
    {
        var ids = MeleeBatchIds().Concat(new[] { 8641000, 8641001, 8641003, 8641004, 8641005, 8641006 }).OrderBy(id => id).ToArray();
        Assert.AreEqual(106, ids.Length, "the 100 batch mobs plus the six open Erda");
        foreach (int mobId in ids)
        {
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{mobId}.json")))!;
            var lists = new List<MobAction>[] { mob.Actions, mob.AttackHits ?? new(), mob.AttackBalls ?? new(), mob.AttackEffects ?? new() };
            foreach (var action in lists.SelectMany(l => l))
            {
                Assert.IsTrue(action.Frames.Count > 0, $"mob {mobId} {action.Name} has no frames");
                foreach (var frame in action.Frames)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(frame.Image), $"mob {mobId} {action.Name} frame has no image");
                    Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", frame.Image)), $"mob {mobId} {action.Name} frame missing: {frame.Image}");
                }
            }
        }
    }

    // T-20261230002332: the 12 normal type-2 shots and the 5 dual-slot second
    // slots export sp/r/bulletSpeed and their attackN ball frames; the four WZ
    // slots without bulletSpeed get the 300 px/s project default.
    private static readonly int[] Type2Mobs =
    {
        8641002, 8641008, 8642050, 8642060, 8644001, 8644005, 8644008, 8644010, 8644403, 8644404, 8644412, 8644709
    };

    private static readonly int[] DualSlotMobs = { 8642012, 8642013, 8642014, 8642015, 8644007 };

    [TestMethod]
    public void ExportedArcaneType2Shots_MatchCsvAndReadAKit()
    {
        var csv = ReadCsv("plans/arcane-river-mobs.csv").ToDictionary(r => int.Parse(r["mob_id"]));
        int slots = 0;
        foreach (int mobId in Type2Mobs.Concat(DualSlotMobs))
        {
            bool dual = DualSlotMobs.Contains(mobId);
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{mobId}.json")))!;
            Assert.AreEqual(dual ? 2 : 1, mob.Attacks!.Count, $"mob {mobId} attack slots");
            var attack = mob.Attacks[dual ? 1 : 0];
            Assert.AreEqual(2, attack.Type, $"mob {mobId} type-2 slot");
            string part = csv[mobId]["attacks"].Split(';').First(p => p.Contains("type=2"));
            int action = int.Parse(Regex.Match(part, @">attack(\d+)").Groups[1].Value);
            Assert.AreEqual(action, attack.Action, $"mob {mobId} action");
            Assert.AreEqual(int.Parse(Regex.Match(part, @"attackAfter=(\d+)").Groups[1].Value), attack.AttackAfter, $"mob {mobId} attackAfter");
            var sp = Regex.Match(part, @"range/sp=(-?\d+),(-?\d+)");
            Assert.AreEqual(int.Parse(sp.Groups[1].Value), attack.Range!.SpX, $"mob {mobId} sp x");
            Assert.AreEqual(int.Parse(sp.Groups[2].Value), attack.Range.SpY, $"mob {mobId} sp y");
            Assert.AreEqual(int.Parse(Regex.Match(part, @"range/r=(\d+)").Groups[1].Value), attack.Range.R, $"mob {mobId} r");
            var speed = Regex.Match(part, @"bulletSpeed=(\d+)");
            Assert.AreEqual(speed.Success ? int.Parse(speed.Groups[1].Value) : 300, attack.BulletSpeed, $"mob {mobId} bulletSpeed");
            var frames = mob.Actions.FirstOrDefault(a => a.Name == $"attack{action}")?.Frames;
            Assert.IsTrue(frames is { Count: > 0 } && frames.Sum(f => f.Delay) > attack.AttackAfter, $"mob {mobId} attack{action} frames");
            var ball = mob.AttackBalls?.FirstOrDefault(b => b.Name == $"attack{action}");
            Assert.IsTrue(ball is { Frames.Count: > 0 }, $"mob {mobId} attack{action} ball frames");
            var kit = MobAttackKit.Read(mob);
            Assert.IsNotNull(kit, $"mob {mobId} attack kit");
            var move = kit!.Moves[dual ? 1 : 0];
            Assert.AreEqual(MobAttackKind.Ball, move.Kind, $"mob {mobId} ball move");
            Assert.AreEqual(attack.Range.SpX, move.SpX, $"mob {mobId} kit sp x");
            Assert.AreEqual(attack.Range.SpY, move.SpY, $"mob {mobId} kit sp y");
            Assert.AreEqual(attack.Range.R, move.Range, $"mob {mobId} kit r");
            Assert.AreEqual(attack.BulletSpeed, move.BulletSpeed, $"mob {mobId} kit speed");
            var lists = new List<MobAction>[] { mob.Actions, mob.AttackHits ?? new(), mob.AttackBalls ?? new(), mob.AttackEffects ?? new() };
            foreach (var act in lists.SelectMany(l => l))
            {
                Assert.IsTrue(act.Frames.Count > 0, $"mob {mobId} {act.Name} has no frames");
                foreach (var frame in act.Frames)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(frame.Image), $"mob {mobId} {act.Name} frame has no image");
                    Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", frame.Image)), $"mob {mobId} {act.Name} frame missing: {frame.Image}");
                }
            }
            slots++;
        }
        Assert.AreEqual(17, slots, "type-2 slots in scope");
    }
}
