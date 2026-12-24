using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Ignite (210.img 2101010), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/Ignite.cs.
// Rules (the code below is where each one lives):
//   A fire hit starts a wall of fire at its first target (one roll for the whole cast, WZ: "when casting Fire magic"): a Resolved hit listener, so every WZ hit of the pipeline rolls it (a cast, a zone's first
//   hit, a Mist Eruption blast, a meteor); a DoT tick and the wall's own hits never do. A skill with NoHitTriggers (Ifrit) does not roll it, unless MobWorld.IfritTriggersIgnite is on (the tests turn it on).
//   The wall is a ground zone (WZ lt..rb round the bottom middle of the target's box, like a ball's explosion, so the wall of an arm or a flying mob stands where its
//   box is; a target with no box: round its feet, `x` seconds at max level) that puts a DoT of Ignite on every mob in its box: damage % (WZ damage), attackCount hits each time, one time every
//   subTime ms (the interval: the developer's reading of subTime, 未核实), at most mobCount mobs (the nearest). The zone refreshes the DoT every tick and the DoT lasts one interval after the last refresh, so a
//   mob that leaves the wall is hit at most once more. Each wall is its own DoT on a mob (Dot.Source = the zone's uid; the user's rule, 2026-12-04): a mob in two walls is hit by each on its own clock, the beat of the one that
//   started first and the beat of the other (Elemental Drain still counts Ignite once: MobStatuses.DotCount counts skills). The element is fire (WZ elemAttr), the numbers are the caster's at the cast (the Build). The wall is up after one tick (no body action).
//   The wall's hits are direct hits (the user's rule, 2026-12-04): each one can crit (the build's crit rate and the boost node's) and takes the node's final damage of a hit (Dot.Direct); the rest of the DoT path stays.
//   The wall's numbers are read in the cast of the hit's skill (Needs: the node is loaded when the Build has Ignite: the hit that starts it may land in the tick loop, which must not read files).
[ServerSkill(WzSkillData.Ignite)]
internal sealed class IgniteServer : SkillBehavior, IHitListener
{
    public HitStage Stage => HitStage.Resolved;

    public int Order => 10;

    public override IEnumerable<int> Needs(Build build, int castSkill)
    {
        if (build.Passive(Ignite.Prop) > 0) yield return WzSkillData.Ignite;
    }

    public void OnHit(HitContext h)
    {
        if (h.Element != AttackElement.Fire || h.Build.Passive(Ignite.Prop) <= 0 || h.Targets.Count == 0 || (h.NoHitTriggers && !h.World.IfritTriggersIgnite)) return;
        if (h.Rng.NextDouble() * 100 < h.Build.Passive(Ignite.Prop)) StartWall(h.World, h.Targets[0], h.Rng, h.Build, h.Attacker, h.CasterX, h.CasterY);
    }

    private static void StartWall(MobWorld w, Mob target, Random rng, Build build, int attacker, float casterX, float casterY)
    {
        var wz = w.Wz(WzSkillData.Ignite); // loaded in the cast
        int interval = (int)wz.Value("subTime", wz.MaxLevel);
        var dot = new Dot
        {
            Skill = wz.SkillId,
            Attacker = attacker,
            Build = build,
            Pct = (int)wz.Value("damage", wz.MaxLevel),
            Segments = (int)wz.Value("attackCount", wz.MaxLevel),
            Direct = true,
            Element = AttackElement.Fire,
            Rng = rng,
            Map = target.Map,
            CasterX = casterX,
            CasterY = casterY,
            IntervalMs = interval,
            MsLeft = interval,
        };
        // facingRight (true here) does not matter: the wall box (lt/rb) is symmetric left and right
        var (x, y) = target.AimBounds is { } box ? ((box.Left + box.Right) / 2, box.Bottom) : (target.X, w.FeetOnFloor(target));
        var live = w.StartZone(target.Map, x, y, true, rng, build, wz, AttackElement.Fire, 0, attacker, dot, (int)(wz.Value("x", wz.MaxLevel) * 1000), MobWorld.TickMs, SkillBoost.TargetCount(build, wz.SkillId, (int)wz.Value("mobCount", wz.MaxLevel))); // the Inner Ability adds a mob
        dot.Source = live.Zone.Uid; // the zone's DoT is its own: two walls on one mob beat twice, each on its own clock
    }
}
