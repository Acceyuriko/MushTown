namespace MushTown.Shared;

// Princess No Normal (Weekly, BossParty family 18, difficulty 1) shared constants (PNO-1..PNO-5).
// Route: Hieizan Temple Plaza (811000999) -> Waiting Room (811002000, 10m) -> Temple 5th Floor (811000500, 30m).
// Old floors 811000100..400 and effect coupon 2432758 are intentionally skipped per user decision (2026-12-28).
public static class PrincessNoData
{
    public const int LobbyMap = 811000999;   // Hieizan Temple Plaza
    public const int WaitingMap = 811002000; // Princess No Waiting Map (10m staging, shares room with BattleMap)
    public const int BattleMap = 811000500;  // Temple 5th Floor (30m fight)

    public const int Family = 18;
    public const int NormalDifficulty = 1;

    public const int LobbyNpc = 9130100;        // Ayame (Plaza -> opens Boss Entry window)
    public const int WaitingNpc = 9270325;      // Ayame (Waiting room -> Enter 5th Floor / Leave)
    public const int GateNpc = 9401486;         // Door (5th Floor exit to Plaza)
    public const int IgnoredDummyMob = 9834610; // Waiting room straw dummies (skipped during export)

    public const int BossMob = 9450022;                // Princess No
    public const long BossMaxHp = 500_000_000_000L;    // 500B (Wiki Normal; WZ 271 finalmaxHP is 200B, user decision 2026-12-28)
    public const int GoldfishMob = 9450004;            // Mikagami (NH0 cyan trigram summon)
    public const int GoldfishFixDamR = 20;             // WZ info/attack/0/fixDamR = 20 (Wiki notes 50%; WZ wins for PNO-4)
    public const int RenkaMob = 9450010;               // Renka (NH1 pink trigram summon)
    public const int OuraShogunMob = 9450014;          // Oura Shogun (NH2 cyan trigram summon)
    public const int MirokuMob = 9450020;              // Miroku (NH3 pink trigram summon)
    public const int EelMob = 9450053;                 // Princess No's Summon (penalty eel, cross-links 9450011)

    public const int ChairId = 3010864;                // Princess No Chair

    // PNO-5: drops, 15-piece secondary exchange, Sengoku Treasure Set (473), Heroic crystal pricing.
    public const int PieceCaptivating = 2630594;       // 15x -> Lv140 Magician secondary (1352236/246/256)
    public const int PieceCost = 15;
    public const long CrystalPrice = 81_000_000L;      // GMS v273 Heroic Normal Princess No (16.2M x 5)
    public const int SengokuSetId = 473;               // Sengoku Treasure Set (2/3 pc: Damage +3% / +6% = +9%)
    public const int KannaRingId = 1113155;            // Kanna's Treasure (Ring)
    public const int AyameBeltId = 1132275;            // Ayame's Treasure (Belt)
    public const int HayatoShoulderId = 1152171;       // Hayato's Treasure (Shoulder)
    public static readonly int[] SecondaryMageRewards = { 1352236, 1352246, 1352256 };
    public static readonly int[] SengokuEquipIds = { KannaRingId, AyameBeltId, HayatoShoulderId };
    public static readonly int[] EquipIds = { KannaRingId, AyameBeltId, HayatoShoulderId, 1352236, 1352246, 1352256 };
    public static readonly int[] DropConsumeIds = { PieceCaptivating, 2710029, 2710030, 2049401, 2049400, 2710028, 2870761 }; // Power Elixir 2000005 is exported by ExportPotions (keeps HpR/MpR/Price); no Soul Enchanter 2590006
    public static readonly int[] DropEtcIds = { 4001832 }; // 4001928 & 4021031 already exported elsewhere
    public static bool IsPiece(int itemId) => itemId == PieceCaptivating;

    public const int WaitingTimeLimitMs = 10 * 60 * 1000; // 10 min waiting room countdown (does not eat fight time)
    public const int TimeLimitMs = 30 * 60 * 1000;        // 30 min battle countdown (Wiki)
    public const int MaxDeaths = 5;                       // 5 death counts (Wiki)
    public const int PotionCooldownSec = 5;               // WZ 811000500 consumeItemCoolTime = 5
    public const int ReviveInvincibleMs = 2000;           // WZ 811000500 ReviveCurFieldOfNoTransferNotDamaged = 2000
    public const int ReviveX = -594;
    public const int ReviveY = -235;
    public const int BossStartX = 200;                    // [未核实] initial spawn X on main ground [-687, 677]
    public const int BossGroundY = -205;                  // WZ 811000500 foothold/4/0 y = -205
    public const int BattleLeftX = -685;                  // WZ VRLeft
    public const int BattleRightX = 675;                  // WZ VRRight
    public const int BattleGroundLeftX = -687;            // WZ 811000500 foothold/4/0/1 x1
    public const int BattleGroundRightX = 677;            // WZ 811000500 foothold/4/0/2 x2

