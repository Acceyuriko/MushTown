using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The full-screen show holds little of its 250 full-screen frames (4 MB each). The layer's load and unload callbacks are recorded while a show runs from the wait
// stage through the result to the end: every load has its unload; a one-time layer (start, end) holds only its current frame; a loop frame is loaded once for the
// whole show (the second round decodes nothing) and is dropped when its set ends; the wait set is gone when the result starts; nothing is held at the end.
[TestClass]
public class EnhanceFullLayerTests
{
    private static List<EnhanceFxFrame> Frames(int count) => Enumerable.Range(0, count).Select(_ => new EnhanceFxFrame { DelayMs = 60 }).ToList();

    private static EnhanceFullData Data() => new()
    {
        Set =
        {
            [EnhanceFullData.Wait] = new EnhanceFullSet
            {
                Background = new EnhanceFullPic { Stem = "wait_bg" },
                Info = { [0] = new EnhanceFullPic { Stem = "wait_info_0" } },
                Clips = { ["start_back"] = Frames(5), ["loop_back"] = Frames(4) },
            },
            [EnhanceFullData.Success] = new EnhanceFullSet
            {
                Background = new EnhanceFullPic { Stem = "success_bg" },
                Info = { [20] = new EnhanceFullPic { Stem = "success_info_20" } },
                Clips = { ["end_back"] = Frames(6), ["end_front"] = Frames(6), ["loop_back"] = Frames(5), ["loop_front"] = Frames(5) },
            },
        },
    };

    // The layer of a loaded picture: its name without the frame number ("ui/enchfull/success_end_front_3.png" -> "ui/enchfull/success_end_front"); bars and discs are their own layer.
    private static string LayerOf(string image) => System.Text.RegularExpressions.Regex.Replace(image, @"_\d+\.png$", "");

    [TestMethod]
    public void OneTimeFramesAreDropped_LoopFramesLoadOnce_AndEverythingPairsUp()
    {
        var show = new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1);
        var held = new HashSet<string>();
        var loadCount = new Dictionary<string, int>();
        int loads = 0, unloads = 0;
        var layer = new EnhanceFullLayer(show, (683, 384), "icon.png",
            image =>
            {
                Assert.IsTrue(held.Add(image), $"{image} loaded while held");
                loadCount[image] = loadCount.GetValueOrDefault(image) + 1;
                loads++;
            },
            image => { Assert.IsTrue(held.Remove(image), $"{image} unloaded while not held"); unloads++; });

        bool Loop(string image) => image.Contains("_loop_");

        void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += 0.02f)
            {
                layer.Update(0.02f);
                var oneTime = held.Where(h => !Loop(h) && !h.Contains("_info_") && !h.EndsWith("_bg.png")).GroupBy(LayerOf);
                Assert.IsTrue(oneTime.All(g => g.Count() == 1), "a one-time layer holds more than one frame: " + string.Join(", ", held));
            }
        }

        Run(0.2f); // the start stage (300 ms)
        Assert.IsFalse(held.Any(Loop), "no loop frame yet");
        Run(0.2f); // into the wait loop
        Run(1.0f); // the loop (240 ms) wraps four times
        Assert.AreEqual(4, held.Count(h => h.Contains("wait_loop_back")), "the whole wait loop is kept");
        Assert.IsFalse(held.Any(h => h.Contains("wait_start")), "the start frames went when the loop began");
        Assert.IsTrue(show.Click());
        Run(0.05f);
        Assert.IsFalse(held.Any(h => h.Contains("/wait_")), "the wait set, loop frames too, is dropped when the result starts");
        Run(0.2f); // end back and front (the end stage is 360 ms)
        Assert.IsTrue(held.Any(h => h.Contains("success_end_back")) && held.Any(h => h.Contains("success_end_front")));
        Run(0.4f); // into the success loop
        Assert.IsFalse(held.Any(h => h.Contains("success_end_")), "the end frames are gone in the loop");
        Run(1.5f); // the loop (300 ms) wraps five times
        Assert.AreEqual(5, held.Count(h => h.Contains("success_loop_front")), "the whole success loop is kept");
        Assert.IsTrue(show.Click());
        layer.Update(0.02f); // Closed: nothing new is loaded
        layer.Release();

        Assert.AreEqual(0, held.Count, "everything is dropped at the end");
        Assert.AreEqual(loads, unloads, "every load has its unload");
        Assert.IsTrue(loadCount.Where(c => Loop(c.Key)).All(c => c.Value == 1), "a loop frame is loaded once in the whole show: " + string.Join(", ", loadCount.Where(c => Loop(c.Key) && c.Value != 1)));
        Assert.IsTrue(loadCount.Keys.Count(Loop) == 4 + 5 + 5, "every loop frame was loaded");
    }
}
