using MushTown.Shared;

namespace MushTown.Tests;

// The full-screen high-star show sounds (EnhanceFullSfx, T-20261207174532): the wait intro + one random wait loop at the start, the result
// end + result loop at the first click, and the loop released at the end. The player is faked with Action<string> callbacks, and the clock
// is the show's own (the test advances it and clicks, exactly like the window does).
[TestClass]
public class EnhanceFullSoundTests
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
            [EnhanceFullData.Destroy] = new EnhanceFullSet
            {
                Background = new EnhanceFullPic { Stem = "destroy_bg" },
                InfoBlank = new EnhanceFullPic { Stem = "destroy_blank" },
                Clips = { ["end_back"] = Frames(6), ["loop_back"] = Frames(5) },
            },
        },
    };

    private sealed class Player
    {
        public readonly List<string> Played = new();
        public readonly List<string> Loops = new();
        public int Stops;
    }

    private static EnhanceFullSfx Make(EnhanceFullShow show, Player player, Func<int> pickWaitLoop) =>
        new(show, player.Played.Add, player.Loops.Add, () => player.Stops++, pickWaitLoop);

    [TestMethod]
    public void Keys_NameTheFilePerPhaseAndResult()
    {
        Assert.AreEqual("ench_fs_wait_start", EnhanceSound.FullWaitStart);
        Assert.AreEqual("ench_fs_wait_loop_0", EnhanceSound.FullWaitLoop(0));
        Assert.AreEqual("ench_fs_wait_loop_1", EnhanceSound.FullWaitLoop(1));
        Assert.AreEqual("ench_fs_succ_end", EnhanceSound.FullResultEnd("success"));
        Assert.AreEqual("ench_fs_dest_end", EnhanceSound.FullResultEnd("destroy"));
        Assert.AreEqual("ench_fs_succ_loop", EnhanceSound.FullResultLoop("success"));
        Assert.AreEqual("ench_fs_dest_loop", EnhanceSound.FullResultLoop("destroy"));
    }

    // The show sounds are read when a show starts, never preloaded at boot: none is in SoundKey.Sfx.
    [TestMethod]
    public void FullScreenSounds_AreNotPreloaded()
    {
        CollectionAssert.DoesNotContain(SoundKey.Sfx, EnhanceSound.FullWaitStart);
        foreach (int index in new[] { 0, 1 }) CollectionAssert.DoesNotContain(SoundKey.Sfx, EnhanceSound.FullWaitLoop(index));
        foreach (string result in new[] { "success", "destroy" })
        {
            CollectionAssert.DoesNotContain(SoundKey.Sfx, EnhanceSound.FullResultEnd(result));
            CollectionAssert.DoesNotContain(SoundKey.Sfx, EnhanceSound.FullResultLoop(result));
        }
    }

    // Nothing is asked for before Begin (lazy), then the wait intro plays and one wait loop starts; the picker chooses which (both tested).
    [TestMethod]
    public void Begin_PlaysTheWaitIntro_AndOneWaitLoop()
    {
        foreach (int pick in new[] { 0, 1 })
        {
            var player = new Player();
            var sfx = Make(new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1), player, () => pick);
            Assert.AreEqual(0, player.Played.Count, "nothing is played before the show starts");
            Assert.AreEqual(0, player.Loops.Count);

            sfx.Begin();
            CollectionAssert.AreEqual(new[] { EnhanceSound.FullWaitStart }, player.Played);
            CollectionAssert.AreEqual(new[] { $"ench_fs_wait_loop_{pick}" }, player.Loops);
            Assert.AreEqual(0, player.Stops);
        }
    }

    // The first click (Wait -> Result) stops the wait loop, plays the result end one-shot and starts the result loop; success and destroy
    // pick their own files.
    [TestMethod]
    public void ResultClick_StopsTheWaitLoop_ThenEndAndResultLoop()
    {
        foreach ((string result, string end, string loop) in new[]
                 {
                     ("success", "ench_fs_succ_end", "ench_fs_succ_loop"),
                     ("destroy", "ench_fs_dest_end", "ench_fs_dest_loop"),
                 })
        {
            var player = new Player();
            var show = new EnhanceFullShow(Data(), result, 19, 1);
            var sfx = Make(show, player, () => 0);
            sfx.Begin();

            show.Advance(1f); // past the start stage
            Assert.IsTrue(show.Click(), "the first click enters the result");
            sfx.Tick();

            Assert.AreEqual(1, player.Stops, "the wait loop stopped");
            Assert.AreEqual(end, player.Played.Last(), "the result end one-shot");
            Assert.AreEqual(loop, player.Loops.Last(), "the result loop");
            Assert.AreEqual(2, player.Loops.Count);
        }
    }

    // The end stops and releases the loop, every start is matched by a stop, and a second End does nothing (a clicked-away or closed show
    // leaves no loop running).
    [TestMethod]
    public void End_ReleasesTheLoop_AndEveryStartHasAStop()
    {
        var player = new Player();
        var show = new EnhanceFullShow(Data(), EnhanceFullData.Destroy, 19, 1);
        var sfx = Make(show, player, () => 1);
        sfx.Begin();

        show.Advance(1f);
        Assert.IsTrue(show.Click()); // result
        sfx.Tick();
        show.Advance(1f);
        Assert.IsTrue(show.Click()); // closed
        sfx.End();

        Assert.AreEqual(player.Loops.Count, player.Stops, "every loop start is matched by a stop");
        sfx.End(); // idempotent
        Assert.AreEqual(player.Loops.Count, player.Stops);
    }
}
