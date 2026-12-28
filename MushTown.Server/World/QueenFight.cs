using MushTown.Shared;

namespace MushTown.Server;

// Chaos Crimson Queen fight state on map 105200710 (CRA-C5).
// Only 3 faces exist: Wrath 8920002 (starts), Smile 8920000, Joy 8920001 (8920003 does not exist).
// All 3 faces share one 140B HP pool and rotate every 35s; killing Queen spawns chest 8920006 (30,000 / 1,000 = 30 hits).
public sealed class QueenFight
{
    public sealed class PendingAttack
    {
        public int MobUid;
        public int FaceMobId;
        public int Kind; // 0=claw(attack1), 1=flameBreath(Wrath attack2), 2=inhale(Joy attack2..6)
        public int DelayMs;
        public int HitsLeft = 1;
        public int HitIntervalMs = 200;
        public float X;
        public float Y;
        public bool FacingRight;
    }

    public sealed class ActiveHeart
    {
        public int Uid;
        public int LeftMs = CraData.QueenHeartLifetimeMs;
        public float Vy = -25f;
    }

    public sealed class ActiveBlackHole
    {
        public int HazardUid;
        public float X;
        public int LeftMs;
    }

    public static readonly int[] FaceOrder = { CraData.QueenWrathMob, CraData.QueenSmileMob, CraData.QueenJoyMob };

    public int Map { get; }
    public int Phase { get; private set; } = 1; // 1=active 3-face fight, 2=chest 8920006, 0=ended
    public int ReactorHits { get; set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }
    public Random Rng { get; }

    public int BossUid { get; set; }
    public int FaceMobId { get; set; } = CraData.QueenWrathMob;
    public int FaceRotateLeftMs { get; set; } = CraData.QueenFaceRotateMs;
    public int ActionBusyMs { get; set; } = CraData.QueenRegenMs;

    // Shared & per-face cooldowns.
    public int ClawCdMs { get; set; }
    public int FlameBreathCdMs { get; set; } = CraData.QueenFlameBreathCdMs;
    public int BurnCdMs { get; set; } = CraData.QueenBurnIntervalMs;
    public int MirrorCdMs { get; set; }
    public int MirrorSeduceCdMs { get; set; } = CraData.QueenMirrorSeduceIntervalMs;
    public int HeartCdMs { get; set; }
    public int BlackHoleCdMs { get; set; }
    public int InhaleCdMs { get; set; } = CraData.QueenInhaleCdMs;

    // Joy inhale animation chain (attack2 -> 3 -> 4 -> 5 -> 6).
    public int InhaleNextAction { get; set; }
    public int InhaleStepMs { get; set; }
    public bool InhaleFacingRight { get; set; }

    // Active summons / hazards.
    public int MirrorUid { get; set; }
    public int SeducedPlayerId { get; set; }
    public List<ActiveHeart> Hearts { get; } = new();
    public List<ActiveBlackHole> BlackHoles { get; } = new();
    public List<PendingAttack> PendingAttacks { get; } = new();

    public QueenFight(int map, Random? rng = null)
    {
        Map = map;
        Rng = rng ?? new Random();
    }

    public bool IsBossUid(int uid) => uid > 0 && uid == BossUid;

    public bool IsOwnedMobUid(int uid) =>
        uid > 0 && (uid == BossUid || uid == MirrorUid || Hearts.Any(h => h.Uid == uid));

    public int NextFaceMobId()
    {
        int cur = Array.IndexOf(FaceOrder, FaceMobId);
        return FaceOrder[(cur + 1) % FaceOrder.Length];
    }

    public void EnterChest(int chestUid)
    {
        Phase = 2;
        BossUid = chestUid;
        FaceMobId = CraData.QueenChestMob;
        MirrorUid = 0;
        SeducedPlayerId = 0;
        Hearts.Clear();
        BlackHoles.Clear();
        PendingAttacks.Clear();
        InhaleNextAction = 0;
        InhaleStepMs = 0;
    }

    public void Clear()
    {
        Phase = 0;
        Cleared = true;
        BossUid = 0;
        MirrorUid = 0;
        SeducedPlayerId = 0;
        Hearts.Clear();
        BlackHoles.Clear();
        PendingAttacks.Clear();
        InhaleNextAction = 0;
        InhaleStepMs = 0;
    }

    public void Fail()
    {
        Phase = 0;
        Failed = true;
        BossUid = 0;
        MirrorUid = 0;
        SeducedPlayerId = 0;
        Hearts.Clear();
        BlackHoles.Clear();
        PendingAttacks.Clear();
        InhaleNextAction = 0;
        InhaleStepMs = 0;
    }
}
