using MushTown.Shared;

namespace MushTown.Skills;

// ElementalWeakness (200.img 2000007, invisible in WZ). In the registry, but on no skill page.
// Shot:
//   --weak (with --skill) casts once first with a 100% Elemental Weakness chance and shows the second cast: the same
//   rolls, with the mark on the mobs (+20 damage %). A shown cast never rolls the mark itself.
[Skill(WzSkillData.ElementalWeakness, StatTables.FirePoisonMage, Hidden = true)]
public sealed class ElementalWeakness : SkillDef { }
