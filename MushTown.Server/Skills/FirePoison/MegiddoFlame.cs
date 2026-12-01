using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Megiddo Flame (212.img 2121052), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/MegiddoFlame.cs.
// Rules (the code below is where each one lives):
//   Cast (OnCast): the cast takes bulletCount (3) flames, each starting at its WZ place above the caster (Vectors flame0.., mirrored when he faces right) and flying from WZ enableDelay (720 ms) after the cast. A flame
//   picks its target when it is made (PickTarget) and tells everyone with a BallEvent: the ball art is the atom's flame, the flight is Projectile's (the same numbers on the client). With no mob to pick, no flame is made.
//   Landing (Lands, a CastWait of the world: a caster that leaves the map takes its flames away, CancelBalls): the flame hits its target if the target is still alive, as one attack of the pipeline (WZ damage 380%,
//   attackCount hits, the DoT 700% 1 s x 30 s of the cast on a mob it leaves alive, a fire hit: Ignite may come). A flame after the first one that landed on the same mob takes WZ u (55) percent off its final
//   damage (FinalPctOf: the independent final damage bucket, the WZ text says "Final Damage"; the same cut for every later flame, 未核实).
//   The DoT: a later flame that leaves the mob alive gives it the cast's DoT again, which refreshes the time of the one DoT, it does not stack (未核实: the WZ text does not say).
//   Split (Lands): after a hit it makes v2 (1) more flames from the mob it hit, while fewer than x (11) flames were made in this cast (the first three count). The new flame is picked from the mobs in the atom's search box
//   round that mob (Vectors atomLt / atomRb) and flies from it at once.
//   Target (PickTarget): the boss with the most HP first (WZ findBossFirst), else the mob the cast gave the fewest flames, the nearest first (未核实: WZ names no rule for the others). One mob alone takes all the flames.
[ServerSkill(WzSkillData.MegiddoFlame)]
internal sealed class MegiddoFlameServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var cast = new FlameCast { Cast = c };
        int delay = int.Parse(c.Wz.Info["enableDelay"], System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < (int)c.Wz.Value("bulletCount", c.Wz.MaxLevel); i++)
        {
            var pos = c.Wz.Vectors[$"flame{i}"];
            float fromX = c.X + (c.FacingRight ? -pos[0] : pos[0]), fromY = c.Y + pos[1];
            var target = PickTarget(cast, m => c.Wz.InBodyRect(m.X - c.X, m.Y - c.Y, m.BodyH, c.FacingRight), fromX, fromY);
            if (target != null) Launch(cast, fromX, fromY, delay, target);
        }
        return true;
    }

    // The mobs a flame may pick, the boss with the most HP first, else the mob with the fewest flames given, the nearest to (ox, oy) first (the flame's own start: the caster's side for the first three, the mob it split from for the rest).
    private static Mob? PickTarget(FlameCast cast, Func<Mob, bool> inBox, float ox, float oy)
    {
        var mobs = cast.Cast.World.Lives.Where(m => m.Map == cast.Cast.Map && inBox(m)).ToList();
        var boss = mobs.Where(m => m.Boss).OrderByDescending(m => m.Hp).FirstOrDefault();
        return boss ?? mobs.OrderBy(m => cast.Given.GetValueOrDefault(m.Uid)).ThenBy(m => (m.X - ox) * (m.X - ox) + (m.Y - oy) * (m.Y - oy)).FirstOrDefault();
    }

    // One flame from (fromX, fromY) to the target, after delayMs: everyone is told, and it lands after the delay and the flight (the first tick after, like every ball).
    private static void Launch(FlameCast cast, float fromX, float fromY, int delayMs, Mob target)
    {
        var c = cast.Cast;
        float toX = target.X, toY = target.Y - target.BodyH / 2f;
        cast.Made++;
        cast.Given[target.Uid] = cast.Given.GetValueOrDefault(target.Uid) + 1;
        c.World.Events.Raise(new BallEvent(c.Wz.SkillId, c.Map, fromX, fromY, toX, toY, delayMs));
        c.World.Tree.Casts.Add(new CastWait
        {
            Map = c.Map,
            Attacker = c.Attacker,
            MsLeft = delayMs + Projectile.FlightMs(fromX, fromY, toX, toY) + MobWorld.TickMs,
            Due = _ => Lands(cast, target.Uid),
        });
    }

    private static void Lands(FlameCast cast, int uid)
    {
        var c = cast.Cast;
        var w = c.World;
        var target = w.Lives.FirstOrDefault(m => m.Uid == uid && m.Map == c.Map);
        if (target == null) return; // it died on the way: the flame goes out
        var wz = c.Wz;
        int before = cast.Landed.GetValueOrDefault(uid);
        double cut = wz.Value("u", wz.MaxLevel);
        int segments = (int)wz.Value("attackCount", wz.MaxLevel) + SkillBoost.Get(c.Build, wz.SkillId, SkillBoost.AttackCount);
        foreach (var h in w.ResolveWz(new List<Mob> { target }, c.Map, c.Rng, c.Build, wz, c.Element, segments, c.Pct, c.Attacker, c.Dot, c.X, c.Y, _ => before > 0 ? -cut : 0))
            w.Strikes.Add((h, c.Attacker));
        cast.Landed[uid] = before + 1;
        var lt = wz.Vectors["atomLt"];
        var rb = wz.Vectors["atomRb"];
        for (int i = 0; i < (int)wz.Value("v2", wz.MaxLevel) && cast.Made < (int)wz.Value("x", wz.MaxLevel); i++)
        {
            var next = PickTarget(cast, m => m.X - target.X >= lt[0] && m.X - target.X <= rb[0] && m.Y - target.Y >= lt[1] && m.Y - target.Y - m.BodyH <= rb[1], target.X, target.Y);
            if (next != null) Launch(cast, target.X, target.Y - target.BodyH / 2f, 0, next);
        }
    }
}

// What the flames of one cast share: the cast's numbers, how many flames were made (the cap x counts them all), how many each mob was given (the pick) and how many landed on each (the final damage cut).
internal sealed class FlameCast
{
    public CastContext Cast = null!;
    public int Made;
    public Dictionary<int, int> Given = new();
    public Dictionary<int, int> Landed = new();
}
