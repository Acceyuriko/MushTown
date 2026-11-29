using MushTown.Shared;

namespace MushTown.Skills;

// MagicArmor (200.img 2000010).
// Export: a 1st job skill (200.img): its json and icons are exported by the generic path (assets/skill/wz/<id>.json and icons; the numbers come from the WZ `common` formulas).
[Skill(WzSkillData.MagicArmor, StatTables.FirePoisonMage, Page = 0, Slot = 4)]
public sealed class MagicArmor : SkillDef { }
