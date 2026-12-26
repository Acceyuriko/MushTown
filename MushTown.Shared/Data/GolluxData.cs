namespace MushTown.Shared;

// Hard Gollux constants and dynamic stage rules (plans/2026-12-23-gollux.md & gollux-rulings-20261226.md).
public static class GolluxData
{
    public const int LobbyMap = 863010000;
    public const int HeadMap = 863010600;
    public const int RewardMap = 863010700;

    public const int P1JawMob = 9390600;         // 75B, Lv190, PDR/MDR 150%, hpTagColor=1
    public const int P2EyesMob = 9390601;        // 75B, Lv190, PDR/MDR 150%, hpTagColor=3
    public const int P3JewelMob = 9390602;       // 15B, Lv190, PDR/MDR 150%, hpTagColor=4
    public const int VeilstoneHardMob = 9390622; // Corrupted Veilstone Gamma (HP 2.51M, speed=-80, PDR/MDR=20%)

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

    public const string ReentryBlockedText = "You cannot re-enter Gollux after a Veilstone reached the center.";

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
