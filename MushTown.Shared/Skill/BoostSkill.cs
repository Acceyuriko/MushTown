namespace MushTown.Shared;

// The base of a boost skill (Skill/40000.img 400004177 to 400004190, vSkill 2: the skills of a V Matrix boost node). A boost skill has the level of its node (VMatrixData.BoostLevel, 0 to 60) and changes nothing by itself:
// at its level it gives the 2nd to 4th job skills its WZ psdSkill names these numbers (NodeNumbers), which the Build carries to the server under SkillBoost.Node(skill, field). The code that works on a boosted skill
// reads them by the skill's id (HitPipeline, MobWorld, MistEruption, CreepingToxin) and never asks which boost skill exists, so the boosted skills have no id branch.
//   damR_5th = 5*x, 4*x, 3*x or 2*x (WZ): the final damage %, the number grows with every level of the node (WZ text: "<skill> Final Damage: +N%").
//   targetPlus_5th, cr and ignoreMobpdpR are the three rows of the WZ text, not a curve: "Lv. 20 - Max Targets: +1" (or "Critical Rate: +5%") and "Lv. 40 - Ignore Defense: +20%". WZ writes them as log20(x), log20(x)*5 and log40(x)*20, which are exactly
//   1, 5 and 20 at level 20 or 40 (the developer's reading, 未核实: a step, because the text says Lv. 20 and Lv. 40; read as a curve they would give a little at every level, 22.5 DEF at 60). So from its level on, a field has the WZ value
//   of that level, and below it nothing. WZ bdR (log70(x)*20) is not read: no text mentions it, and read as steps like the others it has its first step at level 70, so it is 0 up to level 60 (the 19.27 at level 60 in the exported json is the value of the curve).
public abstract class BoostSkill : SkillDef
{
    // The levels where a field starts (WZ text rows), in the order of the text.
    private static readonly (string Field, int Level)[] Steps = { (SkillBoost.TargetPlus, 20), (SkillBoost.Cr, 20), (SkillBoost.IgnoreMobpdpR, 40) };

    // False: the final damage does not reach the ticks of the DoT of the boosted skill (Flame Haze: WZ "Final Damage (Excluding Damage Over Time)"); every other boost says nothing and has it.
    protected virtual bool DotToo => true;

    // The numbers of this boost skill at the level of its node, for every skill of its psdSkill that the game has (WZ also names 6th job skills that are in no registry: their numbers would only fill the Build,
    // which is held to NetReader.MaxFrame, Net.WriteBuild). Level 0 gives none.
    public IEnumerable<(PassiveKey Key, int Value)> NodeNumbers(WzSkillData wz, int level)
    {
        if (level == 0) yield break;
        foreach (int skill in wz.PsdSkills.Where(id => SkillRegistry.Default.Find(id) != null))
        {
            int damR = (int)wz.Value("damR_5th", level);
            yield return (SkillBoost.Node(skill, SkillBoost.DamRFinal), damR);
            if (DotToo) yield return (SkillBoost.Node(skill, SkillBoost.DamRFinalDot), damR);
            foreach (var (field, from) in Steps)
                if (level >= from && wz.Common.TryGetValue(field, out var values))
                    yield return (SkillBoost.Node(skill, field), (int)Math.Round(values[from - 1]));
        }
    }
}
