using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Megiddo Flame (212.img 2121052), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/MegiddoFlame.cs.
// Rules (the code below is where each one lives):
//   Cast (OnCast): the cast makes bulletCount (3) flames, each coming up at its WZ place above the caster (Vectors flame0.., mirrored when he faces right), with no mob needed. A flame may go from WZ enableDelay (720 ms) after the
//   cast. The cast tells everyone with ONE OrbSpawnEvent for its flames (id, place, ready, life); each flame is a BallTally.Perch of the world. A flame lives until the atoms of the cast expire (WZ createDelay + expire = 5480 ms).
//   Search (Seek, every world tick of 100 ms from the ready time): the flame looks for mobs in the atom's box (Vectors atomLt / atomRb, -300..300) round ITS OWN place; with one it goes (BallTally.Pick: the boss with the most HP first,
//   else the mob the cast gave the fewest flames, the nearest first; 未核实: WZ names no rule for the others), with none it stands and looks again. One mob alone takes all the flames.
//   Flight (Launch): everyone is told with an OrbEvent of one flame (from its place, the target's place now, a seed, delay 0, the target uid, the id it came up with). The flame flies a Bezier curve (BezierFlight, drawn by the client from
//   the seed) and hits BezierFlight.FlightMs after it goes: the length of the curve over MegiddoFlame.SpeedPxPerSec (1300 px a second: as fast as a DoT Punisher orb; it was a fixed 1250 ms before T-20261202235512, which was slow);
//   the damage lands one world tick after it (it is made in a tick and stepped in it). A flame that would hit after the atoms expire does not go: it keeps waiting.
//   Target place: the client's flame follows the mob it was sent for (the end of the curve is the mob's place now) and the server lands the damage on the mob as it stands at the landing (if it is alive). So both agree on the
//   time and on the mob; the curve itself may differ a little between the machines (only the seed and the mob's own walk make it, the server draws nothing). A flame whose mob died on the way goes out: no damage, no new target
//   (the client's ball arrives where the mob was last seen, and bursts there, as before).
//   Landing (Lands, a CastWait of the world: a caster that leaves the map takes his flames away, CancelBalls): the flame hits its target if the target is still alive, as one attack of the pipeline (WZ damage 380%,
//   attackCount hits, the DoT 700% 1 s x 30 s of the cast on a mob it leaves alive, a fire hit: Ignite may come). A flame after the first one that landed on the same mob takes WZ u (55) percent off its final
//   damage (FinalPctOf: the independent final damage bucket, the WZ text says "Final Damage"; the same cut for every later flame, 未核实).
//   The DoT: a later flame that leaves the mob alive gives it the cast's DoT again, which refreshes the time of the one DoT, it does not stack (未核实: the WZ text does not say).
//   Split (Lands): after a hit it makes v2 (1) more flames at the mob it hit (a perch there, ready after the WZ split atom's enableDelay 480 ms; the flame is in sight for the last 300 ms of it), while fewer than x (11) flames
//   were made in this cast (the first three count) and the flame can still go before the atoms expire. It looks for its target in its own box like the others, so it may take another mob than the one it came from, or wait.
//   Times (the faster flight): a flame set off at 0.8 s (the first tick after the 720 ms) hits at about 1.3 s; the splits go at about 1.8 s and hit at 2.4 s, and so on. One mob alone reaches the cap x (11 flames, 44 hits) before
//   the atoms expire at 5.48 s. 未核实: the split atom (the WZ atom with no pos) has an expire of its own (also 5000) that is not read: whether it counts from the cast or from its own creation is not known.
[ServerSkill(WzSkillData.MegiddoFlame)]
internal sealed class MegiddoFlameServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var cast = new FlameCast { Cast = c, EndMs = c.World.Tree.Clock.NowMs + Info(c.Wz, "createDelay") + Info(c.Wz, "expire") };
        int ready = Info(c.Wz, "enableDelay");
        var made = new List<OrbSpawnEvent.Spawn>();
        for (int i = 0; i < (int)c.Wz.Value("bulletCount", c.Wz.MaxLevel); i++)
        {
            var pos = c.Wz.Vectors[$"flame{i}"];
            float x = c.X + (c.FacingRight ? -pos[0] : pos[0]), y = c.Y + pos[1];
            made.Add(Make(cast, x, y, ready));
        }
        c.World.Events.Raise(new OrbSpawnEvent(c.Wz.SkillId, c.Map, made.ToArray(), c.Attacker));
        return true;
    }

    private static int Info(WzSkillData wz, string key) => int.Parse(wz.Info[key], System.Globalization.CultureInfo.InvariantCulture);

    // One flame comes up at (x, y) and waits for a mob (BallTally.Perch); it counts for the cap x.
    private static OrbSpawnEvent.Spawn Make(FlameCast cast, float x, float y, int readyMs)
    {
        cast.Made++;
        return cast.Tally.Perch(cast.Cast, cast.EndMs, x, y, readyMs, id => Seek(cast, id, x, y));
    }

    // The flame that waits at (x, y) looks for its target among the mobs in the atom's search box round it (Vectors atomLt / atomRb) and goes if there is one. The target is the one the pick chose: if its flight would not reach it before the end of life (EndMs), the orb does not go and looks again at the next tick; it does not take a nearer mob instead.
    private static bool Seek(FlameCast cast, int id, float x, float y)
    {
        var lt = cast.Cast.Wz.Vectors["atomLt"];
        var rb = cast.Cast.Wz.Vectors["atomRb"];
        var target = cast.Tally.Pick(cast.Cast, m => m.X - x >= lt[0] && m.X - x <= rb[0] && m.Y - y >= lt[1] && m.Y - y - m.BodyH <= rb[1], x, y);
        return target != null && Launch(cast, id, x, y, target);
    }

    // The flame goes from (fromX, fromY) to the target now: everyone is told (an OrbEvent of one orb: the seed of its curve, the mob it follows, the id it came up with), and it lands BezierFlight.FlightMs after now (the
    // first tick after, like every ball). A flame that would land after the atoms of the cast have expired (WZ createDelay + expire) does not go (false): it would be gone before it hit; it keeps waiting and the pick is made again at the next tick (it is not moved to a nearer mob).
    private static bool Launch(FlameCast cast, int id, float fromX, float fromY, Mob target)
    {
        var c = cast.Cast;
        float toX = target.X, toY = target.Y - target.BodyH / 2f;
        int seed = (int)(c.Rng.NextDouble() * int.MaxValue);
        var curve = c.Wz.Curve!;
        int flightMs = BezierFlight.FlightMs(fromX, fromY, toX, toY, BezierFlight.ArmsOf(seed, curve.ArmPx), curve.SpeedPxPerSec);
        if (c.World.Tree.Clock.NowMs + flightMs > cast.EndMs) return false;
        cast.Tally.Give(target.Uid);
        c.World.Tree.Casts.Add(new CastWait
        {
            Map = c.Map,
            Attacker = c.Attacker,
            MsLeft = flightMs + MobWorld.TickMs, // it is made in a tick of the world and stepped in it: the damage lands a tick after the flame
            Due = _ => Lands(cast, target.Uid),
        });
        c.World.Events.Raise(new OrbEvent(c.Wz.SkillId, c.Map, new[] { new OrbEvent.Orb(fromX, fromY, toX, toY, seed, 0, target.Uid, id) }, c.Attacker));
        return true;
    }

    private static void Lands(FlameCast cast, int uid)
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
        int wait = Info(wz, "splitEnableDelay");
        var made = new List<OrbSpawnEvent.Spawn>();
        for (int i = 0; i < (int)wz.Value("v2", wz.MaxLevel) && cast.Made < (int)wz.Value("x", wz.MaxLevel) && w.Tree.Clock.NowMs + wait <= cast.EndMs; i++)
            made.Add(Make(cast, target.X, target.Y - target.BodyH / 2f, wait));
        if (made.Count > 0) w.Events.Raise(new OrbSpawnEvent(wz.SkillId, c.Map, made.ToArray(), c.Attacker));
    }
}

// What the flames of one cast share: the cast's numbers, how many flames were made (the cap x counts them all), the end of their life (the world clock's time after which none is alive), and the pick and the counts of the balls
// (BallTally).
internal sealed class FlameCast
{
    public CastContext Cast = null!;
    public long EndMs; // WZ createDelay + expire after the cast
    public int Made;
    public BallTally Tally = new();
}
