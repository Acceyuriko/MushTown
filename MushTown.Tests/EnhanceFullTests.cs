using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

// The full-screen show of a 20+ star attempt (EnhanceFullData.cs): which attempts use it, the stages and the clicks, the frames of a stage, and the info bar.
[TestClass]
public class EnhanceFullTests
{
    private static List<EnhanceFxFrame> Frames(int count) => Enumerable.Range(0, count).Select(_ => new EnhanceFxFrame { DelayMs = 60 }).ToList();

    private static EnhanceFullPic Pic(string stem) => new() { Stem = stem };

    // wait: start 3 frames (180 ms), loop 2 frames (120 ms); success: end back 4 + front 4 (240 ms), loop front 2; destroy: end front 5 (300 ms), loop back 2.
    private static EnhanceFullData Data() => new()
    {
        Set =
        {
            [EnhanceFullData.Wait] = new EnhanceFullSet
            {
                Info = { [0] = Pic("wait_info_0") },
                Clips = { ["start_back"] = Frames(3), ["loop_back"] = Frames(2) },
            },
            [EnhanceFullData.Success] = new EnhanceFullSet
            {
                Info = { [20] = Pic("success_info_20"), [21] = Pic("success_info_21") },
                Clips = { ["end_back"] = Frames(4), ["end_front"] = Frames(4), ["loop_front"] = Frames(2) },
            },
            [EnhanceFullData.Destroy] = new EnhanceFullSet
            {
                Info = { [12] = Pic("destroy_info_12"), [15] = Pic("destroy_info_15") },
                InfoBlank = Pic("destroy_info_blank"),
                Clips = { ["end_front"] = Frames(5), ["loop_back"] = Frames(2) },
            },
        },
    };

    // The line is the target star (the stars before the attempt plus 1) and only success and destroy have a full-screen set.
    [TestMethod]
    public void Applies_OnlySuccessAndDestroy_AtTheTargetStarOrMore()
    {
        Assert.IsTrue(EnhanceFullData.Applies("success", 19, 20)); // 19 > 20: the first baked success bar
        Assert.IsTrue(EnhanceFullData.Applies("success", 29, 20));
        Assert.IsTrue(EnhanceFullData.Applies("destroy", 19, 20));
        Assert.IsFalse(EnhanceFullData.Applies("success", 18, 20), "18 > 19 stays in the window");
        Assert.IsFalse(EnhanceFullData.Applies("destroy", 17, 20));
        Assert.IsFalse(EnhanceFullData.Applies("fail", 25, 20), "the WZ has no full-screen fail set");
        Assert.IsFalse(EnhanceFullData.Applies("protected", 25, 20));
        Assert.IsFalse(EnhanceFullData.Applies("meltDown", 25, 20));
        Assert.IsFalse(EnhanceFullData.Applies("success", 5, 20));
    }

