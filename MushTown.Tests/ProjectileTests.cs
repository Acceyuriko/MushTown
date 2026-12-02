using MushTown.Shared;

namespace MushTown.Tests;

// The projectile component: a straight flight at 600 px/s, whole milliseconds, one arrival.
[TestClass]
public class ProjectileTests
{
    private static Projectile Launched(float fromX, float fromY, float toX, float toY)
    {
        var node = new GameObject();
        var p = node.Add(new Projectile());
        p.Launch(fromX, fromY, toX, toY);
        return p;
    }

    // 300 px at 600 px/s = 500 ms. Halfway at 250 ms; it arrives at 500 ms, ends its node, and stays at the end point.
    [TestMethod]
    public void Flight_StraightLine_ArrivesOnTime()
    {
        var p = Launched(40, 60, 340, 60);
        Assert.AreEqual(500, p.DurationMs);
        p.Update(0.25f);
        Assert.AreEqual(190f, p.X, 0.01f);
        Assert.AreEqual(60f, p.Y);
        Assert.IsFalse(p.Arrived);
        p.Update(0.249f);
        Assert.IsFalse(p.Arrived);
        Assert.IsFalse(p.Owner.Dead);
        p.Update(0.001f);
        Assert.IsTrue(p.Arrived);
        Assert.IsTrue(p.Owner.Dead);
        Assert.AreEqual(340f, p.X);
        p.Update(1f); // a later step keeps the end point
        Assert.AreEqual(340f, p.X);
    }

    // The 3-4-5 flight (60 px across, 80 px down = 100 px) takes 166.67 ms, so 167. A reused node comes back clean.
    [TestMethod]
    public void Flight_Diagonal_RoundsUp_AndRelaunchResets()
    {
        var p = Launched(0, 0, 60, 80);
        Assert.AreEqual(167, p.DurationMs);
        p.Update(1f);
        Assert.IsTrue(p.Arrived);
        p.Launch(0, 0, 60, 80);
        Assert.IsFalse(p.Arrived);
        Assert.IsFalse(p.Owner.Dead);
        Assert.AreEqual(0f, p.X);
    }

    // No distance: it arrives on the first step.
    [TestMethod]
    public void Flight_NoDistance_ArrivesAtOnce()
    {
        var p = Launched(5, 5, 5, 5);
        Assert.AreEqual(0, p.DurationMs);
        p.Update(0.016f);
        Assert.IsTrue(p.Arrived);
    }

    // The attack-frame delay keeps the ball at its start until it ends, then the flight runs normally.
    [TestMethod]
    public void Delay_WaitsForTheAttackFrame_ThenFlies()
    {
        var p = Launched(40, 60, 340, 60);
        p.Launch(40, 60, 340, 60, 100);
        Assert.IsFalse(p.Started);
        p.Update(0.05f);
        Assert.IsFalse(p.Started);
        Assert.AreEqual(40f, p.X);
        p.Update(0.05f);
        Assert.IsTrue(p.Started);
        Assert.AreEqual(40f, p.X);
        p.Update(0.25f);
        Assert.AreEqual(190f, p.X, 0.01f);
        Assert.IsFalse(p.Arrived);
    }

    // A curving ball (Megiddo Flame): in sight for the last HoverMs of its wait, standing where it is made; then it flies the Bezier curve of its seed and arrives after the time BezierFlight.FlightMs gives for the speed.
    [TestMethod]
    public void Curve_HoversThenFlies_ArrivesAfterTheFlightTime()
    {
        var node = new GameObject();
        var p = node.Add(new Projectile());
        p.Launch(0, 0, 300, 0, 480, new CurveFlight(300, 600f, 120), null, 77);
        var arms = BezierFlight.ArmsOf(77, 120);
        int flight = BezierFlight.FlightMs(0, 0, 300, 0, arms, 600f);
        Assert.AreEqual(flight, p.DurationMs);
        Assert.IsTrue(flight > 500, "the curve is longer than the 300 px line (600 px a second)");
        Assert.IsFalse(p.Visible);
        p.Update(0.179f);
        Assert.IsFalse(p.Visible, "179 ms of the 480 are over: 301 left");
        p.Update(0.001f);
        Assert.IsTrue(p.Visible, "300 ms left: the ball shows");
        Assert.IsFalse(p.Started);
        Assert.AreEqual(0f, p.X);
        Assert.AreEqual(0f, p.Y);
        p.Update(0.299f);
        Assert.IsFalse(p.Started, "still waiting");
        p.Update(0.001f);
        Assert.IsTrue(p.Started);
        int quarter = flight / 4;
        p.Update(quarter / 1000f);
        var at = BezierFlight.At(0, 0, 300, 0, arms, quarter / (float)flight);
        Assert.AreEqual(at.X, p.X, 0.01f, "a quarter of the time: that part of the curve");
        Assert.AreEqual(at.Y, p.Y, 0.01f);
        p.Update((flight - quarter - 1) / 1000f);
        Assert.IsFalse(p.Arrived);
        p.Update(0.001f);
        Assert.IsTrue(p.Arrived);
        Assert.AreEqual(300f, p.X, 0.01f);
        Assert.AreEqual(0f, p.Y, 0.01f);
    }

