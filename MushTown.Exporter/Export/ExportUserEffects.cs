using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Exports world-space user effects (Effect/BasicEff.img/LevelUp, Enchant/Success, Enchant/Failure).
// LevelUp has 21 frames (frame 0 = 500ms blank delay, 1..20 = 90ms each).
// Enchant/Success has 21 frames x 50ms (frames 15/20 cross-node _outlink resolved by WzNodeUtil.ReadCanvas).
// Enchant/Failure has 16 frames x 50ms (frame 0 _outlink resolved to Enchant/Success/0).
public static partial class Export
{
    public static bool RunUserEffects(string outDir)
    {
        var root = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var saved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return ExportUserEffects(root, outDir, saved);
    }

    public static bool ExportUserEffects(WzRoot root, string outDir, HashSet<string> saved)
    {
        var specs = new (string Key, string Path, int DefaultDelay, int ExpectedFrames)[]
        {
            ("levelup", @"Effect\BasicEff.img\LevelUp", 90, 21),
            ("enchant_success", @"Effect\BasicEff.img\Enchant\Success", 50, 21),
            ("enchant_failure", @"Effect\BasicEff.img\Enchant\Failure", 50, 16),
        };
        foreach (var (key, path, defaultDelay, expected) in specs)
        {
            var node = root.Find(path);
            if (node == null)
            {
                Console.WriteLine($"user effect missing: {path}");
                return false;
            }
            var data = ReadUserEffectSeq(root, node, $"effect/{key}", outDir, saved, defaultDelay);
            if (data.Frames.Count != expected)
            {
                Console.WriteLine($"user effect {key}: expected {expected} frames, got {data.Frames.Count}");
                return false;
            }
            WriteJson(Path.Combine(outDir, "effect", $"{key}.json"), data);
            Console.WriteLine($"effect/{key}.json: {data.Frames.Count} frames, total={data.Frames.Sum(f => f.Delay)}ms");
        }
        return true;
    }

    // Allows pure blank delay frames (e.g. LevelUp/0: 1x1 placeholder with delay=500 and no origin).
    // Every frame with an origin or _outlink must resolve cleanly (Enchant/Success frames 15/20, Enchant/Failure frame 0).
    private static UiFramesData ReadUserEffectSeq(WzRoot root, Wz_Node node, string relPrefix, string outDir, HashSet<string> saved, int defaultDelay)
    {
        var data = new UiFramesData();
        var frames = node.Nodes.Cast<Wz_Node>()
            .Where(n => int.TryParse(n.Text, out _))
            .OrderBy(n => int.Parse(n.Text))
            .ToList();
        for (int i = 0; i < frames.Count; i++)
        {
            var frameNode = WzNodeUtil.ResolveUol(frames[i]);
            int delay = Int(frameNode, "delay", defaultDelay);
            var (png, origin) = WzNodeUtil.ReadCanvas(root, frames[i]);
            if (png == null || origin == null)
            {
                if (frameNode?.Nodes["origin"] == null && frameNode?.Nodes["_outlink"] == null)
                {
                    data.Frames.Add(new UiFrame { Image = "", Delay = delay > 0 ? delay : defaultDelay, A0 = 0, A1 = 0 });
                    continue;
                }
                throw new InvalidDataException($"{relPrefix} frame {frames[i].Text}: missing png or origin");
            }
            string rel = $"{relPrefix}/{i}.png";
            SaveOnce(png, Path.Combine(outDir, rel), saved);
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