    [TestMethod]
    public void Show_WaitsForAClickAfterTheFirstStage_ThenShowsTheResult_ThenCloses()
    {
        var show = new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1082609);
        Assert.AreEqual(EnhanceFullPhase.Wait, show.Phase);
        show.Advance(0.1f);
        Assert.IsFalse(show.Click(), "the start stage (180 ms) has not played yet: a double click on Enhance cannot skip the wait");
        Assert.AreEqual(EnhanceFullPhase.Wait, show.Phase);
        show.Advance(0.2f);
        Assert.IsTrue(show.Click());
        Assert.AreEqual(EnhanceFullPhase.Result, show.Phase);
        Assert.AreEqual(0f, show.Ms, "the result starts its own clock");
        Assert.IsFalse(show.Click(), "the end stage (240 ms) has not played yet");
        show.Advance(0.25f);
        Assert.IsTrue(show.Click());
        Assert.AreEqual(EnhanceFullPhase.Closed, show.Phase);
        Assert.IsFalse(show.Click());
    }

    // A stage plays once (the clip past its last frame draws nothing), then the loop wraps.
    [TestMethod]
    public void Layers_PlayTheFirstStageOnce_ThenLoop()
    {
        var show = new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1);
        show.Pose(EnhanceFullPhase.Wait, 0);
        Assert.AreEqual(("start_back", 0), Only(show));
        show.Pose(EnhanceFullPhase.Wait, 179);
        Assert.AreEqual(("start_back", 2), Only(show));
        show.Pose(EnhanceFullPhase.Wait, 180);
        Assert.AreEqual(("loop_back", 0), Only(show), "the loop starts when the start stage ends");
        show.Pose(EnhanceFullPhase.Wait, 180 + 60);
        Assert.AreEqual(("loop_back", 1), Only(show));
        show.Pose(EnhanceFullPhase.Wait, 180 + 120);
        Assert.AreEqual(("loop_back", 0), Only(show), "and wraps");
        show.Pose(EnhanceFullPhase.Wait, 180 + 120 * 50 + 70);
        Assert.AreEqual(("loop_back", 1), Only(show));
    }

    private static (string, int) Only(EnhanceFullShow show)
    {
        var shown = show.Layers().Single();
        return (shown.Clip, shown.Index);
    }

    [TestMethod]
    public void Layers_OfTheResult_BackBeforeFront()
    {
        var show = new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1);
        show.Pose(EnhanceFullPhase.Result, 0);
        CollectionAssert.AreEqual(new[] { "end_back", "end_front" }, show.Layers().Select(l => l.Clip).ToArray());
        show.Pose(EnhanceFullPhase.Result, 240);
        CollectionAssert.AreEqual(new[] { "loop_front" }, show.Layers().Select(l => l.Clip).ToArray(), "the success loop has the front layer only here");
    }

    [TestMethod]
    public void InfoBar_FollowsTheRealStars_AndUsesTheTraceStarBarForDestroy()
    {
        var wait = new EnhanceFullShow(Data(), EnhanceFullData.Success, 19, 1);
        Assert.AreEqual("wait_info_0", wait.InfoBar!.Stem, "the wait bar is the one baked bar");
        wait.Pose(EnhanceFullPhase.Result, 0);
        Assert.AreEqual("success_info_20", wait.InfoBar!.Stem, "19 > 20 shows the bar of the target star 20");
        var next = new EnhanceFullShow(Data(), EnhanceFullData.Success, 20, 1);
        next.Pose(EnhanceFullPhase.Result, 0);
        Assert.AreEqual("success_info_21", next.InfoBar!.Stem);
        var none = new EnhanceFullShow(Data(), EnhanceFullData.Success, 25, 1);
        none.Pose(EnhanceFullPhase.Result, 0);
        Assert.IsNull(none.InfoBar, "no baked bar for the star: nothing is drawn in its place (the caller never uses another frame)");
        var destroy = new EnhanceFullShow(Data(), EnhanceFullData.Destroy, 19, 1);
        destroy.Pose(EnhanceFullPhase.Result, 0);
        Assert.AreEqual("destroy_info_12", destroy.InfoBar!.Stem, "a piece broken at 19 restores to 12: the destroy bar names the trace's star");
        var destroy20 = new EnhanceFullShow(Data(), EnhanceFullData.Destroy, 20, 1);
        destroy20.Pose(EnhanceFullPhase.Result, 0);
        Assert.AreEqual("destroy_info_15", destroy20.InfoBar!.Stem, "broken at 20 restores to 15");
    }

    // The exported file: the ticket's stage lengths, a baked success bar for every target star 20..30 and the blank destroy bar.
    [TestMethod]
    public void ExportedFile_HasTheStagesBarsAndShaderAlpha()
    {
        string? file = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null && file == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfull", "fx.json"))) file = Path.Combine(d.FullName, "assets", "ui", "enchfull", "fx.json");
        if (file == null) { Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- panel enhance)"); return; }
        var data = JsonSerializer.Deserialize<EnhanceFullData>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.AreEqual(178, data.GradientAlpha, "B2000000");
        Assert.AreEqual(3, data.IconScale);
        Assert.AreEqual(1200, data.Set["wait"].LengthMs("start"));
        Assert.AreEqual(1440, data.Set["wait"].LengthMs("loop"));
        Assert.AreEqual(1800, data.Set["success"].LengthMs("end"));
        Assert.AreEqual(1980, data.Set["destroy"].LengthMs("end"));
        Assert.AreEqual(1800, data.Set["destroy"].LengthMs("loop"));
        for (int star = 20; star <= 30; star++) Assert.IsNotNull(data.Set["success"].InfoFor(star), $"success bar of {star}");
        Assert.IsNotNull(data.Set["wait"].InfoFor(0));
        Assert.IsNotNull(data.Set["destroy"].InfoBlank);
        foreach (var set in data.Set.Values)
            foreach (var clip in set.Clips.Values)
                Assert.IsTrue(clip.All(f => f.DelayMs == 60), "60 ms a frame");
    }
}
