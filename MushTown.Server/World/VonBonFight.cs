using MushTown.Shared;

namespace MushTown.Server;

// Chaos Von Bon (8910000 boss + 8910001 realm soul) fight state on maps 105200510 / 105200520 (CRA-C3).
public sealed class VonBonFight
{
    public sealed class PendingAttack
    {
        public int MobUid;
        public int AttackIndex;
        public int DelayMs;
        public float X;
        public float Y;
        public bool FacingRight;
    }

    public sealed class ActiveCrack
    {
        public int HazardUid;
        public float X;
        public int LeftMs;
        public int DeltaSecPerSec; // +15 (191/1) or -15 (191/2)
        public int TickMs;
    }

    public sealed class ActiveOrb
    {
        public int HazardUid;
        public float X;
        public float Y;
        public float Dir; // -1 or +1
        public float LeftMs;
        public HashSet<int> HitPlayers = new();
    }

    public sealed class ShadowMark
    {
        public int HazardUid;
        public int PlayerId;
        public float MarkX;
        public int LeftMs;
    }

    public sealed class TornadoStep
    {
        public int Step;       // 3..7 (action 4..8)
        public int DelayMs;
        public float X;
        public float Y;
    }

    public static readonly int[] TornadoLockMs = { 1_260, 900, 900, 900, 1_080 };
    public static readonly int[] TornadoAfterMs = { 810, 120, 120, 120, 120 };

    public int Map { get; }
    public int Phase { get; private set; } = 1; // 1=normal(>71), 2=stomp/shadow(<=71), 3=collapse(<=41), 4=tornado(<=11), 0=ended
    public int BossUid { get; set; }
    public int SoulUid { get; set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }
    public Random Rng { get; }

    public int ActionBusyMs { get; set; }
    public int SwingCdMs { get; set; }
    public int BallCdMs { get; set; } = 3_000;
    public int StompCdMs { get; set; } = 8_000;
    public int ShadowCdMs { get; set; } = CraData.VonBonShadowIntervalMs;
    public int CrackCdMs { get; set; } = CraData.VonBonCrackIntervalMs;
    public int CollapseCdMs { get; set; } = CraData.VonBonCollapseIntervalMs;
    public int TeleportCdMs { get; set; } = CraData.VonBonTeleportCdMs;
    public int ClockDropCdMs { get; set; } = CraData.VonBonClockIntervalMs;

    // Ground stomp invincibility flag (Wiki: invincible while jumping/stomping).
    public int StompInvincibleLeftMs { get; set; }

    // Space-Time Collapse state (Pt01..Pt09 open, 8910001 active in 105200520).
    public bool CollapseActive { get; set; }
    public int CollapsePortalIdx { get; set; } // 1..9: single open Pt0x portal during Space-Time Collapse
    public int CollapseLeftMs { get; set; }
    public int CollapseHazardUid { get; set; }
    public int VulnerableLeftMs { get; set; }

    // Soul melee cooldown, 2s entry grace buffer, and 700ms attack1 windup in 105200520.
    public int SoulSwingCdMs { get; set; }
    public int SoulSwingWindupMs { get; set; }
    public bool SoulOccupied { get; set; }

    // Active effects / queued attacks.
    public List<PendingAttack> PendingAttacks { get; } = new();
    public List<ActiveCrack> Cracks { get; } = new();
    public List<ActiveOrb> Orbs { get; } = new();
    public List<ShadowMark> Shadows { get; } = new();
    public TornadoStep? ActiveTornado { get; set; }

    public VonBonFight(int map, Random? rng = null)
    {
        Map = map;
        Rng = rng ?? new Random();
    }

    public byte BossFlags => (byte)(
        (CollapseActive ? CraData.VonBonCollapseFlags(CollapsePortalIdx) : 0) |
        (VulnerableLeftMs > 0 ? CraData.VonBonFlagVulnerable : 0));

    public int UpdatePhaseFromHp(long hp, long maxHp)
    {
        if (Phase == 0 || maxHp <= 0) return Phase;
        double pct = hp * 100.0 / maxHp;
        int next = pct <= CraData.VonBonTornadoHpPct ? 4
            : pct <= CraData.VonBonCollapseHpPct ? 3
            : pct <= CraData.VonBonStompHpPct ? 2
            : 1;
        if (next > Phase) Phase = next;
        return Phase;
    }

    public void Clear()
    {
        Phase = 0;
        Cleared = true;
        BossUid = 0;
        SoulUid = 0;
        SoulOccupied = false;
        SoulSwingWindupMs = 0;
        CollapseActive = false;
        PendingAttacks.Clear();
        Cracks.Clear();
        Orbs.Clear();
        Shadows.Clear();
        ActiveTornado = null;
    }

    public void Fail()
    {
        Phase = 0;
        Failed = true;
        BossUid = 0;
        SoulUid = 0;
        SoulOccupied = false;
        SoulSwingWindupMs = 0;
        CollapseActive = false;
        PendingAttacks.Clear();
        Cracks.Clear();
        Orbs.Clear();
        Shadows.Clear();
        ActiveTornado = null;
    }
}
