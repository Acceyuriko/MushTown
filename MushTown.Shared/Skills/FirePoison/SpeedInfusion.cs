using MushTown.Shared;

namespace MushTown.Skills;

// Decent Speed Infusion (Skill/40000.img 400000006, a V skill: the common node 10000006 every mage has, the V page of the skill window (page V, slot 9)). A V skill stands at the level of its V Matrix node (0 to 30;
// WzSkillData.LevelIn). An always-on passive (WZ has no time, no cooltime, no mpCon): no cast.
// Numbers:
//   The skill body adds one attack speed stage: WZ psdWeaponBooster/actionSpeed -1 (the exporter keeps it in Common as boosterActionSpeed, the same field Agile Magic uses), so the stage is -actionSpeed = +1
//   (a FLAT point on ATTACK_SPEED, StatSource.Skill). It is added up with the mage's base stage (StatTables.AttackSpeed) and the other boosters; DelayScale clamps the stage to 1..10 where the swing time is
//   read, so no separate cap is written here. The node's own WZ common passives (strX/dexX/intX/lukX = u(x/5)) are read by VMatrixData.NodePassives, so this file does not add them again.
// Export:
//   Decent Speed Infusion (400000006, page V) is a plain passive: icon only. Run `export` (full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start.
// Shot:
//   --job 210 --clevel 30 --screen stat shows the higher attack speed (row 33) while the node has a level; the skill window page V shows its icon and tooltip ("Attack Speed +1 Level").
[Skill(WzSkillData.SpeedInfusion, StatTables.FirePoisonMage, Page = 4, Slot = 9)]
public sealed class SpeedInfusion : SkillDef
{
    public override IEnumerable<StatModifier> AlwaysOnStats(WzSkillData wz, int level)
    {
        yield return new(StatKey.ATTACK_SPEED, StatValueType.FLAT, -wz.Value("boosterActionSpeed", level), StatSource.Skill, wz.Name);
    }
}
