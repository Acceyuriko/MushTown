using MushTown.Shared;

namespace MushTown.Skills;

// Maple World Goddess's Blessing (Skill/40000.img 400001042, a V skill: the common node 10000025 every job has, the V page of the skill window (page V,
// slot 12)). A V skill stands at the level of its V Matrix node (0 to 30; WzSkillData.LevelIn). It has no always-on WZ common passives, so this file is
// the whole effect.
// Export:
//   Maple World Goddess's Blessing (400001042, page V) is a buff (WZ info has no type 10, so the spec says Kind(KindBuff)). Its 24 frames of cast art are
//   the child node effect0 (the WZ main effect is a blank 1x1 picture: the spec's Effect path points at effect0). Run `export` (full run) after pulling
//   this: the page V id has no json otherwise and GameAssets.cs refuses to start. WZ notIncBuffDuration is set: Buff Mastery's buff time % does not
//   lengthen it. Its action 5thGoddessBless is read as a script (ExportSpec.ActionScript(): alert 0, 1, 2 of 210 ms each) and played once without a lock
//   (StartCastPose): an old json has no Script and the client stops at its start, so run `export`.
// Rules (SkillTraits.TimedBuff, Fighter.TryCastTimedBuff, SkillDef.TimedStats):
//   A self buff (the user's rule 2026-11-18: a party skill works on the caster only). The cast pays WZ mpCon (500) MP, starts the cooldown WZ cooltime
//   (120 s) and the clock WZ time (60 s). While it runs it gives WZ indieDamR (5+d(x/2): 5 at level 1, 12 at 15, 20 at 30) as damage %: WZ writes
//   "Damage", not "Final Damage", so it goes in the damage bucket (StatKey.DAMAGE_PCT, added with the other damage %), not the final damage one.
//   TimedStats reads the number at the node's level (a V timed buff is NOT read by WzSkillStats.TimedBuffs, which is the old max-level path).
// Maple Warrior:
//   WZ's h says "Increases stat bonuses as Maple Warrior by #x%"; x = 100+10*x = 110..400, and WZ skillList names the 54 skills' Maple Warriors (a
//   fire/poison mage's is 2121000). "Needs Maple Warrior" only means one of those skills must be learned; this game gives every character Maple Warrior
//   as a default account passive (DefaultPassives.MapleWarrior, 15% of the pure stat), so the condition is always met. The user settled the value on
//   2026-12-05 (ticket T-20261205122804): reading (2), the buff's extra stat is 15% x (#x/100) of the pure stat, so at 30 it is 15% x 4 = 60% by
//   itself, 75% with the default 15%; at 1 it is 15% x 1.1 = 16.5%, 31.5% with the passive. Basis: the Korean "추가 증가" (additional increase) and
//   "400% 추가", plus the user's 2026-12-05 decision. TimedStats adds it as FLAT stat points on STR/DEX/INT/LUK, the same keys and unit as
//   DefaultPassives.MapleWarrior, from StatSource.Buff, so both the stat panel and the Build (main stat -> damage) carry it. The tooltip's "by #x%"
//   is therefore true at the node's level.
// Shot:
//   --skill 400001042 --job 210 --clevel 30 --flyms <ms> casts it: the cast frames play, and the stat window's stat rows and damage row / buff bar show it.
//   --nofx --flyms 100/310/520/700 shows the body pose: alert 0, 1, 2, then the stand again. --move covers it, --peer lets another player cast it.
[Skill(WzSkillData.MapleWorldGoddessBlessing, StatTables.FirePoisonMage, Page = 4, Slot = 12)]
public sealed class MapleWorldGoddessBlessing : SkillDef
{
    public override SkillTraits Traits => SkillTraits.TimedBuff;

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().CastAlways().NoHit().Kind(WzSkillData.KindBuff).Effect("effect0");

    // WZ indieDamR at the node's level, as damage % (not final damage: WZ says "Damage").
    public override IEnumerable<StatModifier> TimedStats(WzSkillData wz, int level, float elapsedMs, CharaSlot? chara = null)
    {
        yield return new(StatKey.DAMAGE_PCT, StatValueType.FLAT, wz.Value("indieDamR", level), StatSource.Buff, wz.Name);

        // The Maple Warrior part (reading (2), ticket T-20261205122804): Maple Warrior's own 15% of the pure stat, times WZ #x/100 (x = 100+10*level). At 30
        // that is 15% * 400% = 60% added by this buff, 75% with the default passive's 15%; at 1 it is 15% * 110% = 16.5% (31.5% with the passive). Same keys
        // and FLAT stat points as DefaultPassives.MapleWarrior.
        if (chara == null) yield break;
        double pct = DefaultPassives.MapleWarriorPct * (wz.Value("x", level) / 100.0);
        foreach (var (key, pure) in new[] { (StatKey.STR, chara.Str), (StatKey.DEX, chara.Dex), (StatKey.INT, chara.Int), (StatKey.LUK, chara.Luk) })
            yield return new(key, StatValueType.FLAT, Math.Floor(pure * pct / 100.0), StatSource.Buff, wz.Name);
    }
}
