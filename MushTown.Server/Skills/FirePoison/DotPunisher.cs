using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// DoT Punisher (40002.img 400021001, a V skill), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/DotPunisher.cs.
// The pick of the target and the counts of the orbs given and landed are BallTally, which MegiddoFlame uses too.
// Every number is read for the caster's Build (WzSkillData.Value(field, Build)): the level of the V Matrix node, never the max level.
// Rules (the code below is where each one lives):
//   Count (OnCast): the cast makes WZ x (15) flame orbs, and one more for every WZ y (1) damage-over-time stacks of the caster on the mobs in the WZ box lt..rb round him (MobStatuses.DotCount: one stack for each of
//   his DoT skills on a mob), up to WZ z (25) orbs in all. The stacks are counted at the cast, before the orbs put their own DoT on a mob.
//   Target (PickTarget, BallTally.Pick): the boss with the most HP first (the WZ text: "target the boss with the highest HP first"), else the mob that was given the fewest orbs of this cast, the nearest to the orb first (未核实: WZ
//   names no rule for the mobs that are not bosses; it is the same rule as Megiddo Flame's flames). One mob alone takes all the orbs.
//   Orbs: each orb starts at a random place of the WZ box lt2..rb2 (500 px to each side, 75 to 450 px above the caster). All the orbs come up in the same frame, at the end of the first step of the WZ body action
//   (5thDotPunisher: its first step, 360 ms, is the wind-up), and go together WZ startDelay (WzSkillData.Motion, ForceAtomInfo 28: 720 ms) after that, so the delay of the orbs is the same for all (windup + startDelay). The cast tells
//   everyone with ONE OrbEvent for all its orbs (from, the target's place when the orb was made, a seed and the delay); the orb flies the AtomFlight.Path of its seed (a pure function: the client draws the same path) and lands
//   AtomFlight.LandMs after it goes. The orb does not follow a mob that walks away, the damage lands on the mob as it stands then.
//   Landing (Lands, a CastWait of the world at the time AtomFlight.LandMs says: a caster that leaves the map takes his orbs away, CancelBalls): the orb hits its target as one attack of the pipeline (WZ damage % at the level, attackCount hits, the DoT
//   dot % every dotInterval s for dotTime s on a mob it leaves alive). An orb after the first one that landed on the same mob takes WZ w (45) percent off its final damage (FinalPctOf: the independent final damage
//   bucket, the WZ text says "Final Damage"; the same cut for every later orb, 未核实).
//   Life: the orbs live WZ time (20) seconds from the cast. An orb whose target is dead when it lands flies on to another mob of the box (picked by the same rule, from where that mob stood, told as an OrbEvent of
//   one orb with no wait) if its life lasts to the landing, else it is gone. 未核实: WZ does not say what the duration is; this is the developer's reading of "Duration: 20 sec" and of the text "pursue enemies".
[ServerSkill(WzSkillData.DotPunisher)]
internal sealed class DotPunisherServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var wz = c.Wz;
        var cast = new OrbCast { Cast = c, DeadlineMs = (int)(wz.Value("time", c.Build) * 1000) };
        int stacks = c.World.Lives.Where(m => cast.InBox(m)).Sum(m => m.Statuses.DotCount(c.Attacker));
        int orbs = (int)Math.Min(wz.Value("x", c.Build) + stacks / (int)wz.Value("y", c.Build), wz.Value("z", c.Build));
        var from = wz.Vectors["lt2"];
        var to = wz.Vectors["rb2"];
        int delay = wz.Script[0].DelayMs + wz.Motion.StartDelayMs; // the wind-up, then the orb's wait
        var sent = new List<OrbEvent.Orb>();
        for (int i = 0; i < orbs; i++)
        {
            float fromX = c.X + from[0] + (float)c.Rng.NextDouble() * (to[0] - from[0]), fromY = c.Y + from[1] + (float)c.Rng.NextDouble() * (to[1] - from[1]);
            var target = PickTarget(cast, fromX, fromY);
            if (target == null) break; // no mob in the box: no orb is made
            if (Launch(cast, fromX, fromY, delay, target, 0) is { } orb) sent.Add(orb);
        }
        if (sent.Count > 0) c.World.Events.Raise(new OrbEvent(wz.SkillId, c.Map, sent.ToArray()));
        return true;
    }

    private static Mob? PickTarget(OrbCast cast, float ox, float oy) => cast.Tally.Pick(cast.Cast, cast.InBox, ox, oy);

    // One orb from (fromX, fromY) to the target, set off at nowMs of the cast's own clock and in the air after delayMs, and the orb to tell everyone: it lands after the delay and its flight (AtomFlight.LandMs of its seed; the
    // first tick after, like every ball). An orb that would land after its life (WZ time) is not made (null).
    private static OrbEvent.Orb? Launch(OrbCast cast, float fromX, float fromY, int delayMs, Mob target, int nowMs)
    {
        var c = cast.Cast;
        float toX = target.X, toY = target.Y - target.BodyH / 2f;
        int seed = (int)(c.Rng.NextDouble() * int.MaxValue);
        int flightMs = AtomFlight.LandMs(c.Wz.Motion, fromX, fromY, toX, toY, seed);
        int landsAt = nowMs + delayMs + flightMs;
        if (landsAt > cast.DeadlineMs) return null;
        cast.Tally.Give(target.Uid);
        c.World.Tree.Casts.Add(new CastWait
        {
            Map = c.Map,
            Attacker = c.Attacker,
            MsLeft = landsAt - nowMs + MobWorld.TickMs,
            Due = _ => Lands(cast, target.Uid, toX, toY, landsAt),
        });
        return new OrbEvent.Orb(fromX, fromY, toX, toY, seed, delayMs);
    }

    private static void Lands(OrbCast cast, int uid, float x, float y, int landsAt)
    {
        var c = cast.Cast;
        var w = c.World;
        var wz = c.Wz;
        var target = w.Lives.FirstOrDefault(m => m.Uid == uid && m.Map == c.Map);
        if (target == null) // it died on the way: the orb flies on to another mob, from where the dead one stood
        {
            var next = PickTarget(cast, x, y);
            if (next != null && Launch(cast, x, y, 0, next, landsAt) is { } orb) w.Events.Raise(new OrbEvent(wz.SkillId, c.Map, new[] { orb }));
            return;
        }
        int before = cast.Tally.Land(uid);
        double cut = wz.Value("w", c.Build);
        int segments = (int)wz.Value("attackCount", c.Build) + SkillBoost.Get(c.Build, wz.SkillId, SkillBoost.AttackCount);
        foreach (var h in w.ResolveWz(new List<Mob> { target }, c.Map, c.Rng, c.Build, wz, c.Element, segments, c.Pct, c.Attacker, c.Dot, c.X, c.Y, _ => before > 0 ? -cut : 0))
            w.Strikes.Add((h, c.Attacker));
    }
}

// What the orbs of one cast share: the cast's numbers, the life of the orbs (the time of the cast's own clock after which none is alive), and the pick and the counts of the orbs (BallTally).
internal sealed class OrbCast
{
    public CastContext Cast = null!;
    public int DeadlineMs;
    public BallTally Tally = new();

    // The mobs of the cast's box (WZ lt..rb round the caster) on its map.
    public bool InBox(Mob m) => m.Map == Cast.Map && Cast.Wz.InBodyRect(m.X - Cast.X, m.Y - Cast.Y, m.BodyH, Cast.FacingRight);
}
