using MushTown.Shared;

namespace MushTown.Client.Tests;

// The art and frame an aura shows at its age (MushTownGame.AuraFrame): a start art plays once, then the repeat art loops; an aura with no start art (Mana Overload) has only the repeat art. A loop waits its WZ lead-in (LeadMs) at the start of every cycle (frame -1 draws nothing) before its first picture; Inferno Aura's lead is 0.
[TestClass]
public class AuraLoopTests
{
    private static WzArt Art(int[] delays, params string[] frames) =>
        new() { Delays = delays, Origins = delays.Select(_ => new[] { 0, 0 }).ToArray(), Frames = frames.ToList() };

    // A bare loop with LeadMs = 0 and no start art: from its first picture at 0, the next ones as its delays go, and back to the first after the whole list.
    [TestMethod]
    public void AuraFrame_ALoopWithNoStart_StartsAtTheFirstPicture_AndWraps()
    {
        var loop = Art(new[] { 90, 90, 90 }, "0.png", "1.png", "2.png");
        Assert.AreEqual((loop, 0), Frame(null, loop, 0));
        Assert.AreEqual((loop, 1), Frame(null, loop, 90));
        Assert.AreEqual((loop, 2), Frame(null, loop, 200));
        Assert.AreEqual((loop, 0), Frame(null, loop, 270), "the list ends: back to the first picture");
        Assert.AreEqual((loop, 1), Frame(null, loop, 360));
    }

    // With a start art (Inferno Aura): the start art plays once, then the repeat art loops.
    [TestMethod]
    public void AuraFrame_WithAStartArt_PlaysItOnce_ThenLoopsTheRepeat()
    {
        var start = Art(new[] { 100, 100 }, "s0.png", "s1.png");
        var loop = Art(new[] { 50, 50 }, "r0.png", "r1.png");
        Assert.AreEqual((start, 0), Frame(start, loop, 0));
        Assert.AreEqual((start, 1), Frame(start, loop, 150));
        Assert.AreEqual((loop, 0), Frame(start, loop, 200), "the start art is over");
        Assert.AreEqual((loop, 1), Frame(start, loop, 250));
        Assert.AreEqual((loop, 0), Frame(start, loop, 300), "the repeat loops");
    }

    // A loop with a WZ lead-in (LeadMs) waits it out first each cycle: the cycle is LeadMs + the delays, the first LeadMs draws nothing (frame -1).
    [TestMethod]
    public void AuraFrame_ALoopWithALead_WaitsTheLeadBlankEveryCycle()
    {
        var loop = Art(new[] { 90, 90 }, "0.png", "1.png");
        loop.LeadMs = 1000;
        Assert.AreEqual((loop, -1), Frame(null, loop, 0));
        Assert.AreEqual((loop, -1), Frame(null, loop, 999));
        Assert.AreEqual((loop, 0), Frame(null, loop, 1000), "the lead is over: the first picture");
        Assert.AreEqual((loop, 1), Frame(null, loop, 1090));
        Assert.AreEqual((loop, -1), Frame(null, loop, 1180), "the cycle ends at 1000+180: the lead starts again");
        Assert.AreEqual((loop, 0), Frame(null, loop, 2180));
    }

    private static (WzArt Art, int Frame) Frame(WzArt? start, WzArt loop, float ageMs) => MushTownGame.AuraFrame(start, loop, ageMs);
}
