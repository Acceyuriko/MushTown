using MushTown.Shared;

namespace MushTown.Skills;

// MistEruptionCooldownCutter (2120051, 212.img, hyper passive "Mist Eruption - Cooldown Cutter", the 4th job page of the skill window (page IV)).
// Export:
//   Its WZ numbers (common coolTimeR) and its icons are the generic path (assets/skill/wz/2120051.json): it has no art. Page IV lists it; an old export makes the client stop at
//   start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Effect (HyperPassive, SkillBoost): coolTimeR 50: Mist Eruption's cooldown is 50% shorter (10 s becomes 5 s).
//   Its number goes in the Build as the boost of MistEruption (SkillBoost.CoolTimeR); the code that works on MistEruption adds it (no id branch there). The value is WZ at max level (the hyper passive has one level); the player is level 200,
//   so the WZ reqLev (140 to 190, not exported) is always met and it is always on. The skill window shows it as a passive.
// Shot:
//   --screen skillscroll --skilltab 4 --job 210 shows it at the end of page IV; the number it changes shows with the skill it boosts (see MistEruption.cs).
[Skill(WzSkillData.MistEruptionCooldownCutter, StatTables.FirePoisonMage, Page = 3, Slot = 18)]
public sealed class MistEruptionCooldownCutter : HyperPassive
{
    protected override int Target => WzSkillData.MistEruption;

    protected override string Field => SkillBoost.CoolTimeR;
}
