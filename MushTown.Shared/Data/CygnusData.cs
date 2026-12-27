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

    public const int PieceRuin = 2434588;          // 15x -> Lv140 Cygnus weapon
    public const int PieceDarkness = 2434589;      // 5x -> Lv140 Cygnus armor
    public const int Set26Id = 26;                 // Dragon Tail Set (Magician)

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

    public static int PortalFamily(int mapId, string pn) =>
        mapId == LobbyMap && pn == "in00" ? Family : 0;
}
