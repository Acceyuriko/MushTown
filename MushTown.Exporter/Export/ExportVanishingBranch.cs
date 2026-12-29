using System.Text.Json;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Vanishing Journey branch (T-20261229204608): maps 450001011 / 450001012 and
// Raging Erda 8641001, composed from the project's own exported assets - the
// 450001010 scene and recolored copies of the 8641000 pictures. This ticket does not read the WZ
// scenes of the branch maps or the new mob's art. Door names and targets, the
// ARC/return values and the mob stats come from plans/arcane-river-maps.csv,
// arcane-river-portals.csv and arcane-river-mobs.csv; spawn quotas are the WZ
// life counts times three (the Wheel spread), placed by SpreadLife on the
// first field's platforms. A full `export` builds the same data (Export.Run
// calls BuildBranchMap from the exported 450001010 and ExportMob special-cases
// the mob); `vanishing` alone regenerates the branch doors on 450001010, the
// branch maps, the mob and the map panels from the files already in assets.
// Rerun `vanishing` (or `export`) after changing the quotas or doors below.
public static partial class Export
{
    public const int VanishingTown = 450001000, VanishingField = 450001010;
    public const int BranchHappinessRage = 450001011, BranchRage = 450001012;
    public const int HappyErda = 8641000, RagingErda = 8641001;

    // The first field's own portal spots the branch doors stand on (its geometry is
    // reused whole, so every landing is a spot that already has ground):
    // A = PV00 (bottom left), B = PH00 (bottom middle), C = PH01 (top), D = PV02
    // (bottom right, the spot the field's new PV02 door takes).
    private static PortalItem CloneDoor(PortalItem source, string pn, int tm, string tn, int x, int y) =>
        new()
        {
            Pn = pn,
            Pt = source.Pt,
            X = x,
            Y = y,
            Tm = tm,
            Tn = tn,
            Frames = source.Frames.Select(f => new PortalFrame { Image = f.Image, Dx = f.Dx, Dy = f.Dy, Delay = f.Delay }).ToList(),
        };

    private static PortalItem Spot(MapData field, string pn)
    {
        var spot = field.Portals.FirstOrDefault(p => p.Pn == pn);
        if (spot == null) throw new InvalidDataException($"map {field.MapId}: portal spot '{pn}' not found");
        return spot;
    }

    private static T CloneViaJson<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;

    // 450001010 with its two branch doors: PV01 (-387,-390) to 450001011 PV00 and
    // PV02 (1350,45) to 450001012 PV00 (the portal spots from
    // plans/arcane-river-portals.csv; both sit on the field's own platforms).
    // Both doors are normalized to those plans values even when a full export
    // already carries them, so `vanishing` alone and a full export agree.
    public static MapData BuildFieldWithBranchDoors(MapData field)
    {
        var map = CloneViaJson(field);
        bool hasPv01 = map.Portals.Any(p => p.Pn == "PV01"), hasPv02 = map.Portals.Any(p => p.Pn == "PV02");
        if (hasPv01 && hasPv02)
        {
            var pv01 = map.Portals.First(p => p.Pn == "PV01");
            pv01.Tm = BranchHappinessRage; pv01.Tn = "PV00"; pv01.X = -387; pv01.Y = -390;
            var pv02 = map.Portals.First(p => p.Pn == "PV02");
            pv02.Tm = BranchRage; pv02.Tn = "PV00"; pv02.X = 1350; pv02.Y = 45;
            return map;
        }
        if (hasPv01 || hasPv02) throw new InvalidDataException(
            $"map {map.MapId}: branch door {(hasPv01 ? "PV02" : "PV01")} is missing (PV01 -> {BranchHappinessRage} PV00, PV02 -> {BranchRage} PV00)");
        var pv = Spot(map, "PV00");
        var doors = new List<PortalItem>
        {
            CloneDoor(pv, "PV01", BranchHappinessRage, "PV00", -387, -390),
            CloneDoor(pv, "PV02", BranchRage, "PV00", 1350, 45),
        };
        int at = map.Portals.FindIndex(p => p.Pn == "PV00") + 1;
        map.Portals.InsertRange(at, doors);
        return map;
    }

