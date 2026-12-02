namespace MushTown.Shared;

// A ball that does not fly straight (Megiddo Flame): it waits HoverMs in sight where it is made, then goes once round a circle of RadiusPx (up first, over the top and down) while it moves to its target,
// and arrives FlightMs after it set off, whatever the distance. A skill says so with SkillDef.LoopOf. The server (when the damage lands) and the client (where the ball is) read the same record.
public sealed record LoopFlight(int HoverMs, int FlightMs, float RadiusPx);

// A bolt that flies in a straight line from one point to another at a fixed speed and arrives once. It only
// moves (X, Y); the node it sits on draws it and acts on Arrived. WZ has no speed for a ball, so the speed is one
// number here: both the server (when the damage lands) and the client (how long the ball flies) take the flight
// time from FlightMs, and the two agree.
public sealed class Projectile : Component
{
    public const float SpeedPxPerSec = 600f; // a proposal: WZ ships no ball speed (Energy Bolt: 340 px in 567 ms)

    public float FromX;
    public float FromY;
    public float ToX;
    public float ToY;
    public int DelayMs; // the body action's attack frame; the ball is hidden and still until this runs out
    public int DurationMs;
    public int ElapsedMs;
    public float X;
    public float Y;
    public bool Started;
    public bool Arrived;
    public LoopFlight? Loop; // null: a straight flight (when Path is null too)
    public (float X, float Y)[]? Path; // an orb of a force atom (AtomFlight.Path): the ticks of its flight; null: a straight line or Loop

    // Sight: the ball is drawn once it is moving, or, for a looping ball, for the last HoverMs of the wait (it stands where it is made).
    public bool Visible => Started || (Loop != null && DelayMs - ElapsedMs <= Loop.HoverMs);

    public static int FlightMs(float fromX, float fromY, float toX, float toY, LoopFlight? loop = null) =>
        loop?.FlightMs ?? (int)MathF.Ceiling(MathF.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY)) / SpeedPxPerSec * 1000f);

    // Where a looping ball is when t (0..1) of its flight is over: the straight line to the target plus one turn of the circle, which starts and ends at the ball's own place. The circle swings to the side of
    // the target first (to the right when the target is straight above or below).
    public static (float X, float Y) LoopAt(float fromX, float fromY, float toX, float toY, float radiusPx, float t)
    {
        float turn = t * 2f * MathF.PI, side = toX >= fromX ? 1f : -1f;
        return (fromX + (toX - fromX) * t + side * radiusPx * MathF.Sin(turn), fromY + (toY - fromY) * t - radiusPx * (1f - MathF.Cos(turn)));
    }

    // A pooled node comes back clean: the launch site sets the two points and the attack-frame delay.
    public void Launch(float fromX, float fromY, float toX, float toY, int delayMs = 0, LoopFlight? loop = null, (float X, float Y)[]? path = null)
    {
        FromX = fromX; FromY = fromY; ToX = toX; ToY = toY;
        DelayMs = delayMs;
        Loop = loop;
        Path = path;
        DurationMs = path != null ? AtomFlight.LandMs(path) : FlightMs(fromX, fromY, toX, toY, loop);
        ElapsedMs = 0;
        X = fromX; Y = fromY;
        Started = delayMs == 0;
        Arrived = false;
        Owner.Dead = false;
    }

    // Whole milliseconds, like the world tick that lands the damage: the ball never arrives later than the hit.
    public override void Update(float dt)
    {
        int ms = (int)MathF.Round(dt * 1000f);
        if (!Started)
        {
            ElapsedMs += ms;
            if (ElapsedMs < DelayMs) return;
            Started = true;
            ElapsedMs -= DelayMs; // the waiting time was not flight time; keep the overflow
        }
        else ElapsedMs += ms;
        float t = DurationMs == 0 ? 1f : Math.Min(1f, (float)ElapsedMs / DurationMs);
        (X, Y) = Path != null ? AtomFlight.At(Path, ElapsedMs) : Loop == null ? (FromX + (ToX - FromX) * t, FromY + (ToY - FromY) * t) : LoopAt(FromX, FromY, ToX, ToY, Loop.RadiusPx, t);
        if (t < 1f) return;
        Arrived = true;
        Owner.Dead = true;
    }
}
