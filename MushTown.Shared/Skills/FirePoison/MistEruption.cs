using MushTown.Shared;

namespace MushTown.Skills;

// MistEruption (212.img 2121003).
// Export:
//   Mist Eruption (2121003, skill window page IV) was added (assets/skill/wz/2121003.json, its icons and its art under
//   assets/skill/wz/2121003/: effect, hit, and effect2 saved as the blast played at each exploded mist; Script is the WZ action mistEruption).
//   An old export makes the client stop at start (no wz def for the page IV id, or no blast layer): run `export`.
//   Mist Eruption (212.img, page IV) is a poison damage skill with no ball: effect (the cast sigil) and hit/0 (the spark on each mob) are the generic art; WZ also
//   has effect2, the big explosion, saved as Art["blast"]: the client plays it at the middle of every Poison Mist the cast blows up, not on the caster (its first
//   frame is a 360 ms blank lead-in: the cast plays from frame 0 so the blank frames act as the wind-up, see GameCombat).
//   Its action mistEruption is read as a script (WzSkillData.ActionScripts); Re-run `export` after pulling this: an old export has no 2121003 json or art.
// Hyper passives (page IV; HyperPassive.cs, SkillBoost): Reinforce (2120049, damR +10: damage %), Guardbreaker (2120050, ignoreMobpdpR +20, added to the skill's own 40) and Cooldown Cutter (2120051, coolTimeR 50: the
//   cooldown 10 s becomes 5 s). They are numbers of the Build's passive block that HitPipeline (damR, ignoreMobpdpR) and SkillCost.CooldownMs (coolTimeR) add for the skill they work on: this skill has no branch for them.
// Shot:
//   Mist Eruption (2121003) first plants its own Poison Mist 400 px in front (the shot needs a mist to explode), waits
//   for the mist to start, then casts: the blast art starts at the cast on each mist's middle, its frame 0 is a 360 ms blank lead-in (the wind-up), so the
//   explosion shows from about 360 ms and is bright a few frames later; the action's attack frame is 420 ms (+ one tick), so the 10 segment numbers are up by
//   then and the mist is gone (a Gone event removes it): --flyms 700 shows the explosion at the mist (not on the character) with the 10 segment numbers.
//   The shot also pays Flame Haze (its cooldown starts, --job 210) before the cast: the blast hits the mob in the mist, so the cooldown is reset (the buff bar shows Flame Haze's timer before --flyms 100 and not after --flyms 1200).
[Skill(WzSkillData.MistEruption, StatTables.FirePoisonMage, Page = 3, Slot = 4)]
public sealed class MistEruption : SkillDef
{
    // The passive of this skill: Poison Mist's DoT percent when it is learned (WZ x at the effective level: 300, 301 under Decent Combat Orders' +1; 0 = not learned: Poison Mist uses its own dot). MistEruptionServer.DotPct reads it.
    public static readonly PassiveKey PoisonMistDot = new(WzSkillData.MistEruption, "poisonMistDot");

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz, int levelBonus) => new[] { (PoisonMistDot, (int)wz.Value("x", wz.LevelAt(levelBonus))) };

    public override ExportSpec Export { get; } = new ExportSpec().List("effect2", "blast");
}