    // PatternSystem 8000/00 multi-hit counts & timings (verified against Wiki Battle Overview & WZ 271 patterns.json).
    public const int FlamethrowerHits = 6;                // 000: 10% every 250ms (X=250) x6
    public const int WaterStrikeHits = 3;                 // 001: 20% every 400ms (X=400) x3
    public const int PurpleExplosionsCount = 3;           // 002: Y=3, 40% every 1500ms (X=1500)
    public const int TeleportAppearMs = 800;              // 003: seSound/1/playDelay = 800 (skill4 -> skillAfter4)

    // PNO-4 summons & 004 Sakura Shower (WZ 271 assets/mob/*.json + patterns.json + plans/2026-12-28-princess-no.md).
    public const string SakuraPatternCode = "004";
    public const int SakuraDurationMs = 4_000;            // 004 y = 4000 (boss takes 1 damage per hit during cast)
    public const int SakuraHitDelayMs = 3_000;            // 004 attackDelay = 3000
    public const int SakuraDamPct = 200;                  // 004 fixDamR = 200
    public const int GeneralRemoveAfterMs = 5_000;        // 9450004/010/014/020 removeAfter = 5s
    public const int GeneralAttackCdMs = 10_000;          // 9450004/010/014/020 cooltime = 10s
    public const int EelRemoveAfterMs = 15_000;           // 9450053 removeAfter = 15s
    public const int EelAttackCdMs = 3_000;               // 9450053 cooltime = 3s
    public const int EelAttackDelayMs = 450;              // 9450053 attackAfter = 450ms
    public const int EelDamPct = 10;                      // 9450053 fixDamR = 10
    public const int EelMaxAlive = 9;                     // cap simultaneous eels to avoid runaway stacking
    public const string GoldfishBallArt = "pno_goldfish_ball";
    public const float GoldfishBallSpeedPxPerSec = 500f;  // 9450004 bulletSpeed = 500
    public const int GoldfishStunMs = 3_000;              // MobSkill 123/57 = 3s
    public const int RenkaWeaknessMs = 4_000;             // MobSkill 122/27 = 4s
    public const int MirokuStunMs = 4_000;                // MobSkill 123/113 = 4s (ignoreResist=1)

    // Eight Trigrams states (Etc/BossNohime.img/EightTrigrams/0..4).
    public const byte TrigramInactive = 0;
    public const byte TrigramStopable = 1;
    public const byte TrigramActive = 2;
    public const string TrigramDispelledNotice = "Eight Trigrams seal dispelled!";

    public static ushort PackTrigramStates(ReadOnlySpan<byte> states)
    {
        ushort packed = 0;
        int count = Math.Min(5, states.Length);
        for (int i = 0; i < count; i++)
            packed |= (ushort)((states[i] & 0x3) << (i * 2));
        return packed;
    }

    public static byte UnpackTrigramState(ushort packed, int index) =>
        (byte)((packed >> (index * 2)) & 0x3);

    public static byte TrigramPlatformMask(ushort packed)
    {
        byte mask = 0;
        for (int i = 0; i < 5; i++)
            if (UnpackTrigramState(packed, i) != TrigramInactive)
                mask |= (byte)(1 << i);
        return mask;
    }

    public static TrigramPlatform? TrigramForSn(int sn)
    {
        if (sn <= 0) return null;
        foreach (var tp in TrigramPlatforms)
            if (tp.Sn == sn) return tp;
        return null;
    }

    public sealed class TrigramTable
    {
        public int ActivateIntervalMs { get; set; }
        public int ActiveTimeMs { get; set; }
        public int ActiveTimeByHpMs { get; set; }
        public int KeyDownAbleTimeMs { get; set; }
        public int KeyDownHoldTimeMs { get; set; }
        public int PenaltyMobId { get; set; }
        public int PenaltyMobCount { get; set; }
        public List<int> HpRates { get; set; } = new();
        public int WeatherType { get; set; }
        public int WeatherDurationMs { get; set; }
        public List<string> WeatherMessages { get; set; } = new();
        public List<TrigramDef> Trigrams { get; set; } = new();
    }

