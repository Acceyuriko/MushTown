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
    public const byte VonBonFlagVulnerable = 32;               // BossStateEvent.BossFlags bit 5: 5s dizzy skillFail after killing Soul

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

    // Chaos Crimson Queen (3 faces ONLY: Wrath 8920002 / Smile 8920000 / Joy 8920001; 8920003 does not exist)
    // plus Heart Bomb 8920004, Alluring Mirror 8920005, and Treasure Chest 8920006 on map 105200710 (CRA-C5, WZ 271).
    public const int QueenSmileMob = 8920000;
    public const int QueenJoyMob = 8920001;
    public const int QueenWrathMob = 8920002;
    public const int QueenHeartMob = 8920004;
    public const int QueenMirrorMob = 8920005;
    public const int QueenChestMob = 8920006;
    public const int QueenReactorX = 41;
    public const int QueenReactorY = 133;
    public const int QueenReactorTriggerRange = 180;
    public const int QueenReactorHitsRequired = 4;             // WZ Reactor/1058019.img states 0->1->2->3->4 (blank)
    public const int QueenSpawnX = -355;
    public const int QueenBossStartX = 41;
    public const int QueenGroundY = 135;
    public const int QueenFloorLeftX = -935;
    public const int QueenFloorRightX = 1025;
    public const long QueenMaxHp = 140_000_000_000L;
    public const long QueenMirrorMaxHp = 550_000_000L;
    public const long QueenHeartMaxHp = 20;
    public const int QueenHeartFixedDamage = 1;
    public const long QueenChestMaxHp = 30_000;
    public const int QueenChestFixedDamage = 1_000;            // 30 hits to break
    public const int QueenRegenMs = 1_440;                     // 8920000/01/02 regen (4f)
    public const int QueenFaceRotateMs = 35_000;               // 35s face rotation sharing 140B HP
    public const int QueenClawCdMs = 3_000;                    // attack1 cooltime=3000
    public const int QueenClawLockMs = 2_280;                  // attack1 (12f)
    public const int QueenClawAfterMs = 900;                   // attack1 attackAfter=900
    public const int QueenClawAttackCount = 2;                 // WZ 8920000/01/02 attack1 attackCount=2
    public const int QueenClawPct = 20;                        // fixDamR=20
    // Wrath (8920002): Flame Breath + 183/1 Burn (3 stacks x 4,000/s)
    public const int QueenFlameBreathCdMs = 15_000;            // attack2 cooltime=15000
    public const int QueenFlameBreathLockMs = 4_500;           // attack2 (37f)
    public const int QueenFlameBreathAfterMs = 2_400;          // attack2 attackAfter=2400
    public const int QueenFlameBreathPct = 45;                 // WZ 8920002 attack2 fixDamR=45
    public const int QueenFlameBreathFixedDmg = 70_000;        // WZ fixDamage=70000, damageSharingTime=3000, fixDamRType=3
    public const int QueenBurnIntervalMs = 5_000;              // WZ 183/1 interval=5
    public const int QueenBurnDurationMs = 900_000;            // WZ 183/1 time=900
    // Smile (8920000): Alluring Mirror (201/47 + 188/1) + 12 Heart Bombs (201/48) + Seal 3s
    public const int QueenMirrorIntervalMs = 20_000;           // WZ 201/47 interval=20
    public const int QueenMirrorSeduceIntervalMs = 30_000;     // WZ 188/1 interval=30
    public const int QueenMirrorSeduceMs = 5_000;
    public const int QueenMirrorHealPct = 20;                  // WZ 188/1 bossHeal=20
    public const int QueenHeartIntervalMs = 10_000;            // WZ 201/48 interval=10
    public const int QueenHeartCount = 12;                     // WZ 201/48 0..11=8920004
    public const int QueenHeartLifetimeMs = 10_000;            // WZ 8920004 selfDestruction removeAfter=10
    public const int QueenHeartDmgPct = 45;                    // WZ 8920004 attack1 fixDamR=45
    // Joy (8920001): Black Hole (186/1) + 5-hit Inhale (attack2..6 + 186/2)
    public const int QueenBlackHoleCastMs = 3_420;             // WZ 8920001 skill1 (19f = 3420ms)
    public const int QueenBlackHoleIntervalMs = 5_000;         // WZ 186/1 interval=5
    public const int QueenBlackHoleDurationMs = 5_000;         // WZ 186/1 time=5
    public const int QueenBlackHoleDamage = 10_000;            // WZ 186/1 x=10000 (Wiki 3000; WZ wins)
    public const int QueenInhaleCdMs = 10_000;                 // attack2 cooltime=10000
    public const int QueenInhaleLockMs = 1_800;                // attack2 (15f)
    public const int QueenInhale3Ms = 720;                     // attack3 (6f)
    public const int QueenInhale4Ms = 600;                     // attack4 (5f)
    public const int QueenInhale5Ms = 600;                     // attack5 (5f)
    public const int QueenInhale6Ms = 1_440;                   // attack6 (12f)
    public const int QueenInhaleChainTotalMs = QueenInhaleLockMs + QueenInhale3Ms + QueenInhale4Ms + QueenInhale5Ms + QueenInhale6Ms; // 5160ms
    public const int QueenInhaleAfterMs = 1_200;               // attack2 attackAfter=1200
    public const int QueenInhalePullMs = 4_200;                // spans inhale core frames attack2..attack6
    public const int QueenInhalePct = 100;                     // fixDamR=100
    public const byte QueenFlagReactorHidden = 1;              // BossStateEvent.BossFlags bit 0: 1058019 finished waking Queen
    public const int QueenReactorStateShift = 1;               // bits 1..3: reactor state 0..3 while waking Queen
    public const byte QueenReactorStateMask = 7;

    public static byte QueenReactorFlags(bool hidden, int state) =>
        (byte)((hidden ? QueenFlagReactorHidden : 0) | ((Math.Clamp(state, 0, 7) & QueenReactorStateMask) << QueenReactorStateShift));

    public static int QueenReactorStateOf(byte flags) => (flags >> QueenReactorStateShift) & QueenReactorStateMask;

    // Chaos Vellum (8930000 200B HP + Tail 8930001) on map 105200810 (CRA-C6, WZ 271).
    public const int VellumBossMob = 8930000;
    public const int VellumTailMob = 8930001;
    public const int VellumReactorX = -190;
    public const int VellumReactorY = 450;
    public const int VellumReactorTriggerRange = 220;
    public const int VellumBossStartX = -190;
    public const int VellumGroundY = 443;
    public const int VellumFloorLeftX = -1890;
    public const int VellumFloorRightX = 1170;
    public const int VellumLeftCornerX = -1710;                // WZ mobTeleport left corner
    public const int VellumRightCornerX = 965;                 // WZ mobTeleport right corner
    public const long VellumMaxHp = 200_000_000_000L;
    public const int VellumLeapHpPct = 81;                     // <=81%: Ground Leap (attack8)
    public const int VellumPoisonHpPct = 61;                   // <=61%: Poison Spray (attack13..16)
    public const int VellumDeepBreathHpPct = 41;               // <=41%: Corner Deep Breath (170/13 + attack9..12)
    public const int VellumStoneIntervalMs = 5_000;            // Wiki: stalactites every 5s
    public const int VellumStoneWarnMs = 1_560;                // DebuffEffect/DropStone areaWarning
    public const int VellumPoisonDurationMs = 4_000;           // WZ 131/17 time=4
    public const int VellumPoisonDamage = 8_000;               // WZ 131/17 x=8000
    public const int VellumDeepBreathPullMs = 5_500;           // covers attack9 (1260ms) + attack10 repeatFrameTime (4210ms)
    public const int VellumDeepBreathRepeatMs = 4_210;         // WZ 8930000.img/attack10/repeatFrameTime = 4210
    // 未核实: WZ 186/6 forcex=2000 无像素速度单位换算表，改为可走路对抗的风力 100 px/s（基础步速 140 px/s -> 反向净 +40 px/s 可逃开）。
    public const float VellumDeepBreathPullSpeedPxPerSec = 100f;
    // 未核实: WZ 8930000 attack10 嘴部相对脚底 X 偏移（朝右 +120px，朝左 -120px）。
    public const int VellumMouthOffsetX = 120;
    public static float VellumMouthX(float bossX, bool facingRight) => bossX + (facingRight ? VellumMouthOffsetX : -VellumMouthOffsetX);
    public const int VellumDeepBreathSafeX = 635;              // WZ attack10 rb.x=-635 (symmetric when facing right)
    public const int VellumDeepBreathDamage = 99_999_999;      // WZ 186/5 x=99999999
    public const int VellumTailLockMs = 4_080;                 // 8930001 attack1 (41f)
    public const int VellumTailAfterMs = 2_070;                // 8930001 attack1 attackAfter=2070
    public const int VellumTailSummonDelayMs = 600;            // WZ callSkill 201/49 delay=600
    public const int VellumTailDmgPct = 100;
    public const byte VellumFlagReactorHidden = 1;             // BossStateEvent.BossFlags: 1058021 summoned Vellum
    public const byte VellumFlagDeepBreathWarn = 2;            // BossStateEvent.BossFlags: Deep Breath screen warning
    public const string VellumDeepBreathWarning = "Vellum takes a deep breath!";
    // WZ 8930000 attack cooldowns / durations (index 0..15 -> action attack1..attack16).
    public const int VellumFullEmergeCdMs = 10_000;
    public const int VellumFullEmergeLockMs = 4_350;
    public const int VellumFullEmergeAfterMs = 1_290;
    public const int VellumFullEmergeDelayMs = 4_500;
    public const int VellumPartialEmergeCdMs = 4_000;
    public const int VellumPartialEmergeLockMs = 3_300;
    public const int VellumPartialEmergeAfterMs = 1_050;
    public const int VellumPartialEmergeDelayMs = 4_500;
    public const int VellumFireballCdMs = 25_000;
    public const int VellumLeapCdMs = 30_000;
    public const int VellumLeapLockMs = 4_290;
    public const int VellumLeapAfterMs = 3_360;
    public const int VellumLeapDelayMs = 6_000;
    public const int VellumPoisonCdMs = 30_000;
    public const int VellumPoisonDelayMs = 5_000;
    public const int VellumDeepBreathCdMs = 60_000;
    public const int VellumDeepBreathDelayMs = 6_000;

    // CRA-C7: Piece double-click exchange (2434584..2434587) & Heroic crystal sell prices (4001928).
    public const int PieceTime = 2434584;        // 5x -> Top 1042255
    public const int PieceMockery = 2434585;     // 5x -> Bottom 1062166
    public const int PieceAnguish = 2434586;     // 5x -> Hat 1003798
    public const int PieceDestruction = 2434587; // 15x -> Fafnir Wand 1372177 / Staff 1382208
    public const int DummyWeaponId = 1302312;    // non-Magician placeholder (same as Zakum OtherJobs)
    public const long CrystalPriceBase = 81_000_000L;      // Pierre / Von Bon / Crimson Queen / Zakum
    public const long CrystalPriceVellum = 105_062_500L;   // Chaos Vellum

    public static readonly int[] PieceIds = { PieceTime, PieceMockery, PieceAnguish, PieceDestruction };

    public static bool IsPiece(int itemId) =>
        itemId is PieceTime or PieceMockery or PieceAnguish or PieceDestruction || CygnusData.IsPiece(itemId) || PrincessNoData.IsPiece(itemId);

    public static int PieceCost(int pieceId) => pieceId switch
    {
        PieceDestruction => 15,
        CygnusData.PieceRuin => CygnusData.PieceRuinCost,
        CygnusData.PieceDarkness => CygnusData.PieceDarknessCost,
        PrincessNoData.PieceCaptivating => PrincessNoData.PieceCost,
        _ => 5,
    };

    public static bool IsMagicianJob(int jobId) => jobId is >= 200 and < 300;

    public static int[] PieceRewards(int pieceId, int jobId)
    {
        if (!IsMagicianJob(jobId)) return new[] { DummyWeaponId };
        return pieceId switch
        {
            PieceTime => new[] { 1042255 },
            PieceMockery => new[] { 1062166 },
            PieceAnguish => new[] { 1003798 },
            PieceDestruction => new[] { 1372177, 1382208 },
            CygnusData.PieceDarkness => CygnusData.DarknessArmorRewards,
            CygnusData.PieceRuin => CygnusData.RuinWeaponRewards,
            PrincessNoData.PieceCaptivating => PrincessNoData.SecondaryMageRewards,
            _ => Array.Empty<int>(),
        };
    }

    public static bool TryExchangePiece(CharaSlot chara, int pieceId, int rewardId, IReadOnlyDictionary<int, ItemData> defs, Random rng, out string error)
    {
        error = "";
        ArgumentNullException.ThrowIfNull(rng);
        if (!IsPiece(pieceId)) { error = "Not an exchangeable boss piece."; return false; }
        var allowed = PieceRewards(pieceId, chara.Job);
        if (!allowed.Contains(rewardId)) { error = "Invalid reward for this piece."; return false; }
        if (!defs.ContainsKey(rewardId)) { error = "Reward item not found."; return false; }
        int cost = PieceCost(pieceId);
        if (Inventory.Count(chara, "use", pieceId) < cost) { error = $"Need {cost} pieces to exchange."; return false; }
        if (!Inventory.CanAdd(chara, "equip", rewardId, 1)) { error = "Your EQUIP bag is full."; return false; }
        Inventory.Remove(chara, "use", pieceId, cost);
        var piece = rewardId == DummyWeaponId ? chara.NewPlainPiece(rewardId) : chara.NewPiece(rewardId, defs, rng);
        Inventory.AddPiece(chara, piece);
        return true;
    }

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
