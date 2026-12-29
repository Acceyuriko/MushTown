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

    // --- CPAP-2 Room Mechanisms (from assets/papulatus/config.json & 220080300.json) ---
    public readonly record struct CraneSpec(
        string Tag, int X, int Y, int MoveBoundY,
        int IdleUpMs, int MoveDownMs, int IdleDownMs, int MoveUpMs, int HoldMs, int ReleaseMs);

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
