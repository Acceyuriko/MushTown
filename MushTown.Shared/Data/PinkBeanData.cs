namespace MushTown.Shared;

// Chaos Pink Bean (Daily exception approved 2026-12-28 for Pink Holy Cup 1162025 pocket slot).
// Route: Forgotten Twilight (270050000) -> Twilight of the Gods (270051100, 30m) <-> Banish (270051200).
// Terminal active statue IDs (8820214/216/220/224/227) and body ID (8820212); static placeholders 8820019..023 are skipped.
public static class PinkBeanData
{
    public const int LobbyMap = 270050000;   // Forgotten Twilight (Hall of the Gods)
    public const int BattleMap = 270051100;  // Twilight of the Gods
    public const int BanishMap = 270051200;  // Banished room (in00 at -1156,-41 returns directly to BattleMap)

    public const int Family = 11;
    public const int ChaosDifficulty = 3;

    public const int LobbyNpc = 2141001;     // Forgotten Temple Keeper (opens Boss Entry window)
    public const int GateNpc = 2141002;      // Exit NPC (returns to LobbyMap)

    public const int ThroneMob = 8820100;    // Throne Pink Bean (invincible until all 5 statues fall)
    public const int SolomonMob = 8820214;   // Solomon the Wise (21B)
    public const int RexMob = 8820216;       // Rex the Wise (21B)
    public const int HuginMob = 8820220;     // Hugin (25.2B)
    public const int MuninMob = 8820224;     // Munin (25.2B)
    public const int ArielMob = 8820227;     // Ariel (37.8B)
    public const int BodyMob = 8820212;      // Chaos Pink Bean ground body (3 bars: 12.6B / 23.1B / 33.6B)
    public const int ChaosMiniBeanMob = 8820107;  // Chaos Mini Bean (100M)
    public const int ThroneMiniBeanMob = 8820007; // Throne-summoned Mini Bean

    public const long SolomonMaxHp = 21_000_000_000L;
    public const long RexMaxHp = 21_000_000_000L;
    public const long HuginMaxHp = 25_200_000_000L;
    public const long MuninMaxHp = 25_200_000_000L;
    public const long ArielMaxHp = 37_800_000_000L;
    public const long StatueTotalHp = 130_200_000_000L;
    public static readonly long[] BodyPhaseHps = { 12_600_000_000L, 23_100_000_000L, 33_600_000_000L };
    public const long BodyTotalHp = 69_300_000_000L;
    public const long MiniBeanMaxHp = 100_000_000L;

    public const int StatueSpawnX = 5;       // WZ 270051100 static life anchor (frame origins place all 5 statues)
    public const int StatueSpawnY = -46;

    public const int TimeLimitMs = 30 * 60 * 1000; // 30 min (Wiki)
    public const int MaxDeaths = 5;                // 5 death counts (Wiki)
    public const int ReviveInvincibleMs = 2000;    // WZ 270051100 ReviveCurFieldOfNoTransferNotDamaged = 2000
    public const int ReviveX = -801;               // WZ 270051100 ReviveCurFieldOfNoTransferPoint
    public const int ReviveY = -152;
    public const int BanishReturnX = -1156;        // WZ 270051200 portal/in00
    public const int BanishReturnY = -41;
    public const int PostKillCountdownMs = 5 * 60 * 1000; // 5 min loot countdown before lobby return

    public static readonly int[] IgnoredStaticStatues = { 8820019, 8820020, 8820021, 8820022, 8820023 };
    public static readonly int[] StatueIds = { SolomonMob, RexMob, HuginMob, MuninMob, ArielMob };
    public static readonly int[] MobIds =
    {
        ThroneMob, SolomonMob, RexMob, HuginMob, MuninMob, ArielMob, BodyMob, ChaosMiniBeanMob, ThroneMiniBeanMob,
    };
    public static readonly int[] AllMaps = { LobbyMap, BattleMap, BanishMap };
    public static readonly int[] NpcIds = { LobbyNpc, GateNpc };

    public static bool IsPinkBeanMap(int mapId) => mapId is LobbyMap or BattleMap or BanishMap;
    public static bool IsBattleOrBanishMap(int mapId) => mapId is BattleMap or BanishMap;
    public static bool IsIgnoredStaticStatue(int mobId) => mobId is >= 8820019 and <= 8820023;
    public static bool IsGateNpc(int npcId) => npcId == GateNpc;

    public static long StatueMaxHp(int mobId) => mobId switch
    {
        SolomonMob => SolomonMaxHp,
        RexMob => RexMaxHp,
        HuginMob => HuginMaxHp,
        MuninMob => MuninMaxHp,
        ArielMob => ArielMaxHp,
        _ => 0,
    };
}
