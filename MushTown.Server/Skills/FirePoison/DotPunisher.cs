using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// DoT Punisher (40002.img 400021001, a V skill), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/DotPunisher.cs.
// Duplicate code: picking the target, counting the orbs given and landed, re-targeting and the same-target cut are the same as in MegiddoFlame. They are to be merged: do not copy them a third time.
// Every number is read for the caster's Build (WzSkillData.Value(field, Build)): the level of the V Matrix node, never the max level.
// Rules (the code below is where each one lives):
//   Count (OnCast): the cast makes WZ x (15) flame orbs, and one more for every WZ y (1) damage-over-time stacks of the caster on the mobs in the WZ box lt..rb round him (MobStatuses.DotCount: one stack for each of
//   his DoT skills on a mob), up to WZ z (25) orbs in all. The stacks are counted at the cast, before the orbs put their own DoT on a mob.
//   Target (PickTarget): the boss with the most HP first (the WZ text: "target the boss with the highest HP first"), else the mob that was given the fewest orbs of this cast, the nearest to the orb first (未核实: WZ
//   names no rule for the mobs that are not bosses; it is the same rule as Megiddo Flame's flames). One mob alone takes all the orbs.
//   Orbs: each orb starts at a random place of the WZ box lt2..rb2 (500 px to each side, 75 to 450 px above the caster). All the orbs come up in the same frame, at the end of the first step of the WZ body action
//   (5thDotPunisher: its first step, 360 ms, is the wind-up), and go together WZ startDelay (Info, ForceAtomInfo 28: 720 ms) after that, so the ball event's delay is the same for all (windup + startDelay: the client plays the
//   ring of the orb coming up in the last startDelay ms of it). Each flies straight to the place its target stood at when the orb was made (Projectile.FlightMs, BallEvent: the art is the client's).
//   The orb does not follow a mob that walks away, the damage lands on the mob as it stands then.
//   Landing (Lands, a CastWait of the world: a caster that leaves the map takes his orbs away, CancelBalls): the orb hits its target as one attack of the pipeline (WZ damage % at the level, attackCount hits, the DoT
//   dot % every dotInterval s for dotTime s on a mob it leaves alive). An orb after the first one that landed on the same mob takes WZ w (45) percent off its final damage (FinalPctOf: the independent final damage
//   bucket, the WZ text says "Final Damage"; the same cut for every later orb, 未核实).
//   Life: the orbs live WZ time (20) seconds from the cast. An orb whose target is dead when it lands flies on to another mob of the box (picked by the same rule, from where that mob stood) if its life lasts to
//   the landing, else it is gone. 未核实: WZ does not say what the duration is; this is the developer's reading of "Duration: 20 sec" and of the text "pursue enemies".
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
        int delay = wz.Script[0].DelayMs + int.Parse(wz.Info["startDelay"], System.Globalization.CultureInfo.InvariantCulture); // the wind-up, then the orb's wait
        for (int i = 0; i < orbs; i++)
        {
            float fromX = c.X + from[0] + (float)c.Rng.NextDouble() * (to[0] - from[0]), fromY = c.Y + from[1] + (float)c.Rng.NextDouble() * (to[1] - from[1]);
            var target = PickTarget(cast, fromX, fromY);
            if (target == null) break; // no mob in the box: no orb is made
            Launch(cast, fromX, fromY, delay, target, 0);
        }
        return true;
    }

    // The mob an orb at (ox, oy) picks: the boss with the most HP first, else the mob with the fewest orbs given, the nearest first.
    private static Mob? PickTarget(OrbCast cast, float ox, float oy)
    {
        var mobs = cast.Cast.World.Lives.Where(m => cast.InBox(m)).ToList();
        var boss = mobs.Where(m => m.Boss).OrderByDescending(m => m.Hp).FirstOrDefault();
        return boss ?? mobs.OrderBy(m => cast.Given.GetValueOrDefault(m.Uid)).ThenBy(m => (m.X - ox) * (m.X - ox) + (m.Y - oy) * (m.Y - oy)).FirstOrDefault();
    }

    // One orb from (fromX, fromY) to the target, set off at nowMs of the cast's own clock and in the air after delayMs: everyone is told, and it lands after the delay and its flight (the first tick after, like every
    // ball). An orb that would land after its life (WZ time) is not made.
    private static void Launch(OrbCast cast, float fromX, float fromY, int delayMs, Mob target, int nowMs)
    {
        var c = cast.Cast;
        float toX = target.X, toY = target.Y - target.BodyH / 2f;
        int landsAt = nowMs + delayMs + Projectile.FlightMs(fromX, fromY, toX, toY);
        if (landsAt > cast.DeadlineMs) return;
        cast.Given[target.Uid] = cast.Given.GetValueOrDefault(target.Uid) + 1;
        c.World.Events.Raise(new BallEvent(c.Wz.SkillId, c.Map, fromX, fromY, toX, toY, delayMs));
        c.World.Tree.Casts.Add(new CastWait
        {
            Map = c.Map,
            Attacker = c.Attacker,
            MsLeft = landsAt - nowMs + MobWorld.TickMs,
            Due = _ => Lands(cast, target.Uid, toX, toY, landsAt),
        });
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
            if (next != null) Launch(cast, x, y, 0, next, landsAt);
            return;
        }
        int before = cast.Landed.GetValueOrDefault(uid);
        double cut = wz.Value("w", c.Build);
        int segments = (int)wz.Value("attackCount", c.Build) + SkillBoost.Get(c.Build, wz.SkillId, SkillBoost.AttackCount);
        foreach (var h in w.ResolveWz(new List<Mob> { target }, c.Map, c.Rng, c.Build, wz, c.Element, segments, c.Pct, c.Attacker, c.Dot, c.X, c.Y, _ => before > 0 ? -cut : 0))
            w.Strikes.Add((h, c.Attacker));
        cast.Landed[uid] = before + 1;
    }
}

// What the orbs of one cast share: the cast's numbers, the life of the orbs (the time of the cast's own clock after which none is alive), how many orbs each mob was given (the pick) and how many landed on
// each (the final damage cut).
internal sealed class OrbCast
{
    public CastContext Cast = null!;
    public int DeadlineMs;
    public Dictionary<int, int> Given = new();
    public Dictionary<int, int> Landed = new();

    // The mobs of the cast's box (WZ lt..rb round the caster) on its map.
    public bool InBox(Mob m) => m.Map == Cast.Map && Cast.Wz.InBodyRect(m.X - Cast.X, m.Y - Cast.Y, m.BodyH, Cast.FacingRight);
}
