using MushTown.Shared;

namespace MushTown.Skills;

// Erda Nova (Skill/40000.img 400001008, a V skill: the common node 10000008 every job has, the V page of the skill window (page V, slot 13)).
// A V skill stands at the level of its V Matrix node (0 to 30; WzSkillData.LevelIn).
// Export:
//   Erda Nova (400001008, page V) is a damage skill: the default spec keeps its cast effect (effect) and hit spark (hit/0), and the exporter
//   reads its action 5thEldaNova into Script because 400001008 is in WzSkillData.ActionScripts (the action already exists in
//   Character/00002000.img, 3 frames). WZ has no mpCon (the cast costs HP: hpCon), so the exporter would read it as a passive: the spec says
//   Kind(KindActive). Run `export` (the full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start.
//   The hit node has 5 groups (0..4) and randomHit=1; the exporter keeps only hit/0 (the generic rule), so which group each
//   hit draws is 未核实. The mob node (the bind icon over a mob's head) is a loop of 4 groups, not a flat node: it is not kept (NoMob) and no
//   icon is drawn. WZ info2/ignoreImmune and info2/ignoreCounter are only recorded in this note: this game's mobs have neither attack immunity
//   nor attack reflection, so they have no effect (未核实).
// Rules (MushTown.Server/Skills/FirePoison/ErdaNova.cs):
//   The cast pays WZ hpCon (100) HP, starts the cooldown WZ cooltime (220-4*x s: 216 at level 1, 160 at 15, 100 at 30) and hits the lt(-350,-450)
//   rb(350,50) box for WZ damage 150+6*x (156/240/330%), 5 segments, at most 10 mobs: those are the generic box judge (no OnCast, no id branch).
//   Every mob the hits reach is stunned for WZ time 10 s (the server file's Stun returns prop 100 and 10000 ms); a later segment refreshes it.
//   The text "Bind Duration increases by up to 100% based on damage inflicted" has no WZ field: not implemented, the bind is fixed 10 s (未核实).
// Shot:
//   --skill 400001008 --job 210 --clevel 30 --flyms <ms> casts it (the cast effect, the box and the stunned mobs; see the ticket's commands).
[Skill(WzSkillData.ErdaNova, StatTables.FirePoisonMage, Page = 4, Slot = 13)]
public sealed class ErdaNova : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().NoMob().Kind(WzSkillData.KindActive);
}
