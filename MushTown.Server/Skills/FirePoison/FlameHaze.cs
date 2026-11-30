using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Flame Haze (212.img 2121011), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/FlameHaze.cs.
// Rules (the code below is where each one lives):
//   A single-target skill (WZ has no lt/rb box): the generic cast throws a ball at the nearest mob ahead within its range (MobWorld.SingleTargetTargets) and the hit lands when the ball arrives.
//   Stun (Stun): the one target is stunned always (info mes = stun, the leader's call), for WZ time.
//   Slow (AfterJudge): WZ x = -20-x (max -50) is the percent the speed is cut by, for WZ time; only the mobs that live. The stun and the slow both last WZ time (30 s): while stunned Mob.Step skips Walk, so
//   the -50% walk speed is masked by the equally long stun and cannot be seen in play (a fact of the WZ numbers; the Slow mechanic itself is unit-tested by SlowStatus_SlowsTheWalk_AndRestoresOnExpiry).
//   Poison Mist (AfterJudge, T-20261119195819): one zone of Poison Mist's own numbers (WZ of 2111003 at its max level: 270% hit once when it starts, a DoT of its own, its own time and its box lt/rb round
//   (x, y)), owned by the caster, so it is a PoisonMist zone like a cast one and Mist Eruption can pick and blow it up. It forms where the ball hit (the mob's feet; a kill takes the mob out of the world, its
//   feet stay), or at the caster's feet when nothing was hit. None of Flame Haze's dot, damage or special numbers are used. It starts after one tick (the ball has landed; no body action). The DoT
//   (Mist Eruption's +%, Burning Magic's time) is the caster's. The cast numbers of the zone (Drain counts the mobs round the caster) are the caster's place, not the mist's. The wall of Ignite does not
//   make it: only this hit (fire) does, once per cast.
//   Needs: Poison Mist's node, loaded in the cast (the mist is made where the ball lands, in the tick loop).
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
        double slowPct = -wz.Value("x", wz.MaxLevel); // WZ stores it negative; the status holds the positive cut
        int slowMs = (int)(wz.Value("time", wz.MaxLevel) * 1000);
        foreach (var m in h.Targets)
            if (m.Hp > 0) m.Statuses.Add(MobStatusKind.Slow, slowPct, slowMs);
        var (x, y) = h.Targets.Count > 0 ? (h.Targets[0].X, h.Targets[0].Y) : (h.CasterX, h.CasterY);
        StartMist(h, x, y);
    }

    private static void StartMist(HitContext h, float x, float y)
    {
        var w = h.World;
        var mist = w.Wz(WzSkillData.PoisonMist); // loaded in the cast (Needs)
        var element = mist.Element();
        var cast = w.StartZone(h.Map, x, y, h.FacingRight, h.Rng, h.Build, mist, element, (int)mist.Value("damage", mist.MaxLevel), h.Attacker,
            MobWorld.MakeDot(mist, element, h.Build, h.Rng, h.Map, h.Attacker, h.CasterX, h.CasterY), (int)(mist.Value("time", mist.MaxLevel) * 1000), MobWorld.TickMs, 0).Cast;
        cast.CasterX = h.CasterX;
        cast.CasterY = h.CasterY;
    }
}
