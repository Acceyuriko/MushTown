using MushTown.Shared;

namespace MushTown.Skills;

// FerventDrain (212.img 2120014).
// Export:
//   the Fire/Poison 4th-job passives were added (assets/skill/wz/2120004, 2120010, 2120012, 2120014 .json and their icons; the
//   numbers are the WZ common formulas: Infinity mdR/x/s, Arcane Aim prop/x/y/ignoreMobpdpR/time, Buff Mastery madX/bufftimeR/
//   stanceProp, Fervent Drain x). The skill window's page IV shows them; an old export makes the client stop at start (no exported
//   wz def for the page IV ids): run `export`.
//   The 4th job passives (212.img: Infinity, Arcane Aim, Buff Mastery, Fervent Drain) have no art but their icons: the generic path above
//   (formulas, text, icon and disabled icon) is all they need. Their numbers are read by WzSkillStats (the always-on final damage, DEF ignored,
//   magic attack, buff time and knockback resistance) and by the Client (Infinity's clock, Arcane Aim's stacks, Fervent Drain's per-DoT final damage).
//   Re-run `export` after pulling this: an old export has no page IV json and GameAssets.cs refuses the page IV ids.
[Skill(WzSkillData.FerventDrain, StatTables.FirePoisonMage, Page = 3, Slot = 3)]
public sealed class FerventDrain : SkillDef
{
    // The final damage percent each DoT on the mob gives (WZ x at max level); once learned it REPLACES Elemental Drain's percent per layer (the two are not added, see HitPipeline).
    public static readonly PassiveKey Pct = new(WzSkillData.FerventDrain, "pct");

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (Pct, (int)wz.Value("x", wz.MaxLevel)) };
}
