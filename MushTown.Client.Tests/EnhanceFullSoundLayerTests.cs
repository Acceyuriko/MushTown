using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The full-screen show layer drives the sounds: EnhanceFullLayer.Update advances the show's clock and calls EnhanceFullSfx.Tick, so the phase
// change a click makes (Wait -> Result -> Closed) switches the sound on the next frame. The player is faked with Action<string> callbacks and
// the clock is the layer's own dt (a fake clock), no audio device needed.
[TestClass]
public class EnhanceFullSoundLayerTests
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
                Clips = { ["end_back"] = Frames(6), ["loop_back"] = Frames(5) },
            },
        },
    };

    [TestMethod]
    public void LayerUpdate_TicksTheSound_OnEachPhaseChange()
    {
        var show = new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1);
        var played = new List<string>();
        var loops = new List<string>();
        int stops = 0;
        var sfx = new EnhanceFullSfx(show, played.Add, loops.Add, () => stops++, () => 0);
        var layer = new EnhanceFullLayer(show, (683, 384), "icon.png", _ => { }, _ => { }, sfx);
        sfx.Begin();
        Assert.AreEqual("ench_fs_wait_loop_0", loops.Single());

        for (float t = 0; t < 0.5f; t += 0.02f) layer.Update(0.02f); // the wait start stage, then into the wait loop
        Assert.IsTrue(played.Contains("ench_fs_wait_start"));
        Assert.AreEqual(0, stops, "the wait loop still runs");

        Assert.IsTrue(show.Click(), "past the start stage: the first click enters the result");
        layer.Update(0.02f); // the layer ticks the sound: the result switch
        Assert.AreEqual(1, stops, "the wait loop stopped");
        Assert.IsTrue(played.Contains("ench_fs_succ_end"));
        Assert.AreEqual("ench_fs_succ_loop", loops.Last());

        for (float t = 0; t < 0.5f; t += 0.02f) layer.Update(0.02f); // the result end stage
        Assert.IsTrue(show.Click(), "past the end stage: the second click closes");
        layer.Update(0.02f); // the layer ticks the sound on Closed
        Assert.AreEqual(loops.Count, stops, "the result loop stopped; every start has a stop");
    }
}