    // One anchor per foothold segment (its middle), dealt round-robin over platform
    // levels so the spawns spread over the whole map. null when the map's platforms
    // cannot hold the quota (the caller prints and stops, like a failed spread).
    private static List<LifeItem>? BranchLife(MapData map, (int MobId, int Anchors)[] quotas, bool topFirst)
    {
        var byLevel = map.Footholds
            .Where(f => f.X2 != f.X1)
            .GroupBy(f => (f.Y1 + f.Y2) / 2)
            .OrderBy(g => topFirst ? g.Key : -g.Key)
            .Select(g => g.Select(f => ((f.X1 + f.X2) / 2, (f.Y1 + f.Y2) / 2)).OrderBy(p => topFirst ? p.Item1 : -p.Item1).ToList())
            .ToList();
        var anchors = new List<(int X, int Y)>();
        for (int i = 0; byLevel.Any(g => g.Count > 0); i++)
        {
            var level = byLevel[i % byLevel.Count];
            if (level.Count == 0) continue;
            anchors.Add(level[0]);
            level.RemoveAt(0);
        }

        var used = new HashSet<(int X, int Y)>();
        var life = new List<LifeItem>();
        int at = 0;
        foreach (var (mobId, count) in quotas)
        {
            for (int placed = 0; placed < count;)
            {
                if (at >= anchors.Count)
                {
                    Console.WriteLine($"map {map.MapId}: branch anchors exhausted at {placed}/{count} for mob {mobId}");
                    return null;
                }
                var (x, y) = anchors[at++];
                int reach = Math.Max(Math.Abs(x - map.Info.VrLeft), Math.Abs(map.Info.VrRight - x)) + 1;
                var points = SpreadLife(map.Footholds, mobId, x, y, reach, used);
                if (points == null) continue;
                life.AddRange(points);
                foreach (var p in points) used.Add((p.X, p.Cy));
                placed++;
            }
        }
        return life;
    }

