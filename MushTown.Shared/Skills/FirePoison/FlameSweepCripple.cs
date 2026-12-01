using MushTown.Shared;

namespace MushTown.Skills;

// FlameSweepCripple (2120047, 212.img, hyper passive "Flame Sweep - Cripple", the 4th job page of the skill window (page IV)).
// Export:
//   Its WZ numbers (common dot) and its icons are the generic path (assets/skill/wz/2120047.json): it has no art. Page IV lists it; an old export makes the client stop at
//   start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Effect (HyperPassive, SkillBoost): dot 20: 20 percent points more on Flame Sweep's DoT percent (240 becomes 260; points or multiplier 未核实, as Poison Mist - Cripple).
//   Its number goes in the Build as the boost of FlameSweep (SkillBoost.Dot); the code that works on FlameSweep adds it (no id branch there). The value is WZ at max level (the hyper passive has one level); the player is level 200,
//   so the WZ reqLev (140 to 190, not exported) is always met and it is always on. The skill window shows it as a passive.
// Shot:
//   --screen skillscroll --skilltab 4 --job 210 shows it at the end of page IV; the number it changes shows with the skill it boosts (see FlameSweep.cs).
[Skill(WzSkillData.FlameSweepCripple, StatTables.FirePoisonMage, Page = 3, Slot = 14)]
public sealed class FlameSweepCripple : HyperPassive
{
    protected override int Target => WzSkillData.FlameSweep;

    protected override string Field => SkillBoost.Dot;
}
