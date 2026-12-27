namespace MushTown.Shared;

// Cygnus Normal (Weekly, BossParty family 12, difficulty 1) shared constants (CYG-1..CYG-4).
// Traditional frame-by-frame PNGs (not Spine). WZ dirty node 8850011/info/revive/0 = 8840006 (Von Leon) MUST be ignored.
public static class CygnusData
{
    public const int LobbyMap = 271040000;
    public const int BattleMap = 271040100;
    public const int BanishMap = 271040300;

    public const int Family = 12;
    public const int NormalDifficulty = 1;

    public const int LobbyNpc = 2143004; // Another Informant (opens Cygnus Boss Entry window)
    public const int GateNpc = 9091008;  // Battle map exit Gate NPC

    public const int BossMob = 8850011;
    public const long BossMaxHp = 63_000_000_000L;
    public const int ShinsooMob = 8850010;
    public const int IgnoredReviveMob = 8840006; // WZ dirty node pointing to Von Leon

    public const int TimeLimitMs = 30 * 60 * 1000; // 30 minutes (Wiki)
    public const int MaxDeaths = 5;                // 5 death counts (Wiki)
    public const int PotionCooldownSec = 6;        // WZ 271040100 consumeItemCoolTime = 6
    public const int ReviveInvincibleMs = 2000;    // WZ 271040100 ReviveCurFieldOfNoTransferNotDamaged = 2000
    public const int ReviveX = -475;
    public const int ReviveY = 20;
    public const int BossStartX = 0;
    public const int BossGroundY = 115;            // battle map floor y (checked post-export)
    public const int BattleLeftX = -1000;          // inside 271040100 foothold [-1063, 763]
    public const int BattleRightX = 700;
    public const int BanishGroundY = 113;          // banish map 271040300 floor y
    public const int BanishLeftX = -1140;          // inside 271040300 foothold [-1217, -24]
    public const int BanishRightX = -100;

    // BossFlags bits (BossStateEvent.BossFlags).
    public const byte FlagBanishLocked = 1; // out00 in 271040300 is locked until all banished Advanced Knights are slain

    // Attack timings & damages (aligned with WZ 8850011.json + Wiki).
    public const int Attack1AfterMs = 3_510;
    public const int Attack1LockMs = 4_320;
    public const int Attack1CdMs = 9_000;
    public const int Attack1DamPct = 100;

    public const int Attack2AfterMs = 1_200;
    public const int Attack2LockMs = 2_520;
    public const int Attack2CdMs = 6_000;
    public const int Attack2DamPct = 100;
    public const float DarkBallSpeedPxPerSec = 380f;
    public const int DarkBallHitRadius = 56;
    public const int DarkBallHitHeight = 90;

    public const int Attack3AfterMs = 2_950;
    public const int Attack3LockMs = 2_160;
    public const int Attack3CdMs = 15_000;
    public const int PhoenixFireDurationMs = 5_000; // WZ 131/13 time = 5
    public const int PhoenixFireDamage = 10_000;    // WZ 131/13 x = 10000
    public const int PhoenixFireHalfWidth = 200;    // WZ 131/13 lt=-200, rb=200
    public const int PhoenixFireTickMs = 1_000;

    public const int Attack4AfterMs = 4_080;
    public const int Attack4LockMs = 4_560;
    public const int Attack4CdMs = 18_000;
    public const int Attack4DamPct = 10;
    public const int TornadoDurationMs = 4_000;     // WZ 173/1 time = 4
    public const int TornadoTickDamage = 2_000;     // WZ 173/1 x = 2000
    public const int TornadoHalfWidth = 100;        // WZ attack4 lt=-100, rb=100
    public const int TornadoDodgeHeightPx = 45;     // jumping above ground dodges Black Tornado

    public const int Attack5AfterMs = 3_510;
    public const int Attack5LockMs = 4_320;
    public const int Attack5DamPct = 90;            // 90% Dark Genesis (onlyFsm / triggered on Chief Knight kill in CYG-3)

