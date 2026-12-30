using System.Text.Json.Serialization;

namespace MushTown.Shared;

// Exported MobSkill table (assets/mobskill.json): only the skill/level pairs
// referenced by exported Boss/Zakum mobs (and their affectedOtherSkill chain),
// plus the normal mob 8643007's Stun disease 123 level 4 (T-20261230002333).
// Effect/affected/hit canvas frame lists are omitted; values stay raw WZ.
public sealed class MobSkillTable
{
    public List<MobSkillData> Skills { get; set; } = new();

    public MobSkillData? Find(int skillId, int level) =>
        Skills.FirstOrDefault(s => s.SkillId == skillId && s.Level == level);
}

public sealed class MobSkillData
{
    public int SkillId { get; set; }
    public int Level { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Info { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MpCon { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Interval { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Time { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Prop { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Hp { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Limit { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Count { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int X { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Y { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FixDamR { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FixDamRBT { get; set; } // WZ fixDamR_BT (e.g. Gollux 171/7 reverse bomb = 99)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HpDeltaR { get; set; } // WZ HPDeltaR (e.g. Gollux 145/26 reflect = 5)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int BossHeal { get; set; } // % of boss MaxHp healed (e.g. Gollux 188/3 bossHeal=10)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SummonEffect { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int CastingTime { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackSuccessProp { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Tremble { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NotMissAttack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IgnoreEvasion { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IgnoreResist { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool LimitMoveSkill { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LtX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LtY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RbX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RbY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FixedPosX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FixedPosY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? Summons { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? AffectedOtherSkillId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? AffectedOtherSkillLev { get; set; }
}
