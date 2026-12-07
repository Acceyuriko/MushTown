using MushTown.Shared;

namespace MushTown.Tests;

// The Star Force window-in show sounds (EnhanceSound.cs): which file each band and result picks, and which cues an attempt fires
// on its show clock. The player is faked with an Action<string> so no audio device is needed.
[TestClass]
public class EnhanceSoundTests
{
    private static List<EnhanceFxFrame> Frames(params int[] delays) => delays.Select(d => new EnhanceFxFrame { DelayMs = Math.Abs(d), Blank = d < 0 }).ToList();

    // 0-9 band 0, 10-14 band 1, 15-19 band 2, 20-24 band 3, 25-30 band 4 (the WZ type/normal table).
    private static int[] Normal() => Enumerable.Range(0, 31).Select(s => s < 10 ? 0 : s < 15 ? 1 : s < 20 ? 2 : s < 25 ? 3 : 4).ToArray();

    private static EnhanceFxData Data() => new()
    {
        Normal = Normal(),
        Band = Enumerable.Range(0, EnhanceFxData.Bands).Select(_ => new Dictionary<string, EnhanceFxAction>
        {
            ["success"] = new() { Item = Frames(60, 60), Summary = Frames(60, 60, 60), Text = Frames(60, 60, 60, 60) },
            ["fail"] = new() { Item = Frames(60), Text = Frames(60, 60) },
            ["destroy"] = new() { Item = Frames(60), Text = Frames(60) },
            ["protected"] = new() { Item = Frames(60), Text = Frames(60) },
        }).ToList(),
    };

    // The show the window builds: the banner starts at 1500 ms on success (the layout) and at once on the other results.
    private static EnhanceFxShow Show(string action, int stars = 16) =>
        new(Data(), stars, action, textMs: action == "success" ? 1500 : 0, summaryGapMs: 100, holdMs: 400);

    [TestMethod]
    public void Level_Bands0To4_Are1To5_AndTheBlueBand5_Is3()
    {
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 3 }, Enumerable.Range(0, 6).Select(EnhanceSound.Level).ToArray());
    }

    [TestMethod]
    public void Keys_PickTheFilePerActionAndLevel()
    {
        Assert.AreEqual("ench_sf_try_4", EnhanceSound.Try(3));
        Assert.AreEqual("ench_sf_succ_item_4", EnhanceSound.Item(3, "success"));
        Assert.AreEqual("ench_sf_succ_text_4", EnhanceSound.Text(3, "success"));
        Assert.AreEqual("ench_sf_succ_sum_4", EnhanceSound.Summary(3));
        Assert.AreEqual("ench_sf_fail_item", EnhanceSound.Item(0, "fail"));
        Assert.AreEqual("ench_sf_fail_text", EnhanceSound.Text(0, "fail"));
        Assert.AreEqual("ench_sf_dest_item", EnhanceSound.Item(0, "destroy"));
        Assert.AreEqual("ench_sf_dest_text", EnhanceSound.Text(0, "destroy"));
        Assert.AreEqual("ench_sf_prot_item", EnhanceSound.Item(0, "protected"));
        Assert.AreEqual("ench_sf_prot_text", EnhanceSound.Text(0, "protected"));
        Assert.AreEqual("ench_sf_try_3", EnhanceSound.Try(5)); // the blue band reuses Level 3
    }

    // Click Enhance (the try at 0), then the item light at 0, the banner at 1500 and the star-strip burst after the banner.
    [TestMethod]
    public void Success_PlaysTheTryThenItemBannerAndBurst_EachOnce()
    {
        var show = Show("success"); // 16 stars = band 2 = Level 3
        var played = new List<string>();
        var sfx = new EnhanceSfx(EnhanceSound.Cues(show));

        sfx.Tick(0, played.Add);
        Assert.IsTrue(played.Contains("ench_sf_try_3"), "the try (charge) plays at the click");
        Assert.IsTrue(played.Contains("ench_sf_succ_item_3"), "the item light plays at once");
        Assert.IsFalse(played.Contains("ench_sf_succ_text_3"), "the banner waits for 1500 ms");

        sfx.Tick(1500, played.Add);
        Assert.IsTrue(played.Contains("ench_sf_succ_text_3"));

        sfx.Tick(1840, played.Add); // banner ends (1500 + 240) + the 100 ms gap
        Assert.IsTrue(played.Contains("ench_sf_succ_sum_3"));

        Assert.AreEqual(played.Count, played.Distinct().Count(), "every sound plays only once");
    }

    [TestMethod]
    public void FailDestroyProtected_PlayTheTryItemAndBanner_WithNoBurst()
    {
        foreach (string action in new[] { "fail", "destroy", "protected" })
        {
            var show = Show(action);
            var played = new List<string>();
            new EnhanceSfx(EnhanceSound.Cues(show)).Tick(100_000, played.Add);

            Assert.AreEqual(3, played.Count, action); // the try, the item and the banner
            Assert.IsTrue(played.Contains("ench_sf_try_3"), action);
            Assert.IsTrue(played.Contains(EnhanceSound.Item(3, action)), action);
            Assert.IsTrue(played.Contains(EnhanceSound.Text(3, action)), action);
            Assert.IsFalse(played.Contains(EnhanceSound.Summary(3)), action + " has no burst");
        }
    }

    // Safeguard on and the roll would destroy: the show is "protected", so the protected pair plays and destroy does not.
    [TestMethod]
    public void GuardedDestroy_PlaysProtected_NotDestroy()
    {
        string action = EnhanceFxData.ActionFor(StarForceOutcome.Destroy, guard: true);
        Assert.AreEqual("protected", action);

        var show = Show(action);
        var played = new List<string>();
        new EnhanceSfx(EnhanceSound.Cues(show)).Tick(100_000, played.Add);

        Assert.IsTrue(played.Contains("ench_sf_prot_item"));
        Assert.IsTrue(played.Contains("ench_sf_prot_text"));
        Assert.IsFalse(played.Contains("ench_sf_dest_item"));
        Assert.IsFalse(played.Contains("ench_sf_dest_text"));
    }

    // The full-screen line: a success or destroy that reaches fromStars (20) is the full-screen show (T-20261207174532 owns its
    // sound); one star lower stays in the window and plays. Whether the window builds a window show on that path (none) is checked
    // in EnhanceSoundWindowTests, since only the window decides it.
    [TestMethod]
    public void FullScreenLine_StartsAt20_AndOneStarLowerStaysInTheWindow()
    {
        foreach (string action in new[] { "success", "destroy" })
        {
            Assert.IsTrue(EnhanceFullData.Applies(action, 19, 20), action + " at 20 stars is full-screen");

            var window = new List<string>();
            var low = Show(action, 18);
            new EnhanceSfx(EnhanceSound.Cues(low)).Tick(1_000_000f, window.Add);
            Assert.IsTrue(window.Count > 0, action + " below the line stays in the window");
        }

        // fail has no full-screen set even at 20 stars: it keeps playing in the window (the ticket's "fail / protected at 20+ stay in the window").
        Assert.IsFalse(EnhanceFullData.Applies("fail", 20, 20), "fail has no full-screen set");
        var fail = new List<string>();
        new EnhanceSfx(EnhanceSound.Cues(Show("fail", 20))).Tick(1_000_000f, fail.Add);
        Assert.IsTrue(fail.Count > 0, "fail at 20 stars still plays in the window");
    }
}
