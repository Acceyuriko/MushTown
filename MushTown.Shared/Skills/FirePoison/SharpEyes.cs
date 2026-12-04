using MushTown.Shared;

namespace MushTown.Skills;

// Decent Sharp Eyes (Skill/40000.img 400001002, a V skill: the common node 10000002 every mage has, the V page of the skill window (page V, slot 6)). A V skill stands at the level of its V Matrix node (0 to 30;
// WzSkillData.LevelIn). The node's own WZ common passives (strX/dexX/intX/lukX = u(x/5)) are read by VMatrixData.NodePassives; this file adds only the skill body's numbers.
// Export:
//   Decent Sharp Eyes (400001002, page V) is exported as a buff (WZ has no mpCon, so the exporter would read it as a passive: the spec says Kind(KindBuff)). Its icon and its cast effect are NOT under its own
//   skill node: WZ links them to the old Sharp Eyes node Skill/_Canvas/000.img/skill/0008002 (the icon _outlink; the effect/0 _outlink). The normal cast-art path reads the skill's own canvas (which does not
//   exist), so this skill's exporter class (MushTown.Exporter/Skills/SharpEyes.cs) saves the effect by following the Base effect node's _outlink (Export.SaveSharedEffect) and drops the broken "HP Cost: #hpCon"
//   part of the WZ h line (the node has no hpCon: only hpRCon 0, so the skill costs no HP). Run `export` (full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start.
//   WZ notIncBuffDuration is set: the buff duration % of Buff Mastery does not lengthen the time.
// Rules (SkillTraits.TimedBuff, Fighter.TryCastTimedBuff, SkillDef.TimedStats):
//   A self buff (the user's rule 2026-11-18: a party skill works on the caster only): the cast costs no MP (no mpCon) and no HP, starts the cooldown WZ cooltime (180 s) and the clock WZ time (180+3*x s: 183 s
//   at level 1, 225 at 15, 270 at 30). While it runs the caster has WZ x (10) more crit rate and WZ y (8) more crit damage (FLAT points on CRIT_RATE / CRIT_DAMAGE, StatSource.Buff); the buff bar shows the icon
//   with the time left. A swing drops it (Fighter.SwingDrops, a buff). Level 0 cannot be cast and is not on the page (JobSkills.Listed).
// Shot:
//   --skill 400001002 --job 210 --clevel 30 casts it; --flyms ages the effect; the stat window (--screen stat) shows the crit rate/damage while it runs, the buff bar the time left. --flyms 0 is the moment of
//   the cast. (See the ticket's screenshot list.)
[Skill(WzSkillData.SharpEyes, StatTables.FirePoisonMage, Page = 4, Slot = 6)]
public sealed class SharpEyes : SkillDef
{
    public override SkillTraits Traits => SkillTraits.TimedBuff;

    // No cast art under its own node: the exporter class saves the shared effect (see the header).
    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Kind(WzSkillData.KindBuff);

    // WZ x crit rate and WZ y crit damage while the buff runs.
    public override IEnumerable<StatModifier> TimedStats(WzSkillData wz, int level, float elapsedMs)
    {
        yield return new(StatKey.CRIT_RATE, StatValueType.FLAT, wz.Value("x", level), StatSource.Buff, wz.Name);
        yield return new(StatKey.CRIT_DAMAGE, StatValueType.FLAT, wz.Value("y", level), StatSource.Buff, wz.Name);
    }
}
