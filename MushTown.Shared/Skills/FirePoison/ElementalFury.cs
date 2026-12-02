using MushTown.Shared;

namespace MushTown.Skills;

// ElementalFury (40002.img 400021066, a V skill: "Elemental Fury", the V page of the skill window (page V, slot 2)). A V skill stands at the level of its V Matrix node.
// Export:
//   Elemental Fury (400021066, page V) was added (assets/skill/wz/400021066.json and its icons): the common numbers, the String text and the action 5thFuryOfIfrit. Its art (WZ effect, 18 frames) is NOT exported yet: the ticket
//   that makes the effect (A3) adds it. An old export makes the client stop at start (no wz def for the page V ids): run `export`.
// Rules:
//   None yet: the effect is not made (SkillTraits.NoEffectYet). It shows on the V page with its icon and text at the level of its node and can be put on a key or a quick slot; a cast shows the notice "<name> has no effect yet."
//   in the chat log and does nothing (no MP, no cooldown).
[Skill(WzSkillData.ElementalFury, StatTables.FirePoisonMage, Page = 4, Slot = 2)]
public sealed class ElementalFury : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NoEffectYet;

    public override ExportSpec Export { get; } = new ExportSpec().CastNever();
}
