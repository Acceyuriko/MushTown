using MushTown.Shared;

namespace MushTown.Skills;

// ElementalWeakness (200.img 2000007, invisible in WZ). In the registry, but on no skill page.
// Shot:
//   --weak (with --skill) casts once first with a 100% Elemental Weakness chance and shows the second cast: the same
//   rolls, with the mark on the mobs (+20 damage %). A shown cast never rolls the mark itself.
[Skill(WzSkillData.ElementalWeakness, StatTables.FirePoisonMage, Hidden = true)]
public sealed class ElementalWeakness : SkillDef
{
    // The chance, in percent, that one of our hits marks the mob (WZ prop at max level; 0 = not learned). The mark's own numbers (x, time) are read by the server from the same node.
    public static readonly PassiveKey Prop = new(WzSkillData.ElementalWeakness, "prop");

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (Prop, (int)wz.Value("prop", wz.MaxLevel)) };
}
