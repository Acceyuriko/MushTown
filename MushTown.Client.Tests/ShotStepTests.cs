namespace MushTown.Client.Tests;

// The --step text of a --shot (R10): <kind>:<positive number>.
[TestClass]
public class ShotStepTests
{
    [TestMethod]
    public void TryParse_TakesTheKinds_AndAPositiveNumber()
    {
        Assert.IsTrue(ShotStep.TryParse("cast:2121005", out var cast));
        Assert.AreEqual(new ShotStep(ShotStepKind.Cast, 2121005), cast);
        Assert.IsTrue(ShotStep.TryParse("fly:2000", out var fly));
        Assert.AreEqual(new ShotStep(ShotStepKind.Fly, 2000), fly);
        Assert.IsTrue(ShotStep.TryParse("recast:400", out var recast));
        Assert.AreEqual(new ShotStep(ShotStepKind.Recast, 400), recast);
        Assert.IsTrue(ShotStep.TryParse("hop:450001000", out var hop));
        Assert.AreEqual(new ShotStep(ShotStepKind.Hop, 450001000), hop);
        Assert.IsTrue(ShotStep.TryParse("die:600", out var die));
        Assert.AreEqual(new ShotStep(ShotStepKind.Die, 600), die);
        Assert.IsTrue(ShotStep.TryParse("revive:900", out var revive));
        Assert.AreEqual(new ShotStep(ShotStepKind.Revive, 900), revive);
        Assert.IsTrue(ShotStep.TryParse("lift:160", out var lift));
        Assert.AreEqual(new ShotStep(ShotStepKind.Lift, 160), lift);
        Assert.IsTrue(ShotStep.TryParse("land:2000", out var land));
        Assert.AreEqual(new ShotStep(ShotStepKind.Land, 2000), land);
        Assert.IsTrue(ShotStep.TryParse("slay:600", out var slay));
        Assert.AreEqual(new ShotStep(ShotStepKind.Slay, 600), slay);
    }

    [TestMethod]
    public void TryParse_RefusesAnythingElse()
    {
        foreach (var text in new[] { "", "fly", "fly:", "fly:0", "fly:-5", "fly:x", "jump:100", "1:100", "fly:1:2" })
            Assert.IsFalse(ShotStep.TryParse(text, out _), text);
    }
}
