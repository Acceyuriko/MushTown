using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// Flame Haze (212.img 2121011), the client side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/FlameHaze.cs.
// Rules (the code below is where each one lives):
//   The ball lands as the fire bursts of FlameHazeFx on the mob it reached, not as the plain landing special (Landed, SpawnHaze).
[ClientSkill(WzSkillData.FlameHaze)]
internal sealed class FlameHazeView : MushTown.Skills.SkillView
{
    public override bool Landed(SkillEffects fx, float x, float y, int actor)
    {
        SpawnHaze(fx, x, y, actor);
        return true;
    }

    // Flame Haze's special: the fire bursts on the mob the ball reached. The ball's end (ToX, ToY) is where the server aims at the mob (WzStrike sent the ball there: Mob.Aim);
    // the mob there gives the box the bursts scatter in: its hitbox (without one now, the last hit's: MobArt.AimBounds), never having one its body over the feet. No mob there (the no-target ball flew the range and vanished): no bursts.
    // Known, rare visual risk (this ticket only notes it, no protocol change): with no target the ball flies to the range end and vanishes, but SpawnHaze still
    // looks for a mob within 150 px of that landing; if a mob outside the range/+-75 happens to sit very close to the landing it gets bursts without being hit.
    // With a target the landing is on the target (distance about 0), so it does not mis-attach.
    private static void SpawnHaze(SkillEffects fx, float x, float y, int actor)
    {
        if (MobAt(fx.Mobs, x, y) is not { } m) return;
        var (centerX, feetY, halfW, height) = m.AimBounds is { } b ? ((b.Left + b.Right) / 2, b.Bottom, (b.Right - b.Left) / 2, b.Bottom - b.Top) : (m.X, m.Y, m.BodyWidth / 2f, m.BodyHeight);
        fx.StartHaze(fx.WzSkills[WzSkillData.FlameHaze], centerX, feetY, halfW, (int)height, actor);
    }

    // The mob whose aim point (MobArt.Aim) is nearest a world point, within 150 px, or null. The bursts just need a body to fall on.
    private static MobArt? MobAt(IReadOnlyDictionary<int, MobArt> mobs, float x, float y)
    {
        MobArt? best = null;
        float bestD = 150f * 150f;
        foreach (var m in mobs.Values)
        {
            var (mx, my) = m.Aim;
            float d = (mx - x) * (mx - x) + (my - y) * (my - y);
            if (d >= bestD) continue;
            bestD = d;
            best = m;
        }
        return best;
    }
}
