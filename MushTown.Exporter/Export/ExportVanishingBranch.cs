using System.Drawing;
using System.Text.Json;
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
    }

    private const int HappyErda = 8641000;
    private static T CloneViaJson<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;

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

    public static bool RunVanishingBranch(string outDir)
    {
        var happyPath = Path.Combine(outDir, "mob", "8641000.json");
        if (!File.Exists(happyPath))
        {
            Console.WriteLine($"vanishing: {happyPath} not found (run `export` first)");
            return false;
        }

        var dataDir = ExporterPaths.DataDir;
        var root = WzRoot.LoadBase(dataDir, packs: true);
        var str = WzRoot.LoadCategory(dataDir, "String");
        var ids = MapIds.Where(id => id / 1000 == 450001);
        if (!ExportOpenMaps(root, str, dataDir, outDir, new HashSet<string>(), ids)) return false;

        var happy = JsonSerializer.Deserialize<MobData>(File.ReadAllText(happyPath))!;
        foreach (int mobId in ErdaVariants.Keys.OrderBy(id => id))
        {
            WriteJson(Path.Combine(outDir, "mob", $"{mobId}.json"), BuildErdaVariant(happy, mobId));
            WriteErdaArt(happy, mobId, outDir);
        }

        var ui = WzRoot.LoadCategory(dataDir, "UI");
        var mapRoot = WzRoot.LoadCategory(dataDir, "Map");
        return ExportMapUi(ui, mapRoot, str, outDir) && ExportWorldMap(ui, mapRoot, str, outDir);
    }
}
