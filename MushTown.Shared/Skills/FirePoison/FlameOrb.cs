using MushTown.Shared;

namespace MushTown.Skills;

// FlameOrb (210.img 2101004).
// Export:
//   the Fire/Poison 2nd-job actives were added (assets/skill/wz/2101001.json Meditation and 2101004.json Flame Orb, their icons
//   and their art under assets/skill/wz/<id>/: effect, hit for Flame Orb, effect and affected for Meditation; the json has
//   AffectedFrames and Art["affected"]). An old export makes the client stop at start.
//   Flame Orb (2101004) and Explosion (2111002) got a body action script (assets/skill/wz/2101004.json and 2111002.json have Script: the steps of Character
//   00002000.img/flameOrb and explosion, like Poison Breath's). An old json has none and GameAssets.cs refuses it: run `export`.
//   The 2nd job actives (210.img): Flame Orb is a damage skill with no ball and no special: its effect (14 pictures, origins
//   walking from 172 to 583 along x) is the orb and its blast, and hit/0 is the spark on each mob.
//   Flame Orb and Explosion also keep their action as steps (Script, see ExportSpec.ActionScript()), like the other skills of that set.
// Shot:
//   Flame Orb (2101004) judges at the action's attack frame (300 ms), so it needs --flyms 400 or more to show its numbers.
[Skill(WzSkillData.FlameOrb, StatTables.FirePoisonMage, Page = 1, Slot = 6)]
public sealed class FlameOrb : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript();
}
