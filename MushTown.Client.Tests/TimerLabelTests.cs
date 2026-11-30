using MushTown.Client;

namespace MushTown.Client.Tests;

[TestClass]
public class TimerLabelTests
{
    [TestMethod]
    public void UnderOneMinute_WholeSecondsRoundedDown()
    {
        Assert.AreEqual((59, false), TimerOverlay.Label(59900));
        Assert.AreEqual((1, false), TimerOverlay.Label(1900));
        Assert.AreEqual((0, false), TimerOverlay.Label(500)); // number 0 is not drawn
        Assert.AreEqual((0, false), TimerOverlay.Label(480)); // Teleport cooldown
    }

    [TestMethod]
    public void FromOneMinute_WholeMinutesRoundedDown()
    {
        Assert.AreEqual((1, true), TimerOverlay.Label(60000));
        Assert.AreEqual((1, true), TimerOverlay.Label(119000));
        Assert.AreEqual((2, true), TimerOverlay.Label(120000));
    }

    // A whole time under 1 s (Teleport's 0.48 s cooldown) is no countdown: Draw returns at once on Active, in the buff bar, the key window, the quick slots and the skill window.
    [TestMethod]
    public void UnderOneSecondTotal_IsNotActive_OneSecondIs()
    {
        Assert.IsFalse(new SkillTimer(480, 480).Active);
        Assert.IsTrue(new SkillTimer(1000, 1000).Active);
        Assert.IsTrue(new SkillTimer(500, 1000).Active);
    }
}
