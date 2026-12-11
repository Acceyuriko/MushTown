using MushTown.Shared;

namespace MushTown.Skills;

// FlameSweep (212.img 2121006).
// Export:
//   Flame Sweep (2121006, skill window page IV) was added (assets/skill/wz/2121006.json, its icons and its art under
//   assets/skill/wz/2121006/: effect, hit and mob (the burn icon over a mob's head), and Script (the WZ action paralyze)). An old
//   export makes the client stop at start (no wz def for the page IV id or no action script art): run `export`.
//   Flame Sweep (212.img, page IV) is a fire damage skill with no ball: effect at the caster, hit/0 the spark on each mob, and mob (8 loops) the burn icon over a
//   mob that has its DoT. Its action paralyze is read as a script. Re-run `export` after pulling this: an old export has no 2121006
//   json or art and GameAssets.cs refuses the page IV id or the missing art.
// Hyper passives (page IV; HyperPassive.cs, SkillBoost): Reinforce (2120046, damR +10: damage %, hits and ticks), Cripple (2120047, dot +20 percent points) and Extra Strike (2120048, attackCount +1: 8 hits). They are numbers
//   of the Build's passive block that HitPipeline (damR), MobWorld.MakeDot (dot) and MobWorld.WzStrike (attackCount) add for the skill they work on: this skill has no branch for them.
// Shot:
//   Flame Sweep (2121006) judges at its action's attack frame (330 ms): --flyms 500 shows its 7 segments, and from about 1500 ms the burn ticks (5 s at max level).
[Skill(WzSkillData.FlameSweep, StatTables.FirePoisonMage, Page = 3, Slot = 5)]
public sealed class FlameSweep : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript();
}
