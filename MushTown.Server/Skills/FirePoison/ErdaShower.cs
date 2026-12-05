using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Erda Shower (400001036), the server side. The skill's main class, its export and its shot notes are in
// MushTown.Shared/Skills/FirePoison/ErdaShower.cs.
// Rules (the code below is where each one lives):
//   The damage, the 6 segments and the at-most-15-mobs cap are the generic box judge's, so there is no OnCast and no skill id branch here.
//   After the judge, every mob the cast hit cuts the caster's cooldown by WZ x (2 s): the server tells only the caster (CooldownCutEvent).
//   The WZ time/y fields belong to the Erda Fountain part (C11), not this file.
[ServerSkill(WzSkillData.ErdaShower)]
internal sealed class ErdaShowerServer : SkillBehavior
{
    public override void AfterJudge(HitContext h)
    {
        int mobs = h.Targets.Count;
        if (mobs == 0) return;
        int cutMs = mobs * (int)h.Wz.Value("x", h.Build) * 1000;
        h.World.Events.Raise(new CooldownCutEvent(h.Wz.SkillId, cutMs, h.Attacker));
    }
}
