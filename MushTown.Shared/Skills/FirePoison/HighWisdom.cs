using MushTown.Shared;

namespace MushTown.Skills;

// HighWisdom (210.img 2100007).
// Export:
//   the Fire/Poison 2nd-job passives were added (assets/skill/wz/2100000, 2100006, 2100007, 2100009, 2100011 .json and their
//   icons; Agile Magic's attack speed is Common boosterActionSpeed). The skill window's page II shows them; an old export
//   makes the client stop at start (no exported wz def for the page II ids).
[Skill(WzSkillData.HighWisdom, StatTables.FirePoisonMage, Page = 1, Slot = 2)]
public sealed class HighWisdom : SkillDef { }
