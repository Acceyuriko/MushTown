using MushTown.Shared;

namespace MushTown.Skills;

// Erda Nova (400001008), the server side. The skill's main class, its export and its shot notes are in
// MushTown.Shared/Skills/FirePoison/ErdaNova.cs.
// Rules (the code below is where each one lives):
//   Bind: every mob the generic box judge hits is bound for a fixed 10 s; prop 100 means always. A bind is its own status
//   (MobStatusKind.Bind, not a stun): the mob cannot walk or touch, Burning Magic does NOT count it, and the client locks its
//   hit1 frame 0 and draws the skill's mob art at its feet. The damage, the 5 segments and the at-most-10-mobs cap are the
//   generic box judge's, so there is no OnCast and no skill id branch here.
//   未核实: the text says the bind lasts up to 100% longer by damage; WZ has no field for it, so the bind is the fixed 10 s.
[ServerSkill(WzSkillData.ErdaNova)]
internal sealed class ErdaNovaServer : SkillBehavior
{
    public override (int Prop, int Ms) Bind(WzSkillData wz) => (100, 10_000);
}
