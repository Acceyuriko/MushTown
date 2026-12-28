namespace MushTown.Shared;

// Princess No Normal (Weekly, BossParty family 18, difficulty 1) shared constants (PNO-1..PNO-5).
// Route: Hieizan Temple Plaza (811000999) -> Waiting Room (811002000, 10m) -> Temple 5th Floor (811000500, 30m).
// Old floors 811000100..400 and effect coupon 2432758 are intentionally skipped per user decision (2026-12-28).
public static class PrincessNoData
{
    public const int LobbyMap = 811000999;   // Hieizan Temple Plaza
    public const int WaitingMap = 811002000; // Princess No Waiting Map (10m staging, shares room with BattleMap)
    public const int BattleMap = 811000500;  // Temple 5th Floor (30m fight)

    public const int Family = 18;
    public const int NormalDifficulty = 1;

    public const int LobbyNpc = 9130100;        // Ayame (Plaza -> opens Boss Entry window)
    public const int WaitingNpc = 9270325;      // Ayame (Waiting room -> Enter 5th Floor / Leave)
    public const int GateNpc = 9401486;         // Door (5th Floor exit to Plaza)
    public const int IgnoredDummyMob = 9834610; // Waiting room straw dummies (skipped during export)

    public const int BossMob = 9450022;                // Princess No
    public const long BossMaxHp = 500_000_000_000L;    // 500B (Wiki Normal; WZ 271 finalmaxHP is 200B, user decision 2026-12-28)
    public const int GoldfishMob = 9450004;            // Mikagami (NH0 cyan trigram summon)
    public const int GoldfishFixDamR = 20;             // WZ info/attack/0/fixDamR = 20 (Wiki notes 50%; WZ wins for PNO-4)
    public const int RenkaMob = 9450010;               // Renka (NH1 pink trigram summon)
    public const int OuraShogunMob = 9450014;          // Oura Shogun (NH2 cyan trigram summon)
    public const int MirokuMob = 9450020;              // Miroku (NH3 pink trigram summon)
    public const int EelMob = 9450053;                 // Princess No's Summon (penalty eel, cross-links 9450011)

    public const int ChairId = 3010864;                // Princess No Chair

    public const int WaitingTimeLimitMs = 10 * 60 * 1000; // 10 min waiting room countdown (does not eat fight time)
    public const int TimeLimitMs = 30 * 60 * 1000;        // 30 min battle countdown (Wiki)
    public const int MaxDeaths = 5;                       // 5 death counts (Wiki)
    public const int PotionCooldownSec = 5;               // WZ 811000500 consumeItemCoolTime = 5
    public const int ReviveInvincibleMs = 2000;           // WZ 811000500 ReviveCurFieldOfNoTransferNotDamaged = 2000
    public const int ReviveX = -594;
    public const int ReviveY = -235;
    public const int BossStartX = 200;                    // [未核实] initial spawn X on main ground [-687, 677]
    public const int BossGroundY = -205;                  // WZ 811000500 foothold/4/0 y = -205
    public const int BattleLeftX = -685;                  // WZ VRLeft
    public const int BattleRightX = 675;                  // WZ VRRight

    public sealed record TrigramPlatform(int Index, string Name, int Sn, int X1, int X2, int Y, int SummonMobId);

    // WZ 811000500 dynamic/name/SN0 <-> foothold/4/* <-> Etc/BossNohime.img/EightTrigrams/0..4.
    public static readonly TrigramPlatform[] TrigramPlatforms =
    {
        new(0, "NH0", 6, -583, -263, -569, GoldfishMob),   // 10 o'clock cyan
        new(1, "NH1", 3, -674, -354, -389, RenkaMob),      // 9 o'clock pink
        new(2, "NH2", 7, 262, 582, -571, OuraShogunMob),   // 2 o'clock cyan
        new(3, "NH3", 4, 347, 667, -390, MirokuMob),       // 3 o'clock pink
        new(4, "NH4", 5, -260, 266, -682, 0),              // 12 o'clock black (enables 004 Sakura Shower, no summon)
    };

    public static readonly int[] AllMaps = { LobbyMap, WaitingMap, BattleMap };
    public static readonly int[] MobIds = { BossMob, GoldfishMob, RenkaMob, OuraShogunMob, MirokuMob, EelMob };
    public static readonly int[] NpcIds = { LobbyNpc, WaitingNpc, GateNpc };

    public static bool IsPrincessNoMap(int mapId) => mapId is LobbyMap or WaitingMap or BattleMap;
    public static bool IsWaitingOrBattleMap(int mapId) => mapId is WaitingMap or BattleMap;
    public static bool IsGateNpc(int npcId) => npcId == GateNpc;
}
