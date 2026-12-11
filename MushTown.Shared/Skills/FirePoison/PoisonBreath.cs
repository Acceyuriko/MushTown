using MushTown.Shared;

namespace MushTown.Skills;

// PoisonBreath (210.img 2101005).
// Export:
//   Poison Breath was added (assets/skill/wz/2101005.json, its icons and its art under assets/skill/wz/2101005/: effect and hit; the
//   json has the dot, dotInterval and dotTime formulas in Common). The skill window's page II lists it; an old export makes the
//   client stop at start (no exported wz def for the page II ids).
//   Poison Breath got its body action script (assets/skill/wz/2101005.json has Script: the steps of Character 00002000.img/
//   poisonBreath, an action name, a frame and a time each). An old json has no Script and GameAssets.cs refuses it: run `export`.
//   Poison Breath (210.img) is a damage skill with no ball and no special: its effect is the breath at the caster, hit/0 the poison on each mob; its
//   Common also keeps dot, dotInterval and dotTime (the damage-over-time numbers), and there is no ball, so its box is centred on the target mob.
// Shot:
//   A DoT skill (Poison Breath 2101005) puts its real DoT on the mobs it hits (MobWorld.WzHits): with --flyms <ms> the world runs and each
//   tick (every dotInterval) shows its number on the mob's head; the numbers stop after dotTime (10 s at max level).
[Skill(WzSkillData.PoisonBreath, StatTables.FirePoisonMage, Page = 1, Slot = 7)]
public sealed class PoisonBreath : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript();
}
