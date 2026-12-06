using MushTown.Shared;

namespace MushTown.Tests;

// The Star Force table of a 140-level piece (Data/starforce.json, numbers from .dsh/research/gmsr-enhancement.md section
// 3). This ticket only shows the numbers in the enhancement window, so the test pins the shipped file: 30 steps, the
// first and the last row, and the total the research doc gives for 0 -> 15 stars.
[TestClass]
public class StarForceTableTests
{
    [TestMethod]
    public void HasThirtySteps()
    {
        Assert.AreEqual(30, StarForceTable.MaxStars);
        Assert.AreEqual(95, StarForceTable.Step(0).Success);
        Assert.AreEqual(5, StarForceTable.Step(0).Fail);
        Assert.AreEqual(0, StarForceTable.Step(0).Destroy);
        Assert.AreEqual(110800L, StarForceTable.Step(0).Cost);
    }

    [TestMethod]
    public void LastStepIsTheHardest()
    {
        var last = StarForceTable.Step(StarForceTable.MaxStars - 1);
        Assert.AreEqual(1, last.Success);
        Assert.AreEqual(79.2, last.Fail);
        Assert.AreEqual(19.8, last.Destroy);
    }

    // The doc's table: 0 -> 15 stars costs this much at 140. A wrong step shifts the sum.
    [TestMethod]
    public void FifteenStarsCostTheDocumentedTotal()
    {
        long total = 0;
        for (int stars = 0; stars < 15; stars++) total += StarForceTable.Step(stars).Cost;
        Assert.AreEqual(125155500L, total);
    }

    // The window does not ask for a step at 30 stars (it draws no next star then); below 0 it stays on the first row.
    [TestMethod]
    public void ClampsBelowTheTable()
    {
        Assert.AreEqual(StarForceTable.Step(0), StarForceTable.Step(-1));
    }

    [TestMethod]
    public void APieceStartsWithNoEnhancement()
    {
        var piece = new EquipEnhance();
        Assert.AreEqual(0, piece.Stars);
        Assert.AreEqual(PotentialGrade.None, piece.Grade);
        Assert.AreEqual(0, piece.Flame.Count);
        Assert.AreEqual(0, piece.Potential.Count);
        Assert.AreEqual(4, EquipEnhance.FlameLines);
        Assert.AreEqual(3, EquipEnhance.PotentialLines);
    }
}
