using MushTown.Shared;

namespace MushTown.Skills;

// PoisonChain (40002.img 400021101, a V skill: "Poison Chain", the V page of the skill window (page V, slot 3)). A V skill stands at the level of its V Matrix node.
// Export:
//   Poison Chain (400021101, page V) was added (assets/skill/wz/400021101.json and its icons): the common numbers, the String text, the action 5thPoisonChain, and its children 400021102 and 400021103 (their common numbers,
//   Children). Its art (WZ effect, effect0, effectFlash, hit; the children's mob, effect, SecondAtom) is NOT exported yet: the ticket that makes the effect (A4) adds it. An old export makes the client stop at start (no wz def for
//   the page V ids): run `export`.
// Rules:
//   None yet: the effect is not made (SkillTraits.NoEffectYet). It shows on the V page with its icon and text at the level of its node and can be put on a key or a quick slot; a cast shows the notice "<name> has no effect yet."
//   in the chat log and does nothing (no MP, no cooldown). The numbers of the children are read at the level of this skill's node (they have no key in the Build: WzSkillData.LevelIn of the parent).
//   Trap for A4: a child of a V skill (400021102, 400021103) is not in the Build and its VSkill is False, so child.Value(field, build) silently reads it at its max level. A child must read child.Value(field, parent.LevelIn(build)).
[Skill(WzSkillData.PoisonChain, StatTables.FirePoisonMage, Page = 4, Slot = 3)]
public sealed class PoisonChain : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NoEffectYet;

    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Child(400021102).Child(400021103);
}
