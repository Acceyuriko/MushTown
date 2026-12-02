using MushTown.Shared;

namespace MushTown.Tests;

// BezierFlight, the curve of a Megiddo Flame flame (T-20261202212424): a pure function of the seed, the start and the end the flame has now.
[TestClass]
public class BezierFlightTests
{
    // The same seed gives the same arms (every machine draws the same curve); other seeds give other arms.
    [TestMethod]
    public void ArmsOf_SameSeedSameArms_OtherSeedsOtherArms()
    {
        Assert.AreEqual(BezierFlight.ArmsOf(42, 300), BezierFlight.ArmsOf(42, 300));
        Assert.AreEqual(100, Enumerable.Range(0, 100).Select(s => BezierFlight.ArmsOf(s, 300)).Distinct().Count());
    }

    // Every arm points up (the flame rises first) inside the spread, with a length of 0.6 to 1.4 of the skill's arm, and both sides and both ends are reached by some seed.
    [TestMethod]
    public void ArmsOf_PointUpInsideTheSpreadAndLength()
    {
        var arms = Enumerable.Range(0, 500).Select(s => BezierFlight.ArmsOf(s, 300)).ToList();
        foreach (var (x, y) in arms.SelectMany(a => new[] { (a.X1, a.Y1), (a.X2, a.Y2) }))
        {
            double length = Math.Sqrt(x * x + y * y), angle = Math.Atan2(Math.Abs(x), -y) * 180 / Math.PI; // from straight up
            Assert.IsTrue(y < 0, "up");
            Assert.IsTrue(angle <= BezierFlight.SpreadDeg + 0.01, $"angle {angle}");
            Assert.IsTrue(length >= 300 * BezierFlight.ArmMin - 0.01 && length <= 300 * BezierFlight.ArmMax + 0.01, $"length {length}");
        }
        Assert.IsTrue(arms.Any(a => a.X1 < -50) && arms.Any(a => a.X1 > 50), "to the left and to the right");
    }

    // t = 0 is the start and t = 1 is the end it is given now (so a flame whose mob walked arrives on the mob); the curve rises above a level line before it comes down.
    [TestMethod]
    public void At_StartsAtTheStart_EndsAtTheEndNow_AndRises()
    {
        var arms = BezierFlight.ArmsOf(9, 300);
        Assert.AreEqual((10f, 20f), BezierFlight.At(10, 20, 500, 20, arms, 0f));
        var end = BezierFlight.At(10, 20, 500, 20, arms, 1f);
        Assert.AreEqual(500f, end.X, 0.001f);
        Assert.AreEqual(20f, end.Y, 0.001f);
        var moved = BezierFlight.At(10, 20, 620, -40, arms, 1f);
        Assert.AreEqual(620f, moved.X, 0.001f);
        Assert.AreEqual(-40f, moved.Y, 0.001f);
        Assert.IsTrue(Enumerable.Range(1, 9).Any(i => BezierFlight.At(10, 20, 500, 20, arms, i / 10f).Y < 20 - 100), "it rises over the line between the two");
    }
}
