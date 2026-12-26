using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Flame Haze (212.img 2121011), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/FlameHaze.cs.
// Rules (the code below is where each one lives):
//   A single-target skill (WZ has no lt/rb box): the generic cast throws a ball at the nearest mob ahead within its range (MobWorld.SingleTargetTargets) and the hit lands when the ball arrives.
//   Stun (Stun): the one target is stunned always (info mes = stun, the leader's call), for WZ time.
//   Slow (AfterJudge): WZ x = -20-x (max -50, -51 at the effective level 31 under Decent Combat Orders) is the percent the speed is cut by, for WZ time; only the mobs that live. The stun and the slow both last WZ time (30 s): while stunned Mob.Step skips Walk, so
//   the -50% walk speed is masked by the equally long stun and cannot be seen in play (a fact of the WZ numbers; the Slow mechanic itself is unit-tested by SlowStatus_SlowsTheWalk_AndRestoresOnExpiry).
//   Poison Mist (OnCast, T-20261201181801): one zone of Poison Mist's own numbers (WZ of 2111003 at its max level: 270% hit once when it starts, a DoT of its own, its own time and its box lt/rb round
//   (x, y)), owned by the caster, so it is a PoisonMist zone like a cast one and Mist Eruption can pick and blow it up. The user's rule (2026-12-01): Mist Eruption cast right when Flame Haze's action ends
//   must blow it up. Mist Eruption picks only started mists (WaitMs 0). Who was latest: the mist used to form after the ball landed (attack frame 540 ms + the ball's flight, 275 ms at 200 px, up to ~750 ms at
//   the 450 range, + one tick for the hit + one tick of wait = ~1015 ms and later), the action (WZ flameHaze: 90+90+90+270+120) ends at 660 ms. So the mist now forms AT THE CAST, where the ball is thrown
//   to (the nearest mob's feet, locked at the cast like the ball; the caster's feet when no mob is ahead) and starts at Flame Haze's attack frame (540 ms, no extra tick: the server ticks every 100 ms and a cast arrives between two ticks, so the wait ends at the 6th tick, 600 ms at the latest), before the
//   action ends (660 ms). The client plays the action shorter at a faster attack speed (660 ms x StatTables.DelayScale: 412 ms at stage 10), so the wait is never longer than that time less one tick (MistWaitMs; the stage rides the Build). Poison Mist's own cast keeps its attack frame + one tick. It does not wait for the ball and does not need a hit. None of Flame Haze's dot, damage or special numbers are used. The DoT (Mist Eruption's +%, Burning Magic's time) is the caster's.
//   The cast numbers of the zone (Drain counts the mobs round the caster) are the caster's place, not the mist's. The wall of Ignite does not make it. The ball and its judge still wait the unscaled attack frame,
//   like every attack-frame wait here.
//   Needs: Poison Mist's node, loaded in the cast (the mist is made in the cast, OnCast).
[ServerSkill(WzSkillData.FlameHaze)]
internal sealed class FlameHazeServer : SkillBehavior
{
    public override IEnumerable<int> Needs(Build build, int castSkill)
    {
        if (castSkill == WzSkillData.FlameHaze) yield return WzSkillData.PoisonMist;
    }

    public override (int Prop, int Ms) Stun(WzSkillData wz) => (100, (int)(wz.Value("time", wz.MaxLevel) * 1000));

    public override void AfterJudge(HitContext h)
    {
        var wz = h.Wz;
        double slowPct = -wz.Value("x", wz.LevelIn(h.Build)); // WZ stores it negative; the status holds the positive cut
        int slowMs = (int)(wz.Value("time", wz.MaxLevel) * 1000);
        foreach (var m in h.Targets)
            if (m.Hp > 0) m.Statuses.Add(MobStatusKind.Slow, slowPct, slowMs);
    }

    public override bool OnCast(CastContext c)
    {
        var w = c.World;
        var target = w.SingleTargetTargets(c.Map, c.X, c.Y, c.FacingRight, c.Wz).FirstOrDefault();
        var (x, y) = target == null ? (c.X, c.Y)
            : target.AimBounds is { } box ? ((box.Left + box.Right) / 2, box.Bottom)
            : (target.X, w.FeetOnFloor(target));
        var mist = w.Wz(WzSkillData.PoisonMist); // loaded in the cast (Needs)
        var element = mist.Element();
        var cast = w.StartZone(c.Map, x, y, c.FacingRight, c.Rng, c.Build, mist, element, (int)mist.Value("damage", mist.MaxLevel), c.Attacker,
            MobWorld.MakeDot(mist, element, c.Build, c.Rng, c.Map, c.Attacker, c.X, c.Y), (int)(mist.Value("time", mist.MaxLevel) * 1000), MistWaitMs(c), 0).Cast;
        cast.CasterX = c.X;
        cast.CasterY = c.Y;
        return false; // the generic cast goes on: the ball and its judge
    }

    // The attack frame, but no later than one server tick before the caster's action ends: the client plays the action shorter the faster the attack speed is (StatTables.DelayScale), and the zone starts on the first tick after the wait.
    private static int MistWaitMs(CastContext c) =>
        Math.Min(c.Wz.AttackDelayMs, (int)(c.Wz.Script.Sum(s => s.DelayMs) * StatTables.DelayScale(c.Build.Passive(StatTables.AttackSpeedKey))) - MobWorld.TickMs);
}
