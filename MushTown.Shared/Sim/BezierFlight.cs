namespace MushTown.Shared;

// The curve of one flame of Megiddo Flame, a pure function: a cubic Bezier from the start to the target's place now. Its two control points are the start and the end each moved by an arm; the arms come from the
// flame's seed (a direction up to SpreadDeg either side of straight up, a length of ArmMin..ArmMax times the skill's ArmPx), so the same seed gives the same arms on every machine and the network carries only the seed.
// The end is not part of the seed: the client gives the place the target stands at now, so the flame follows a mob that walks, and it is on the mob when the time is up. The server never draws it; it lands the damage
// FlightMs after the flame moved off, on the mob as it stands then.
// 未核实 (the video shows a high arc, it gives no numbers): SpreadDeg, ArmMin and ArmMax are guesses, and so is the use of a cubic Bezier.
public static class BezierFlight
{
    public const float SpreadDeg = 70f;
    public const float ArmMin = 0.6f;
    public const float ArmMax = 1.4f;

    // The two control arms: the first is added to the start, the second to the end.
    public readonly record struct Arms(float X1, float Y1, float X2, float Y2);

    public static Arms ArmsOf(int seed, float armPx)
    {
        var rng = new Random(seed);
        var (x1, y1) = Arm(rng, armPx);
        var (x2, y2) = Arm(rng, armPx);
        return new Arms(x1, y1, x2, y2);
    }

    // Where the flame is when t (0..1) of its flight is over.
    public static (float X, float Y) At(float fromX, float fromY, float toX, float toY, Arms arms, float t)
    {
        float u = 1f - t, b0 = u * u * u, b1 = 3f * u * u * t, b2 = 3f * u * t * t, b3 = t * t * t;
        return (b0 * fromX + b1 * (fromX + arms.X1) + b2 * (toX + arms.X2) + b3 * toX, b0 * fromY + b1 * (fromY + arms.Y1) + b2 * (toY + arms.Y2) + b3 * toY);
    }

    // One arm: up (screen y goes down), turned by a random angle, of a random length.
    private static (float X, float Y) Arm(Random rng, float armPx)
    {
        double angle = (rng.NextDouble() * 2 - 1) * SpreadDeg * Math.PI / 180;
        float length = armPx * (ArmMin + (float)rng.NextDouble() * (ArmMax - ArmMin));
        return (length * (float)Math.Sin(angle), -length * (float)Math.Cos(angle));
    }
}
