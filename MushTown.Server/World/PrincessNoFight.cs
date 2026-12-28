using MushTown.Shared;

namespace MushTown.Server;

// Princess No (9450022) battle state, PatternSystem 8000/00 scheduler (PNO-2),
// and Eight Trigrams state machine (PNO-3).
public sealed class PrincessNoFight
{
    public enum PendingKind
    {
        FlamethrowerTick,
        WaterStrikeTick,
        PurpleDetonate,
        TeleportAppear,
        TeleportHit,
    }

    public sealed class PendingAttack
    {
        public PendingKind Kind;
        public string PatternCode = "";
        public int DelayMs;
        public int DamagePct;
        public float OriginX;
        public float OriginY;
        public bool FacingRight;
        public int WarnHazardUid;
        public int PurpleRemaining; // remaining follow-up purple circles to spawn on detonation
    }

    public int Map { get; }
    public int BossUid { get; internal set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }

    public PrincessNoData.PatternTable Table { get; }
    public PrincessNoData.TrigramTable Trigrams { get; }
    public Random Rng { get; set; } = new();

    public int GlobalCdMs { get; internal set; }
    public int ActionBusyMs { get; internal set; }
    public Dictionary<string, int> PatternCds { get; } = new();
    public List<PendingAttack> PendingAttacks { get; } = new();
    public HashSet<int> ActiveHazardUids { get; } = new();

    // Eight Trigrams (0..4): Inactive / Stopable / Active + hold progress.
    public byte[] TrigramStates { get; } = new byte[5];
    public int[] TrigramTimersMs { get; } = new int[5];
    public int TrigramActivateCdMs { get; internal set; }
    public int HolderPlayerId { get; internal set; } = -1; // -1 = nobody (local single-player id is 0)
    public int HoldTrigramIndex { get; internal set; } = -1;
    public int HoldMs { get; internal set; }
    public HashSet<int> HoldingPlayers { get; } = new();

    public PrincessNoFight(int map, PrincessNoData.PatternTable table, PrincessNoData.TrigramTable trigrams)
    {
        Map = map;
        Table = table;
        Trigrams = trigrams;
        GlobalCdMs = table.StartCooltimeMs;
        TrigramActivateCdMs = trigrams.ActivateIntervalMs;
        foreach (var p in table.Patterns)
            PatternCds[p.Code] = p.StartCooltimeMs;
    }

    public bool IsBossUid(int uid) => BossUid != 0 && uid == BossUid;
    internal void Clear() => Cleared = true;
    internal void Fail() => Failed = true;

    public ushort PackedTrigramStates() => PrincessNoData.PackTrigramStates(TrigramStates);

    public PnoTrigramEvent ToTrigramEvent(sbyte noticeIndex = -1) =>
        new(Map, PackedTrigramStates(), HolderPlayerId, (sbyte)HoldTrigramIndex, HoldMs, Trigrams.KeyDownHoldTimeMs, noticeIndex);

    public void ClearHold()
    {
        HolderPlayerId = -1;
        HoldTrigramIndex = -1;
        HoldMs = 0;
    }

    public static (float Left, float Top, float Right, float Bottom) PatternBox(
        PrincessNoData.PatternDef def, float originX, float originY, bool facingRight)
    {
        // Raw art faces left: mirror horizontally when facing right.
        float left = facingRight ? originX - def.RbX : originX + def.LtX;
        float right = facingRight ? originX - def.LtX : originX + def.RbX;
        return (Math.Min(left, right), originY + def.LtY, Math.Max(left, right), originY + def.RbY);
    }

    public static bool OverlapsPlayer(
        (float Left, float Top, float Right, float Bottom) box, float px, float py, bool prone)
    {
        var ch = CharaBox.At(px, py, prone);
        return ch.Right >= box.Left && ch.Left <= box.Right && ch.Bottom >= box.Top && ch.Top <= box.Bottom;
    }

    public static float ClampTeleportX(float x) =>
        Math.Clamp(x, PrincessNoData.BattleGroundLeftX, PrincessNoData.BattleGroundRightX);
}