    public sealed class TrigramDef
    {
        public int Index { get; set; }
        public int PosX { get; set; }
        public int PosY { get; set; }
        public int LtX { get; set; }
        public int LtY { get; set; }
        public int RbX { get; set; }
        public int RbY { get; set; }
        public int SummonMobId { get; set; }
        public int SummonCooltimeMs { get; set; }
        public List<TrigramPos> SummonPositions { get; set; } = new();
        public Dictionary<string, UiFramesData> States { get; set; } = new();

        // Player feet inside trigram LT..RB (NH0..NH4 sit 9..18px below RB.y in WZ 271; +30px covers every platform surface).
        public bool ContainsPlayer(float px, float py) =>
            px >= LtX && px <= RbX && py >= LtY && py <= RbY + 30;
    }

    public sealed class TrigramPos
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public static string PatternSfxKey(string patternCode, string seName) => (patternCode, seName) switch
    {
        ("000", "Attack1") => "pno_000_atk",
        ("001", "Attack1") => "pno_001_atk",
        ("002", "Attack1") => "pno_002_atk",
        ("002", "End") => "pno_002_end",
        ("003", "Pre") => "pno_003_pre",
        ("003", "Attack1") => "pno_003_atk",
        ("004", "Attack1") => "pno_004_atk",
        _ => "",
    };

    public static string ActionSfxKey(string action) => action switch
    {
        "skill1" => "pno_000_atk",
        "skill2" => "pno_001_atk",
        "skill3" => "pno_002_atk",
        "skill4" => "pno_003_pre",
        "skillAfter4" => "pno_003_atk",
        "skill5" => "pno_004_atk",
        _ => "",
    };

    public static readonly string[] PatternEffectSheets =
    {
        "pno/fx_000_hit",
        "pno/fx_001_hit",
        "pno/fx_002_hit",
        "pno/fx_002_pre",
        "pno/fx_002_attack",
        "pno/fx_003_hit",
        "pno/fx_004_hit",
        "pno/fx_004_screen",
    };

    public sealed class PatternTable
    {
        public int Category { get; set; }
        public int StartCooltimeMs { get; set; }
        public int GlobalCooltimeMs { get; set; }
        public List<PatternDef> Patterns { get; set; } = new();

        public PatternDef? Find(string code) => Patterns.FirstOrDefault(p => p.Code == code);
    }

    public sealed class PatternDef
    {
        public string Code { get; set; } = "";
        public int StartCooltimeMs { get; set; }
        public int CooltimeMs { get; set; }
        public int AttackDelayMs { get; set; }
        public int FixDamR { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Q { get; set; }
        public int LtX { get; set; }
        public int LtY { get; set; }
        public int RbX { get; set; }
        public int RbY { get; set; }
        public List<string> Actions { get; set; } = new();
        public List<PatternSeSound> SeSounds { get; set; } = new();
        public bool NeedTargetInAttackRange { get; set; }
        public int Priority { get; set; }
    }

    public sealed class PatternSeSound
    {
        public string Key { get; set; } = "";
        public string Name { get; set; } = "";
        public int DelayMs { get; set; }
    }

    public sealed record TrigramPlatform(int Index, string Name, int Sn, int X1, int X2, int Y, int SummonMobId);

    // WZ 811000500 dynamic/name/SN0 <-> foothold/4/* <-> Etc/BossNohime.img/EightTrigrams/0..4.
    public static readonly TrigramPlatform[] TrigramPlatforms =
    {
        new(0, "NH0", 6, -583, -263, -569, GoldfishMob),   // 10 o'clock cyan
        new(1, "NH1", 3, -674, -354, -389, RenkaMob),      // 9 o'clock pink
        new(2, "NH2", 7, 262, 582, -571, OuraShogunMob),   // 2 o'clock cyan
        new(3, "NH3", 4, 347, 667, -390, MirokuMob),       // 3 o'clock pink
        new(4, "NH4", 5, -260, 266, -682, 0),              // 12 o'clock black (enables 004 Sakura Shower, no summon)
    };

    public static readonly int[] AllMaps = { LobbyMap, WaitingMap, BattleMap };
    public static readonly int[] MobIds = { BossMob, GoldfishMob, RenkaMob, OuraShogunMob, MirokuMob, EelMob };
    public static readonly int[] NpcIds = { LobbyNpc, WaitingNpc, GateNpc };

    public static bool IsPrincessNoMap(int mapId) => mapId is LobbyMap or WaitingMap or BattleMap;
    public static bool IsWaitingOrBattleMap(int mapId) => mapId is WaitingMap or BattleMap;
    public static bool IsGateNpc(int npcId) => npcId == GateNpc;
}
