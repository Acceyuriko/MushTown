using MushTown.Shared;

namespace MushTown.Skills;

// Erda Shower (Skill/40000.img 400001036, common node 10000022, the V page of the skill window (page V, slot 15)).
// A V skill stands at the level of its V Matrix node (0 to 30; WzSkillData.LevelIn).
// Export:
//   The Fire/Poison numbers are common/attackInfo/212 (damage 507+16*x, attackCount 6): the exporter copies the 212 row into Common for
//   the game's one Fire/Poison Arch Mage job. common gives mobCount 15, cooltime 40 and x 2. WZ has no mpCon (the cast costs HP: hpCon 100),
//   so the spec says Kind(KindActive). The action 5thErdaShower is read as a script by ExportSpec.ActionScript().
//   Run `export` (the full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start.
//   The common time and y are the Erda Fountain part (C11); this file does not make the fountain. WZ notCooltimeReset is not recorded;
//   its meaning is 未核实.
// Rules (MushTown.Server/Skills/FirePoison/ErdaShower.cs):
//   The cast pays WZ hpCon (100) HP, starts the cooldown WZ cooltime (40 s) and hits the lt(-360,-470) rb(360,160) box for WZ damage
//   507+16*x (523/747/987%), 6 segments, at most 15 mobs: those are the generic box judge (no OnCast, no id branch). Every mob the cast
//   hits cuts the cooldown by WZ x = 2 s; the server raises a CooldownCutEvent for the caster.
// Shot:
//   --skill 400001036 --job 210 --clevel 30 --map 450001010 --flyms <ms> casts it (the cast effect and the damage; the ticket's commands).
[Skill(WzSkillData.ErdaShower, StatTables.FirePoisonMage, Page = 4, Slot = 15)]
public sealed class ErdaShower : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().Kind(WzSkillData.KindActive);

    // The Down key summons Erda Fountain (400001064): it has no key of its own, so its frames must load with this skill.
    public override IReadOnlyList<int> ArtDependencies => new[] { WzSkillData.ErdaFountain };
}
