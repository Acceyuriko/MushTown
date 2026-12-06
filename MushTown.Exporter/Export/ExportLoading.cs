using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Loading-screen backgrounds, one set per WorldSelect subfolder (UI/LoginBack.img/WorldSelect): each world is a
// different official full-screen login art. Frames come from the _Canvas mirror (the stub frame nodes there carry
// repeated or dangling _outlink, so read the canvas frames directly): the numeric png children of <world>/0 in node
// order are the frames, all 1366x768. One frame = a still; more = a frame-loop animation (the client loads only the
// set it picks). 11 subfolders: default / ridelight / jupiter / 2025Collabo1 / 2025Collabo3 are single stills;
// sundayMaple / specialSundayMaple / 2512_1 / annual2025 (16 frames each) and facham (26) animate; 2025Collabo2 is a
// Spine rig (atlas + .skel, no flat frame) and is skipped. jupiter uses its base layer (its flying ship is a Spine
// overlay). FrameMs is a fixed 100 ms: the WZ frames carry no usable per-frame delay for most sets.
public static partial class Export
{
    private static bool ExportLoadingBackgrounds(WzRoot ui, string outDir)
    {
        var root = ui.Find("_Canvas/LoginBack.img/WorldSelect");
        if (root == null)
        {
            Console.WriteLine("loading bg: no _Canvas/LoginBack.img/WorldSelect");
            return false;
        }
        var data = new LoadingSetsData { FrameMs = 100 };
        foreach (Wz_Node world in root.Nodes)
        {
            var frames = new List<Wz_Node>();
            if (world.Nodes["0"] is { } framesNode)
                foreach (Wz_Node n in framesNode.Nodes)
                    if (n.Value is Wz_Png && int.TryParse(n.Text, out _)) frames.Add(n);
            frames.Sort((x, y) => int.Parse(x.Text).CompareTo(int.Parse(y.Text)));
            if (frames.Count == 0)
            {
                Console.WriteLine($"loading bg {world.Text}: Spine scene, no flat frames (skipped)");
                continue;
            }
            var set = new LoadingSetData { Name = world.Text };
            int w = 0, h = 0;
            foreach (Wz_Node n in frames)
            {
                var png = (Wz_Png)n.Value!;
                string file = $"ui/loadbg/{world.Text}_{n.Text}.png";
                WzNodeUtil.SavePng(png, Path.Combine(outDir, file));
                set.Frames.Add(file);
                (w, h) = (png.Width, png.Height);
            }
            data.Sets.Add(set);
            Console.WriteLine($"loading bg {world.Text}: {set.Frames.Count} frame(s) {w}x{h}{(set.Frames.Count > 1 ? " animated" : "")}");
        }
        if (data.Sets.Count == 0)
        {
            Console.WriteLine("loading bg: no sets exported");
            return false;
        }
        WriteJson(Path.Combine(outDir, "ui", "loadbg", "sets.json"), data);
        Console.WriteLine($"loading bg: {data.Sets.Count} sets -> ui/loadbg/sets.json");
        return true;
    }
}