    // The end of the curve is the target's place now: a target that moves (Chase) is where the ball arrives; a target that is gone (Chase gives null) leaves the end where it was. The straight ball has no curve and is in
    // sight only once it moves.
    [TestMethod]
    public void Curve_FollowsTheTarget_StraightBallHasNoHover()
    {
        var node = new GameObject();
        var p = node.Add(new Projectile());
        p.Launch(0, 0, 300, 0, 0, new CurveFlight(300, 600f, 120), null, 5);
        var arms = BezierFlight.ArmsOf(5, 120);
        int flight = BezierFlight.FlightMs(0, 0, 300, 0, arms, 600f), quarter = flight / 4;
        (float X, float Y)? at = (300, 0);
        p.Chase = () => at;
        p.Update(2 * quarter / 1000f);
        var half = BezierFlight.At(0, 0, 300, 0, arms, 2 * quarter / (float)flight);
        Assert.AreEqual(half.X, p.X, 0.01f);
        at = (400, 50); // it walked
        p.Update(quarter / 1000f);
        var moved = BezierFlight.At(0, 0, 400, 50, arms, 3 * quarter / (float)flight);
        Assert.AreEqual(moved.X, p.X, 0.01f);
        Assert.AreEqual(moved.Y, p.Y, 0.01f);
        at = null; // it is gone: the end stays at the last place
        p.Update(flight / 1000f);
        Assert.IsTrue(p.Arrived);
        Assert.AreEqual(400f, p.X, 0.01f);
        Assert.AreEqual(50f, p.Y, 0.01f);
        var straight = new GameObject().Add(new Projectile());
        straight.Launch(0, 0, 100, 0, 400);
        Assert.IsFalse(straight.Visible);
        straight.Update(0.4f);
        Assert.IsTrue(straight.Visible);
    }

    // An orb that has come up and waits (Perch): it stands where it came up, shows when it may leave (a curving one a little before), is gone after its life with no arrival, and Launch sets it going from there.
    [TestMethod]
    public void Perch_StandsShowsWaitsAndIsGone_OrLaunchSetsItGoing()
    {
        var p = new GameObject().Add(new Projectile());
        p.Perch(10, 20, 1000, 3000, null, 7);
        Assert.IsTrue(p.Parked && p.PerchId == 7);
        p.Update(0.999f);
        Assert.IsFalse(p.Visible, "not up yet");
        p.Update(0.001f);
        Assert.IsTrue(p.Visible && p.Started, "it may leave now: it shows");
        Assert.AreEqual((10f, 20f), (p.X, p.Y));
        p.Update(1.9f);
        Assert.IsFalse(p.Owner.Dead);
        p.Update(0.1f);
        Assert.IsTrue(p.Owner.Dead && !p.Arrived, "gone with its life, and it never arrived: no burst");

        var curved = new GameObject().Add(new Projectile());
        curved.Perch(0, 0, 1000, 5000, new CurveFlight(300, 1300f, 300), 8);
        curved.Update(0.699f);
        Assert.IsFalse(curved.Visible);
        curved.Update(0.001f);
        Assert.IsTrue(curved.Visible, "a curving orb shows 300 ms before it may leave");
        curved.Launch(0, 0, 400, 0, 0, new CurveFlight(300, 1300f, 300), null, 8);
        Assert.IsFalse(curved.Parked);
        Assert.AreEqual(0, curved.PerchId);
        Assert.IsTrue(curved.Started && curved.DurationMs > 0, "it goes now");
        curved.Update(curved.DurationMs / 1000f);
        Assert.IsTrue(curved.Arrived);
    }
}
