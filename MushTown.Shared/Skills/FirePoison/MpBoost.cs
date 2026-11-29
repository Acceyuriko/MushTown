using MushTown.Shared;

namespace MushTown.Skills;

// MpBoost (200.img 2000006).
// Export:
//   the Fire/Poison 1st-job skills changed (new assets/skill/wz/<id>.json and icons; the numbers come from the WZ
//   `common` formulas). The MP Boost weapon crit change is part of this: 2000006.json got WeaponBonus.
[Skill(WzSkillData.MpBoost, StatTables.FirePoisonMage, Page = 0, Slot = 5)]
public sealed class MpBoost : SkillDef { }