    // A branch map: the first field's scene whole (platforms, art, ladders, camera,
    // ARC 30, return to the town), with its own doors and life. 450001011 mixes
    // Happy Erda x14 and Raging Erda x15 WZ lives; 450001012 is Raging Erda x26.
    // Doors: PV00 back to the field, then the mirror chain (011: PH00 -> PH02 ->
    // PH01 -> PH00; 012: PH00 <-> PH01 and PH02 -> PH00).
    public static MapData? BuildBranchMap(MapData fieldWithDoors, int mapId)
    {
        if (mapId is not (BranchHappinessRage or BranchRage))
            throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "not a Vanishing Journey branch map");
        var map = CloneViaJson(fieldWithDoors);
        map.MapId = mapId;
        var a = Spot(map, "PV00");
        var b = Spot(map, "PH00");
        var c = Spot(map, "PH01");
        var d = Spot(map, "PV02");
        var sp = Spot(map, "sp");
        map.Portals = mapId == BranchHappinessRage
            ? new List<PortalItem>
            {
                CloneDoor(sp, "sp", PortalRules.NoTarget, "", sp.X, sp.Y),
                CloneDoor(a, "PV00", VanishingField, "PV01", a.X, a.Y),
                CloneDoor(b, "PH00", mapId, "PH02", b.X, b.Y),
                CloneDoor(b, "PH01", mapId, "PH00", c.X, c.Y),
                CloneDoor(b, "PH02", mapId, "PH01", d.X, d.Y),
            }
            : new List<PortalItem>
            {
                CloneDoor(sp, "sp", PortalRules.NoTarget, "", sp.X, sp.Y),
                CloneDoor(a, "PV00", VanishingField, "PV02", a.X, a.Y),
                CloneDoor(b, "PH00", mapId, "PH01", b.X, b.Y),
                CloneDoor(b, "PH01", mapId, "PH00", c.X, c.Y),
                CloneDoor(b, "PH02", mapId, "PH00", d.X, d.Y),
            };
        var life = mapId == BranchHappinessRage
            ? BranchLife(map, new[] { (HappyErda, 14), (RagingErda, 15) }, topFirst: true)
            : BranchLife(map, new[] { (RagingErda, 26) }, topFirst: false);
        if (life == null)
        {
            Console.WriteLine($"map {mapId}: branch life failed");
            return null;
        }
        map.Life = life;
        return map;
    }

    // Raging Erda: a recolored copy of Happy Erda's pictures (WriteRagingErdaArt
    // writes them under mob/8641001/, this project's own art only), with the plans
    // numbers (arcane-river-mobs.csv, 8641001 row: level 201, HP 46056000,
    // EXP 101389, both defenses 10%, MADamage 12825, PADamage 12938, acc 832,
    // eva 240, speed -10 -> 90 px/s, idle box -82,-175..82,-1). Aggro stays the
    // field mob's feel number.
    public static MobData BuildRagingErda(MobData happyErda)
    {
        var mob = CloneViaJson(happyErda);
        mob.MobId = RagingErda;
        mob.Name = "Raging Erda";
        mob.Level = 201;
        mob.MaxHp = 46_056_000;
        mob.MaxMp = 35_000;
        mob.Def = 0.1;
        mob.MDef = 0.1;
        mob.Mad = 12_825;
        mob.Exp = 101_389;
        mob.Acc = 832;
        mob.Eva = 240;
        mob.Touch = 12_938;
        mob.Speed = 90;
        mob.Boss = false;
        mob.ElemAttr = "";
        mob.TouchBox = new MobTouchBox(-82, -175, 82, -1);
        string from = $"mob/{HappyErda}/", to = $"mob/{RagingErda}/";
        foreach (var action in mob.Actions)
            foreach (var frame in action.Frames)
                frame.Image = frame.Image.Replace(from, to);
        return mob;
    }

    // Copy Happy Erda's frames to mob/8641001/ with the color channels rotated
    // (blue -> orange; grays and the white core stay), so the two mobs read apart
    // on screen. Regenerated on every `vanishing` / full `export` run.
    public static void WriteRagingErdaArt(MobData happyErda, string outDir)
    {
        string from = $"mob/{HappyErda}/", to = $"mob/{RagingErda}/";
        var images = happyErda.Actions.SelectMany(a => a.Frames).Select(f => f.Image).Distinct();
        foreach (string image in images)
        {
            string source = Path.Combine(outDir, image.Replace('/', Path.DirectorySeparatorChar));
            string target = Path.Combine(outDir, image.Replace(from, to).Replace('/', Path.DirectorySeparatorChar));
            // Never recolor in place: a path without the mob/8641000/ prefix would
            // make target == source and overwrite Happy Erda's own frame.
            if (target == source) throw new InvalidDataException(
                $"mob {HappyErda} frame {image}: path does not start with {from}, refusing to recolor it in place");
            if (!File.Exists(source)) throw new InvalidDataException($"mob {HappyErda} frame not found: {source}");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var bitmap = new System.Drawing.Bitmap(source);
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    bitmap.SetPixel(x, y, System.Drawing.Color.FromArgb(pixel.A, pixel.B, pixel.G, pixel.R));
                }
            bitmap.Save(target, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    // `vanishing` alone: rebuild the field doors, both branch maps and the mob from
    // the exported files in outDir, then refresh the map panels (mapui/worldmap)
    // exactly like `panel map`, so the separate refresh and a full export agree.
    public static bool RunVanishingBranch(string outDir)
    {
        string fieldPath = Path.Combine(outDir, "maps", $"{VanishingField}.json");
        string townPath = Path.Combine(outDir, "maps", $"{VanishingTown}.json");
        string happyPath = Path.Combine(outDir, "mob", "8641000.json");
        foreach (string path in new[] { fieldPath, townPath, happyPath })
            if (!File.Exists(path))
            {
                Console.WriteLine($"vanishing: {path} not found (run `export` first)");
                return false;
            }
        MapData LoadMap(string path) => JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
        var field = BuildFieldWithBranchDoors(LoadMap(fieldPath));
        var branch1 = BuildBranchMap(field, BranchHappinessRage);
        var branch2 = BuildBranchMap(field, BranchRage);
        if (branch1 == null || branch2 == null) return false;
        var maps = new Dictionary<int, MapData>
        {
            [VanishingTown] = LoadMap(townPath),
            [VanishingField] = field,
            [BranchHappinessRage] = branch1,
            [BranchRage] = branch2,
        };
        if (!VerifyLinks(maps)) return false;
        foreach (var map in maps.Values.Skip(1)) // the town file is unchanged
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        var happy = JsonSerializer.Deserialize<MobData>(File.ReadAllText(happyPath))!;
        WriteJson(Path.Combine(outDir, "mob", $"{RagingErda}.json"), BuildRagingErda(happy));
        WriteRagingErdaArt(happy, outDir);
        Console.WriteLine($"vanishing branch: maps {VanishingField}, {BranchHappinessRage} ({branch1.Life.Count} life), {BranchRage} ({branch2.Life.Count} life), mob {RagingErda}");

        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var mapRoot = WzRoot.LoadCategory(ExporterPaths.DataDir, "Map");
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        return ExportMapUi(ui, mapRoot, str, outDir) && ExportWorldMap(ui, mapRoot, str, outDir);
    }
}
