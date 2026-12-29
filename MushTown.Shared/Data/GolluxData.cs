namespace MushTown.Shared;

// Hellux (3-core Gollux) constants and dynamic stage rules (plans/2026-12-23-gollux.md & gollux-rulings-20261226.md).
public static class GolluxData
{
    public const int LobbyMap = 863010000;
    public const int HeartMap = 863010500;
    public const int HeadMap = 863010600;
    public const int RewardMap = 863010700;

    public const int P1JawMob = 9390600;         // 350B, Lv190, PDR/MDR 150%, hpTagColor=1
    public const int P2EyesMob = 9390601;        // 350B, Lv190, PDR/MDR 150%, hpTagColor=3
    public const int P3JewelMob = 9390602;       // 70B, Lv190, PDR/MDR 150%, hpTagColor=4
    public const int VeilstoneHardMob = 9390623; // Corrupted Veilstone Delta (HP 3.51M, PDR/MDR=20%; name kept for compatibility)
    public const int RewardHeartMob = 9601462;   // Gollux's Corrupted Heart (Hellux 3-core, revive=9601463)
    public const int RewardHeartDoneMob = 9601463; // Purified heart revive target (invincible=1)
    public const int LuciaNpc = 9390123;         // Lobby coin-exchange shopkeeper
    public const int RewardHeartX = 92;          // Center of altar foothold (-7,74)->(192,74) on 863010700
    public const int RewardHeartY = 74;

    public const int TotalTimeLimitMs = 30 * 60 * 1000; // 30 minutes (Zakum stays 20 minutes)
    public const int P3TimeLimitMs = 90 * 1000;         // 90 seconds P3 jewel timer (user decision 2026-12-23)
    public const int MaxStacks = 5;                     // 5 stacks -> instant wipe
    public const int BlockReentryStack = 1;             // >= 1 stack -> block re-entry after leaving

    // 未核实：剪辑演示视频 BV1554y1T7Et 114s→120s 粗测约 6s（WZ 与 Wiki 均无权威刷新间隔）
    public const int VeilstoneSpawnIntervalMs = 6_000;
    // 未核实：每层非 %HP 增伤百分比在 WZ 与 Wiki 均无权威出处，暂记 0
    public const int StackDamageBonusPct = 0;

    public const int GroundY = 62;
    public const int GroundLeftX = -895;
    public const int GroundRightX = 913;
    public const int P2PlatformY = -264;
    public const int P3PlatformY = -446;
    public const int P2ObjY = -308;
    public const int P3ObjY = -490;
    public const int CenterAbsorbHalfWidth = 15;

    // Boss head anchor on 863010600 (center of the head map floor).
    public const int BossX = 0;
    public const int BossY = GroundY;
    public const int JawTouchHalfWidth = 90; // inside 9390600 TouchBox (-200..197): pulled player reaching jaw center triggers KO + 10% heal
    // 未核实：WZ 188/3 无独立 time 与牵引速度字段（仅 prop=100, count=1, interval=3, x=50, bossHeal=10, ignoreResist=1）；
    // 暂取 220 px/s × 2000ms ≈ 440px 覆盖近中距离站位（远端 -850px 单次拉拽不一定触达下巴中心）。
    public const float SeducePullSpeedPxPerSec = 220f;
    public const int SeducePullMaxMs = 2_000;
    public const int P1StunMs = 2_000; // Skill 123/52 time=2s, ignoreResist=1

    // P2 Eyes (9390601) — Reverse Bomb (MobSkill 171/7; WZ time=3, bombInfo/time=3 overrides old Wiki 10s text)
    public const int BombSkillId = 171;
    public const int BombSkillLevel = 7;
    public const int BombTimeMs = 3_000;
    public const int BombCooldownMs = 20_000;
    public const int BombDamagePct = 99;
    public const int BombStunMs = 2_000; // Wiki/video supplement (WZ has no stun duration field)
    public const int BombLtX = -220;
    public const int BombLtY = -150;
    public const int BombRbX = 220;
    public const int BombRbY = 0;

    // P2 Eyes (9390601) — Immune / Damage Reflect (MobSkill 145/26: x=100000, y=500, interval=30, time=4, HPDeltaR=5)
    public const int ReflectSkillId = 145;
    public const int ReflectSkillLevel = 26;
    public const int ReflectDurationMs = 4_000;
    public const int ReflectCooldownMs = 30_000;
    public const int ReflectHpDeltaR = 5;
    // 未核实：WZ 145/26 未给出精确反伤公式（x=100000, y=500, HPDeltaR=5），暂按反射窗口内每次命中返还固定 10% MaxHp
    public const int ReflectDamagePct = 10;

    // P3 Jewel (9390602) — Non-Critical Attack x / HARDSKIN (MobSkill 142/8: x=1, hp=10, interval=1, time=10)
    public const int HardSkinSkillId = 142;
    public const int HardSkinSkillLevel = 8;
    public const int HardSkinDurationMs = 10_000;
    public const int HardSkinCooldownMs = 1_000;
    public const int HardSkinHpPct = 10;
    // 未核实：WZ 142/8 未给出非暴击减伤精确倍率（x=1），暂按非暴击伤害降为 10%（最低 1）
    public const double HardSkinNonCritFactor = 0.1;

    // P3 Jewel (9390602) — Weak shockwave uses PADamage=8500 (no fixDamR in WZ)
    public const int JewelShockwaveDamage = 8500;

    // BossStateEvent BossFlags bitmask for Gollux boss statuses
    public const byte FlagReflect = 1;
    public const byte FlagHardSkin = 2;

    public const string Out00BlockedText = "A Veilstone has already reached the center. The exit is sealed.";

    public static int MobForPhase(int phase) => phase switch
    {
        1 => P1JawMob,
        2 => P2EyesMob,
        3 => P3JewelMob,
        _ => 0,
    };

    public static bool PortalEnabledForPhase(string pn, int phase) => pn switch
    {
        "cx1_1" or "cx2_1" => phase >= 2,
        "cx2_2" or "cx3_1" => phase >= 3,
        _ => true,
    };

    public static bool FootholdEnabledForPhase(FootholdItem fh, int phase)
    {
        if (fh.Y1 == P2PlatformY && fh.Y2 == P2PlatformY) return phase >= 2;
        if (fh.Y1 == P3PlatformY && fh.Y2 == P3PlatformY) return phase >= 3;
        return true;
    }

    public static bool ObjEnabledForPhase(ObjItem obj, int phase)
    {
        if (obj.Layer == 5 && obj.Y == P2ObjY) return phase >= 2;
        if (obj.Layer == 5 && obj.Y == P3ObjY) return phase >= 3;
        return true;
    }
}
