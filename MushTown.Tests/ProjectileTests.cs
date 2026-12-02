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

    // A curving ball (Megiddo Flame): in sight for the last HoverMs of its wait, standing where it is made; then it flies the Bezier curve of its seed and arrives FlightMs after it set off, whatever the distance.
    [TestMethod]
    public void Curve_HoversThenFlies_ArrivesAfterTheFlightMs()
    {
        var node = new GameObject();
        var p = node.Add(new Projectile());
        p.Launch(0, 0, 300, 0, 480, new CurveFlight(300, 1000, 120), null, 77);
        var arms = BezierFlight.ArmsOf(77, 120);
        Assert.AreEqual(1000, p.DurationMs);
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
        p.Update(0.25f);
        var quarter = BezierFlight.At(0, 0, 300, 0, arms, 0.25f);
        Assert.AreEqual(quarter.X, p.X, 0.01f, "a quarter of the time: a quarter of the curve");
        Assert.AreEqual(quarter.Y, p.Y, 0.01f);
        p.Update(0.749f);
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
        p.Launch(0, 0, 300, 0, 0, new CurveFlight(300, 1000, 120), null, 5);
        float targetX = 300;
        (float X, float Y)? at = (targetX, 0);
        p.Chase = () => at;
        p.Update(0.5f);
        var arms = BezierFlight.ArmsOf(5, 120);
        var half = BezierFlight.At(0, 0, 300, 0, arms, 0.5f);
        Assert.AreEqual(half.X, p.X, 0.01f);
        at = (400, 50); // it walked
        p.Update(0.25f);
        var moved = BezierFlight.At(0, 0, 400, 50, arms, 0.75f);
        Assert.AreEqual(moved.X, p.X, 0.01f);
        Assert.AreEqual(moved.Y, p.Y, 0.01f);
        at = null; // it is gone: the end stays at the last place
        p.Update(0.25f);
        Assert.IsTrue(p.Arrived);
        Assert.AreEqual(400f, p.X, 0.01f);
        Assert.AreEqual(50f, p.Y, 0.01f);
        var straight = new GameObject().Add(new Projectile());
        straight.Launch(0, 0, 100, 0, 400);
        Assert.IsFalse(straight.Visible);
        straight.Update(0.4f);
        Assert.IsTrue(straight.Visible);
    }
}
