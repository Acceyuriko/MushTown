using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Exports CRA-C2 generic falling hazard art (DebuffEffect CapEffect/DropStone
// and ObtacleAtom 22/23/24) and new player status visuals (Seal 120, Seduce 188,
// Burn 183 stacks 0..2, Petrify 174 phase 1, Pierre Red/Blue hats 189/190).
public static partial class Export
{
    public static bool ExportCraEffects(WzRoot root, string outDir, HashSet<string> saved)
    {
        // 1. DebuffEffect falling traps (DropStone misspells "delay" as "dealy" in WZ 271).
        foreach (var (name, key) in new[] { ("CapEffect", "debuff_cap"), ("DropStone", "debuff_stone") })
        {
            var node = root.Find($@"Effect\DebuffEffect.img\{name}");
            if (node == null)
            {
                Console.WriteLine($"debuff effect missing: {name}");
                return false;
            }
            var range = node.Nodes["info"]?.Nodes["range"];
            var lt = Vec(range, "lt");
            var rb = Vec(range, "rb");
            var data = new DebuffEffectData
            {
                Name = name,
                LtX = lt?.X ?? 0,
                LtY = lt?.Y ?? 0,
                RbX = rb?.X ?? 0,
                RbY = rb?.Y ?? 0,
                AreaWarning = ReadEffectSeq(root, node.Nodes["areaWarning"], $"effect/{key}/aw", outDir, saved, 90),
                Start = ReadEffectSeq(root, node.Nodes["start"], $"effect/{key}/start", outDir, saved, 90),
                Loop = ReadEffectSeq(root, node.Nodes["loop"], $"effect/{key}/loop", outDir, saved, 120),
                End = ReadEffectSeq(root, node.Nodes["end"], $"effect/{key}/end", outDir, saved, 90),
            };
            if (data.AreaWarning.Frames.Count == 0 || data.Start.Frames.Count == 0 || data.Loop.Frames.Count == 0 || data.End.Frames.Count == 0)
            {
                Console.WriteLine($"debuff effect incomplete: {name}");
                return false;
            }
            WriteJson(Path.Combine(outDir, "effect", $"{key}.json"), data);
            Console.WriteLine($"effect/{key}.json: aw={data.AreaWarning.Frames.Count} start={data.Start.Frames.Count} loop={data.Loop.Frames.Count} end={data.End.Frames.Count}");
        }

        // 2. Von Bon falling clocks (ObtacleAtom 22 purple / 23 blue / 24 green; no delay field in WZ).
        foreach (int id in new[] { 22, 23, 24 })
        {
            var node = root.Find($@"Effect\BasicEff.img\ObtacleAtom\{id}");
            if (node == null)
            {
                Console.WriteLine($"ObtacleAtom missing: {id}");
                return false;
            }
            var data = new ObtacleAtomData
            {
                Id = id,
                Start = ReadEffectSeq(root, node.Nodes["start"], $"effect/atom_{id}/start", outDir, saved, 100),
                Ing = ReadEffectSeq(root, node.Nodes["ing"], $"effect/atom_{id}/ing", outDir, saved, 100),
                End = ReadEffectSeq(root, node.Nodes["end"], $"effect/atom_{id}/end", outDir, saved, 100),
            };
            if (data.Start.Frames.Count == 0 || data.Ing.Frames.Count == 0 || data.End.Frames.Count == 0)
            {
                Console.WriteLine($"ObtacleAtom incomplete: {id}");
                return false;
            }
            WriteJson(Path.Combine(outDir, "effect", $"atom_{id}.json"), data);
            Console.WriteLine($"effect/atom_{id}.json: start={data.Start.Frames.Count} ing={data.Ing.Frames.Count} end={data.End.Frames.Count}");
        }

        // 3. New player status head/body animations.
        var statuses = new (string Name, string Path)[]
        {
            ("seal", @"Skill\MobSkill\120.img\level\11\affected"),
            ("seduce", @"Skill\MobSkill\188.img\level\1\affected"),
            ("burn_0", @"Skill\MobSkill\183.img\level\1\affected\0"),
            ("burn_1", @"Skill\MobSkill\183.img\level\1\affected\1"),
            ("burn_2", @"Skill\MobSkill\183.img\level\1\affected\2"),
            ("petrify", @"Skill\MobSkill\174.img\level\1\affectedPhase\1"),
            ("pierre_fire", @"Skill\MobSkill\131.img\level\16\tile\0"),
            ("vonbon_ball", @"Mob\8910000.img\attack2\info\ball"),
            ("vonbon_crack_plus", @"Skill\MobSkill\191.img\level\1\effect\loop"),
            ("vonbon_crack_minus", @"Skill\MobSkill\191.img\level\2\effect\loop"),
            ("vonbon_shadow", @"Skill\MobSkill\184.img\level\1\target"),
            ("vonbon_collapse", @"Skill\MobSkill\203.img\level\1\special"),
            ("queen_blackhole", @"Skill\MobSkill\186.img\level\1\tile\0"),
            ("vellum_poison", @"Skill\MobSkill\131.img\level\17\tile\0"),
        };
        foreach (var (name, path) in statuses)
        {
            var seq = ReadEffectSeq(root, root.Find(path), $"effect/{name}", outDir, saved, 100);
            if (seq.Frames.Count == 0)
            {
                Console.WriteLine($"CRA status effect missing/empty: {path}");
                return false;
            }
            if (name == "vellum_poison") seq.OffY = 13; // WZ tile/0 origin sits 13px below solid bottom pixel (Oy - H = +13)
            WriteJson(Path.Combine(outDir, "effect", $"{name}.json"), seq);
            Console.WriteLine($"effect/{name}.json: {seq.Frames.Count} frames");
        }

        // 4. Pierre Red/Blue Hat head sprites and status icons (MobSkill 189/190 -> Cap 01003727/01003728).
        foreach (var (key, capPath, iconPath) in new[]
        {
            ("hat_red", @"Character\Cap\01003727.img\default\default", @"Skill\MobSkill\189.img\level\1\icon"),
            ("hat_blue", @"Character\Cap\01003728.img\default\default", @"Skill\MobSkill\190.img\level\1\icon"),
        })
        {
            var (capPng, capOrigin) = WzNodeUtil.ReadCanvas(root, root.Find(capPath));
            if (capPng == null || capOrigin == null)
            {
                Console.WriteLine($"CRA hat sprite missing: {capPath}");
                return false;
            }
            string capRel = $"effect/{key}.png";
            SaveOnce(capPng, Path.Combine(outDir, capRel), saved);
            WriteJson(Path.Combine(outDir, "effect", $"{key}.json"), new UiFramesData
            {
                Frames = { new UiFrame { Image = capRel, Delay = 100, Ox = capOrigin.X, Oy = capOrigin.Y } },
            });

            var (iconPng, _) = WzNodeUtil.ReadCanvas(root, root.Find(iconPath));
            if (iconPng == null)
            {
                Console.WriteLine($"CRA hat icon missing: {iconPath}");
                return false;
            }
            SaveOnce(iconPng, Path.Combine(outDir, $"effect/{key}_icon.png"), saved);
            Console.WriteLine($"effect/{key}.json + {key}_icon.png exported");
        }

        // 5. Official alternating Left/Right key-mash prompt (UI/UIWindow4.img/inputDirection/inputRepeat/key/0/normal/{0,1}).
        // Offsets are relative to backgrnd top-left (negative origins); rebase onto center-bottom of the two keycaps so
        // the client can anchor both sequences straight at (centerX, feetY - petrifyPromptUp).
        var repeatRoot = root.Find(@"UI\UIWindow4.img\inputDirection\inputRepeat");
        var leftNode = repeatRoot?.Nodes["key"]?.Nodes["0"]?.Nodes["normal"]?.Nodes["0"];
        var rightNode = repeatRoot?.Nodes["key"]?.Nodes["0"]?.Nodes["normal"]?.Nodes["1"];
        var (bgPng, _) = WzNodeUtil.ReadCanvas(root, repeatRoot?.Nodes["backgrnd"]);
        if (leftNode == null || rightNode == null || bgPng == null)
        {
            Console.WriteLine("UI inputRepeat key prompt missing");
            return false;
        }
        int bgCenterX = bgPng.Width / 2;
        var leftSeq = ReadEffectSeq(root, leftNode, "effect/petrify_key_l", outDir, saved, 150);
        var rightSeq = ReadEffectSeq(root, rightNode, "effect/petrify_key_r", outDir, saved, 150);
        if (leftSeq.Frames.Count == 0 || rightSeq.Frames.Count == 0)
        {
            Console.WriteLine("UI inputRepeat key prompt incomplete");
            return false;
        }
        int anchorY = 0;
        foreach (var f in leftSeq.Frames.Concat(rightSeq.Frames))
            anchorY = Math.Max(anchorY, -f.Oy + ReadPngHeight(File.ReadAllBytes(Path.Combine(outDir, f.Image))));
        foreach (var f in leftSeq.Frames.Concat(rightSeq.Frames))
        {
            f.Ox += bgCenterX;
            f.Oy += anchorY;
        }
        WriteJson(Path.Combine(outDir, "effect", "petrify_key_l.json"), leftSeq);
        WriteJson(Path.Combine(outDir, "effect", "petrify_key_r.json"), rightSeq);
        Console.WriteLine($"effect/petrify_key_l.json ({leftSeq.Frames.Count}f) + petrify_key_r.json ({rightSeq.Frames.Count}f) anchor=({bgCenterX},{anchorY})");
        return true;
    }

    // Exports Cygnus Normal body skill effects and Morph 0002 Ribbon Pig frames (CYG-2).
    private static bool ExportCygnusEffects(WzRoot root, string outDir, HashSet<string> saved)
    {
        var seqs = new (string Name, string Path, int DefaultDelay)[]
        {
            ("cygnus_ball", @"Mob\8850011.img\attack2\info\ball", 60),
            ("cygnus_fire", @"Skill\MobSkill\131.img\level\13\tile\0", 100),
            ("cygnus_tornado", @"Skill\MobSkill\173.img\level\1\affected", 90),
            ("cygnus_zombie", @"Skill\MobSkill\133.img\level\8\affected", 120),
            ("cygnus_pig_stand", @"Morph\0002.img\stand", 180),
            ("cygnus_pig_walk", @"Morph\0002.img\walk", 100),
            ("cygnus_pig_jump", @"Morph\0002.img\jump", 150),
            ("cygnus_shield", @"Skill\MobSkill\146.img\level\1\mob", 120),
        };
        foreach (var (name, path, defaultDelay) in seqs)
        {
            var seq = ReadEffectSeq(root, root.Find(path), $"effect/{name}", outDir, saved, defaultDelay);
            if (seq.Frames.Count == 0)
            {
                Console.WriteLine($"Cygnus effect missing/empty: {path}");
                return false;
            }
            WriteJson(Path.Combine(outDir, "effect", $"{name}.json"), seq);
            Console.WriteLine($"effect/{name}.json: {seq.Frames.Count} frames");
        }
        return true;
    }

    private static int ReadPngHeight(byte[] png) =>
        (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];

    private static UiFramesData ReadEffectSeq(WzRoot root, Wz_Node? node, string relPrefix, string outDir, HashSet<string> saved, int defaultDelay)
    {
        var data = new UiFramesData();
        if (node == null) return data;
        var frames = node.Nodes.Cast<Wz_Node>()
            .Where(n => int.TryParse(n.Text, out _))
            .OrderBy(n => int.Parse(n.Text))
            .ToList();
        for (int i = 0; i < frames.Count; i++)
        {
            var frameNode = WzNodeUtil.ResolveUol(frames[i]);
            var (png, origin) = WzNodeUtil.ReadCanvas(root, frames[i]);
            if (png == null || origin == null)
                throw new InvalidDataException($"{relPrefix} frame {frames[i].Text}: missing png or origin");
            string rel = $"{relPrefix}/{i}.png";
            SaveOnce(png, Path.Combine(outDir, rel), saved);
            // DropStone in WZ 271 misspells "delay" as "dealy".
            int delay = Int(frameNode, "delay", Int(frameNode, "dealy", defaultDelay));
            data.Frames.Add(new UiFrame
            {
                Image = rel,
                Ox = origin.X,
                Oy = origin.Y,
                Delay = delay > 0 ? delay : defaultDelay,
                A0 = Int(frameNode, "a0", 255),
                A1 = Int(frameNode, "a1", 255),
            });
        }
        return data;
    }
}
