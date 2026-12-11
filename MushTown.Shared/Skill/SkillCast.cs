namespace MushTown.Shared;

// The Inner Ability's Cooldown Skip (StatKey.COOLDOWN_SKIP_PCT) for one cast: the chance in percent that the cast starts no cooldown, and the dice
// that roll it, and the Cooldown Reduction seconds (StatKey.CDR_SECONDS) every cooldown the cast starts is cut by (SkillCost.CutMs). default = no chance, no dice and no cut
// (a caller that has none of them passes nothing).
public readonly record struct CooldownSkip(int Pct, Random? Rng, int CutSec = 0);

// Live skill casting: the MP and cooldown a cast pays. Authority unchanged: net mode still sends the
// cast to the server, which judges with its own random; local mode runs its own world.
public sealed class SkillCost : Component
{
    // A WZ skill at the level lv (0 = not learned): mpCon of the level, and the cooltime
    // when the skill has one (Teleport's 480 ms: the user decided). A buff pays its MP only. A skill with no mpCon costs no MP; one with hpCon (Ethereal Form) pays that HP and is refused when the HP is not above it (the cast cannot kill the caster; 未核实).
    // mpCostPct (Element Amplification, percent points) raises the MP of a damage skill only (a buff, Teleport and Mana Wave cost what
    // they cost); the raised cost is rounded down (unverified). passives (the character's passive numbers) carry the cooldown cut of a hyper passive (CooldownMs).
    // cooldownId (0: the skill's own id) is the clock this cast starts and checks: Erda Fountain shares Erda Shower's.
    public bool Pay(CharaSlot? chara, WzSkillData skill, int lv, IDictionary<int, float> cooldowns, int mpCostPct = 0, PassiveValues passives = default, int cooldownId = 0, CooldownSkip skip = default)
    {
        if (chara == null || lv <= 0) return false;
        int cdId = cooldownId != 0 ? cooldownId : skill.SkillId;
        cooldowns.TryGetValue(cdId, out float left);
        int mp = skill.Common.ContainsKey("mpCon") ? (int)skill.Value("mpCon", lv) : 0;
        int hp = skill.Common.ContainsKey("hpCon") ? (int)skill.Value("hpCon", lv) : 0;
        if (skill.Common.ContainsKey("damage")) mp = mp * (100 + mpCostPct) / 100;
        if (chara.Mp < mp || hp > 0 && chara.Hp <= hp || left > 0) return false;
        chara.Mp -= mp;
        chara.Hp -= hp;
        if (skill.Kind != WzSkillData.KindBuff || skill.Traits.HasFlag(SkillTraits.TimedBuff)) cooldowns[cdId] = Cooldown(skill, CooldownMs(skill, lv, passives), skip); // a shield (Elemental Adaptation) starts its cooldown when its layers run out (Fighter.TryBlockStatus); a timed buff (Epic Adventure) at its cast
        return true;
    }

    // The cooldown a cast really starts: ms, or 0 when the character's Cooldown Skip chance rolls (the Inner Ability word, wiki: "% chance to skip cooldowns"). The one
    // place that says it: Pay, Fighter.Toggle and Fighter.TryBlockStatus all start their cooldown through it. No dice are rolled for a cast with no cooldown, for no chance, or
    // for a skill that is not skipped: a V skill (5th job; WZ vSkill) and a hyper skill (SkillTraits.NoCooldownSkip). Passives never start a cooldown, and the project has no ring.
    // 未核实: which skills are excluded comes from one fan guide (ayumilove, 2021); there is no cap on the chance (the Inner Ability gives at most 20).
    // The Cooldown Reduction seconds cut the cooldown first (CutMs; the percent cut of a hyper passive is already in ms: percent first, then seconds), then the Skip is rolled.
    public static float Cooldown(WzSkillData skill, float ms, CooldownSkip skip)
    {
        ms = CutMs(ms, skip.CutSec);
        return ms > 0 && skip.Pct > 0 && !skill.VSkill && !skill.Traits.HasFlag(SkillTraits.NoCooldownSkip) && skip.Rng!.NextDouble() * 100 < skip.Pct ? 0f : ms;
    }

    // The cooldown ms after the Cooldown Reduction seconds (StatKey.CDR_SECONDS). The rule is the local WZ's (UI.wz Stat/14, research/character-stats.md): the seconds come off
    // after the percent cut; the seconds that take the cooldown below 10 seconds count 5% of 10 seconds (0.5 s) each; the cooldown does not go below 5 seconds; a cooldown of 5
    // seconds or less is left as it is (Teleport's 480 ms is never lengthened). 未核实: the 5% base (read here as 5% of 10 seconds: the whole seconds are cut down to 10 s, and every
    // second left to cut takes 0.5 s, down to 5 s); which skills the cut does not apply to (the WZ says "some skills": here every skill with a cooldown takes it); "5 seconds or less is left as it is" is judged on the value after the percent cut (a 10 s skill at coolTimeR 50 is 5 s here, so the seconds do not cut it), not on the base cooldown.
    public static float CutMs(float ms, int cutSec)
    {
        if (cutSec <= 0 || ms <= 5000f) return ms;
        float whole = Math.Min(cutSec, Math.Max(0f, ms / 1000f - 10f)); // the seconds that cut one for one: only the part above 10 s
        float left = cutSec - whole; // each of these takes 0.5 s
        return Math.Max(5000f, ms - whole * 1000f - left * 500f);
    }

    // The MP of a pool blast of Creeping Toxin (the child skill, level lv): mpCon of the level, raised by the MP percent of the damage skills (Element Amplification) and rounded down,
    // the same as Pay. Not enough MP does not stop a blast: the caster pays what he has (the MP goes to 0 at the least; the user agreed).
    public static int BlastMp(WzSkillData child, int lv, int mpCostPct) => (int)child.Value("mpCon", lv) * (100 + mpCostPct) / 100;

    // WZ cooltime is seconds, Teleport's teleportCooltime is milliseconds; no cooldown is 0. The cut of a hyper passive (the boost coolTimeR of this skill, in percent, in passives) takes that share off the cooltime.
    public static float CooldownMs(WzSkillData skill, int lv, PassiveValues passives = default) =>
        skill.Common.ContainsKey("cooltime") ? (float)skill.Value("cooltime", lv) * 1000f * (100 - passives.Get(SkillBoost.Of(skill.SkillId, SkillBoost.CoolTimeR))) / 100f
        : skill.Common.ContainsKey("teleportCooltime") ? (float)skill.Value("teleportCooltime", lv)
        : 0f;
}
