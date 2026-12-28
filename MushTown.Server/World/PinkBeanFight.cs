using MushTown.Shared;

namespace MushTown.Server;

// Chaos Pink Bean (270051100) statue-phase battle state (CPB-2).
// Ground body 8820212 and Chaos Mini Bean 8820107 belong to CPB-3.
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
        public bool IsSkill;
        public int SkillId;
        public int SkillLevel;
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
    public Dictionary<int, int> MiniBeanActionCds { get; } = new();   // uid -> ms

    public int MuninBanishCdMs { get; internal set; } = PinkBeanData.MuninBanishIntervalMs / 2;
    public int ArielHealCdMs { get; internal set; } = PinkBeanData.ArielHealIntervalMs;
    public int ArielMistCdMs { get; internal set; } = PinkBeanData.ArielMistIntervalMs / 2;
    public int ArielPullCdMs { get; internal set; } = PinkBeanData.ArielPullIntervalMs / 2;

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

    public bool IsThroneUid(int uid) => ThroneUid != 0 && uid == ThroneUid;
    public bool IsStatueUid(int uid) => StatueUids.ContainsValue(uid);
    public bool IsMiniBeanUid(int uid) => MiniBeanUids.Contains(uid);
    public bool IsOwnedMobUid(int uid) => IsThroneUid(uid) || IsStatueUid(uid) || IsMiniBeanUid(uid);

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
        MiniBeanActionCds.Remove(uid);
        PendingAttacks.RemoveAll(p => p.SourceUid == uid);
        return MiniBeanUids.Remove(uid);
    }

    public void RecomputeBossFlags()
    {
        byte flags = 0;
        foreach (var (mobId, leftMs) in StatueReflectLeftMs)
            if (leftMs > 0 && StatueUids.ContainsKey(mobId))
                flags |= PinkBeanData.ReflectFlagFor(mobId);
        BossFlags = flags;
    }

    internal void Clear() => Cleared = true;
    internal void Fail() => Failed = true;
}
