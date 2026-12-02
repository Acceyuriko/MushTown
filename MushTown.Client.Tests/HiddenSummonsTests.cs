namespace MushTown.Client.Tests;

// The buff bar while the character is dead (T-20261201203156): Ifrit's look is gone but its icon stays with the time that is left, and the time runs on.
[TestClass]
public class HiddenSummonsTests
{
    [TestMethod]
    public void Hidden_StaysOnTheBar_AndCountsDown()
    {
        var h = new HiddenSummons();
        h.Hide(7, 2121005, 60_000f, 600_000f);
        h.Tick(4000f);
        var e = h.Entries.Single();
        Assert.AreEqual((2121005, 56_000f, 600_000f), (e.Skill, e.LeftMs, e.TotalMs));
    }

    [TestMethod]
    public void Hidden_IsDropped_WhenItsTimeRunsOutWhileDead()
    {
        var h = new HiddenSummons();
        h.Hide(7, 2121005, 3000f, 600_000f);
        h.Tick(2000f);
        Assert.AreEqual(1, h.Entries.Count());
        h.Tick(1000f);
        Assert.AreEqual(0, h.Entries.Count());
    }

    [TestMethod]
    public void Show_TakesTheEntryAway_TheLookHasTheIconAgain()
    {
        var h = new HiddenSummons();
        h.Hide(7, 2121005, 60_000f, 600_000f);
        h.Hide(8, 2121005, 50_000f, 600_000f);
        h.Show(7);
        Assert.AreEqual(50_000f, h.Entries.Single().LeftMs);
        h.Clear();
        Assert.AreEqual(0, h.Entries.Count());
    }
}
