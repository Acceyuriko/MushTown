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

    // CRA battle-map exit Gate NPCs (sit on top of hid00 portals; show client-made Leave row).
    public static readonly int[] GateNpcs = { 9091004, 9091021, 9091023 };
    public static bool IsGateNpc(int npcId) => npcId is 9091004 or 9091021 or 9091023;

    public const int VonBonTimeLimitMs = 10 * 60 * 1000;
    public const int DefaultTimeLimitMs = 20 * 60 * 1000;

    // Chaos Pierre (8900000..003) on map 105200610 (C4, WZ 271 + .dsh/research/cra-c2-c4-prep-20261227.md).
    public const int PierrePurpleMob = 8900000;
    public const int PierreRedMob = 8900001;
    public const int PierreBlueMob = 8900002;
    public const int PierreChestMob = 8900003;
    public const int PierreSpawnX = 495;
    public const int PierreBossStartX = 850;
    public const int PierreGroundY = 551;
    public const int PierreFloorLeftX = -462;
    public const int PierreFloorRightX = 1536;
    public const int PierreTransHpOn = 70;
    public const int PierreTransHpOff = 31;
    public const int PierreSplitHpPct = 31;
    public const int PierreTransformDurationMs = 20_000;       // WZ 8900000 trans time=20
    public const int PierreTransformCooldownMs = 30_000;       // WZ 8900000 trans cooltime=30
    public const int PierreSplitTransformDurationMs = 30_000;  // WZ 8900001/02 trans time=30
    public const int PierreSplitTransformCooldownMs = 60_000;  // WZ 8900001/02 trans cooltime=60
    public const int PierreReviveDelayMs = 5_000;              // WZ linkMob reviveDelay=5
    public const int PierreReviveHpPct = 10;                   // WZ linkMob reviveHP=10
    public const int PierreForcePartnerReviveMs = 10_000;      // WZ linkMob forcePartnerReviveTime=10000
    public const int PierreFireTrailIntervalMs = 350;          // 密集火径(~38.5px@110px/s; WZ 131/16 tile) [未核实]
    public const int PierreFireTrailDurationMs = 4_000;        // WZ 131/16 time=4
    public const int PierreFireTrailDamage = 6_000;            // WZ 131/16 x=6000
    public const int PierreFireTrailHalfW = 30;                // WZ 131/16 lt=-30, rb=23
    public const int PierreHatWarnMs = 2_520;                  // DebuffEffect/CapEffect areaWarning 40f=2520ms
    // 未核实: 礼帽掉落频率与分裂后各留一半 HP（WZ 无脚本数字，参考 Wiki「分裂后翻倍」）。
    public const int PierreHatIntervalMs = 3_500;
    public const int PierreHatSplitIntervalMs = 1_750;
    public const int PierreHatCount = 2;
    public const int PierreHatSplitCount = 4;
    public const int PierreSplitHpShareDivisor = 2;
    public const int PierreChestMaxHp = 30_000;
    public const int PierreChestFixedDamage = 1_000;           // 30 hits to break
    // WZ 271 exact action durations & skill cooldowns (pierre-map-ai-feedback-20261227.md).
    public const int PierreRegenMs = 3_420;                    // 8900000 regen (9 frames)
    public const int PierreTransformMs = 1_620;                // 8900000/01/02 transform (8 frames)
    public const int PierrePurpleSwingLockMs = 1_050;          // 8900000 attack1 (10 frames)
    public const int PierrePurplePushLockMs = 1_680;           // 8900000 attack2 (14 frames)
    public const int PierreRedSwingLockMs = 780;               // 8900001 attack1 (7 frames)
    public const int PierreRedVanishMs = 1_080;                // 8900001 skill1 170/10 vanish telegraph (7 frames 1x1)
    public const int PierreRedComboLockMs = 1_260;             // 8900001 attack2 3-hit combo (16 frames)
    public const int PierreRedSkillAfterMs = 1_080;            // 8900001 skillAfter1 recovery (6 frames)
    public const int PierreRedSkillForbidMs = 2_160;           // 8900001 skill 0 skillForbid
    public const int PierreRedTeleportCdMs = 9_000;            // MobSkill 170/10 interval=9s

    // Chaos Von Bon (8910000 boss + 8910001 realm soul) on maps 105200510 / 105200520 (C3, WZ 271).
    public const int VonBonBossMob = 8910000;
    public const int VonBonSoulMob = 8910001;
    public const int VonBonReactorX = -131;
    public const int VonBonReactorY = 454;
    public const int VonBonReactorTriggerRange = 180;
    public const int VonBonBossStartX = -131;
    public const int VonBonGroundY = 455;
    public const int VonBonFloorLeftX = -1120;
    public const int VonBonFloorRightX = 760;
    public const int VonBonRealmGroundY = 245;
    public const int VonBonRealmSoulX = 0;
    public const int VonBonRealmFloorLeftX = -1080;
    public const int VonBonRealmFloorRightX = 800;
    public const byte VonBonFlagCollapse = 1;                  // BossStateEvent.BossFlags bit 0; bits 1..4 = single open portal idx (1..9)

    public static byte VonBonCollapseFlags(int portalIdx) =>
        (byte)(VonBonFlagCollapse | (Math.Clamp(portalIdx, 1, 9) << 1));

    public static int VonBonCollapsePortalIdx(byte flags) =>
        (flags & VonBonFlagCollapse) == 0 ? 0 : (flags >> 1) & 0xF;

    public static bool IsVonBonPortalOpen(string pn, byte flags)
    {
        int idx = VonBonCollapsePortalIdx(flags);
        return idx is >= 1 and <= 9 && pn == $"Pt0{idx}";
    }

    public const int VonBonStompHpPct = 71;                    // <=71%: Ground Stomp + Shadow Teleport enabled
    public const int VonBonCollapseHpPct = 41;                 // <=41%: Space-Time Collapse enabled, Cracks stopped
    public const int VonBonTornadoHpPct = 11;                  // <=11%: 5-hit Wing Tornado + falling clocks 22/23/24

    public const int VonBonSwingLockMs = 1_530;                // 8910000 attack1 (14f)
    public const int VonBonSwingCdMs = 3_000;                  // cooltime=3000
    public const int VonBonSwingAfterMs = 930;                 // attackAfter=930
    public const int VonBonBallLockMs = 2_340;                 // 8910000 attack2 (23f)
    public const int VonBonBallCdMs = 6_000;                   // cooltime=6000
    public const int VonBonBallAfterMs = 1_800;                // attackAfter=1800
    public const float VonBonBallSpeed = 250f;                 // bulletSpeed=250
    public const int VonBonStompLockMs = 1_650;                // 8910000 attack3 (16f)
    public const int VonBonStompCdMs = 15_000;                 // cooltime=15000
    public const int VonBonStompAfterMs = 1_020;               // attackAfter=1020
    public const int VonBonShadowIntervalMs = 10_000;          // 184/1 interval=10
    public const int VonBonShadowDelayMs = 5_000;              // 184/1 time=5
    public const int VonBonShadowLockMs = 1_440;               // 184/1 skillAfter=1440
    public const int VonBonCrackIntervalMs = 10_000;           // 191/1&2 interval=10
    public const int VonBonCrackDurationMs = 20_000;           // 191/1&2 time=20
    public const int VonBonCrackDeltaSec = 15;                 // WZ 191/1 x=+15, 191/2 x=-15 (Wiki ±7; WZ wins)
    public const int VonBonCollapseIntervalMs = 45_000;        // 203/1 interval=45
    // 未核实: 203/1 WZ time=10 可能为护盾/动画时长，Wiki 倒计时为 22s（待视频对照确认）。
    public const int VonBonCollapseDurationMs = 22_000;
    public const int VonBonCollapseVulnerableMs = 5_000;       // 5s stun/vulnerable after killing 8910001
    public const int VonBonTeleportCdMs = 6_000;               // 170/11 interval=6
    public const int VonBonP4TeleportCdMs = 10_000;            // 170/14 interval=10
    // 未核实: 旋风期三色时钟下落间隔与每波数量（WZ 无脚本数字，按 Magnus 陨石雨压迫感加密）。
    public const int VonBonClockIntervalMs = 950;
    public const int VonBonClockWaveMin = 2;
    public const int VonBonClockWaveMax = 3;
    public const int VonBonClockPurpleDmgPct = 100;            // atom_22
    public const int VonBonClockBlueDmgPct = 50;               // atom_23
    public const int VonBonClockGreenDmgPct = 30;              // atom_24

    public static int PierreHatOfMob(int mobId) => mobId switch
    {
        PierreRedMob => BossRules.HatRed,
        PierreBlueMob => BossRules.HatBlue,
        _ => BossRules.HatNone,
    };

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
