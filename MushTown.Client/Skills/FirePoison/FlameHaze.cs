using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// Flame Haze (212.img 2121011), the client side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/FlameHaze.cs.
// Rules (the code below is where each one lives):
//   The ball lands as the fire bursts of FlameHazeFx on the mob it reached, not as the plain landing special (Landed, SpawnHaze).
public partial class MushTownGame
{
    [ClientSkill(WzSkillData.FlameHaze)]
    private sealed class FlameHazeView : MushTown.Skills.SkillView
    {
        public override bool Landed(MushTownGame game, float x, float y)
        {
            game.SpawnHaze(x, y);
            return true;
        }
    }

    // Flame Haze's special: the fire bursts on the mob the ball reached. The ball's end (ToX, ToY) is the mob body middle (WzStrike sent the ball there);
    // the mob there gives the body box the bursts scatter in. No mob there (the no-target ball flew the range and vanished): no bursts.
    // Known, rare visual risk (this ticket only notes it, no protocol change): with no target the ball flies to the range end and vanishes, but SpawnHaze still
    // looks for a mob within 150 px of that landing; if a mob outside the range/+-75 happens to sit very close to the landing it gets bursts without being hit.
    // With a target the landing is on the target (distance about 0), so it does not mis-attach.
    private void SpawnHaze(float x, float y)
    {
        if (MobAt(x, y) is not { } m) return;
        var sf = m.Data.Actions.First(a => a.Name == m.Idle).Frames[0]; // the idle (stand) frame, not the hit1 the ball caught it in
        var haze = _hazePool.TryPop(out var p) ? p : new GameObject().Add(new FlameHazeFx());
        haze.Start(_wzSkills[WzSkillData.FlameHaze], m.X, m.Y, _textures[sf.Image].Width / 2f, sf.OriginY, _rng);
        _world.AddChild(haze.Owner);
        _haze.Add(haze);
    }

    // The mob whose body middle is nearest a world point, within 150 px (Flame Haze's landing is the mob body middle: WzStrike sends the ball there), or null.
    // A rough box: the bursts just need a body to fall on.
    private MobArt? MobAt(float x, float y)
    {
        MobArt? best = null;
        float bestD = 150f * 150f;
        foreach (var m in _mobs.Values)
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
