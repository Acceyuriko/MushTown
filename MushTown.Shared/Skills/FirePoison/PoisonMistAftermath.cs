using MushTown.Shared;

namespace MushTown.Skills;

// PoisonMistAftermath (2120044, 212.img, hyper passive "Poison Mist - Aftermath", the 4th job page of the skill window (page IV)).
// Export:
//   Its WZ numbers (common dotTime) and its icons are the generic path (assets/skill/wz/2120044.json): it has no art. Page IV lists it; an old export makes the client stop at
//   start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Effect (HyperPassive, SkillBoost): dotTime 6: Poison Mist's DoT lasts 6 s more (6 s at max level, so 12 s), before Burning Magic's percent.
//   Its number goes in the Build as the boost of PoisonMist (SkillBoost.DotTime); the code that works on PoisonMist adds it (no id branch there). The value is WZ at max level (the hyper passive has one level); the player is level 200,
//   so the WZ reqLev (140 to 190, not exported) is always met and it is always on. The skill window shows it as a passive.
// Shot:
//   --screen skillscroll --skilltab 4 --job 210 shows it at the end of page IV; the number it changes shows with the skill it boosts (see PoisonMist.cs).
[Skill(WzSkillData.PoisonMistAftermath, StatTables.FirePoisonMage, Page = 3, Slot = 11)]
public sealed class PoisonMistAftermath : HyperPassive
{
    protected override int Target => WzSkillData.PoisonMist;

    protected override string Field => SkillBoost.DotTime;
}
