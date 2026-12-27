using MushTown.Shared;

namespace MushTown.Server;

// Chaos Vellum fight state on map 105200810 (CRA-C6, WZ 271).
// Implements the 16-attack chain state machine (attack1..attack16), burrowed invincibility,
// 5s stalactites (debuff_stone), tail summons (8930001), poison spray (attack13..16),
// and <=41% corner deep breath laser (170/13 + attack9..12).
public sealed class VellumFight
{
    public sealed class PendingAttack
    {
        public int AttackIndex; // WZ Attacks[] index 0..15 (action = attack{Index+1})
        public int DelayMs;
        public float X;
        public float Y;
        public bool FacingRight;
        public bool IsPoisonWarning;
        public bool IsDeepBreath;
        public int[]? AreaXs;
    }

    public sealed class ActiveTail
    {
        public int Uid;
        public int HitDelayMs = CraData.VellumTailAfterMs;
        public int LeftMs = CraData.VellumTailLockMs;
        public bool HitDone;
        public float X;
    }

    public sealed class PendingTail
    {
        public int DelayMs = CraData.VellumTailSummonDelayMs;
        public float X;
    }

    public int Map { get; }
    public int Phase { get; private set; } = 1; // 1=100..82%, 2=<=81% leap, 3=<=61% poison, 4=<=41% deep breath, 0=ended
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }
    public Random Rng { get; }

    public int BossUid { get; set; }
    public bool Burrowed { get; set; } = true;
    public int BurrowLeftMs { get; set; } = 1_200;
    public int ActionBusyMs { get; set; }
    public int CurrentChainIndex { get; set; } = -1; // -1 when idle/burrowed
    public int NextChainIndex { get; set; } = -1;
    public int NextChainDelayMs { get; set; }
    public bool DeepBreathWarn { get; set; }

    // Cooldowns.
    public int FullEmergeCdMs { get; set; } = 2_000;
    public int PartialEmergeCdMs { get; set; }
    public int FireballCdMs { get; set; } = 8_000;
    public int LeapCdMs { get; set; } = 6_000;
    public int PoisonCdMs { get; set; } = 6_000;
    public int DeepBreathCdMs { get; set; } = 4_000;
    public int StoneCdMs { get; set; } = CraData.VellumStoneIntervalMs;

    public List<ActiveTail> Tails { get; } = new();
    public List<PendingTail> PendingTails { get; } = new();
    public List<PendingAttack> PendingAttacks { get; } = new();

    public VellumFight(int map, Random? rng = null)
    {
        Map = map;
        Rng = rng ?? new Random();
    }

    public byte BossFlags => (byte)(CraData.VellumFlagReactorHidden | (DeepBreathWarn ? CraData.VellumFlagDeepBreathWarn : 0));

    public bool IsBossUid(int uid) => uid > 0 && uid == BossUid;

    public bool IsOwnedMobUid(int uid) =>
        uid > 0 && (uid == BossUid || Tails.Any(t => t.Uid == uid));

    public void UpdatePhase(long hp, long maxHp)
    {
        if (Phase == 0 || maxHp <= 0) return;
        double pct = hp * 100.0 / maxHp;
        int target = pct <= CraData.VellumDeepBreathHpPct ? 4
            : pct <= CraData.VellumPoisonHpPct ? 3
            : pct <= CraData.VellumLeapHpPct ? 2
            : 1;
        if (target > Phase) Phase = target;
    }

    public void Clear()
    {
        Phase = 0;
        Cleared = true;
        BossUid = 0;
        Burrowed = false;
        DeepBreathWarn = false;
        CurrentChainIndex = -1;
        NextChainIndex = -1;
        Tails.Clear();
        PendingTails.Clear();
        PendingAttacks.Clear();
    }

    public void Fail()
    {
        Phase = 0;
        Failed = true;
        BossUid = 0;
        Burrowed = false;
        DeepBreathWarn = false;
        CurrentChainIndex = -1;
        NextChainIndex = -1;
        Tails.Clear();
        PendingTails.Clear();
        PendingAttacks.Clear();
    }
}
