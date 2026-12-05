namespace MushTown.Shared;

// Live skill casting: the MP and cooldown a cast pays. Authority unchanged: net mode still sends the
// cast to the server, which judges with its own random; local mode runs its own world.
public sealed class SkillCost : Component
{
    // A WZ skill at the level lv (0 = not learned): mpCon of the level, and the cooltime
    // when the skill has one (Teleport's 480 ms: the user decided). A buff pays its MP only. A skill with no mpCon costs no MP; one with hpCon (Ethereal Form) pays that HP and is refused when the HP is not above it (the cast cannot kill the caster; 未核实).
    // mpCostPct (Element Amplification, percent points) raises the MP of a damage skill only (a buff, Teleport and Mana Wave cost what
    // they cost); the raised cost is rounded down (unverified). passives (the character's passive numbers) carry the cooldown cut of a hyper passive (CooldownMs).
    // cooldownId (0: the skill's own id) is the clock this cast starts and checks: Erda Fountain shares Erda Shower's.
    public bool Pay(CharaSlot? chara, WzSkillData skill, int lv, IDictionary<int, float> cooldowns, int mpCostPct = 0, PassiveValues passives = default, int cooldownId = 0)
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
        if (skill.Kind != WzSkillData.KindBuff || skill.Traits.HasFlag(SkillTraits.TimedBuff)) cooldowns[cdId] = CooldownMs(skill, lv, passives); // a shield (Elemental Adaptation) starts its cooldown when its layers run out (Fighter.TryBlockStatus); a timed buff (Epic Adventure) at its cast
        return true;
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
