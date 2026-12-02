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

    // The flight time is the length of the curve over the speed: the same inputs give the same time (the server and the client agree), twice the speed halves it, and a curve is longer than the straight line.
    [TestMethod]
    public void FlightMs_IsTheCurveLengthOverTheSpeed()
    {
        var arms = BezierFlight.ArmsOf(3, 300);
        int slow = BezierFlight.FlightMs(0, 0, 400, 0, arms, 650f), fast = BezierFlight.FlightMs(0, 0, 400, 0, arms, 1300f);
        Assert.AreEqual(slow, BezierFlight.FlightMs(0, 0, 400, 0, arms, 650f));
        Assert.AreEqual(slow / 2.0, fast, 1.0);
        Assert.IsTrue(slow > 400 / 650f * 1000, "the curve is longer than the line");
    }

    // Megiddo Flame's flames fly as fast as DoT Punisher's orbs (the user: "as fast as DoT Punisher"): from the same random starts above a caster to the same random mobs, the average flight of a flame (MegiddoFlame.SpeedPxPerSec
    // along its Bezier curve) is within 15 percent of the average of an orb (AtomFlight with ForceAtomInfo 28's numbers). Both are about 0.5 s; the flame took 1250 ms before.
    [TestMethod]
    public void MegiddoFlameFlies_AsFastAsADotPunisherOrb()
    {
        var motion = new AtomMotion(40, 45, 3, 5, 0, 360, 720);
        var rng = new Random(7);
        double flame = 0, orb = 0;
        const int n = 2000;
        for (int i = 0; i < n; i++)
        {
            float fx = (float)rng.NextDouble() * 1000 - 500, fy = -75 - (float)rng.NextDouble() * 375, tx = (float)rng.NextDouble() * 600 - 300, ty = -40;
            int seed = rng.Next();
            flame += BezierFlight.FlightMs(fx, fy, tx, ty, BezierFlight.ArmsOf(seed, MushTown.Skills.MegiddoFlame.ArmPx), MushTown.Skills.MegiddoFlame.SpeedPxPerSec);
            orb += AtomFlight.LandMs(motion, fx, fy, tx, ty, seed);
        }
        Assert.AreEqual(orb / n, flame / n, orb / n * 0.15, $"flame {flame / n:F0} ms, orb {orb / n:F0} ms");
    }
}
