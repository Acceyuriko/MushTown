using MushTown.Shared;

namespace MushTown.Skills;

// MpEater (210.img 2100000).
// Export:
//   the Fire/Poison 2nd-job passives were added (assets/skill/wz/2100000, 2100006, 2100007, 2100009, 2100011 .json and their
//   icons; Agile Magic's attack speed is Common boosterActionSpeed). The skill window's page II shows them; an old export
//   makes the client stop at start (no exported wz def for the page II ids).
[Skill(WzSkillData.MpEater, StatTables.FirePoisonMage, Page = 1, Slot = 0)]
public sealed class MpEater : SkillDef
{
    // The chance, in percent, that a mob a magic hit reaches gives MP back (WZ prop at max level).
    public static readonly PassiveKey Prop = new(WzSkillData.MpEater, "prop");

    // The share of the mob's max MP absorbed from a normal mob (WZ x).
    public static readonly PassiveKey Pct = new(WzSkillData.MpEater, "pct");

    // The share absorbed from a boss (WZ y).
    public static readonly PassiveKey BossPct = new(WzSkillData.MpEater, "bossPct");

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (Prop, (int)wz.Value("prop", wz.MaxLevel)), (Pct, (int)wz.Value("x", wz.MaxLevel)), (BossPct, (int)wz.Value("y", wz.MaxLevel)) };
}
