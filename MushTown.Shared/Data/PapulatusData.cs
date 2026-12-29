namespace MushTown.Shared;

// Chaos Papulatus (CPAP-1, plans/2026-12-28-papulatus.md).
// Route: Deep Inside the Clocktower (220080000) -> Origin of Clocktower (220080300, 20m, 5 deaths, 5s potion CD).
// Excluded同名/无关 maps: 220080400 (g_reset), 220080001 (no papulatusStart).
public static class PapulatusData
{
    public const int LobbyMap = 220080000;
    public const int BattleMap = 220080300;

    public const int Family = 22;
    public const int ChaosDifficulty = 3;
    public const int LevelMin = 190;

    public const int LobbyNpc = 2041024; // Tombstone (opens BossEntryWindow)
    public const int GateNpc = 2041025;  // Machine Apparatus (battle-map Leave NPC)

    public const int ReactorId = 2201004;
    public const int ReactorX = 281;
    public const int ReactorY = 59;
    public const int ReactorLtX = -9;
    public const int ReactorLtY = -114;
    public const int ReactorRbX = 71;
    public const int ReactorRbY = -39;
    public static readonly int[] VisualReactorIds = { 2208005, 2208006, 2208007, 2208008, 2208009, 2208010, 2208011 };

    public const string TimeGatePortal = "timeGate00";
    public const int TimeGateX = -185;
    public const int TimeGateY = 52;

    public const int CrackedPieceItemId = 4031179; // Piece of Cracked Dimension (ETC)
    public const int PapulatusMarkId = 1022277;    // Eye Decoration (Ay, Set 462)

    public const int TimeLimitMs = 20 * 60 * 1000;        // 20 minutes (Wiki Chaos)
    public const int MaxDeaths = 5;                       // 5 death counts (Wiki Chaos)
    public const int ConsumeItemCoolTimeSec = 5;          // WZ 220080300 consumeItemCoolTime = 5
    public const int ReviveX = -930;                      // WZ ReviveCurFieldOfNoTransferPoint
    public const int ReviveY = 137;
    public const int ReviveInvincibleMs = 2000;           // WZ ReviveCurFieldOfNoTransferNotDamaged
    public const int PostKillCountdownMs = 5 * 60 * 1000; // 5 min post-kill countdown before lobby return

    public const int GroundY = 179;
    public const int OrbSpawnX = 0;
    public const int OrbRemoveAfterMs = 6_000; // WZ 8500020/info/removeAfter = 6

    // BossStateEvent BossFlags bitmask
    public const byte FlagReactorHidden = 1;

    // Mob IDs
    public const int OrbMob = 8500020;             // Time sphere (link=8500000, removeAfter=6, revive=8500021)
    public const int Phase1Mob = 8500021;          // Clock robot (revive=8500022)
    public const int Phase2Mob = 8500022;          // Flying Chaos Papulatus body
    public const int LowDarkstarMob = 8500003;
    public const int HighDarkstarMob = 8500004;
    public const int CurseTimerMobA = 8500007;
    public const int CurseTimerMobB = 8500008;
    public const int MirrorImageMob = 8500013;
    public const int CrackInTimeMob = 8500014;
    public const int LaserExplosionMob = 8500015; // Invisible WZ script trigger placeholder (all actions empty; exported as 1x1 transparent PNG)

    // Wiki Chaos HP baseline (3:1 split, total 346.248B).
    // [未核实] WZ 271 finalmaxHP stores 504,000,000,000 on both 8500021 and 8500022 without distinguishing phases.
    public const long OrbMaxHp = 539_925L;
    public const long Phase1MaxHp = 259_686_000_000L;
    public const long Phase2MaxHp = 86_562_000_000L;
    public const int BossLevel = 190;
    public const double BossDef = 2.50; // PDR/MDR 250%

    public static readonly int[] MobIds =
    {
        OrbMob, Phase1Mob, Phase2Mob,
        LowDarkstarMob, HighDarkstarMob,
        CurseTimerMobA, CurseTimerMobB,
        MirrorImageMob, CrackInTimeMob, LaserExplosionMob,
    };

    // Items exported for CPAP-1 (strictly NO 2437478 Soul Shard and NO Cubes).
    public static readonly int[] EquipIds = { PapulatusMarkId };
    public static readonly int[] EtcItemIds = { CrackedPieceItemId };
    public static readonly int[] ConsumeItemIds =
    {
        2437606, 2437607, // x2 / ÷2 curse time adjusters
        2437659, 2437660, 2437661, 2437662, 2437663, 2437664, // Time Travel Item 1..6
    };
    public static readonly int[] AllMaps = { LobbyMap, BattleMap };
    public static readonly int[] NpcIds = { LobbyNpc, GateNpc };

    public static bool IsPapulatusMap(int mapId) => mapId is LobbyMap or BattleMap;
    public static bool IsGateNpc(int npcId) => npcId == GateNpc;
    public static bool IsVisualReactor(int reactorId) => Array.IndexOf(VisualReactorIds, reactorId) >= 0;
}
