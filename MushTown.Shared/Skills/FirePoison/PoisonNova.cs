using MushTown.Shared;

namespace MushTown.Skills;

// PoisonNova (40002.img 400021028, a V skill: "Poison Nova", the V page of the skill window (page V, slot 1)). A V skill stands at the level of its V Matrix node.
// Export:
//   Poison Nova (400021028, page V) was added (assets/skill/wz/400021028.json and its icons): the common numbers, the String text, the action 5thPoisonNova, and its child 400021029 (the explosion: its common numbers, Children).
//   Its art (WZ effect 18 frames, hit, mob, shootobj) is NOT exported yet: the ticket that makes the effect (A2) adds it. An old export makes the client stop at start (no wz def for the page V ids): run `export`.
// Rules:
//   None yet: the effect is not made (SkillTraits.NoEffectYet). It shows on the V page with its icon and text at the level of its node and can be put on a key or a quick slot; a cast shows the notice "<name> has no effect yet."
//   in the chat log and does nothing (no MP, no cooldown). The numbers of the child 400021029 are read at the level of this skill's node (the child has no key in the Build: WzSkillData.LevelIn of the parent).
//   Trap for A2: a child of a V skill (400021029) is not in the Build and its VSkill is False, so child.Value(field, build) silently reads it at its max level. A child must read child.Value(field, parent.LevelIn(build)).
[Skill(WzSkillData.PoisonNova, StatTables.FirePoisonMage, Page = 4, Slot = 1)]
public sealed class PoisonNova : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NoEffectYet;

    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Child(400021029);
}
