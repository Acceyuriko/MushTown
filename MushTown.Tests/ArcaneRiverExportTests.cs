using System.Text.Json;
using System.Text.RegularExpressions;
using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

// The Arcane River raw export (T-20261229222811): plans 492 maps / 210 mobs, the
// not-yet-open ones exported by `dotnet run --project MushTown.Exporter -- arcane`
// as data + art only. These tests pin the export's two promises: nothing opened
// (the arcane lists stay disjoint from the open list and off the world map), and
// every exported file matches the plan CSVs (doors kept/dropped, mob numbers).
// The maps that could not be exported are pinned in GapMaps: a missing file
// outside that list fails here (the exporter log lists the reasons one by one).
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

    // The 23 plan maps the raw export could not write (T-20261229222811): 22 carry
    // a pt=3 portal with no art rule (Laqceln dream + Arcana + Moonbridge pairs),
    // 450002019's only platform is 2px wide for the x3 life spread. Pinned so a
    // new gap - or one of these quietly landing - turns these tests red.
    private static readonly int[] GapMaps =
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
        Assert.AreEqual(468, arcaneMaps.Length);
        // Both lists stay strictly ascending: the mob loop relies on it (8641000
        // must land on disk before its recolor variants read it).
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
        // The five fields opened by this ticket changed seven CSV script gates
        // into ordinary, walkable doors (the ticket's connection table).
        var added = new[] { 450001005, 450001007, 450001100, 450001105, 450001107 };
        // Four gates take the ground under x: 007 PCS00/PCS011 keep their WZ x
        // but snap y; 107 PCS00/PCS01 move x to the bottom floor and snap y.
        // The other three (005 PS00, 105 PS00/PS01) keep their WZ x and y.
        // Open snaps y whenever it is given an x, even when x equals the WZ value.
        var links = new Dictionary<(int, string), (int Target, string Landing, int X, int? WzY)>
        {
            [(450001005, "PS00")] = (450001007, "PI00", 128, 65),
            [(450001007, "PCS00")] = (450001005, "PS00", -403, null),
            [(450001007, "PCS011")] = (450001105, "PS00", 1173, null),
            [(450001105, "PS00")] = (450001007, "PI01", 552, 71),
            [(450001105, "PS01")] = (450001107, "PI00", 1348, 64),
            [(450001107, "PCS00")] = (450001105, "PS01", -1581, null),
            [(450001107, "PCS01")] = (450001100, "PV00", -1260, null),
        };
        foreach (int id in added.Concat(Enumerable.Range(450001011, 6)).Concat(Enumerable.Range(450001110, 5)))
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
                var door = map.Portals.Single(p => p.Pn == row["pn"]);
                Assert.AreEqual((int.Parse(row["x"]), int.Parse(row["y"]), target, row["tn"]),
                    (door.X, door.Y, door.Tm, door.Tn), $"map {id} door {door.Pn}");
            }
        }
    }

    // vanishing reads the previous full export's mob/8641000.json as input: a
    // missing file must fail before reading WZ or writing any map.
    [TestMethod]
    public void Vanishing_WithoutMobData_FailsBeforeWriting()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mushtown-vanishing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.IsFalse(Export.RunVanishingBranch(dir));
            Assert.AreEqual(0, Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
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
        CollectionAssert.AreEqual(GapMaps, missing, "exported arcane maps differ from the pinned gap list");
        foreach (int mapId in ListIds("arcane-maps"))
        {
            if (GapMaps.Contains(mapId)) continue;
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
            if (GapMaps.Contains(mapId)) continue;
            var map = maps[mapId]; // pinned above: every other file must exist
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
                    Assert.IsTrue(GapMaps.Contains(p.Tm), $"map {mapId} door {p.Pn} -> {p.Tm}: target file missing outside the gap list");
                    continue;
                }
                bool lands = target.Portals.Any(q => q.Pn == p.Tn);
                // The town still has no PV00 for 003, the two hidden-map
                // entrances wait for R02, and Limina has one missing landing.
                bool known = (mapId, p.Pn) is (450001003, "PV01")
                    or (450001260, "PV00") or (450001261, "PV00")
                    or (450012310, "west00");
                Assert.IsTrue(lands || known, $"map {mapId} door {p.Pn} -> {p.Tm}/{p.Tn} has no landing portal");
            }
        }
    }

    // Numbers: every exported plan mob matches arcane-river-mobs.csv (level, HP
    // from finalmaxHP else maxHP, EXP, both defenses, touch, speed, attack slots).
    // The seven Erda are asserted like every other mob (measured equal on MDef and
    // attack slots, R2): 8641000 is a real WZ export; 8641001-8641006 are recolor
    // clones of its file with table-defined stats, and their slots match the CSV.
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
        Assert.AreEqual(17, withBalls, "mobs carrying AttackBalls");
        Assert.AreEqual(6, withEffects, "mobs carrying AttackEffects");
        Assert.AreEqual(143, withHits, "mobs carrying AttackHits");
    }
}
