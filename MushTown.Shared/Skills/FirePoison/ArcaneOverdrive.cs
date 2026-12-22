using MushTown.Shared;

namespace MushTown.Skills;

// Arcane Overdrive (Skill/40000.img 400001021, a V skill: the common node 10000012 every mage has, the V page of the skill window (page V, slot 10)). A V skill stands at the level of its V Matrix node (0 to 30;
// WzSkillData.LevelIn). It has no always-on WZ common passives (VMatrixData.NodePassives gives it nothing), so this file is the whole effect.
// Export:
//   Arcane Overdrive (400001021, page V) is a buff (WZ info type 12 is not a mage buff type, so the exporter would read it as an active: the spec says Kind(KindBuff)). Its cast art is effect (the main layer, kept as
//   Art["effect"]); the WZ effect0 back layer (z -1) is NOT kept: one of its frames (frame 8) has no delay, so it is left out (the main layer carries the cast effect). Its action 5thArcanaOverride is read as a script
//   (ExportSpec.ActionScript(): alert 0, 1, 2 of 240 ms each) and played once without a lock (StartCastPose), like the other buffs with a WZ action: an old json has no Script and the client stops at its start, so run `export`. The WZ `number` node (the on-screen stage digits) is not drawn: the buff bar shows the time left and the stat window shows the final damage of the
//   stage that is up (below). Run `export` (full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start. WZ notIncBuffDuration is set.
// Rules (SkillTraits.TimedBuff, Fighter.TryCastTimedBuff, SkillDef.TimedStats):
//   A self buff (the user's rule 2026-11-18: a party skill works on the caster only). The cast pays WZ mpCon (500) MP, starts the cooldown WZ cooltime (120 s) and the clock WZ time (15+d(x/2) s: 15 s at level 1,
//   22 at 15, 30 at 30). It gives WZ x (3) stages of "magical power"; each stage adds WZ z (2+d(x/6): 2 at level 1, 4 at 15, 7 at 30) percent FINAL damage (the independent multiplier bucket: WZ says "Final Damage"),
//   and one stage drops every WZ y (10) seconds. So the final damage is stages x z: 3z at once, 2z after 10 s, z after 20 s, 0 when the clock ends. TimedStats reads the clock's elapsed ms (total - left) for the
//   stage count, so the panel and the local judge (the Build reads the same snapshot) both follow the drop; a swing drops it (Fighter.SwingDrops, a buff). Level 0 cannot be cast and is not on the page (JobSkills.Listed).
//   Net play: when a stage drops the Build's FinalDamagePct changes, and SyncArcaneBuild sees that change and resends the Build, so the peer's judged final damage drops with each stage. A solo session reads the
//   fresh Build every cast, so it follows every stage as before.
// Shot:
//   --skill 400001021 --job 210 --clevel 30 casts it; --flyms 0/5000/10000/20000 show the cast effect and the stat window's final damage at 3/3/2/1 stages (the buff bar counts the time left). (See the ticket's list.)
//   --nofx --flyms 100/340/580/800 shows the body pose: alert 0, 1, 2, then the stand again. --move covers it, --peer lets another player cast it.
[Skill(WzSkillData.ArcaneOverdrive, StatTables.FirePoisonMage, Page = 4, Slot = 10)]
public sealed class ArcaneOverdrive : SkillDef
{
    public override SkillTraits Traits => SkillTraits.TimedBuff;

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().CastAlways().NoHit().Kind(WzSkillData.KindBuff);

    // The stages left at elapsed ms (WZ x stages, one drop every WZ y seconds): x - floor(elapsed / (y*1000)), never below 0.
    public static int Stages(WzSkillData wz, int level, float elapsedMs) =>
        Math.Max(0, (int)wz.Value("x", level) - (int)(elapsedMs / (float)(wz.Value("y", level) * 1000f)));

    public override IEnumerable<StatModifier> TimedStats(WzSkillData wz, int level, float elapsedMs, CharaSlot? chara = null)
    {
        int stages = Stages(wz, level, elapsedMs);
        if (stages <= 0) yield break;
        yield return new(StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, 1.0 + stages * wz.Value("z", level) / 100.0, StatSource.Buff, wz.Name);
    }
}
