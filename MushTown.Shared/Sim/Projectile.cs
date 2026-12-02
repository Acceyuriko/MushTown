namespace MushTown.Shared;

// A ball that flies a Bezier curve (Megiddo Flame, BezierFlight): it waits HoverMs in sight where it is made, then goes up and round to its target, which it follows, at SpeedPxPerSec along the curve (BezierFlight.FlightMs).
// ArmPx is the length of the control arms of the curve. A skill says so with SkillDef.CurveOf. The server (when the damage lands) and the client (where the ball is) read the same record.
public sealed record CurveFlight(int HoverMs, float SpeedPxPerSec, float ArmPx);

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
    public CurveFlight? Curve; // null: a straight flight (when Path is null too)
    public BezierFlight.Arms Arms; // the control arms of the curve (BezierFlight.ArmsOf of the seed)
    public bool Parked; // an orb that has come up and waits (Perch): it stands at From, shows when DelayMs is over (a curving one a little before) and is gone after LifeMs; Launch sets it going
    public int LifeMs; // a parked orb: the time after which it is gone
    public int PerchId; // the id the server gave the parked orb (OrbSpawnEvent), 0 when it is not parked
    public Func<(float X, float Y)?>? Chase; // where the target is now (the curve ends there); null, or null when the target is gone: the end stays where it was
    public (float X, float Y)[]? Path; // an orb of a force atom (AtomFlight.Path): the ticks of its flight; null: a straight line or Curve

    // Sight: the ball is drawn once it is moving, or, for a curving ball, for the last HoverMs of the wait (it stands where it is made).
    public bool Visible => Started || (Curve != null && DelayMs - ElapsedMs <= Curve.HoverMs);

    public static int FlightMs(float fromX, float fromY, float toX, float toY) =>
        (int)MathF.Ceiling(MathF.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY)) / SpeedPxPerSec * 1000f);

    // An orb that stands where it came up and waits for the server to set it going: it may leave after readyMs, and it is gone after lifeMs.
    public void Perch(float x, float y, int readyMs, int lifeMs, CurveFlight? curve, int id)
    {
        FromX = ToX = X = x; FromY = ToY = Y = y;
        DelayMs = readyMs;
        LifeMs = lifeMs;
        Curve = curve;
        Arms = default;
        Chase = null;
        Path = null;
        DurationMs = 0;
        ElapsedMs = 0;
        Started = readyMs == 0;
        Arrived = false;
        Parked = true;
        PerchId = id;
        Owner.Dead = false;
    }

    // A pooled node comes back clean: the launch site sets the two points and the attack-frame delay.
    public void Launch(float fromX, float fromY, float toX, float toY, int delayMs = 0, CurveFlight? curve = null, (float X, float Y)[]? path = null, int seed = 0)
    {
        FromX = fromX; FromY = fromY; ToX = toX; ToY = toY;
        DelayMs = delayMs;
        Curve = curve;
        Arms = curve != null ? BezierFlight.ArmsOf(seed, curve.ArmPx) : default;
        Chase = null;
        Path = path;
        Parked = false;
        PerchId = 0;
        DurationMs = path != null ? AtomFlight.LandMs(path) : curve != null ? BezierFlight.FlightMs(fromX, fromY, toX, toY, Arms, curve.SpeedPxPerSec) : FlightMs(fromX, fromY, toX, toY);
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
        if (Parked)
        {
            ElapsedMs += ms;
            if (ElapsedMs >= DelayMs) Started = true;
            if (ElapsedMs >= LifeMs) Owner.Dead = true;
            return;
        }
        if (!Started)
        {
            ElapsedMs += ms;
            if (ElapsedMs < DelayMs) return;
            Started = true;
            ElapsedMs -= DelayMs; // the waiting time was not flight time; keep the overflow
        }
        else ElapsedMs += ms;
        if (Chase?.Invoke() is { } at) (ToX, ToY) = at;
        float t = DurationMs == 0 ? 1f : Math.Min(1f, (float)ElapsedMs / DurationMs);
        (X, Y) = Path != null ? AtomFlight.At(Path, ElapsedMs) : Curve == null ? (FromX + (ToX - FromX) * t, FromY + (ToY - FromY) * t) : BezierFlight.At(FromX, FromY, ToX, ToY, Arms, t);
        if (t < 1f) return;
        Arrived = true;
        Owner.Dead = true;
    }
}
