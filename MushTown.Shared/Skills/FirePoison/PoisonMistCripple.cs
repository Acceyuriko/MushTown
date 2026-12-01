using MushTown.Shared;

namespace MushTown.Skills;

// PoisonMistCripple (2120045, 212.img, hyper passive "Poison Mist - Cripple", the 4th job page of the skill window (page IV)).
// Export:
//   Its WZ numbers (common dot) and its icons are the generic path (assets/skill/wz/2120045.json): it has no art. Page IV lists it; an old export makes the client stop at
//   start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Effect (HyperPassive, SkillBoost): dot 20: 20 percent points more on the DoT percent of Poison Mist (240, or 300 with Mist Eruption's passive, becomes 260 or 320; the WZ text says "Additional 20% damage", whether it is points or a multiplier is 未核实).
//   Its number goes in the Build as the boost of PoisonMist (SkillBoost.Dot); the code that works on PoisonMist adds it (no id branch there). The value is WZ at max level (the hyper passive has one level); the player is level 200,
//   so the WZ reqLev (140 to 190, not exported) is always met and it is always on. The skill window shows it as a passive.
// Shot:
//   --screen skillscroll --skilltab 4 --job 210 shows it at the end of page IV; the number it changes shows with the skill it boosts (see PoisonMist.cs).
[Skill(WzSkillData.PoisonMistCripple, StatTables.FirePoisonMage, Page = 3, Slot = 12)]
public sealed class PoisonMistCripple : HyperPassive
{
    protected override int Target => WzSkillData.PoisonMist;

    protected override string Field => SkillBoost.Dot;
}
