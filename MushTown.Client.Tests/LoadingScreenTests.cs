using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class LoadingScreenTests
{
    private static LoadingScreen Create() => new()
    {
        Sets = new LoadingSetsData
        {
            Sets =
            [
                new LoadingSetData { Name = "maple", Frames = ["a"] },
                new LoadingSetData { Name = "specialMaple", Frames = ["b", "c", "d"] },
            ],
        },
    };

    [TestMethod]
    public void CompletionWaitsForBothTimeAndUploadedBatch()
    {
        var screen = Create();
        screen.Start(screen.Sets.Sets[1]);
        int finishes = 0;
        screen.Advance(399, 2, 2, () => finishes++);
        Assert.AreEqual(0, finishes);
        Assert.AreEqual(1f, screen.Progress);
        screen.Advance(1, 1, 2, () => finishes++);
        Assert.AreEqual(0, finishes);
        Assert.AreEqual(0.5f, screen.Progress);
        screen.Advance(0, 2, 2, () => finishes++);
        Assert.AreEqual(1, finishes);
    }

    [TestMethod]
    public void EmptyBatchFinishesAt400Milliseconds()
    {
        var screen = Create();
        screen.Start(screen.Sets.Sets[0]);
        int finishes = 0;
        screen.Advance(399, 0, 0, () => finishes++);
        Assert.AreEqual(1f, screen.Progress);
        Assert.AreEqual(0, finishes);
        screen.Advance(1, 0, 0, () => finishes++);
        Assert.AreEqual(1, finishes);
    }

    [TestMethod]
    public void FrameStaysOnTheFirstImageAndNextEntryResetsState()
    {
        var screen = Create();
        screen.Start(screen.Sets.Sets[1]);
        screen.Advance(200, 1, 4, () => Assert.Fail());
        Assert.AreEqual(0, screen.Frame, "the loading background is a still: only its first frame is submitted");
        Assert.AreEqual(0.25f, screen.Progress);
        screen.Advance(100, 1, 4, () => Assert.Fail());
        Assert.AreEqual(0, screen.Frame);
        screen.Clear();
        Assert.IsNull(screen.Current);
        screen.Start(screen.Sets.Sets[1]);
        Assert.AreEqual(0, screen.Frame);
        Assert.AreEqual(0f, screen.Progress);
        int finishes = 0;
        screen.Advance(399, 1, 1, () => finishes++);
        Assert.AreEqual(0, finishes);
        screen.Advance(1, 1, 1, () => finishes++);
        Assert.AreEqual(1, finishes);
    }

    [TestMethod]
    public void ShotUsesLongestNameClampsFrameAndSetsProgress()
    {
        var screen = Create();
        screen.Pose("loading_specialMaple_f99.png");
        Assert.AreSame(screen.Sets.Sets[1], screen.Current);
        Assert.AreEqual(2, screen.Frame);
        Assert.AreEqual(0.53f, screen.Progress);
        screen.Pose("loading.png");
        Assert.AreSame(screen.Sets.Sets[0], screen.Current);
        Assert.AreEqual(0, screen.Frame);
        Assert.AreEqual(0.53f, screen.Progress);
    }
}
