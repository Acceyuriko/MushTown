using MushTown.Shared;

namespace MushTown.Server;

// Chaos Pink Bean (270051100) statue-phase (CPB-2) and ground body 8820212 3-bar phase (CPB-3) battle state.
public sealed class PinkBeanFight
{
    public sealed class PendingAttack
    {
        public int SourceUid;
        public int SourceMobId;
        public string Action = "";
        public int DelayMs;
        public int[] ColumnXs = Array.Empty<int>();
        public int ColumnHalfW;
        public int ColumnTopOffset;
        public int ColumnBottomOffset;
        public int OriginX;
        public int OriginY;
    }

    public sealed class GreenMist
    {
        public int LeftX;
        public int RightX;
        public int TopY;
        public int BottomY;
        public int LifeLeftMs;
        public int TickAccMs;
        public List<int> HazardUids { get; } = new();
    }

    public int Map { get; }
    public int ThroneUid { get; internal set; }
    public Dictionary<int, int> StatueUids { get; } = new(); // mobId -> uid
    public List<int> MiniBeanUids { get; } = new();         // throne-summoned 8820007
    public bool StatuesCleared { get; internal set; }

    // CPB-3 Ground body (8820212) 3-bar state (12.6B -> 23.1B -> 33.6B) & Chaos Mini Beans (8820107).
    public int BodyUid { get; internal set; }
    public int BodyStage { get; internal set; }             // 0 = statues, 1/2/3 = body HP bar index
    public List<int> ChaosMiniBeanUids { get; } = new();    // body 201/9 summoned 8820107 (distinct from 8820007)

    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }

    public Random Rng { get; set; } = new();
    public List<PendingAttack> PendingAttacks { get; } = new();
    public List<GreenMist> GreenMists { get; } = new();
    public HashSet<int> ActiveHazardUids { get; } = new();

    public int ThroneSkillCdMs { get; internal set; } = PinkBeanData.ThroneStartCdMs;
    public int ThroneSummonCdMs { get; internal set; } = PinkBeanData.ThroneStartCdMs;
    public Dictionary<int, int> StatueActionCds { get; } = new();     // mobId -> ms
    public Dictionary<int, int> StatueSkillCds { get; } = new();      // mobId -> ms
    public Dictionary<int, int> StatueReflectLeftMs { get; } = new(); // mobId -> ms
    public Dictionary<int, int> MiniBeanActionCds { get; } = new();   // uid -> ms (shared for 8820007 & 8820107)

    public int MuninBanishCdMs { get; internal set; } = PinkBeanData.MuninBanishIntervalMs / 2;
    public int ArielHealCdMs { get; internal set; } = PinkBeanData.ArielHealIntervalMs;
    public int ArielMistCdMs { get; internal set; } = PinkBeanData.ArielMistIntervalMs / 2;
    public int ArielPullCdMs { get; internal set; } = PinkBeanData.ArielPullIntervalMs / 2;

    // Ground body 8820212 cooldowns & teleport state (S2 intentionally omitted: no WZ info/skill ref).
    public int BodyActionCdMs { get; internal set; } = PinkBeanData.BodyStartCdMs;
    public int BodyA4CdMs { get; internal set; } = PinkBeanData.BodyA4CdMs;
    public int BodyS1CdMs { get; internal set; } = PinkBeanData.BodySkillCdMs;
    public int BodyS3CdMs { get; internal set; } = PinkBeanData.BodyS3IntervalMs / 2;
    public int BodyS4CdMs { get; internal set; } = PinkBeanData.BodyS4IntervalMs / 2;
    public int BodyS5CdMs { get; internal set; } = PinkBeanData.BodyS5IntervalMs / 3;
    public int BodyS6CdMs { get; internal set; } = PinkBeanData.BodyS6IntervalMs;
    public int BodyS7CdMs { get; internal set; } = PinkBeanData.BodyS7IntervalMs / 3;
    public int BodyReflectLeftMs { get; internal set; }
    public int BodyAnimLockMs { get; internal set; }
    public int BodyTeleportLeftMs { get; internal set; }
    public float BodyTeleportTargetX { get; internal set; }

    public byte BossFlags { get; internal set; }

    public PinkBeanFight(int map)
    {
        Map = map;
        foreach (int sid in PinkBeanData.StatueIds)
        {
            StatueActionCds[sid] = PinkBeanData.StatueStartCdMs;
            StatueSkillCds[sid] = PinkBeanData.StatueSkillCdMs;
        }
    }

    public int BossMobId => BodyUid != 0 ? PinkBeanData.BodyMob : ThroneUid != 0 ? PinkBeanData.ThroneMob : 0;
    public int BossStage => BodyStage > 0 ? BodyStage : ThroneUid != 0 ? 1 : 0;

    public bool IsThroneUid(int uid) => ThroneUid != 0 && uid == ThroneUid;
    public bool IsBodyUid(int uid) => BodyUid != 0 && uid == BodyUid;
    public bool IsStatueUid(int uid) => StatueUids.ContainsValue(uid);
    public bool IsMiniBeanUid(int uid) => MiniBeanUids.Contains(uid);
    public bool IsChaosMiniBeanUid(int uid) => ChaosMiniBeanUids.Contains(uid);
    public bool IsOwnedMobUid(int uid) => IsThroneUid(uid) || IsBodyUid(uid) || IsStatueUid(uid) || IsMiniBeanUid(uid) || IsChaosMiniBeanUid(uid);

    public int RemoveStatue(int uid)
    {
        foreach (var (mobId, suid) in StatueUids)
        {
            if (suid != uid) continue;
            StatueUids.Remove(mobId);
            StatueReflectLeftMs.Remove(mobId);
            PendingAttacks.RemoveAll(p => p.SourceUid == uid);
            RecomputeBossFlags();
            return mobId;
        }
        return 0;
    }

    public bool RemoveMiniBean(int uid)
    {
        bool removed = MiniBeanUids.Remove(uid) | ChaosMiniBeanUids.Remove(uid);
        if (removed)
        {
            MiniBeanActionCds.Remove(uid);
            PendingAttacks.RemoveAll(p => p.SourceUid == uid);
        }
        return removed;
    }

    public int ClearPendingA3(int bodyUid) =>
        PendingAttacks.RemoveAll(p => p.SourceUid == bodyUid && p.Action == "attack3");

    public void RecomputeBossFlags()
    {
        byte flags = 0;
        foreach (var (mobId, leftMs) in StatueReflectLeftMs)
            if (leftMs > 0 && StatueUids.ContainsKey(mobId))
                flags |= PinkBeanData.ReflectFlagFor(mobId);
        if (BodyReflectLeftMs > 0 && BodyUid != 0)
            flags |= PinkBeanData.FlagReflectBody;
        BossFlags = flags;
    }

    internal void Clear() => Cleared = true;
    internal void Fail() => Failed = true;
}
