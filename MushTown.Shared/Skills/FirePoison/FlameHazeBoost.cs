using MushTown.Shared;

namespace MushTown.Skills;

// FlameHazeBoost (400004184, 40000.img, vSkill 2: a boost skill of the V Matrix node 20020001 "Flame Haze/Mist Eruption Boost"; no page of its own).
// Export:
//   Its WZ numbers (common damR_5th = 2*x, cr, ignoreMobpdpR, bdR), its psdSkill (the skills it adds to), its icons and its text (the coloured rows of the desc are WzSkillData.Milestones) are the generic path
//   (assets/skill/wz/400004184.json): it has no art. It is hidden in the registry; the skill window lists it at the end of page V when its node has a level (JobSkills.Listed). An old export makes the client stop at start (no json for a registry skill): run `export`.
// Effect (BoostSkill): at the level of its node (0 to 60) Flame Haze takes 2% final damage for each level (not on the ticks of its DoT: the WZ text says "Excluding Damage Over Time"); from level 20 Critical Rate +5%, from level 40 +20% DEF ignored (the WZ text rows;
//   read as steps: 未核实, see BoostSkill.cs). The Build carries only the level of the node (as a V skill's level does, WzSkillData.LevelKey); BoostSkill.Expand makes the numbers (SkillBoost.Node) for every skill of its psdSkill that the game has, where a cast is judged;
//   the code that works on Flame Haze reads them by its id (no id branch there). Its DEF ignored is its own factor beside every other source (DamageChain.CombineIedPct).
// Shot:
//   --screen skillscroll --skilltab 5 --job 210 --blevel 60 shows page V (the tab V is 5) with every boost skill at level 60; --hover x,y on a cell shows the tip (400,408 is Flame Sweep Boost); --screen vmatrix --blevel 60 --hover 800,318 shows the tip of the Explosion/Teleport Mastery/Poison Mist node.
[Skill(WzSkillData.FlameHazeBoost, StatTables.FirePoisonMage, Hidden = true)]
public sealed class FlameHazeBoost : BoostSkill
{
    protected override bool DotToo => false;
}
