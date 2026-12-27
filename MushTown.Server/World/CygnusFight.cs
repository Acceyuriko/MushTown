using MushTown.Shared;

namespace MushTown.Server;

// Normal Cygnus (8850011, 63B HP) fight state on map 271040100 + banish map 271040300 (CYG-2).
// Handles 6 body attacks (attack1..attack6), 11% self-heal (114/43), reverse bomb (171/1),
// Zombify (133/8), Ribbon Pig morph (172/1), and Banish (129/13 -> 271040300 Advanced Knights).
public sealed class CygnusFight
{
    public sealed class PendingAttack
    {
        public int AttackIndex; // 0..5 -> action attack1..attack6
        public int DelayMs;
        public float X;
        public float Y;
        public bool FacingRight;
        public int[]? AreaXs;
    }

    public sealed class ActiveOrb
    {
        public int HazardUid;
        public float X;
        public float Y;
        public float EndX;
        public bool FacingRight;
        public HashSet<int> HitPlayers { get; } = new();
    }

    public sealed class ActiveFire
    {
        public int HazardUid;
        public float X;
        public float Y;
        public int LeftMs = CygnusData.PhoenixFireDurationMs;
        public int TickMs;
    }

    public sealed class ActiveBomb
    {
        public int PlayerId;
        public int LeftMs = CygnusData.BombDurationMs;
        public int LastShownSec = -1;
    }

    public int Map { get; }
    public int Phase { get; private set; } = 1; // 1 = active, 0 = ended
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }
    public Random Rng { get; }

    public int BossUid { get; set; }
    public int ActionBusyMs { get; set; }

    // Attack cooldowns.
    public int Attack1CdMs { get; set; } = 3_000;
    public int Attack2CdMs { get; set; } = 1_500;
    public int Attack3CdMs { get; set; } = 8_000;
    public int Attack4CdMs { get; set; } = 12_000;
    public int Attack6CdMs { get; set; } = 10_000;

    // Skill cooldowns (from WZ mobskill.json; first-cast delays tuned so players experience them).
    public int HealCdMs { get; set; }
    public int BombCdMs { get; set; } = CygnusData.BombInitialCdMs;
    public int ZombifyCdMs { get; set; }
    public int PigCdMs { get; set; } = CygnusData.PigInitialCdMs;
    public int BanishCdMs { get; set; } = CygnusData.BanishInitialCdMs;

    // Summon ecology cooldowns & state (CYG-3).
    public int ShinsooCdMs { get; set; }
    public int SingleSummonCdMs { get; set; }
    public int BattleKnightCdMs { get; set; }
    public bool GroupSummoned { get; set; }
    public int SingleSummonCount { get; set; }

    public int ShinsooUid { get; set; }
    public int ShinsooHealCdMs { get; set; } = CygnusData.ShinsooHealCdMs;
    public int ShinsooShieldCdMs { get; set; }
    public int ShinsooShieldLeftMs { get; set; }

    public int GroupMihileUid { get; set; }
    public int MihileReflectCdMs { get; set; }
    public int MihileReflectLeftMs { get; set; }

    public List<PendingAttack> PendingAttacks { get; } = new();
    public List<ActiveOrb> Orbs { get; } = new();
    public List<ActiveFire> Fires { get; } = new();
    public Dictionary<int, ActiveBomb> Bombs { get; } = new();
    public List<int> BanishKnightUids { get; } = new();
    public List<int> SingleKnightUids { get; } = new();
    public List<int> GroupKnightUids { get; } = new();
    public List<int> BattleKnightUids { get; } = new();

    public byte BossFlags => (byte)(
        (BanishKnightUids.Count > 0 ? CygnusData.FlagBanishLocked : 0) |
        (ShinsooShieldLeftMs > 0 ? CygnusData.FlagShinsooShield : 0) |
        (MihileReflectLeftMs > 0 ? CygnusData.FlagMihileReflect : 0));

    public CygnusFight(int map, Random? rng = null)
    {
        Map = map;
        Rng = rng ?? new Random();
    }

    public bool IsBossUid(int uid) => uid > 0 && uid == BossUid;
    public bool IsBanishKnightUid(int uid) => uid > 0 && BanishKnightUids.Contains(uid);

    public void Clear()
    {
        Phase = 0;
        Cleared = true;
        BossUid = 0;
        ActionBusyMs = 0;
        ShinsooUid = 0;
        ShinsooShieldLeftMs = 0;
        GroupMihileUid = 0;
        MihileReflectLeftMs = 0;
        PendingAttacks.Clear();
        Orbs.Clear();
        Fires.Clear();
        Bombs.Clear();
        BanishKnightUids.Clear();
        SingleKnightUids.Clear();
        GroupKnightUids.Clear();
        BattleKnightUids.Clear();
    }

    public void Fail()
    {
        Phase = 0;
        Failed = true;
        BossUid = 0;
        ActionBusyMs = 0;
        ShinsooUid = 0;
        ShinsooShieldLeftMs = 0;
        GroupMihileUid = 0;
        MihileReflectLeftMs = 0;
        PendingAttacks.Clear();
        Orbs.Clear();
        Fires.Clear();
        Bombs.Clear();
        BanishKnightUids.Clear();
        SingleKnightUids.Clear();
        GroupKnightUids.Clear();
        BattleKnightUids.Clear();
    }
}
