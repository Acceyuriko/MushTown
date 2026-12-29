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
    public const int WeeklyCrystalId = 4001928;    // Weekly Intense Power Crystal
    public const long WeeklyCrystalPrice = 132_250_000L; // GMS v273 Heroic 5x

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

    // --- CPAP-2 Room Mechanisms (from assets/papulatus/config.json & 220080300.json) ---
    public readonly record struct CraneSpec(
        string Tag, int X, int Y, int MoveBoundY,
        int IdleUpMs, int MoveDownMs, int IdleDownMs, int MoveUpMs, int HoldMs, int ReleaseMs)
    {
        public (int X, int Y) Head(int offsetY) => (X + CraneTweezerBaseX, Y + offsetY + CraneTweezerBaseY);

        public bool Catches(int offsetY, CharaBox body)
        {
            var (x, y) = Head(offsetY);
            return body.Meets(x + CraneLtX, y + CraneLtY, x + CraneRbX, y + CraneRbY);
        }

        // WZ gives the mouth, not a player anchor. Centre the standing hit box in it.
        public (int X, int Y) HeldFeet(int offsetY)
        {
            var (x, y) = Head(offsetY);
            return (x + (CraneLtX + CraneRbX) / 2, y + (CraneLtY + CraneRbY + (int)CharaBox.StandH) / 2);
        }
    }

    public readonly record struct LaserObjSpec(int Index, string Tag, int X, int Y, float AngleBaseDeg, float AnglePerSecDeg);
    public readonly record struct LaserPairSpec(int Index, int Obj0, int Obj1, int DurationMs);

    public const int CraneLtX = -54;
    public const int CraneLtY = 35;
    public const int CraneRbX = 64;
    public const int CraneRbY = 125;
    public const int CraneTweezerBaseX = 0;
    public const int CraneTweezerBaseY = 50;

    // Six ceiling cranes anchored at (obj.X + 44, obj.Y + 51).
    // [未核实] Simultaneous grab capacity per crane is undocumented in WZ/Wiki; capped at 1 player per crane.
    public static readonly CraneSpec[] Cranes =
    {
        new("ticktockCraneE0", 930, -423, 270, 3000, 900, 800, 1200, 2000, 700),
        new("ticktockCraneE1", -743, -423, 360, 4000, 800, 1000, 600, 2000, 700),
        new("ticktockCraneE2", 247, -424, 215, 8000, 800, 1000, 600, 2000, 700),
        new("ticktockCraneE3", -461, -424, 210, 10000, 900, 800, 1200, 2000, 700),
        new("ticktockCrane0", -272, -424, 300, 15000, 900, 600, 1200, 2000, 700),
        new("ticktockCrane1", 83, -424, 360, 12000, 900, 1000, 1200, 2000, 700),
    };

    public const float LaserLtX = 92f;
    public const float LaserRbX = 913f;
    public const float LaserLtY = -12f;
    public const float LaserRbY = 6f;
    public const int LaserExplosionDamagePct = 100; // 176/41 x=999999 lethal FixedHurtEvent (respects active invincibility)
    public const int LaserStartCooldownMs = 15_000;  // phaseInfo/21 cooltime
    public const int LaserCooldownMs = 12_000;       // [未核实] phaseInfo/22 cooltime fallback

    public static readonly LaserObjSpec[] LaserObjs =
    {
        new(0, "ticktockLaserE0_0", -560, 146, 60f, 35f),
        new(1, "ticktockLaserE0_1", 627, 141, 270f, -10f),
        new(2, "ticktockLaserE2_0", -603, 1, 130f, -20f),
        new(3, "ticktockLaserE2_1", 361, 73, 130f, 30f),
        new(4, "ticktockLaserE0_0", -560, 146, 0f, 30f),
        new(5, "ticktockLaserE0_1", 627, 141, 300f, -10f),
        new(6, "ticktockLaser0", -423, -165, 0f, 100f),
        new(7, "ticktockLaser1", 707, 63, 300f, -10f),
    };

    public static readonly LaserPairSpec[] LaserPairs =
    {
        new(0, 0, 1, 10_000),
        new(1, 2, 3, 24_000),
        new(2, 4, 5, 24_000),
        new(3, 6, 7, 10_000),
    };

    // [未核实] Exact HP-bucket draw algorithm for phaseInfo (-1 random entries) is undocumented; cycles deterministically.
    public static readonly int[] LaserPairCycle = { 2, 1, 0, 3 };

    // Alarm (220080300 info/alarm: 120s cycle, 30s duration; 241/6: subTime=1000, fixDamR=10, consumeItemCoolTime=6)
    public const int AlarmIntervalMs = 120_000;
    public const int AlarmDurationMs = 30_000;
    public const int AlarmRepeatFrame = 21;
    public const int AlarmFinishMs = 2_160; // skill4 / skill6, 12 frames x 180 ms
    public static string AlarmAction(int mob, bool finishing) =>
        mob == Phase1Mob ? (finishing ? "skill4" : "skill3") : (finishing ? "skill6" : "skill5");
    public static bool IsAlarmCast(int mob, string action) =>
        mob is Phase1Mob or Phase2Mob && action == AlarmAction(mob, false);
    public static bool IsAlarmPose(int mob, string action) =>
        mob is Phase1Mob or Phase2Mob && (action == AlarmAction(mob, false) || action == AlarmAction(mob, true));

    public const int AlarmTickMs = 1_000;
    public const int AlarmDamagePct = 10;
    public const int AlarmPotionCoolTimeSec = 6;

    // [未核实] ObtacleAtom 60 (purple) / 61 (orange) spawn cadence, fall speed, damage/stun, and inner hitbox (not full halo PNG).
    public const int ClockworkSpawnIntervalMs = 900;
    public const float ClockworkFallSpeedPxPerSec = 320f;
    public const int ClockworkStartY = -420;
    public const int ClockworkDamagePct = 10;
    public const int ClockworkStunMs = 2_000;
    public const int ClockworkHitHalfW = 36;
    public const int ClockworkHitHeight = 48;

    // --- CPAP-3 P1 Robot (8500021) Attacks, Cracks (8500014), & Dual-Timer Curse (241/1,2) ---
    public const int TimeDoubleItemId = 2437606; // ×2 (runOnPickup from 8500007)
    public const int TimeHalfItemId = 2437607;   // ÷2 (runOnPickup from 8500008)
    public static bool IsInstantTimeItem(int itemId) => itemId is TimeDoubleItemId or TimeHalfItemId;

    // A1 Blue Clocks (attack1: 7 columns, pick 4, 70% MaxHP, clearAreaWarningOnBind=1)
    public const int P1A1ColumnStart = -3;
    public const int P1A1AreaCount = 7;
    public const int P1A1AttackCount = 4;
    public const int P1A1ColWidth = 200;
    public const int P1A1ColHalfW = 100;
    public const int P1A1TopOffset = -500;
    public const int P1A1BottomOffset = 1;
    public const int P1A1AfterMs = 1_560;
    public const int P1A1DamagePct = 70;
    public const int P1A1CooldownMs = 8_000; // [未核实]

    // A2 Smash (attack2: melee range + horizontal knockback)
    public const int P1A2AfterMs = 900;
    public const int P1A2DamagePct = 35;     // [未核实] ticket range 30-40%
    public const int P1A2CooldownMs = 7_000; // [未核实]
    public const int P1A2LtX = -360;
    public const int P1A2RbX = 205;
    public const int P1A2LtY = -132;
    public const int P1A2RbY = 7;

    // S5 Crack in Time (201/236: 3 x 8500014 at fixed ground positions, removeAfter=10s, bindRemoveMob=8500014, 100% MaxHP)
    public const int P1S5CooldownMs = 60_000;
    public const int P1S5LifetimeMs = 10_000;
    public const int P1S5DamagePct = 100;
    public const int P1S5TouchCooldownMs = 1_000;
    public const int P1S5HalfW = 120;
    public const int P1S5TopOffset = -115;
    public const int P1S5BottomOffset = 10;
    public static readonly (int X, int Y)[] CrackSpawnPoints = { (-562, 179), (-9, 179), (662, 179) };

    // S1 Dual-Timer Curse (local WZ labels: 241/2 = 40-85% Seal 30s/60s CD; 241/1 = <=39% Stun 60s/75s CD)
    // [未核实] Local WZ 241/1,2 labels are opposite to Wiki text; following local WZ per plan.
    public const byte CurseNone = 0;
    public const byte CurseSeal = 1;
    public const byte CurseStun = 2;
    public const int CurseSealHpMinPct = 40;
    public const int CurseSealHpMaxPct = 85;
    public const int CurseSealBossMs = 30_000;
    public const int CurseSealCooldownMs = 60_000;
    public const int CurseSealDurationMs = 5_000; // [未核实]
    public const int CurseStunHpMaxPct = 39;
    public const int CurseStunBossMs = 60_000;
    public const int CurseStunCooldownMs = 75_000;
    public const int CurseStunDurationMs = 4_000; // [未核实]
    public const int CurseMaxPlayerMs = 120_000;
    public const int CurseMinPlayerMs = 1_000;
    public static readonly (int MobId, int X, int Y)[] CurseTimerMobSpawns =
    {
        (CurseTimerMobA, -446, -33),
        (CurseTimerMobA, -556, 93),
        (CurseTimerMobA, 662, 157),
        (CurseTimerMobA, -377, 160),
        (CurseTimerMobA, 325, -41),
        (CurseTimerMobB, 721, 95),
        (CurseTimerMobB, 995, 18),
    };

    public static IEnumerable<(int MobId, int X, float Y)> CurseTimerLandings(List<FootholdItem> footholds)
    {
        foreach (var (mobId, x, y) in CurseTimerMobSpawns)
            yield return (mobId, x, SceneMath.LandY(footholds, x, y));
    }

    public const float P1WalkSpeedPxPerSec = 95f; // [未核实]
    public const int P1ActionCooldownMs = 2_200; // [未核实]
    public static int P1AnimLockMs(string action) => action switch
    {
        "attack1" => 3_000,
        "attack2" => 2_220,
        "skill1" => 1_500,
        "skill5" => 1_500,
        "wakeup" => 1_970,
        _ => 0,
    };

    // --- CPAP-5 P2 Flying Body (8500022), Mirror Images (8500013), Absorb & Bomb DPS Check ---
    public const string ClockworkOrbArt = "cpap_ball";
    public const float P2FlySpeedPxPerSec = 105f;       // [未核实]
    public const float P2HoverOffsetY = -120f;          // [未核实]
    public const int P2ActionCooldownMs = 2_400;        // [未核实]
    public const int P2A1CooldownMs = 4_500;            // [未核实]
    public const int P2A1DamagePct = 30;                // [未核实] fixDamR=30 (Type=1 vs flat 30% MaxHP)
    public const float P2OrbSpeedPxPerSec = 360f;       // [未核实]
    public const float P2OrbHitRadius = 38f;            // [未核实]
    public const float P2OrbTravelDist = 900f;          // [未核实]
    public const int P2S1CooldownMs = 22_000;           // [未核实]
    public const int MirrorImageMaxCount = 4;
    public const float MirrorFlySpeedPxPerSec = 85f;    // [未核实]
    public const int MirrorAttackCooldownMs = 6_000;    // [未核实]
    public const int P2S2CooldownMs = 28_000;           // [未核实]
    public const int MirrorAbsorbHealPct = 5;           // [未核实] per living 8500013 absorbed (plan notes 5% MaxHP)
    public const int P2S4CooldownMs = 35_000;           // [未核实]
    public const int BombDurationMs = 5_000;
    public const int BombDamageThresholdPct = 1;        // [未核实] % of Phase2MaxHp required during 5s DPS check
    public const int BombFailDamagePct = 80;
    public const int BombResultShowMs = 2_500;
    public const int TeleportFxMs = 1_500;
    public const byte BombResultNone = 0;
    public const byte BombResultSuccess = 1;
    public const byte BombResultFail = 2;
    public const string BombSuccessMsg = "You've inflicted a set amount of damage to Papulatus!";
    public const string BombFailMsg = "You failed to inflict a set amount of damage to Papulatus!";

    // Exact move00..move05 portal coordinates from assets/maps/220080300.json for bomb-fail teleport.
    public static readonly (int X, int Y)[] TeleportSpots =
    {
        (-435, -12),
        (318, -22),
        (1034, 178),
        (-119, 178),
        (-827, 176),
        (575, 178),
    };

    public static int P2AnimLockMs(string action) => action switch
    {
        "attack1" => 1_890,
        "skill1" => 1_440,
        "skill2" => 1_560,
        "skill3" => 1_350,
        "skill4" => 2_880,
        _ => 0,
    };

    // --- CPAP-4 P1 Sleep / Heal Roulette (8500021 S2 241/7, config.json heal_Mission) ---
    public const int RouletteTriggerHpPct = 20;
    public const int RouletteDurationMs = 60_000;
    public const int RouletteCooldownMs = 120_000; // 241/7 interval, from cast start
    public const int RouletteSectorCount = 6;
    public const int RouletteTotalMinutes = 720;     // 12-hour clockface
    public const int RouletteMinutesPerSector = 120; // 2 hours per sector (60 deg)
    public const byte RouletteAllSealedMask = 0b0011_1111;
    public const int TimeGateInteractHalfW = 80;
    public const int TimeGateInteractHalfH = 55;
    // Map 220080300: clock/2 anchor and reactor/7 art. The interactive portal is timeGate00.
    public const int ClockAnchorX = 1;
    public const int ClockAnchorY = -147;
    public const int TimeGateArtX = -185;
    public const int TimeGateArtY = 34;

    // From assets/papulatus/config.json heal_Mission.hp: 0%, 1%, 10%, 100%.
    // [未核实] Exact sector probability weights when chaos setCount sums to 7 (>6); guarantees >=1 x 0% and >=1 x 100%.
    public static readonly byte[] RouletteHealPool = { 0, 1, 10, 100 };

    public const int TimeTravelItemMin = 2437659;
    public const int TimeTravelItemMax = 2437664;
    public static bool IsTimeTravelItem(int itemId) => itemId is >= TimeTravelItemMin and <= TimeTravelItemMax;
    public static bool IsInstantPickupItem(int itemId) => IsInstantTimeItem(itemId) || IsTimeTravelItem(itemId);

    // Clockwise minutes added by Time Travel Item 1..6 (+10m/+30m/+50m/+2h/+4h/+9h per Wiki).
    public static int TimeTravelMinutes(int itemId) => itemId switch
    {
        2437659 => 10,
        2437660 => 30,
        2437661 => 50,
        2437662 => 120,
        2437663 => 240,
        2437664 => 540,
        _ => 0,
    };

    public static string TimeTravelLabel(int itemId) => itemId switch
    {
        2437659 => "10m",
        2437660 => "30m",
        2437661 => "50m",
        2437662 => "2h",
        2437663 => "4h",
        2437664 => "9h",
        _ => "",
    };

    public static int RouletteSectorOf(int minutes) => ((minutes % RouletteTotalMinutes + RouletteTotalMinutes) % RouletteTotalMinutes) / RouletteMinutesPerSector;

    public static bool IsNearTimeGate(float x, float y) =>
        Math.Abs(x - TimeGateX) <= TimeGateInteractHalfW && Math.Abs(y - TimeGateY) <= TimeGateInteractHalfH;

    // 220080300/life: six low and five high darkstars. The drop split is still unverified.
    public static readonly (int MobId, int X, int Y)[] DarkstarSpawns =
    {
        (LowDarkstarMob, -377, GroundY),
        (LowDarkstarMob, -671, GroundY),
        (LowDarkstarMob, 226, GroundY),
        (LowDarkstarMob, 735, GroundY),
        (LowDarkstarMob, 995, 22),
        (LowDarkstarMob, 507, 26),
        (HighDarkstarMob, -1, GroundY),
        (HighDarkstarMob, 474, GroundY),
        (HighDarkstarMob, -446, -11),
        (HighDarkstarMob, -184, GroundY),
        (HighDarkstarMob, 836, GroundY),
    };

    public const float PlayerBodyCenterOffsetY = -30f;
    public const float PlayerBlockHalfW = 24f;
    public const float PlayerBlockHalfH = 30f;

    // Clips one laser ray against alive players (closest blocker wins for relay blocking).
    public static (float EndLen, int BlockerId, float EndX, float EndY) LaserRayClip(
        LaserObjSpec obj, float angleDeg, IReadOnlyList<(int id, float x, float y)> players)
    {
        float rad = angleDeg * MathF.PI / 180f;
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        float minLen = LaserRbX;
        int blocker = -1;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            float dx = p.x - obj.X;
            float dy = (p.y + PlayerBodyCenterOffsetY) - obj.Y;
            float lx = dx * cos + dy * sin;
            float ly = -dx * sin + dy * cos;
            if (lx >= LaserLtX - PlayerBlockHalfW && lx <= minLen
                && ly >= LaserLtY - PlayerBlockHalfH && ly <= LaserRbY + PlayerBlockHalfH)
            {
                minLen = Math.Max(LaserLtX, lx);
                blocker = p.id;
            }
        }
        return (minLen, blocker, obj.X + minLen * cos, obj.Y + minLen * sin);
    }

    public static (float StartX, float StartY, float EndX, float EndY) LaserWorldSegment(LaserObjSpec obj, float angleDeg, float len)
    {
        float rad = angleDeg * MathF.PI / 180f;
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        return (obj.X + LaserLtX * cos, obj.Y + LaserLtX * sin, obj.X + len * cos, obj.Y + len * sin);
    }

    public static bool LaserSegmentsIntersect(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
    {
        static float Cross(float px, float py, float qx, float qy, float rx, float ry) =>
            (qx - px) * (ry - py) - (qy - py) * (rx - px);
        float d1 = Cross(ax, ay, bx, by, cx, cy);
        float d2 = Cross(ax, ay, bx, by, dx, dy);
        float d3 = Cross(cx, cy, dx, dy, ax, ay);
        float d4 = Cross(cx, cy, dx, dy, bx, by);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0))
            && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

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
