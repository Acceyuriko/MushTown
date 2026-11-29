using MushTown.Shared;

namespace MushTown.Skills;

// MagicGuard (200.img 2000002).
// Export: a 1st job skill (200.img): its json and icons are exported by the generic path (assets/skill/wz/<id>.json and icons; the numbers come from the WZ `common` formulas).
[Skill(WzSkillData.MagicGuard, StatTables.FirePoisonMage, Page = 0, Slot = 3)]
public sealed class MagicGuard : SkillDef { }
