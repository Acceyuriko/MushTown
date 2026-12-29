using MushTown.Shared;

namespace MushTown.Server;

// Chaos Papulatus (220080300) room fight state:
// CPAP-1 reactor/phase chain + CPAP-2 independent room mechanisms (6 cranes, 4 blocking laser pairs, alarm/clockwork rain).
public sealed class PapulatusFight
{
    public enum CranePhase { IdleUp, MoveDown, IdleDown, MoveUp }

    public sealed class CraneState
    {
        public CranePhase Phase = CranePhase.IdleUp;
        public int PhaseMs;
        public float OffsetY;
        public int HolderPlayerId = -1;
        public int HoldLeftMs;
    }

    public int Map { get; }
    public bool ReactorTriggered { get; internal set; }
    public int OrbUid { get; internal set; }
    public int OrbTimerMs { get; internal set; }
    public bool Phase1Started { get; internal set; } // single-shot guard preventing orb kill + timeout double-spawn
    public int Phase1Uid { get; internal set; }
    public int Phase2Uid { get; internal set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }

    // CPAP-4 sleep/heal wheel sets this true to pause lasers & alarm while cranes continue running.
    public bool PauseLaserAndAlarm { get; set; }

    // Six ceiling cranes (indices match PapulatusData.Cranes)
    public CraneState[] Cranes { get; } = Enumerable.Range(0, PapulatusData.Cranes.Length).Select(_ => new CraneState()).ToArray();
    public Dictionary<int, int> CraneReleaseCds { get; } = new(); // playerId -> remaining release immunity ms (700ms)

    // Four paired lasers (one active pair at a time)
    public int ActiveLaserPair { get; internal set; } = -1;
    public int LaserCycleIdx { get; internal set; }
    public int LaserCooldownMs { get; internal set; } = PapulatusData.LaserStartCooldownMs;
    public int LaserTimeLeftMs { get; internal set; }
    public float LaserAngle0 { get; internal set; }
    public float LaserAngle1 { get; internal set; }
    public float LaserLen0 { get; internal set; } = PapulatusData.LaserRbX;
    public float LaserLen1 { get; internal set; } = PapulatusData.LaserRbX;
    public int LaserBlock0 { get; internal set; } = -1;
    public int LaserBlock1 { get; internal set; } = -1;
    public bool LaserExplodedThisPair { get; internal set; }
    public int LaserExplosionMs { get; internal set; }

    // Alarm (120s cycle, 30s active, 10%/s damage, 6s potion CD, alternating atom_60/61 clockwork rain)
    public int AlarmCooldownMs { get; internal set; } = PapulatusData.AlarmIntervalMs;
    public int AlarmLeftMs { get; internal set; }
    public int AlarmTickAccMs { get; internal set; }
    public int ClockworkSpawnCdMs { get; internal set; } = PapulatusData.ClockworkSpawnIntervalMs;
    public int ClockworkIndex { get; internal set; }
    public HashSet<int> ClockworkHazardUids { get; } = new();
    public Random Rng { get; set; } = new();
    internal int BroadcastCdMs;

    public PapulatusFight(int map) => Map = map;

    public int BossMobId => Phase2Uid != 0 ? PapulatusData.Phase2Mob
        : Phase1Uid != 0 ? PapulatusData.Phase1Mob
        : OrbUid != 0 ? PapulatusData.OrbMob
        : 0;

    public int BossStage => Phase2Uid != 0 ? 2 : Phase1Uid != 0 ? 1 : 0;
    public byte BossFlags => ReactorTriggered ? PapulatusData.FlagReactorHidden : (byte)0;

    public bool IsOrbUid(int uid) => OrbUid != 0 && uid == OrbUid;
    public bool IsPhase1Uid(int uid) => Phase1Uid != 0 && uid == Phase1Uid;
    public bool IsPhase2Uid(int uid) => Phase2Uid != 0 && uid == Phase2Uid;
    public bool IsOwnedMobUid(int uid) => IsOrbUid(uid) || IsPhase1Uid(uid) || IsPhase2Uid(uid);

    public bool IsPlayerGrabbed(int playerId) => Cranes.Any(c => c.HolderPlayerId == playerId);

    public PapulatusRoomEvent ToRoomEvent() => new(
        Map,
        Cranes.Select(c => (short)Math.Round(c.OffsetY)).ToArray(),
        Cranes.Select(c => c.HolderPlayerId).ToArray(),
        (sbyte)ActiveLaserPair,
        LaserAngle0,
        LaserAngle1,
        LaserLen0,
        LaserLen1,
        LaserBlock0,
        LaserBlock1,
        AlarmLeftMs,
        LaserExplosionMs);

    public void Clear() => Cleared = true;
    public void Fail() => Failed = true;
}
