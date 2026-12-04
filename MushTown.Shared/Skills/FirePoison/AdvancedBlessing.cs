using MushTown.Shared;

namespace MushTown.Skills;

// Decent Advanced Blessing (Skill/40000.img 400000005, a V skill: the common node 10000005 every mage has, the V page of the skill window (page V, slot 8)). A V skill stands at the level of its V Matrix node (0 to 30;
// WzSkillData.LevelIn). An always-on passive (WZ has no time, no cooltime, no mpCon): no cast.
// Numbers (the user's decision 2026-12-04, C7 "Architecture decision" line, option A):
//   The WZ common fields of this node ARE its whole effect (padX 20 attack, madX 20 magic attack, pddX 425 defense, mhpX/mmpX 475 max HP/MP, plus the all-stats strX/dexX/intX/lukX = u(x/5)). They are read once,
//   by VMatrixData.NodePassives, under the "V Matrix" stat source. This skill body adds NO stat of its own (a second read here would count every number twice). The class exists only so the skill is on page V and
//   its tooltip (SkillText.EffectAt at the node's level) shows the numbers while the node has a level; a value test of Advanced Blessing is the node-passive test (VMatrixData.NodePassives).
// Export:
//   Decent Advanced Blessing (400000005, page V) is a plain passive: icon only (its art at assets/skill/wz/400000005/icon.png). Run `export` (full run) after pulling this: the page V id has no json otherwise and
//   GameAssets.cs refuses to start.
// Shot:
//   --job 210 --clevel 30 --screen stat shows its attack/magic attack/defense/HP/MP under the "V Matrix" hover of the stat window; the skill window page V (--screen skillscroll --skilltab 5) shows its icon and tooltip.
[Skill(WzSkillData.AdvancedBlessing, StatTables.FirePoisonMage, Page = 4, Slot = 8)]
public sealed class AdvancedBlessing : SkillDef { }
