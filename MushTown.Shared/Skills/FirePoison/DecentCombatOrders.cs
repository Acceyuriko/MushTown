using MushTown.Shared;

namespace MushTown.Skills;

// Decent Combat Orders (Skill/40000.img 400001004, a V skill: the common node 10000004 every mage has, the V page of the skill window (page V, slot 16)).
// An always-on passive while its V Matrix node has a level: WZ has no mpCon, so the exporter reads it as a passive (no cast, no MP, no cooldown, no duration; there is nothing to time).
// Export:
//   Decent Combat Orders (400001004, page V) is a plain passive: icon only. Its icon is NOT under its own skill node: WZ links it to the old Combat Orders node
//   Skill/_Canvas/000.img/skill/0008004 (the icon _outlink, followed by SavePassiveIcon). Its WZ h line names #hpCon although the node has only hpRCon 0, and it
//   still has the buff "Duration"/"Cooldown" words from when WZ wrote the skill as a buff: this skill's exporter class (MushTown.Exporter/Skills/DecentCombatOrders.cs)
//   replaces the h line with the passive text (no HP cost, no duration, no cooldown). Run `export` after pulling this: the page V id has no json otherwise and
//   GameAssets.cs refuses to start.
//   The 9 skills it pushes past level 30 are exported with their `common` array filled to MaxLevel + 2 (ExportWzSkill): 2121006 Flame Sweep, 2121003 Mist Eruption,
//   2121011 Flame Haze, 2121007 Meteor Shower, 2121005 Ifrit, 2120004 Infinity, 2120010 Arcane Aim, 2120012 Buff Mastery, 2120013 (Meteor Shower's passive).
//   2120014 Fervent Drain has no combatOrders flag: it cannot pass 30.
// Rules (WzSkillData.CombatOrders flag + WzSkillData.CombatOrdersBonus):
//   It takes a V point like any node: only while its V Matrix node (10000004) has a level > 0 does it do anything. Then WzSkillData.CombatOrdersBonusKey (=1) goes in the
//   Build, and WzSkillData.LevelIn adds it to every skill whose WZ node has combatOrders, so each of the 9 stands at level 31: the server and the client judge at 31
//   (WZ formulas at x = 31), and the skill window shows "Current Level: 31". At node level 0 there is no +1, and DCO is not on page V (JobSkills.Listed hides a V skill
//   at level 0, like any other).
//   Its asrR passive is the node's WZ common field (VMatrixData.NodePassives), and it is on only while the node has a level > 0 (a level 0 node gives no passive).
//   4th-job talents (Infinity mdR, Arcane Aim ignoreMobpdpR, Buff Mastery madX/bufftimeR/stanceProp, Meteor Shower's passive damage/prop, Flame Haze's slow x) are read
//   at their effective level too: WzSkillStats.Modifiers and SkillPassives.For take the +1, and the per-job passive cache is rebuilt when the DCO node level changes.
//   The second +1 some wikis write (level 32) is Combat Orders (1211011, a Paladin skill): not this job, not in range, not done. Fire/Poison's highest effective level is 31.
// Shot:
//   --job 210 --clevel 1 --screen skill --skilltab 3 --hover <a page IV cell> invests in every common node (so DCO has level 1) and shows an affected skill's tooltip
//   at Current Level 31; --skilltab 4 shows Decent Combat Orders itself on page V; --screen stat shows Arcane Aim's ignore-defense 21% in the panel.
[Skill(WzSkillData.DecentCombatOrders, StatTables.FirePoisonMage, Page = 4, Slot = 16)]
public sealed class DecentCombatOrders : SkillDef
{
}
