using System.Drawing;
using System.Text.Json;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Vanishing Journey generated maps and Erda variants (T-20261229204608 branch
// maps + Raging Erda; T-20261229214935 the ARC30/40 segment maps 450001013-016 and
// 450001110-114 with Erda 8641002-8641006), composed from the project's own exported
// assets - the 450001010 scene whole and recolored copies of the 8641000 pictures.
// No WZ scene of a generated map and no WZ art of a variant mob is read. Door names
// and targets, the ARC/return values, spawn quotas and the mob stats/attacks come
// from plans/arcane-river-maps.csv, arcane-river-portals.csv and
// arcane-river-mobs.csv; spawn quotas are the WZ life counts times three (the Wheel
// spread), placed by SpreadLife on the first field's platforms. A full `export`
// builds the same data (Export.Run calls BuildGeneratedMap from the exported
// 450001010 and ExportMob special-cases the variants); `vanishing` alone regenerates
// the field doors, every generated map, the variant mobs and the map panels from
// the files already in assets. Rerun `vanishing` (or `export`) after changing the
// quotas or doors below.
// Uncreated doors (no dead doors; each opens with its owning ticket): 450001016
// PS00 -> 450001260 and 450001114 PS00 -> 450001261 (hidden ARC80 maps, R02);
// 450001110 PV00 -> 450001100 (opens after R02 builds the 210 -> 200 -> 100 chain
// with connector maps 450001200/450001100). Until then the ARC40 segment is
// reached by world-map nodes only (T-20261229214935 r1 decision D1-P1).
// Hand-copied door/quota tables - change doors or quotas in all of them together:
// SegmentSpecs and BuildBranchMap's 450001012 doors below,
// VanishingJourneySegmentTests.Specs, SpawnSpreadTests' exported-map counts, and
// MapLifeIndexTests' segment-map expectation (四处同步, r1 decision D2-P1).
public static partial class Export
{
    public const int VanishingTown = 450001000, VanishingField = 450001010;
    public const int BranchHappinessRage = 450001011, BranchRage = 450001012;
    public const int HappyErda = 8641000, RagingErda = 8641001;

    // The ARC30/40 segment maps (T-20261229214935), composed like the branch maps.
    public static readonly int[] SegmentMapIds =
    {
        450001013, 450001014, 450001015, 450001016,
        450001110, 450001111, 450001112, 450001113, 450001114,
    };

    public static bool IsGeneratedMap(int mapId) =>
        mapId is BranchHappinessRage or BranchRage || SegmentMapIds.Contains(mapId);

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
    // PH01 -> PH00; 012: PH00 <-> PH01 and PH02 -> PH00). Since T-20261229214935
    // 450001012 also carries its onward doors PV01 -> 450001013 and PV02 -> 450001014
    // (plans/arcane-river-portals.csv); PV01 stands on the field's PV01 spot, PV02 on
    // an extra foothold spot (ExtraSpot), its PH02 keeping the PV02 spot.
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
        var pv01 = Spot(map, "PV01");
        var extra = ExtraSpot(map);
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
                CloneDoor(pv01, "PV01", 450001013, "PV00", pv01.X, pv01.Y),
                CloneDoor(a, "PV02", 450001014, "PV00", extra.X, extra.Y),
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

    // A door spot of its own: the middle of the first foothold segment (file order)
    // that stands clear of every field portal spot, so two doors never share a spot.
    // The 250/200 thresholds sit below the seed spots' own closest separations
    // (PV00-PV01 dy 435, PH00-PH01 dy 681): a point clearing a spot by either amount
    // keeps at least that order of distance from every seed spot on one axis.
    private static (int X, int Y) ExtraSpot(MapData map)
    {
        var spots = new[] { "PV00", "PV01", "PV02", "PH00", "PH01" }
            .Select(pn => Spot(map, pn)).Select(p => (p.X, p.Y)).ToList();
        foreach (var f in map.Footholds.Where(f => f.X2 != f.X1))
        {
            var mid = ((f.X1 + f.X2) / 2, (f.Y1 + f.Y2) / 2 - 2);
            if (spots.All(s => Math.Abs(s.Item1 - mid.Item1) >= 250 || Math.Abs(s.Item2 - mid.Item2) >= 200))
                return mid;
        }
        throw new InvalidDataException($"map {map.MapId}: no free door spot on the first field's platforms");
    }

    private sealed record SegmentDoor(string Pn, int Tm, string Tn, string Spot);
    private sealed record SegmentSpec(int MapId, int Arc, SegmentDoor[] Doors, (int MobId, int Count)[] Quotas, bool TopFirst);
    private static SegmentDoor D(string pn, int tm, string tn, string spot) => new(pn, tm, tn, spot);

    // The ARC30/40 segment maps (plans/arcane-river-maps.csv mob_id_counts and
    // arcane-river-portals.csv fixed doors; quotas are the raw WZ life counts).
    // Door spots are the first field's own portal spots (PV00/PV01/PV02/PH00/PH01),
    // each map's doors on distinct spots. Not created: 450001016 PS00 -> 450001260,
    // 450001114 PS00 -> 450001261 (hidden ARC80 maps, a later ticket) and 450001110
    // PV00 -> 450001100 (a connector map this ticket does not generate).
    private static readonly SegmentSpec[] SegmentSpecs =
    {
        new(450001013, 30, new[]
        {
            D("PV00", 450001012, "PV01", "PV01"),
            D("PH00", 450001013, "PH01", "PH00"),
            D("PH01", 450001013, "PH00", "PH01"),
        }, new[] { (8641001, 15), (8641002, 14) }, TopFirst: true),
        new(450001014, 30, new[]
        {
            D("PV00", 450001012, "PV02", "PV00"),
            D("PV01", 450001015, "PV00", "PV01"),
            D("PV02", 450001016, "PV00", "PV02"),
            D("PH00", 450001014, "PH01", "PH00"),
            D("PH01", 450001014, "PH00", "PH01"),
        }, new[] { (8641002, 26) }, TopFirst: false),
        new(450001015, 30, new[]
        {
            D("PV00", 450001014, "PV01", "PV02"),
            D("PH00", 450001015, "PH01", "PH00"),
            D("PH01", 450001015, "PH00", "PH01"),
        }, new[] { (8641002, 14), (8641003, 15) }, TopFirst: true),
        new(450001016, 30, new[]
        {
            D("PV00", 450001014, "PV02", "PV00"),
            D("PH00", 450001016, "PH01", "PH00"),
            D("PH01", 450001016, "PH00", "PH01"),
        }, new[] { (8641003, 26) }, TopFirst: false),
        new(450001110, 40, new[]
        {
            D("PV01", 450001111, "PV00", "PV01"),
            D("PV02", 450001112, "PV00", "PV02"),
        }, new[] { (8641004, 29) }, TopFirst: false),
        new(450001111, 40, new[]
        {
            D("PV00", 450001110, "PV01", "PV00"),
            D("PH00", 450001111, "PH01", "PH00"),
            D("PH01", 450001111, "PH00", "PH01"),
        }, new[] { (8641004, 15), (8641005, 14) }, TopFirst: true),
        new(450001112, 40, new[]
        {
            D("PV00", 450001110, "PV02", "PV00"),
            D("PV01", 450001113, "PV00", "PV01"),
            D("PV02", 450001114, "PV00", "PV02"),
            D("PH00", 450001112, "PH01", "PH00"),
            D("PH01", 450001112, "PH00", "PH01"),
        }, new[] { (8641005, 28) }, TopFirst: false),
        new(450001113, 40, new[]
        {
            D("PV00", 450001112, "PV01", "PV00"),
            D("PH00", 450001113, "PH01", "PH00"),
            D("PH01", 450001113, "PH00", "PH01"),
            D("PH02", 450001113, "PH03", "PV01"),
            D("PH03", 450001113, "PH02", "PV02"),
        }, new[] { (8641005, 15), (8641006, 14) }, TopFirst: true),
        new(450001114, 40, new[]
        {
            D("PV00", 450001112, "PV02", "PV00"),
        }, new[] { (8641006, 26) }, TopFirst: false),
    };

    // A segment map: the first field's scene whole with the spec's ARC, doors and
    // life (return map and spawn stay the field's town and spawn point).
    public static MapData? BuildSegmentMap(MapData fieldWithDoors, int mapId)
    {
        var spec = SegmentSpecs.FirstOrDefault(s => s.MapId == mapId)
            ?? throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "not a Vanishing Journey segment map");
        var map = CloneViaJson(fieldWithDoors);
        map.MapId = mapId;
        map.Info.BarrierArc = spec.Arc;
        var sp = Spot(map, "sp");
        var doors = new List<PortalItem> { CloneDoor(sp, "sp", PortalRules.NoTarget, "", sp.X, sp.Y) };
        foreach (var door in spec.Doors)
        {
            var template = Spot(map, door.Spot);
            doors.Add(CloneDoor(template, door.Pn, door.Tm, door.Tn, template.X, template.Y));
        }
        map.Portals = doors;
        var life = BranchLife(map, spec.Quotas, spec.TopFirst);
        if (life == null)
        {
            Console.WriteLine($"map {mapId}: segment life failed");
            return null;
        }
        map.Life = life;
        return map;
    }

    // Every generated Vanishing Journey map: the branch maps through BuildBranchMap,
    // the segment maps through BuildSegmentMap. Both `vanishing` and a full export
    // build through here, so the two agree by construction.
    public static MapData? BuildGeneratedMap(MapData fieldWithDoors, int mapId) =>
        mapId is BranchHappinessRage or BranchRage
            ? BuildBranchMap(fieldWithDoors, mapId)
            : BuildSegmentMap(fieldWithDoors, mapId);

    // The Erda variants: recolored copies of Happy Erda's pictures (this project's
    // own art only), with the plans numbers (arcane-river-mobs.csv: level, HP, EXP,
    // both defenses 10%, MADamage, PADamage, acc 832, eva 240, speed -> 100+speed
    // px/s, MP 35000, the idle box, and the single attack slot - type, magic flag,
    // attackAfter and range; 8641002's bullet speed 300 has no MobData field and is
    // recorded in the ticket, not the data). Aggro stays the field mob's feel number.
    // 8641001 keeps its T-20261229204608 form exactly (no Attacks list, blue/red swap).
    private sealed record ErdaVariant(string Name, int Level, long MaxHp, long Exp, long Mad, long Touch,
        int Speed, MobTouchBox TouchBox, MobAttackDef? Attack, Func<Color, Color> Recolor);

    private static readonly Dictionary<int, ErdaVariant> ErdaVariants = new()
    {
        [8641001] = new("Raging Erda", 201, 46_056_000, 101_389, 12_825, 12_938, 90,
            new MobTouchBox(-82, -175, 82, -1), null,
            c => Color.FromArgb(c.A, c.B, c.G, c.R)),
        // 8641002's slot is its arcane-river-mobs.csv attack1 row raw (type 2 magic,
        // r 1000, sp 34,-118, attackAfter 1260). Its bullet speed 300 and ball frames
        // are not stored (no MobData field, no projectile consumer for normal mobs);
        // at runtime it fights as a normal contact mob - see drops/README.md.
        [8641002] = new("Sad Erda", 202, 47_491_200, 104_101, 12_938, 13_050, 80,
            new MobTouchBox(-66, -186, 61, 0),
            new MobAttackDef { Index = 0, Action = 1, Type = 2, AttackRatio = 100, Magic = true, AttackAfter = 1260, Range = new MobAttackRange { R = 1000, SpX = 34, SpY = -118 } },
            c => Color.FromArgb(c.A, c.G, c.B, c.R)),
        [8641003] = new("Joyful Erda", 203, 48_945_600, 107_125, 13_050, 13_163, 70,
            new MobTouchBox(-49, -189, 40, 0),
            new MobAttackDef { Index = 0, Action = 1, AttackRatio = 100, ConMp = 2, AttackAfter = 840, Range = new MobAttackRange { LtX = -178, LtY = -155, RbX = 170, RbY = 0 } },
            c => Color.FromArgb(c.A, c.B, c.R, c.G)),
        [8641004] = new("Stone Erda", 204, 50_419_200, 109_886, 13_163, 13_275, 80,
            new MobTouchBox(-78, -184, 75, 0),
            new MobAttackDef { Index = 0, Action = 1, AttackRatio = 100, ConMp = 2, AttackAfter = 1080, Range = new MobAttackRange { LtX = -234, LtY = -159, RbX = 0, RbY = 0 } },
            // Grayscale, not a channel swap: a swap reads the same green as 8641002 in shots.
            c => { int v = (c.R + c.G + c.B) / 3; return Color.FromArgb(c.A, v, v, v); }),
        [8641005] = new("Blazing Erda", 205, 51_973_800, 112_662, 13_275, 13_388, 80,
            new MobTouchBox(-80, -164, 103, 0),
            new MobAttackDef { Index = 0, Action = 1, AttackRatio = 100, ConMp = 2, AttackAfter = 720, Range = new MobAttackRange { LtX = -150, LtY = -250, RbX = 150, RbY = 0 } },
            c => Color.FromArgb(c.A, c.G, c.R, c.B)),
        [8641006] = new("Soulful Erda", 206, 53_487_000, 115_470, 13_388, 13_500, 90,
            new MobTouchBox(-77, -106, 84, 0),
            new MobAttackDef { Index = 0, Action = 1, AttackRatio = 100, ConMp = 2, AttackAfter = 1200, Range = new MobAttackRange { LtX = -162, LtY = -121, RbX = 179, RbY = 0 } },
            c => Color.FromArgb(c.A, 255 - c.R, 255 - c.G, 255 - c.B)),
    };

    public static MobData BuildErdaVariant(MobData happyErda, int mobId)
    {
        var variant = ErdaVariants[mobId];
        var mob = CloneViaJson(happyErda);
        mob.MobId = mobId;
        mob.Name = variant.Name;
        mob.Level = variant.Level;
        mob.MaxHp = variant.MaxHp;
        mob.MaxMp = 35_000; // arcane-river-mobs.csv maxMP (every Erda row)
        mob.Def = 0.1;
        mob.MDef = 0.1;
        mob.Mad = variant.Mad;
        mob.Exp = variant.Exp;
        mob.Acc = 832; // arcane-river-mobs.csv acc (every Erda row)
        mob.Eva = 240; // arcane-river-mobs.csv eva (every Erda row)
        mob.Touch = variant.Touch;
        mob.Speed = variant.Speed;
        mob.Boss = false;
        mob.ElemAttr = "";
        mob.TouchBox = variant.TouchBox;
        if (variant.Attack != null) mob.Attacks = new List<MobAttackDef> { CloneViaJson(variant.Attack) };
        string from = $"mob/{HappyErda}/", to = $"mob/{mobId}/";
        foreach (var action in mob.Actions)
            foreach (var frame in action.Frames)
                frame.Image = frame.Image.Replace(from, to);
        return mob;
    }

    // Copy Happy Erda's frames to mob/<variant>/ with the variant's channel
    // transform, so the mobs read apart on screen. Regenerated on every
    // `vanishing` / full `export` run.
    public static void WriteErdaArt(MobData happyErda, int mobId, string outDir)
    {
        var recolor = ErdaVariants[mobId].Recolor;
        string from = $"mob/{HappyErda}/", to = $"mob/{mobId}/";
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
            using var bitmap = new Bitmap(source);
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    bitmap.SetPixel(x, y, recolor(pixel));
                }
            bitmap.Save(target, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    // `vanishing` alone: rebuild the field doors, every generated map and the Erda
    // variants from the exported files in outDir, then refresh the map panels
    // (mapui/worldmap) exactly like `panel map`, so the separate refresh and a full
    // export agree.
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
        var maps = new Dictionary<int, MapData>
        {
            [VanishingTown] = LoadMap(townPath),
            [VanishingField] = field,
        };
        foreach (int mapId in new[] { BranchHappinessRage, BranchRage }.Concat(SegmentMapIds))
        {
            var generated = BuildGeneratedMap(field, mapId);
            if (generated == null) return false;
            maps[mapId] = generated;
        }
        if (!VerifyLinks(maps)) return false;
        foreach (var map in maps.Values.Skip(1)) // the town file is unchanged
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        var happy = JsonSerializer.Deserialize<MobData>(File.ReadAllText(happyPath))!;
        foreach (int mobId in ErdaVariants.Keys.OrderBy(id => id))
        {
            WriteJson(Path.Combine(outDir, "mob", $"{mobId}.json"), BuildErdaVariant(happy, mobId));
            WriteErdaArt(happy, mobId, outDir);
        }
        Console.WriteLine("vanishing branch: " + string.Join(", ",
            maps.Values.Skip(1).Select(m => $"{m.MapId} ({m.Life.Count} life)")) +
            $", mobs {string.Join(",", ErdaVariants.Keys.OrderBy(id => id))}");

        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var mapRoot = WzRoot.LoadCategory(ExporterPaths.DataDir, "Map");
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        return ExportMapUi(ui, mapRoot, str, outDir) && ExportWorldMap(ui, mapRoot, str, outDir);
    }
}
