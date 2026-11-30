namespace MushTown.Shared;

// Live skill casting: the MP and cooldown a cast pays. Authority unchanged: net mode still sends the
// cast to the server, which judges with its own random; local mode runs its own world.
public sealed class SkillCost : Component
{
    // A WZ skill at the level lv (0 = not learned): mpCon of the level, and the cooltime
    // when the skill has one (Teleport's 480 ms: the user decided). A buff pays its MP only.
    // mpCostPct (Element Amplification, percent points) raises the MP of a damage skill only (a buff, Teleport and Mana Wave cost what
    // they cost); the raised cost is rounded down (unverified).
    public bool Pay(CharaSlot? chara, WzSkillData skill, int lv, IDictionary<int, float> cooldowns, int mpCostPct = 0)
    {
        if (chara == null || lv <= 0) return false;
        cooldowns.TryGetValue(skill.SkillId, out float left);
        int mp = (int)skill.Value("mpCon", lv);
        if (skill.Common.ContainsKey("damage")) mp = mp * (100 + mpCostPct) / 100;
        if (chara.Mp < mp || left > 0) return false;
        chara.Mp -= mp;
        if (skill.Kind != WzSkillData.KindBuff) cooldowns[skill.SkillId] = CooldownMs(skill, lv); // a shield (Elemental Adaptation) starts its cooldown when its layers run out (Fighter.TryBlockStatus)
        return true;
    }

    // The MP of a pool blast of Creeping Toxin (the child skill, level lv): mpCon of the level, raised by the MP percent of the damage skills (Element Amplification) and rounded down,
    // the same as Pay. Not enough MP does not stop a blast: the caster pays what he has (the MP goes to 0 at the least; the user agreed).
    public static int BlastMp(WzSkillData child, int lv, int mpCostPct) => (int)child.Value("mpCon", lv) * (100 + mpCostPct) / 100;

    // WZ cooltime is seconds, Teleport's teleportCooltime is milliseconds; no cooldown is 0.
    public static float CooldownMs(WzSkillData skill, int lv) =>
        skill.Common.ContainsKey("cooltime") ? (float)skill.Value("cooltime", lv) * 1000f
        : skill.Common.ContainsKey("teleportCooltime") ? (float)skill.Value("teleportCooltime", lv)
        : 0f;
}
