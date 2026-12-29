using MushTown.Shared;

namespace MushTown.Server;

// Chaos Papulatus (220080300) room fight state (CPAP-1: Reactor 2201004 -> 8500020 orb -> single 8500021 -> 8500022).
public sealed class PapulatusFight
{
    public int Map { get; }
    public bool ReactorTriggered { get; internal set; }
    public int OrbUid { get; internal set; }
    public int OrbTimerMs { get; internal set; }
    public bool Phase1Started { get; internal set; } // single-shot guard preventing orb kill + timeout double-spawn
    public int Phase1Uid { get; internal set; }
    public int Phase2Uid { get; internal set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }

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

    public void Clear() => Cleared = true;
    public void Fail() => Failed = true;
}
