using MushTown.Shared;

namespace MushTown.Server;

// Hard Gollux three-phase fight state on map 863010600 (T-20261223102906):
//   Phase 1 (9390600, 75B) -> Phase 2 (9390601, 75B) -> Phase 3 (9390602, 15B, 90s timer) -> Phase 0 (Cleared/Failed).
// Tracks Corrupted Veilstone Gamma (9390622) spawns, center-reach stacks (>=1 blocks re-entry, 5 wipes all),
// and the P3 90-second jewel countdown. Attacks and reward drops belong to T-20261223102907..09.
public sealed class GolluxFight
{
    public int Map { get; }
    public int Phase { get; private set; } = 1; // 1, 2, 3, or 0 when cleared/failed
    public int BossUid { get; set; }
    public int BossMobId => GolluxData.MobForPhase(Phase);
    public int Stacks { get; private set; }
    public int P3LeftMs { get; private set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }

    public HashSet<int> VeilstoneUids { get; } = new();

    private int _spawnTimerMs = GolluxData.VeilstoneSpawnIntervalMs;
    private bool _nextLeft = true;

    public bool AllowReentry => Stacks < GolluxData.BlockReentryStack && Phase is >= 1 and <= 3;

    public GolluxFight(int map) => Map = map;

    // Advance phase when the current head phase mob dies. Returns the new phase (2, 3, or 0 when cleared).
    public int AdvancePhase()
    {
        if (Phase == 1)
        {
            Phase = 2;
            return 2;
        }
        if (Phase == 2)
        {
            Phase = 3;
            P3LeftMs = GolluxData.P3TimeLimitMs;
            return 3;
        }
        if (Phase == 3)
        {
            Phase = 0;
            Cleared = true;
            BossUid = 0;
            return 0;
        }
        return Phase;
    }

    // Tick Veilstone spawn timer while players are present. Returns spawn X side when due, else null.
    public int? TickSpawn(int ms)
    {
        if (Phase is < 1 or > 3) return null;
        _spawnTimerMs -= ms;
        if (_spawnTimerMs > 0) return null;
        _spawnTimerMs += GolluxData.VeilstoneSpawnIntervalMs;
        int x = _nextLeft ? GolluxData.GroundLeftX + 60 : GolluxData.GroundRightX - 60;
        _nextLeft = !_nextLeft;
        return x;
    }

    // Tick P3 90-second timer. Returns true once on timeout (marks fight failed).
    public bool TickP3(int ms)
    {
        if (Phase != 3 || P3LeftMs <= 0) return false;
        P3LeftMs = Math.Max(0, P3LeftMs - ms);
        if (P3LeftMs > 0) return false;
        Phase = 0;
        Failed = true;
        BossUid = 0;
        return true;
    }

    // One Veilstone reached the center (x=0). Returns true when stacks reach MaxStacks (wipe all players).
    public bool RecordCenterHit()
    {
        if (Phase is < 1 or > 3) return false;
        Stacks = Math.Min(GolluxData.MaxStacks, Stacks + 1);
        return Stacks >= GolluxData.MaxStacks;
    }

    // Force end (e.g. room timeout or all deaths exhausted).
    public void Fail()
    {
        Phase = 0;
        Failed = true;
        BossUid = 0;
    }
}
