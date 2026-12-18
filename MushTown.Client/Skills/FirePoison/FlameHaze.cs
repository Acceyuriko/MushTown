using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// Flame Haze (212.img 2121011), the client side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/FlameHaze.cs.
// Rules (the code below is where each one lives):
//   The ball lands as the fire bursts of FlameHazeFx on the mob it reached, not as the plain landing special (Landed, SpawnHaze).
[ClientSkill(WzSkillData.FlameHaze)]
internal sealed class FlameHazeView : MushTown.Skills.SkillView
{
    public override bool Landed(SkillEffects fx, float x, float y)
    {
        SpawnHaze(fx, x, y);
        return true;
    }

    // Flame Haze's special: the fire bursts on the mob the ball reached. The ball's end (ToX, ToY) is the mob body middle (WzStrike sent the ball there);
    // the mob there gives the body box the bursts scatter in. No mob there (the no-target ball flew the range and vanished): no bursts.
    // Known, rare visual risk (this ticket only notes it, no protocol change): with no target the ball flies to the range end and vanishes, but SpawnHaze still
    // looks for a mob within 150 px of that landing; if a mob outside the range/+-75 happens to sit very close to the landing it gets bursts without being hit.
    // With a target the landing is on the target (distance about 0), so it does not mis-attach.
    private static void SpawnHaze(SkillEffects fx, float x, float y)
    {
        if (MobAt(fx.Mobs, x, y) is not { } m) return;
        var sf = m.Data.Actions.First(a => a.Name == m.Idle).Frames[0]; // the idle (stand) frame, not the hit1 the ball caught it in
        fx.StartHaze(fx.WzSkills[WzSkillData.FlameHaze], m.X, m.Y, fx.Textures[sf.Image].Width / 2f, sf.OriginY);
    }

    // The mob whose body middle is nearest a world point, within 150 px (Flame Haze's landing is the mob body middle: WzStrike sends the ball there), or null.
    // A rough box: the bursts just need a body to fall on.
    private static MobArt? MobAt(IReadOnlyDictionary<int, MobArt> mobs, float x, float y)
    {
        MobArt? best = null;
        float bestD = 150f * 150f;
        foreach (var m in mobs.Values)
        {
            float my = m.Y - m.Data.Actions.First(a => a.Name == m.Idle).Frames[0].OriginY / 2f; // the idle (stand) body, not the hit1 it was caught in
            float d = (m.X - x) * (m.X - x) + (my - y) * (my - y);
            if (d >= bestD) continue;
            bestD = d;
            best = m;
        }
        return best;
    }
}