    public const int Attack6AfterMs = 3_510;
    public const int Attack6LockMs = 4_320;
    public const int Attack6CdMs = 14_000;
    public const int Attack6DamPct = 100;

    // Skills (WZ mobskill.json).
    public const int HealHpPct = 11;                // 114/43 hp <= 11%
    public const int HealCdMs = 30_000;             // 114/43 interval = 30s
    public const int HealAmount = 30_000_000;       // 114/43 x = 30,000,000
    public const int HealLockMs = 630;              // skill7 skillAfter = 630

    public const int BombInitialCdMs = 18_000;      // [未核实] first cast delay so solo runs encounter 171/1 promptly
    public const int BombCdMs = 600_000;            // WZ 171/1 interval = 600s
    public const int BombDurationMs = 10_000;       // WZ 171/1 time = 10s
    public const int BombDamage = 20_000;           // WZ 171/1 x = 20,000
    public const int BombStunMs = 5_000;            // Wiki / bombInfo time = 5s
    public const int BombLockMs = 630;

    public const int ZombifyHpPct = 50;             // WZ 133/8 hp <= 50%
    public const int ZombifyCdMs = 60_000;          // WZ 133/8 interval = 60s
    public const int ZombifyDurationMs = 10_000;    // WZ 133/8 time = 10s
    public const int ZombifyPotionPct = 50;         // WZ 133/8 x = 50 (-50% potion healing)
    public const int ZombifyLockMs = 1_760;

    public const int PigInitialCdMs = 25_000;       // [未核实] first morph delay
    public const int PigCdMs = 300_000;             // WZ 172/1 interval = 300s
    public const int PigDurationMs = 5_000;         // WZ 172/1 time = 5s
    public const int PigSpeedPct = 65;              // reduced move speed while Ribbon Pig
    public const int PigJumpPct = 75;               // reduced jump while Ribbon Pig
    public const int PigLockMs = 1_260;

    public const int BanishInitialCdMs = 35_000;    // [未核实] first banish delay
    public const int BanishCdMs = 300_000;          // WZ 129/13 interval = 300s
    public const int BanishLockMs = 990;

    public const int PieceRuin = 2434588;          // 15x -> Lv140 Cygnus weapon
    public const int PieceDarkness = 2434589;      // 5x -> Lv140 Cygnus armor
    public const int Set26Id = 26;                 // Dragon Tail Set (Magician)

    public static readonly int[] BanishKnightIds = { 8610023, 8610024, 8610025, 8610026, 8610027 };
    public static readonly int[] PieceIds = { PieceDarkness, PieceRuin };
    public static readonly int[] Set26MageIds = { 1003173, 1052315, 1072486, 1082296, 1102276, 1152110, 1372084, 1382104 };
    public static readonly int[] AllMaps = { LobbyMap, BattleMap, BanishMap };
    public static readonly int[] MobIds =
    {
        8850011,                                     // Cygnus (63B)
        8850010,                                     // Shinsoo (2.1B)
        8850000, 8850001, 8850002, 8850003, 8850004, // Single-summon Chief Knights (2.1B each)
        8850005, 8850006, 8850007, 8850008, 8850009, // Group-summon Chief Knights (6.3B each)
        8610023, 8610024, 8610025, 8610026, 8610027, // Advanced Knights A..E (25M..30.5M)
    };

    public static bool IsGateNpc(int npcId) => npcId == GateNpc;
    public static bool IsCygnusMap(int mapId) => mapId is LobbyMap or BattleMap or BanishMap;
    public static bool IsBattleOrBanishMap(int mapId) => mapId is BattleMap or BanishMap;
    public static bool IsBanishKnight(int mobId) => mobId is >= 8610023 and <= 8610027;
    public static bool IsBanishPortalOpen(string pn, byte bossFlags) =>
        pn != "out00" || (bossFlags & FlagBanishLocked) == 0;

    public static int PortalFamily(int mapId, string pn) =>
        mapId == LobbyMap && pn == "in00" ? Family : 0;
}
