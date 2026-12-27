namespace MushTown.Shared;

// Chaos Root Abyss (CRA) shared constants for the lobby, battle/realm maps,
// boss family mappings, reactors, and mob IDs (plans/2026-12-27-cra.md).
public static class CraData
{
    public const int LobbyMap = 105200000;
    public const int VonBonMap = 105200510;
    public const int VonBonRealmMap = 105200520;
    public const int PierreMap = 105200610;
    public const int QueenMap = 105200710;
    public const int VellumMap = 105200810;

    public const int PierreFamily = 4;
    public const int VonBonFamily = 5;
    public const int QueenFamily = 6;
    public const int VellumFamily = 7;
    public const int ChaosDifficulty = 3;

    public const int VonBonReactor = 1058017;
    public const int QueenReactor = 1058019;
    public const int VellumReactor = 1058021;

    public const int VonBonTimeLimitMs = 10 * 60 * 1000;
    public const int DefaultTimeLimitMs = 20 * 60 * 1000;

    public static readonly int[] BattleMaps = { PierreMap, VonBonMap, QueenMap, VellumMap };
    public static readonly int[] AllMaps = { LobbyMap, VonBonMap, VonBonRealmMap, PierreMap, QueenMap, VellumMap };

    public static readonly int[] MobIds =
    {
        8900000, 8900001, 8900002, 8900003,                   // Pierre (purple, red, blue, chest)
        8910000, 8910001,                                     // Von Bon (boss, realm soul)
        8920000, 8920001, 8920002, 8920004, 8920005, 8920006, // Crimson Queen (3 faces, heart bomb, mirror, chest)
        8930000, 8930001,                                     // Vellum (boss, tail)
    };

    public static bool IsBattleMap(int mapId) =>
        mapId is PierreMap or VonBonMap or QueenMap or VellumMap;

    public static bool IsCraMap(int mapId) =>
        mapId is LobbyMap or VonBonMap or VonBonRealmMap or PierreMap or QueenMap or VellumMap;

    public static int TimeLimitMs(int mapId) =>
        mapId == VonBonMap ? VonBonTimeLimitMs : DefaultTimeLimitMs;

    // Lobby portal -> BossParty family ID (skips pre-boss corridors per plan).
    public static int PortalFamily(int mapId, string pn)
    {
        if (mapId != LobbyMap) return 0;
        return pn switch
        {
            "boss00" => PierreFamily,
            "boss01" => VonBonFamily,
            "boss02" => QueenFamily,
            "boss03" => VellumFamily,
            _ => 0,
        };
    }
}
