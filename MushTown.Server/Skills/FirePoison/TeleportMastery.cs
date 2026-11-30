using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Teleport Mastery (211.img 2111007), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/TeleportMastery.cs.
// Rules (the code below is where each one lives):
//   A passive that the client casts at the Teleport landing: the server judges it like an active skill (SkillTraits.JudgedLikeActive, read by MobWorld.IsDamageSkill) with the generic box.
//   Stun (Stun): each mob it hits is stunned with WZ subProp percent (at max level), for WZ time (seconds, at max level).
[ServerSkill(WzSkillData.TeleportMastery)]
internal sealed class TeleportMasteryServer : SkillBehavior
{
    public override (int Prop, int Ms) Stun(WzSkillData wz) => ((int)wz.Value("subProp", wz.MaxLevel), (int)(wz.Value("time", wz.MaxLevel) * 1000));
}
