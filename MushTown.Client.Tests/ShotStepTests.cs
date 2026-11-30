namespace MushTown.Client.Tests;

// The --step text of a --shot (R10): <kind>:<positive number>.
[TestClass]
public class ShotStepTests
{
    [TestMethod]
    public void TryParse_TakesTheFourKinds_AndAPositiveNumber()
    {
        Assert.IsTrue(ShotStep.TryParse("cast:2121005", out var cast));
        Assert.AreEqual(new ShotStep(ShotStepKind.Cast, 2121005), cast);
        Assert.IsTrue(ShotStep.TryParse("fly:2000", out var fly));
        Assert.AreEqual(new ShotStep(ShotStepKind.Fly, 2000), fly);
        Assert.IsTrue(ShotStep.TryParse("recast:400", out var recast));
        Assert.AreEqual(new ShotStep(ShotStepKind.Recast, 400), recast);
        Assert.IsTrue(ShotStep.TryParse("hop:450001000", out var hop));
        Assert.AreEqual(new ShotStep(ShotStepKind.Hop, 450001000), hop);
    }

    [TestMethod]
    public void TryParse_RefusesAnythingElse()
    {
        foreach (var text in new[] { "", "fly", "fly:", "fly:0", "fly:-5", "fly:x", "jump:100", "1:100", "fly:1:2" })
            Assert.IsFalse(ShotStep.TryParse(text, out _), text);
    }
}
