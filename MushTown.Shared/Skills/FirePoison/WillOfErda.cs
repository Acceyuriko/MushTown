using MushTown.Shared;

namespace MushTown.Skills;

// Will of Erda (Skill/40000.img 400001009, a V skill: the common node 10000009 every job has, the V page of the skill window (page V, slot 14)).
// A V skill stands at the level of its V Matrix node (0 to 30; WzSkillData.LevelIn).
// Export:
//   Will of Erda (400001009, page V) is a buff: WZ info type 35 is not a mage buff type and WZ has no mpCon (it costs HP: hpCon), so the spec
//   says Kind(KindBuff). Its cast art is effect (11 frames); WZ has no action node, so the cast has no body pose. The spec is CastAlways().NoHit()
//   because there is no hit art. Run `export` (the full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses
//   to start. WZ notIncBuffDuration is set: Buff Mastery's buff time % does not lengthen it. 未核实: WZ time is 1 s but the String text says
//   "Immune to most abnormal status effects for 3 sec. after use."; the ticket takes the text's 3 s, so TimedBuffMs overrides WZ time to 3000 ms.
//   WZ exclCheckForce = 30 is not used; its meaning is 未核实.
//   未核实：本技能按全项目 buff 规则受 SwingDrops 限制，挥砍中按不下，与 WZ「Can be used while using other skills」有差异。
// Rules (SkillTraits.TimedBuff | StatusImmune, Fighter.TryCastTimedBuff, Fighter.StatusImmune, Fighter.TryApplyStatus):
//   A self buff. The cast pays WZ hpCon (100) HP, starts the cooldown WZ cooltime (480-5*x s: 475 at level 1, 405 at 15, 330 at 30) and runs
//   for 3000 ms; the buff bar shows its icon and time left. While it runs Fighter.StatusImmune is true, and TryApplyStatus blocks every abnormal
//   status before the Elemental Adaptation shield or the status resistance cut. No player abnormal status exists yet, so it now blocks nothing:
//   it does not block hurt damage, knockback or dodge (those are not abnormal statuses), and it will block any future Boss status that goes
//   through TryApplyStatus (未核实: some Boss statuses may still get through, per the WZ text).
// Shot:
//   --skill 400001009 --job 210 --clevel 30 --flyms <ms> casts it (the cast effect, the buff bar with 0:03 left; --flyms 1000 shows 0:02).
[Skill(WzSkillData.WillOfErda, StatTables.FirePoisonMage, Page = 4, Slot = 14)]
public sealed class WillOfErda : SkillDef
{
    public override SkillTraits Traits => SkillTraits.TimedBuff | SkillTraits.StatusImmune;

    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().NoHit().Kind(WzSkillData.KindBuff);

    // The ticket's 3 s (the WZ time field is 1 s, 未核实): notIncBuffDuration keeps the buff duration % off it anyway.
    public override float TimedBuffMs(WzSkillData wz, int level, int durationPct) => 3000f;
}
