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

    // CPB-4 Drops, Pocket Slot, and Sets (aligned with plans/2026-12-28-pink-bean.md; no Dea Sidus Earring).
    public const int Set462Id = 462;                  // Boss Accessory Set (1162025, 1132272, 1022232)
    public const int Set119Id = 119;                  // Chaos Pink Bean 2-piece (1003621, 1052526)
    public const int PinkHolyCupId = 1162025;         // Pocket item (Po): no potential + 4 flames
    public const int GoldenCloverBeltId = 1132272;    // Belt (Be)
    public const int BlackBeanMarkId = 1022232;       // Eye Decoration (Ay)
    public const int ChaosHatId = 1003621;            // Cap (Cp)
    public const int ChaosSuitId = 1052526;           // Longcoat (MaPn)
    public const int SoulShardId = 2431661;           // Soul Shard (Consume)
    public const int DailyCrystalId = 4001886;        // Intense Power Crystal (Daily)
    public const int DailyCrystalPrice = 12_800_000;  // GMS v273 Heroic 5x (2,560,000 * 5)
    public static readonly int[] EquipIds = { PinkHolyCupId, GoldenCloverBeltId, BlackBeanMarkId, ChaosHatId, ChaosSuitId };
    public static readonly int[] DropConsumeIds = { SoulShardId };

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

    // BossFlags bits for Pink Bean statue / body Reflect indicators (client renders gollux_reflect over the reflecting mob).
    public const byte FlagReflectRex = 1 << 0;
    public const byte FlagReflectHugin = 1 << 1;
    public const byte FlagReflectMunin = 1 << 2;
    public const byte FlagReflectAriel = 1 << 3;
    public const byte FlagReflectBody = 1 << 4;

    // 270051100 arena geometry (WZ foothold ground floor y=-42, x=-899..901).
    public const int BattleGroundY = -42;
    public const int BattleLeftX = -899;
    public const int BattleRightX = 889;

    // CPB-2 Throne (8820100) support & 200/102 Mini Bean (8820007) summon constants.
    public const int ThroneStartCdMs = 4_000;
    public const int ThroneSkillIntervalMs = 14_000;
    public const int ThroneSummonIntervalMs = 120_000; // WZ 200/102 interval=120s
    public const int ThroneMiniBeanCount = 6;          // WZ 200/102 summons 6 x 8820007 (distinct from ground 8820107)
    public const int ThroneMiniBeanMaxAlive = 6;
    public const long ThroneMiniBeanMaxHp = 15_150_000L; // assets/mob/8820007.json MaxHp
    public const long ThroneHealAmount = 50_000_000L;    // [未核实] 8820100 114/3 support heal fallback

    // CPB-2 Statue combat / reflect / status parameters (from assets/mob/88202*.json + plan).
    public const int StatueStartCdMs = 3_000;
    public const int StatueAttackCdMs = 6_000;
    public const int StatueSkillCdMs = 18_000;
    public const int StatueReflectDurationMs = 15_000;   // Rex S1 / Hugin 145/15 / Munin 145/15
    public const int StatueReflectDamagePct = 10;        // [未核实] reuse GolluxData.ReflectDamagePct magnitude
    public const int DeadlyAttackPct = 99;               // 1/1 via FixedHurtEvent (respects active invincibility, skips passive)
    public const int StatueAttack2Pct = 35;              // [未核实] non-fixed damage statue hits
    public const int StatueAttack3Pct = 30;
    public const int StatueColumnPct = 40;               // Ariel A1 fixDamR=40; shared fallback for Hugin/Munin A2 columns
    public const int StunMs = 3_000;
    public const int SealMs = 5_000;
    public const int SlowMs = 5_000;
    public const int BlindMs = 5_000;
    public const int ReverseMs = 15_000;                 // Rex S1 132/2 reverse 15s (plan)
    public const int MuninReverseMs = 4_000;             // Munin A1 132/1
    public const int ZombifyMs = 10_000;                 // 133/1 zombify
    public const int ZombifyPotionPct = 50;
    public const int WeaknessMs = 4_000;                 // Ticket: Rex A3 Weakness (plan notes WZ 125/9 Poison)

    // Munin (8820224) 129/2 Banish to 270051200 (WZ interval=50s, prop=80%, count=1, box (-64,-150)..(58,44)).
    public const int MuninBanishIntervalMs = 50_000;
    public const int MuninBanishProp = 80;
    public const int MuninBanishLeft = -64;
    public const int MuninBanishTop = -150;
    public const int MuninBanishRight = 58;
    public const int MuninBanishBottom = 44;

    // Ariel (8820227) 131/4 green poison mist (area 100,-246..550,0, time=20s).
    public const int ArielMistIntervalMs = 25_000;
    public const int ArielMistDurationMs = 20_000;
    public const int ArielMistTickMs = 1_000;
    public const int ArielMistLeft = 100;
    public const int ArielMistTop = -246;
    public const int ArielMistRight = 550;
    public const int ArielMistBottom = 0;
    public const int ArielMistDamage = 6_000;            // [未核实] exact 131/4 flat tick damage

    // Ariel (8820227) 114/60 heal alive statues (WZ x=70,000,000, interval=30s).
    public const int ArielHealIntervalMs = 30_000;
    public const long ArielHealAmount = 70_000_000L;

    // Ariel 181/2 pull (from 8820102 WZ: 3s duration, 30s interval, (-1100,-850)..(1100,100); DebuffPull Value=1 wind).
    public const int ArielPullIntervalMs = 30_000;
    public const int ArielPullDurationMs = 3_000;
    public const int ArielPullLeft = -1100;
    public const int ArielPullTop = -850;
    public const int ArielPullRight = 1100;
    public const int ArielPullBottom = 100;

    // CPB-3 Ground body (8820212) 3-bar phase & skill parameters (assets/mob/8820212.json + plan).
    public const int BodyStartCdMs = 2_500;
    public const int BodyAttackCdMs = 5_000;
    public const int BodySkillCdMs = 12_000;
    public const int BodyA1Pct = 30;
    public const int BodyA1AfterMs = 1_200;
    public const int BodyA2AfterMs = 2_040;
    public const int BodyA3Pct = 50;
    public const int BodyA3AfterMs = 4_250;
    public const int BodyA4AfterMs = 1_200;
    public const int BodyA4CdMs = 10_000;               // WZ attack4 cooltime=10000
    public const int BodyS1HpPct = 80;
    public const int BodyS1IntervalMs = 60_000;         // WZ 201/9 interval=60s, HP<=80%
    public const int ChaosMiniBeanCount = 12;           // WZ 201/9 summons 12 x 8820107 (distinct from throne 8820007)
    public const int ChaosMiniBeanMaxAlive = 12;
    public const int BodyS3HpPct = 80;
    public const int BodyS3IntervalMs = 60_000;         // WZ 133/13 HP<=80%, time=60s, x=50
    public const int BodyS3ZombifyMs = 60_000;
    public const int BodyS4IntervalMs = 30_000;         // WZ 132/12 interval=30s; ticket: Reflect 10s (+ Reverse 10s)
    public const int BodyS4ReflectDurationMs = 10_000;
    public const int BodyS4ReflectDamagePct = 10;       // [未核实] reuse GolluxData.ReflectDamagePct magnitude
    public const int BodyS4ReverseMs = 10_000;
    public const int BodyS5IntervalMs = 180_000;        // WZ 128/30 interval=180s, time=4s
    public const int BodyS5SeduceMs = 4_000;
    public const int BodyS6IntervalMs = 20_000;         // WZ 170/8 interval=20s, skill6=600ms, skillForbid=2280ms
    public const int BodyS6DelayMs = 600;
    public const int BodyS7IntervalMs = 300_000;        // WZ 172/4 interval=300s, time=5s
    public const int BodyS7PigMs = 5_000;
    public const float BodyWalkSpeedPxPerSec = 110f;    // [未核实] ground body horizontal chase speed

    // Mini Bean (8820007 / 8820107) attack cooldowns & damage.
    public const int MiniBeanStartCdMs = 2_000;
    public const int MiniBeanAttackCdMs = 4_000;
    public const int MiniBeanA1Pct = 15;
    public const int MiniBeanA2Pct = 20;

    public static byte ReflectFlagFor(int mobId) => mobId switch
    {
        RexMob => FlagReflectRex,
        HuginMob => FlagReflectHugin,
        MuninMob => FlagReflectMunin,
        ArielMob => FlagReflectAriel,
        BodyMob => FlagReflectBody,
        _ => 0,
    };

    // Exact animation durations from assets/mob/8820212.json so ground body locks movement/chasing during attacks & skills.
    // Note: A3 animation lock is 2400ms while its warning/hit PendingAttack settles at 4250ms.
    public static int BodyAnimLockMs(string action) => action switch
    {
        "attack1" => 1_800,
        "attack2" => 2_880,
        "attack3" => 2_400,
        "attack4" => 2_520,
        "skill1" => 2_280,
        "skill3" => 2_880,
        "skill4" => 4_770,
        "skill5" => 6_120,
        "skill6" => 2_280, // 600ms telegraph + 1680ms skillAfter6
        "skill7" => 4_200,
        _ => 0,
    };

    // Maps Chaos Pink Bean mobs & actions to the 16 exported cpb_* SFX keys in SoundKey.Sfx.
    public static string? ActionSfxKey(int mobId, string action) => mobId switch
    {
        BodyMob => action switch
        {
            "attack1" => "cpb_body_atk1",
            "attack2" => "cpb_body_atk2",
            "attack3" => "cpb_body_atk3",
            "attack4" => "cpb_body_atk4",
            _ => null,
        },
        SolomonMob when action.StartsWith("attack", StringComparison.Ordinal) => "cpb_solomon_atk",
        RexMob when action.StartsWith("attack", StringComparison.Ordinal) || action == "skill1" => "cpb_rex_atk",
        HuginMob when action.StartsWith("attack", StringComparison.Ordinal) || action.StartsWith("skill", StringComparison.Ordinal) => "cpb_hugin_atk",
        MuninMob when action.StartsWith("attack", StringComparison.Ordinal) || action.StartsWith("skill", StringComparison.Ordinal) => "cpb_munin_atk",
        ArielMob when action.StartsWith("attack", StringComparison.Ordinal) || action.StartsWith("skill", StringComparison.Ordinal) => "cpb_ariel_atk",
        _ => null,
    };

    public static string? DieSfxKey(int mobId) => mobId switch
    {
        ThroneMob => "cpb_throne_die",
        BodyMob => "cpb_body_die",
        SolomonMob => "cpb_solomon_die",
        RexMob => "cpb_rex_die",
        HuginMob => "cpb_hugin_die",
        MuninMob => "cpb_munin_die",
        ArielMob => "cpb_ariel_die",
        _ => null,
    };

    // Picks attackCount unique column centers from [start .. start+areaCount-1] around anchorX.
    public static int[] PickColumnXs(int anchorX, int start, int areaCount, int attackCount, int colWidth, Random rng)
    {
        int count = Math.Clamp(attackCount, 0, Math.Max(0, areaCount));
        if (count == 0) return Array.Empty<int>();
        var pool = new List<int>(areaCount);
        for (int i = 0; i < areaCount; i++)
            pool.Add(anchorX + (start + i) * colWidth);
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        return pool.Take(count).OrderBy(x => x).ToArray();
    }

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
