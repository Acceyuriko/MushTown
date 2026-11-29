namespace MushTown.Shared;

// One skill of the plain skill table (skill/<id>.json). Kinds: active (cast for damage), buff (cast for a timed
// self effect), passive (always on once learned). Scaling rules, uniform: active damage lerps DmgLo->DmgHi over
// lv 1..max; every other column is per skill level (value = column x lv), except BuffMs (flat). MP and cooldown
// never scale. No skill uses this table now (the Fire/Poison Mage skills are WZ skills, WzSkillData); the Kind
// constants are shared by both tables.
public sealed class SkillData
{
    public const int KindActive = 0;
    public const int KindBuff = 1;
    public const int KindPassive = 2;

    public int SkillId { get; set; }
    public string Name { get; set; } = "";
    public int MaxLevel { get; set; }
    public int Kind { get; set; }
    public int Mp { get; set; }
    public int CooldownMs { get; set; }
    // Active: damage pct at lv 1 and at max, mob cap, ring px, cast lock ms.
    public int DmgLo { get; set; }
    public int DmgHi { get; set; }
    public int MobCount { get; set; }
    public int Range { get; set; }
    public int CastLockMs { get; set; }
    // Buff: duration ms (flat), +attack% / +maxHP% per lv.
    public int BuffMs { get; set; }
    public int AtkPct { get; set; }
    public int HpPct { get; set; }
    // Passive, all per skill level: stats, crit%, run and jump %, flat weapon attack, DEF%.
    public int Str { get; set; }
    public int Dex { get; set; }
    public int CritPct { get; set; }
    public int MovePct { get; set; }
    public int Atk { get; set; }
    public int DefPct { get; set; }
    public List<string> Desc { get; set; } = new(); // String.wz desc, one entry per line (the tooltip)
    public string Icon { get; set; } = "";
    public string Disabled { get; set; } = "";
    public List<string> Effect { get; set; } = new();
    public List<string> Hit { get; set; } = new();
    public List<string> Affected { get; set; } = new(); // buff loop frames (buffs with art only)
}
