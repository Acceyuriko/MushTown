using MushTown.Shared;

namespace MushTown.Skills;

// Explosion (211.img 2111002).
// Export:
//   the Fire/Poison 3rd-job actives were added (assets/skill/wz/2111002.json Explosion with its effect and hit art, and
//   2111011.json Elemental Adaptation, a buff: Kind buff, the cast art effect plus Art["effect0"] with its png paths under
//   assets/skill/wz/2111011/effect0/, its special is exported as Art["block"], png under
//   assets/skill/wz/2111011/block/: the block art, played once per blocked status (special0 is not used); an old json has none and GameAssets.cs refuses it: run `export`).
//   The skill window's page III lists them. An old export makes the client stop at start (no exported wz def for the page III ids;
//   the passive json of Elemental Adaptation, with no art, is refused by GameAssets.cs: run `export`).
//   Flame Orb (2101004) and Explosion (2111002) got a body action script (assets/skill/wz/2101004.json and 2111002.json have Script: the steps of Character
//   00002000.img/flameOrb and explosion, like Poison Breath's). An old json has none and GameAssets.cs refuses it: run `export`.
//   The 3rd job actives (211.img): Explosion is a damage skill with no ball and no special (the effect is the blast at the caster, hit/0 the spark on each mob).
//   Flame Orb and Explosion also keep their action as steps (Script, see ExportSpec.ActionScript()), like the other skills of that set.
// Shot:
//   Explosion (2111002) judges at its action's attack frame (390 ms): it needs --flyms 500 or more to show its numbers.
[Skill(WzSkillData.Explosion, StatTables.FirePoisonMage, Page = 2, Slot = 5)]
public sealed class Explosion : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript();
}
