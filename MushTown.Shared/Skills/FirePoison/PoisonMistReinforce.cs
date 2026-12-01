using MushTown.Shared;

namespace MushTown.Skills;

// PoisonMistReinforce (2120043, 212.img, hyper passive "Poison Mist - Reinforce", the 4th job page of the skill window (page IV)).
// Export:
//   Its WZ numbers (common damR) and its icons are the generic path (assets/skill/wz/2120043.json): it has no art. Page IV lists it; an old export makes the client stop at
//   start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Effect (HyperPassive, SkillBoost): damR 20: +20% damage on Poison Mist's cast hit and on every tick of its DoT, in the damage bucket (the WZ text says Damage, not Final Damage).
//   Its number goes in the Build as the boost of PoisonMist (SkillBoost.DamR); the code that works on PoisonMist adds it (no id branch there). The value is WZ at max level (the hyper passive has one level); the player is level 200,
//   so the WZ reqLev (140 to 190, not exported) is always met and it is always on. The skill window shows it as a passive.
// Shot:
//   --screen skillscroll --skilltab 4 --job 210 shows it at the end of page IV; the number it changes shows with the skill it boosts (see PoisonMist.cs).
[Skill(WzSkillData.PoisonMistReinforce, StatTables.FirePoisonMage, Page = 3, Slot = 10)]
public sealed class PoisonMistReinforce : HyperPassive
{
    protected override int Target => WzSkillData.PoisonMist;

    protected override string Field => SkillBoost.DamR;
}
