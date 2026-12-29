using MushTown.Shared;

namespace MushTown.Server;

// Chaos Papulatus (220080300) room fight state:
// CPAP-1 reactor/phase chain, CPAP-2 room mechanisms, CPAP-3 P1 attacks/cracks/dual-timer curse.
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

    public sealed class PendingP1Attack
    {
        public int SourceUid;
        public string Action = "";
        public int DelayMs;
        public int[] ColumnXs = Array.Empty<int>();
        public float OriginX;
        public float OriginY;
        public bool FacingRight;
    }

    public sealed class CrackInstance
    {
        public int Uid;
        public float X;
        public float Y;
        public int LifeLeftMs;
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
    public bool SleepRouletteActive { get; internal set; }
    public int RouletteCooldownMs { get; internal set; }
    public int RouletteLeftMs { get; internal set; }
    public short RouletteMinutes { get; internal set; }
    public byte RouletteSealedMask { get; internal set; }
    public byte[] RoulettePcts { get; internal set; } = new byte[PapulatusData.RouletteSectorCount];
    internal Dictionary<int, int> DarkstarSlots { get; } = new(); // live UID -> life index
    internal long[] DarkstarDueMs { get; } = new long[PapulatusData.DarkstarSpawns.Length];
    public IReadOnlyCollection<int> RouletteMobUids => DarkstarSlots.Keys;

    public int RouletteSector => PapulatusData.RouletteSectorOf(RouletteMinutes);

    // Reserved hook for CPAP-4 sleep/heal roulette.
    public void EnterSleepRoulette()
    {
        SleepRouletteActive = true;
        PauseLaserAndAlarm = true;
    }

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
    public int AlarmFinishLeftMs { get; internal set; }
    public bool CastingAlarm => AlarmLeftMs > 0 || AlarmFinishLeftMs > 0;
    internal (string Action, int ElapsedMs) AlarmPose => AlarmLeftMs > 0
        ? (PapulatusData.AlarmAction(BossMobId, false), PapulatusData.AlarmDurationMs - AlarmLeftMs)
        : (PapulatusData.AlarmAction(BossMobId, true), PapulatusData.AlarmFinishMs - AlarmFinishLeftMs);
    public int AlarmTickAccMs { get; internal set; }
    public int ClockworkSpawnCdMs { get; internal set; } = PapulatusData.ClockworkSpawnIntervalMs;
    public int ClockworkIndex { get; internal set; }
    public HashSet<int> ClockworkHazardUids { get; } = new();

    // CPAP-3 P1 Robot (8500021) AI, A1/A2 pending attacks, S5 cracks (8500014), & S1 dual-timer curse
    public int P1AnimLockMs { get; internal set; }
    public int P1ActionCdMs { get; internal set; } = PapulatusData.P1ActionCooldownMs;
    public int P1A1CdMs { get; internal set; } = 3_000;
    public int P1A2CdMs { get; internal set; } = 5_000;
    public int P1S5CdMs { get; internal set; } = 12_000;
    public int P1S1CdMs { get; internal set; } = 15_000;
    public List<PendingP1Attack> PendingP1Attacks { get; } = new();
    public List<CrackInstance> Cracks { get; } = new();
    public Dictionary<int, int> CrackHitCds { get; } = new();
    public List<int> CurseMobUids { get; } = new();
    public int BossCurseMs { get; internal set; }
    public byte CurseKind { get; internal set; }
    public Dictionary<int, int> CursePlayerMs { get; } = new();

    public sealed class P2Projectile
    {
        public int Uid;
        public float X;
        public float Y;
        public float EndX;
        public float Speed;
        public int DamagePct;
    }

    // CPAP-5 P2 Flying Body (8500022), Mirror Images (8500013), Absorb & Bomb DPS Check
    public List<int> MirrorImageUids { get; } = new();
    public Dictionary<int, int> MirrorAttackCds { get; } = new();
    public List<P2Projectile> Projectiles { get; } = new();
    public int P2AnimLockMs { get; internal set; }
    public int P2ActionCdMs { get; internal set; } = PapulatusData.P2ActionCooldownMs;
    public int P2A1CdMs { get; internal set; } = 3_000;
    public int P2S1CdMs { get; internal set; } = 8_000;
    public int P2S2CdMs { get; internal set; } = 16_000;
    public int P2S4CdMs { get; internal set; } = 22_000;
    public int BombLeftMs { get; internal set; }
    public long BombStartBossHp { get; internal set; }
    public byte BombResult { get; internal set; }
    public int BombResultFxMs { get; internal set; }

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
    public bool IsCrackUid(int uid) => Cracks.Any(c => c.Uid == uid);
    public bool IsCurseMobUid(int uid) => CurseMobUids.Contains(uid);
    public bool IsRouletteMobUid(int uid) => DarkstarSlots.ContainsKey(uid);
    public bool IsMirrorUid(int uid) => MirrorImageUids.Contains(uid);
    public bool IsOwnedMobUid(int uid) => IsOrbUid(uid) || IsPhase1Uid(uid) || IsPhase2Uid(uid) || IsCrackUid(uid) || IsCurseMobUid(uid) || IsRouletteMobUid(uid) || IsMirrorUid(uid);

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
        LaserExplosionMs,
        BossCurseMs,
        CurseKind,
        CursePlayerMs.Count > 0 ? CursePlayerMs.Keys.ToArray() : Array.Empty<int>(),
        CursePlayerMs.Count > 0 ? CursePlayerMs.Values.ToArray() : Array.Empty<int>(),
        RouletteLeftMs,
        RouletteMinutes,
        RouletteSealedMask,
        RoulettePcts.ToArray(),
        BombLeftMs,
        BombResult);

    public void Clear() => Cleared = true;
    public void Fail() => Failed = true;
}
