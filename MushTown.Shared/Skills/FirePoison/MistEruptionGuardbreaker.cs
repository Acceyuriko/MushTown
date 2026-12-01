using MushTown.Shared;

namespace MushTown.Skills;

// MistEruptionGuardbreaker (2120050, 212.img, hyper passive "Mist Eruption - Guardbreaker", the 4th job page of the skill window (page IV)).
// Export:
//   Its WZ numbers (common ignoreMobpdpR) and its icons are the generic path (assets/skill/wz/2120050.json): it has no art. Page IV lists it; an old export makes the client stop at
//   start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Effect (HyperPassive, SkillBoost): ignoreMobpdpR 20: 20 more DEF ignored by Mist Eruption, added to its own ignoreMobpdpR (40 becomes 60; added, not multiplied: 未核实).
//   Its number goes in the Build as the boost of MistEruption (SkillBoost.IgnoreMobpdpR); the code that works on MistEruption adds it (no id branch there). The value is WZ at max level (the hyper passive has one level); the player is level 200,
//   so the WZ reqLev (140 to 190, not exported) is always met and it is always on. The skill window shows it as a passive.
// Shot:
//   --screen skillscroll --skilltab 4 --job 210 shows it at the end of page IV; the number it changes shows with the skill it boosts (see MistEruption.cs).
[Skill(WzSkillData.MistEruptionGuardbreaker, StatTables.FirePoisonMage, Page = 3, Slot = 17)]
public sealed class MistEruptionGuardbreaker : HyperPassive
{
    protected override int Target => WzSkillData.MistEruption;

    protected override string Field => SkillBoost.IgnoreMobpdpR;
}
