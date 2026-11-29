using MushTown.Shared;

namespace MushTown.Skills;

// ElementAmplification (211.img 2110001).
// Export:
//   the Fire/Poison 3rd-job passives were added (assets/skill/wz/2110000, 2110001, 2110009, 2110015, 2110016 .json and their
//   icons). The skill window's page III shows them; an old export makes the client stop at start (no exported wz def for the
//   page III ids).
//   The 3rd job passives (211.img: Burning Magic, Element Amplification, Magic Critical, Elemental Decrease, Teleport Boost) have no art but their
//   icons: the generic path above (formulas, text, icon and disabled icon) is all they need.
[Skill(WzSkillData.ElementAmplification, StatTables.FirePoisonMage, Page = 2, Slot = 1)]
public sealed class ElementAmplification : SkillDef { }
