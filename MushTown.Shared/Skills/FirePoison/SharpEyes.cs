using MushTown.Shared;

namespace MushTown.Skills;

// Decent Sharp Eyes (Skill/40000.img 400001002, a V skill: the common node 10000002 every mage has, the V page of the skill window (page V, slot 6)). A V skill stands at the level of its V Matrix node (0 to 30;
// WzSkillData.LevelIn). The node's own WZ common passives (strX/dexX/intX/lukX = u(x/5)) are read by VMatrixData.NodePassives; this file adds only the skill body's numbers.
// Export:
//   Decent Sharp Eyes (400001002, page V) is an always-on passive (WZ has no mpCon, so the exporter reads it as a passive). Its icon is NOT under its own skill node: WZ links it to the old Sharp Eyes node
//   Skill/_Canvas/000.img/skill/0008002 (the icon _outlink, followed by SavePassiveIcon). A passive keeps only the icon (no cast effect). Its WZ h line names #hpCon although the node has only hpRCon 0, and it
//   still has the buff "Duration"/"Cooldown" words from when WZ wrote the skill as a buff: this skill's exporter class (MushTown.Exporter/Skills/SharpEyes.cs) replaces the h line with the passive text (no HP cost,
//   no duration, no cooldown). Run `export` (full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start.
// Rules (SkillDef.AlwaysOnStats):
//   An always-on passive (the user's call 2026-12-05, C7 acceptance): no cast, no MP, no cooldown, always on while the node has a level. It gives WZ x (10) crit rate and WZ y (8) crit damage at every level (FLAT
//   points on CRIT_RATE / CRIT_DAMAGE, StatSource.Skill). Level 0 gives nothing and is not on the page (JobSkills.Listed).
// Shot:
//   --job 210 --clevel 30 --screen stat shows the crit rate/damage the node gives; the skill window page V shows its icon and tooltip ("Critical Rate: +10%, Critical Damage: +8%", no duration/cooldown). (See the ticket's list.)
[Skill(WzSkillData.SharpEyes, StatTables.FirePoisonMage, Page = 4, Slot = 6)]
public sealed class SharpEyes : SkillDef
{
    // WZ x crit rate and WZ y crit damage, always on while the node has a level.
    public override IEnumerable<StatModifier> AlwaysOnStats(WzSkillData wz, int level)
    {
        yield return new(StatKey.CRIT_RATE, StatValueType.FLAT, wz.Value("x", level), StatSource.Skill, wz.Name);
        yield return new(StatKey.CRIT_DAMAGE, StatValueType.FLAT, wz.Value("y", level), StatSource.Skill, wz.Name);
    }
}
