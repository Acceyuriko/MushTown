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
//   Orbs (OnCast): each orb comes up at a random place of the WZ box lt2..rb2 (500 px to each side, 75 to 450 px above the caster), with no mob needed in the box: the box only says where they come up. All the orbs come up in the same frame, at
//   the end of the first step of the WZ body action (5thDotPunisher: its first step, 360 ms, is the wind-up), and may go WZ startDelay (WzSkillData.Motion, ForceAtomInfo 28: 720 ms) after that (ready = windup + startDelay). The cast tells
//   everyone with ONE OrbSpawnEvent for the orbs (id, place, ready, life) and puts each orb on the world as a BallTally.Perch (an OrbPerch of the world's Casts phase).
//   Search (Seek, from the ready time, every world tick of 100 ms): the orb looks for mobs in WZ range (650: the distance from the orb to the body centre of the mob; Common range, the vectors lt3/rb3 are not read: 未核实) of ITS OWN place.
//   With one it goes (BallTally.Pick); with none it stays where it is and looks again at the next tick. It is gone at the end of its life (below).
//   Flight (Launch): the orb goes now: everyone is told with an OrbEvent of one orb (from the orb's place, the target's place now, a seed, delay 0, the target uid, the id of the orb that came up); the orb flies the AtomFlight.Path
//   of its seed (a pure function: the client draws the same path) and lands AtomFlight.LandMs after it goes. The orb does not follow a mob that walks away, the damage lands on the mob as it stands then.
//   Landing (Lands, a CastWait of the world at the time AtomFlight.LandMs says: a caster that leaves the map takes his orbs away, CancelBalls): the orb hits its target as one attack of the pipeline (WZ damage % at the level, attackCount hits, the DoT
//   dot % every dotInterval s for dotTime s on a mob it leaves alive). An orb after the first one that landed on the same mob takes WZ w (45) percent off its final damage (FinalPctOf: the independent final damage
//   bucket, the WZ text says "Final Damage"; the same cut for every later orb, 未核实).
//   Life: the orbs live WZ time (20) seconds from the cast. An orb that would land after its life does not go: it stands until its life ends. An orb whose target is dead when it lands looks for another mob in range of where that
//   mob stood and goes at once (an OrbEvent with id 0, no preEff) if there is one, else it stands there until a mob comes (a new OrbSpawnEvent for it) or its life ends. 未核实: WZ does not say what the duration is; this is the
//   developer's reading of "Duration: 20 sec" and of the text "pursue enemies".
[ServerSkill(WzSkillData.DotPunisher)]
internal sealed class DotPunisherServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var wz = c.Wz;
        var cast = new OrbCast { Cast = c, EndMs = c.World.Tree.Clock.NowMs + (long)(wz.Value("time", c.Build) * 1000) };
        int stacks = c.World.Lives.Where(m => cast.InBox(m)).Sum(m => m.Statuses.DotCount(c.Attacker));
        int orbs = (int)Math.Min(wz.Value("x", c.Build) + stacks / (int)wz.Value("y", c.Build), wz.Value("z", c.Build));
        var from = wz.Vectors["lt2"];
        var to = wz.Vectors["rb2"];
        int ready = wz.Script[0].DelayMs + wz.Motion.StartDelayMs; // the wind-up, then the orb's wait
        var made = new List<OrbSpawnEvent.Spawn>();
        for (int i = 0; i < orbs; i++)
        {
            float x = c.X + from[0] + (float)c.Rng.NextDouble() * (to[0] - from[0]), y = c.Y + from[1] + (float)c.Rng.NextDouble() * (to[1] - from[1]);
            made.Add(cast.Tally.Perch(c, cast.EndMs, x, y, ready, id => Seek(cast, id, x, y)));
        }
        if (made.Count > 0) c.World.Events.Raise(new OrbSpawnEvent(wz.SkillId, c.Map, made.ToArray(), c.Attacker));
        return true;
    }

    // The orb that waits at (x, y) looks for its target (BallTally.Pick, the mobs in range of it) and goes if there is one. The target is the one the pick chose: if its flight would not reach it before the end of life (EndMs), the orb does not go and looks again at the next tick; it does not take a nearer mob instead.
    private static bool Seek(OrbCast cast, int id, float x, float y)
    {
        var target = cast.Tally.Pick(cast.Cast, m => cast.InRange(m, x, y), x, y);
        return target != null && Launch(cast, id, x, y, target);
    }

    // The orb goes from (fromX, fromY) to the target now: everyone is told (an OrbEvent of one orb: the seed of its path, the mob, the id it came up with), and it lands AtomFlight.LandMs of its seed after now (the first
    // tick after, like every ball). An orb that would land after its life (WZ time) does not go (false): it keeps waiting and the pick is made again at the next tick (it is not moved to a nearer mob; a mob that moves or dies changes the pick).
    private static bool Launch(OrbCast cast, int id, float fromX, float fromY, Mob target)
    {
        var c = cast.Cast;
        float toX = target.X, toY = target.Y - target.BodyH / 2f;
        int seed = (int)(c.Rng.NextDouble() * int.MaxValue);
        int flightMs = AtomFlight.LandMs(c.Wz.Motion, fromX, fromY, toX, toY, seed);
        if (c.World.Tree.Clock.NowMs + flightMs > cast.EndMs) return false;
        cast.Tally.Give(target.Uid);
        c.World.Tree.Casts.Add(new CastWait
        {
            Map = c.Map,
            Attacker = c.Attacker,
            MsLeft = flightMs + MobWorld.TickMs, // it is made in a tick of the world and stepped in it: the damage lands a tick after the orb
            Due = _ => Lands(cast, target.Uid, toX, toY),
        });
        c.World.Events.Raise(new OrbEvent(c.Wz.SkillId, c.Map, new[] { new OrbEvent.Orb(fromX, fromY, toX, toY, seed, 0, target.Uid, id) }, c.Attacker));
        return true;
    }

    private static void Lands(OrbCast cast, int uid, float x, float y)
    {
        var c = cast.Cast;
        var w = c.World;
        var wz = c.Wz;
        var target = w.Lives.FirstOrDefault(m => m.Uid == uid && m.Map == c.Map);
        if (target == null) // it died on the way: the orb goes on to another mob in range of where the dead one stood, or waits there for one
        {
            var next = cast.Tally.Pick(c, m => cast.InRange(m, x, y), x, y);
            if (next != null && Launch(cast, 0, x, y, next)) return;
            var wait = cast.Tally.Perch(c, cast.EndMs, x, y, 0, id => Seek(cast, id, x, y));
            w.Events.Raise(new OrbSpawnEvent(wz.SkillId, c.Map, new[] { wait }, c.Attacker));
            return;
        }
        int before = cast.Tally.Land(uid);
        double cut = wz.Value("w", c.Build);
        int segments = (int)wz.Value("attackCount", c.Build) + SkillBoost.Get(c.Build, wz.SkillId, SkillBoost.AttackCount);
        foreach (var h in w.ResolveWz(new List<Mob> { target }, c.Map, c.Rng, c.Build, wz, c.Element, segments, c.Pct, c.Attacker, c.Dot, c.X, c.Y, _ => before > 0 ? -cut : 0))
            w.Strikes.Add((h, c.Attacker));
    }
}

// What the orbs of one cast share: the cast's numbers, the end of the orbs' life (the world clock's time after which none is alive), and the pick and the counts of the orbs (BallTally).
internal sealed class OrbCast
{
    public CastContext Cast = null!;
    public long EndMs;
    public BallTally Tally = new();

    // The mobs of the cast's box (WZ lt..rb round the caster) on its map: the mobs whose DoT stacks count.
    public bool InBox(Mob m) => m.Map == Cast.Map && Cast.Wz.InBodyRect(m.X - Cast.X, m.Y - Cast.Y, m.BodyH, Cast.FacingRight);

    // The mobs in range of an orb that stands at (x, y): WZ range (650) is the distance from the orb to the body centre of the mob.
    public bool InRange(Mob m, float x, float y)
    {
        float range = (float)Cast.Wz.Value("range", Cast.Build), dx = m.X - x, dy = m.Y - m.BodyH / 2f - y;
        return dx * dx + dy * dy <= range * range;
    }
}
