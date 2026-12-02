using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Megiddo Flame (212.img 2121052), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/MegiddoFlame.cs.
// Rules (the code below is where each one lives):
//   Cast (OnCast): the cast takes bulletCount (3) flames, each starting at its WZ place above the caster (Vectors flame0.., mirrored when he faces right) and moving from WZ enableDelay (720 ms) after the cast. A flame
//   picks its target when it is made (PickTarget) and tells everyone with ONE OrbEvent for the cast's flames (a split flame: one for itself): from, the target's place when the flame was made, a seed, the wait, and the uid of
//   the target. The ball art is the atom's flame. The flame flies a Bezier curve (BezierFlight, drawn by the client from the seed) and hits the target MegiddoFlame.FlightMs (1250 ms) after it moved off, the same time for every
//   seed (CurveFlight, SkillDef.CurveOf; measured from the video, T-20261201215022); the damage lands then. With no mob to pick, no flame is made.
//   Target place: the client's flame follows the mob it was sent for (the end of the curve is the mob's place now) and the server lands the damage on the mob as it stands at the landing (if it is alive). So both agree on the
//   time and on the mob; the curve itself may differ a little between the machines (only the seed and the mob's own walk make it, the server draws nothing). A flame whose mob died on the way goes out: no damage, no new target
//   (the client's ball arrives where the mob was last seen, and bursts there, as before); the split a landing makes is picked at the landing from where the hit mob stands.
//   Time (Launch), two sets of times. The IDEAL ones (what the life check uses, no server tick in them): the ball of the cast's flames is back at 1.97 s (720 + 1250), of the three they split off at 3.70 s, of the three after at 5.43 s.
//   The REAL ones (the world ticks every 100 ms): a split flame is made in the tick where the damage of the round before lands, so the real balls are back at about 2.07 / 3.83 / 5.63 s and the damage lands one tick after its ball
//   (2.1, 3.9 and 5.7 s on the ticks; the tests: 2100, 3900, 5700). The atoms of a cast live WZ expire (5000 ms) from WZ createDelay (480 ms) = 5480 ms, the life of the BALL, and the check compares it with the IDEAL time: a flame whose
//   ideal time is after it is not made (the video: the 3rd round came, the 4th never). The 3rd round passes only because the check leaves the ticks out: 50 ms to spare (5430 <= 5480; with the real 5.63 s it would be lost). Change
//   FlightMs or the waits and look again. 未核实: the split atom (the WZ atom with no pos) has an expire of its own (also 5000) that is not read: whether it counts from the cast or from its own creation is not known (the video fits the cast's).
//   The cap x (11) is out of reach with the real expire: one mob alone takes 3 + 3 + 3 = 9 flames in the 5 s, as in the video (more than 3 flames to start with would be needed to reach 11); the check stays for such a cast.
//   Landing (Lands, a CastWait of the world: a caster that leaves the map takes its flames away, CancelBalls): the flame hits its target if the target is still alive, as one attack of the pipeline (WZ damage 380%,
//   attackCount hits, the DoT 700% 1 s x 30 s of the cast on a mob it leaves alive, a fire hit: Ignite may come). A flame after the first one that landed on the same mob takes WZ u (55) percent off its final
//   damage (FinalPctOf: the independent final damage bucket, the WZ text says "Final Damage"; the same cut for every later flame, 未核实).
//   The DoT: a later flame that leaves the mob alive gives it the cast's DoT again, which refreshes the time of the one DoT, it does not stack (未核实: the WZ text does not say).
//   Split (Lands): after a hit it makes v2 (1) more flames from the mob it hit, while fewer than x (11) flames were made in this cast (the first three count). The new flame is picked from the mobs in the atom's search box
//   round that mob (Vectors atomLt / atomRb). It comes up at the mob and waits (the WZ atom with no pos: createDelay 180, enableDelay 480: it is in sight for the last 300 ms of the 480), then goes round and hits.
//   Target (PickTarget, BallTally.Pick): the boss with the most HP first (WZ findBossFirst), else the mob the cast gave the fewest flames, the nearest first (未核实: WZ names no rule for the others). One mob alone takes all the flames.
[ServerSkill(WzSkillData.MegiddoFlame)]
internal sealed class MegiddoFlameServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var cast = new FlameCast { Cast = c, DeadlineMs = Info(c.Wz, "createDelay") + Info(c.Wz, "expire") };
        int delay = Info(c.Wz, "enableDelay");
        var sent = new List<OrbEvent.Orb>();
        for (int i = 0; i < (int)c.Wz.Value("bulletCount", c.Wz.MaxLevel); i++)
        {
            var pos = c.Wz.Vectors[$"flame{i}"];
            float fromX = c.X + (c.FacingRight ? -pos[0] : pos[0]), fromY = c.Y + pos[1];
            var target = PickTarget(cast, m => c.Wz.InBodyRect(m.X - c.X, m.Y - c.Y, m.BodyH, c.FacingRight), fromX, fromY);
            if (target != null && Launch(cast, fromX, fromY, delay, target, 0) is { } orb) sent.Add(orb);
        }
        if (sent.Count > 0) c.World.Events.Raise(new OrbEvent(c.Wz.SkillId, c.Map, sent.ToArray()));
        return true;
    }

    // The mob a flame picks (BallTally.Pick): (ox, oy) is the flame's own start, the caster's side for the first three, the mob it split from for the rest.
    private static Mob? PickTarget(FlameCast cast, Func<Mob, bool> inBox, float ox, float oy) => cast.Tally.Pick(cast.Cast, inBox, ox, oy);

    private static int Info(WzSkillData wz, string key) => int.Parse(wz.Info[key], System.Globalization.CultureInfo.InvariantCulture);

    // One flame from (fromX, fromY) to the target, set off at nowMs of the cast (the time of the cast's own clock) and in the air after delayMs, and the orb to tell everyone (the seed of its curve, the mob it follows; the
    // place it was aimed at is the mob's as it stands now): it lands after the delay and its flight (the first tick after, like every ball). A flame that would land after the atoms of the cast have expired (WZ createDelay
    // + expire) is not made (null): it would be gone before it hit. The flight is the curve's time (FlightMs) whatever the seed, so the landing time needs no path; the pick of the target is done by the caller.
    private static OrbEvent.Orb? Launch(FlameCast cast, float fromX, float fromY, int delayMs, Mob target, int nowMs)
    {
        var c = cast.Cast;
        float toX = target.X, toY = target.Y - target.BodyH / 2f;
        int flightMs = Projectile.FlightMs(fromX, fromY, toX, toY, c.Wz.Curve);
        int landsAt = nowMs + delayMs + flightMs;
        if (landsAt > cast.DeadlineMs) return null;
        cast.Made++;
        cast.Tally.Give(target.Uid);
        int seed = (int)(c.Rng.NextDouble() * int.MaxValue);
        c.World.Tree.Casts.Add(new CastWait
        {
            Map = c.Map,
            Attacker = c.Attacker,
            MsLeft = delayMs + flightMs + MobWorld.TickMs,
            Due = _ => Lands(cast, target.Uid, landsAt),
        });
        return new OrbEvent.Orb(fromX, fromY, toX, toY, seed, delayMs, target.Uid);
    }

    private static void Lands(FlameCast cast, int uid, int landsAt)
    {
        var c = cast.Cast;
        var w = c.World;
        var target = w.Lives.FirstOrDefault(m => m.Uid == uid && m.Map == c.Map);
        if (target == null) return; // it died on the way: the flame goes out
        var wz = c.Wz;
        int before = cast.Tally.Land(uid);
        double cut = wz.Value("u", wz.MaxLevel);
        int segments = (int)wz.Value("attackCount", wz.MaxLevel) + SkillBoost.Get(c.Build, wz.SkillId, SkillBoost.AttackCount);
        foreach (var h in w.ResolveWz(new List<Mob> { target }, c.Map, c.Rng, c.Build, wz, c.Element, segments, c.Pct, c.Attacker, c.Dot, c.X, c.Y, _ => before > 0 ? -cut : 0))
            w.Strikes.Add((h, c.Attacker));
        var lt = wz.Vectors["atomLt"];
        var rb = wz.Vectors["atomRb"];
        for (int i = 0; i < (int)wz.Value("v2", wz.MaxLevel) && cast.Made < (int)wz.Value("x", wz.MaxLevel); i++)
        {
            var next = PickTarget(cast, m => m.X - target.X >= lt[0] && m.X - target.X <= rb[0] && m.Y - target.Y >= lt[1] && m.Y - target.Y - m.BodyH <= rb[1], target.X, target.Y);
            if (next != null && Launch(cast, target.X, target.Y - target.BodyH / 2f, Info(wz, "splitEnableDelay"), next, landsAt) is { } orb) w.Events.Raise(new OrbEvent(wz.SkillId, c.Map, new[] { orb }));
        }
    }
}

// What the flames of one cast share: the cast's numbers, how many flames were made (the cap x counts them all), and the pick and the counts of the balls (BallTally).
internal sealed class FlameCast
{
    public CastContext Cast = null!;
    public int DeadlineMs; // WZ createDelay + expire: the time of the cast's own clock after which no flame is alive
    public int Made;
    public BallTally Tally = new();
}
