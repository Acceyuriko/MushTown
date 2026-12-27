using MushTown.Shared;

namespace MushTown.Server;

// Chaos Pierre (8900000..003) fight state on map 105200610 (CRA-C4).
//   Phase 1: Single Pierre (Purple 8900000; 70%-31% HP randomly transforms to Red 8900001 / Blue 8900002 with shared 80B HP).
//   Phase 2: Twin split (<=31% HP, 201/40) into independent Red + Blue; 60s/30s swap, 5s mutual revive at 10% MaxHP.
//   Phase 3: Treasure Chest 8900003 (30,000 HP, FixedDamage 1,000 = 30 hits).
//   Phase 0: Cleared or failed.
public sealed class PierreFight
{
    public sealed class PendingAttack
    {
        public int MobUid;
        public int MobId;
        public int AttackIndex;
        public int DelayMs;
        public int HitsLeft;
        public int HitIntervalMs;
        public float X;
        public float Y;
        public bool FacingRight;
    }

    public sealed class PendingTeleport
    {
        public int MobUid;
        public int LeftMs;
        public float LockX;
        public int SideOffset; // -90 or +90 relative to LockX
        public bool IsSplit;
    }

    public int Map { get; }
    public int Phase { get; private set; } = 1; // 1=single, 2=split twins, 3=chest, 0=ended
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }
    public Random Rng { get; }

    // Phase 1 single boss (or Phase 3 chest)
    public int SingleUid { get; set; }
    public int SingleMobId { get; set; } = CraData.PierrePurpleMob;
    public int PrimaryMobId => Phase switch
    {
        1 => SingleMobId,
        2 => RedUid > 0 ? CraData.PierreRedMob : CraData.PierreBlueMob,
        3 => CraData.PierreChestMob,
        _ => 0,
    };

    // Phase 2 split twins (independent HP)
    public int RedUid { get; set; }
    public int BlueUid { get; set; }
    public long SplitTwinMaxHp { get; set; }
    public int? PendingReviveMobId { get; private set; }
    public int ReviveLeftMs { get; private set; }

    // Shared transform (Phase 1: 20s active / 30s cd) & split swap (Phase 2: 30s active / 60s cd)
    public int TransformActiveLeftMs { get; set; }
    public int TransformCdMs { get; set; } = CraData.PierreTransformCooldownMs;
    public int LastTransformMobId { get; set; }
    public bool SplitSwapped { get; set; }

    // Action cooldowns (per mob id so transforms reset cleanly)
    public int PurpleSwingCdMs { get; set; }
    public int PurplePushCdMs { get; set; }
    public int RedSwingCdMs { get; set; }
    public int RedTeleportCdMs { get; set; } = CraData.PierreRedTeleportCdMs;
    public int RedSkillForbidMs { get; set; }
    public int RedSkillAfterLeftMs { get; set; }
    public int RedSkillAfterUid { get; set; }
    public bool RedSkillAfterIsSplit { get; set; }
    public int BlueFireCdMs { get; set; } = CraData.PierreFireTrailIntervalMs;
    public int HatDropCdMs { get; set; } = CraData.PierreHatIntervalMs;
    public int ActionBusyMs { get; set; } = CraData.PierreRegenMs;
    public int RedActionBusyMs { get; set; }
    public int BlueActionBusyMs { get; set; }
    public PendingTeleport? RedTeleport { get; set; }
    public Dictionary<int, int> BlueTouchCdMs { get; } = new();
    public List<PendingAttack> PendingAttacks { get; } = new();

    public PierreFight(int map, Random? rng = null)
    {
        Map = map;
        Rng = rng ?? new Random();
    }

    public bool IsBossUid(int uid) =>
        uid > 0 && (uid == SingleUid || uid == RedUid || uid == BlueUid);

    public IEnumerable<int> AllUids()
    {
        if (SingleUid > 0) yield return SingleUid;
        if (RedUid > 0) yield return RedUid;
        if (BlueUid > 0) yield return BlueUid;
    }

    public void EnterSplit(int redUid, int blueUid, long splitMaxHp)
    {
        Phase = 2;
        SingleUid = 0;
        RedUid = redUid;
        BlueUid = blueUid;
        SplitTwinMaxHp = Math.Max(1, splitMaxHp);
        PendingReviveMobId = null;
        ReviveLeftMs = 0;
        SplitSwapped = false;
        TransformActiveLeftMs = 0;
        TransformCdMs = CraData.PierreSplitTransformCooldownMs;
        HatDropCdMs = CraData.PierreHatSplitIntervalMs;
        BlueFireCdMs = CraData.PierreFireTrailIntervalMs;
        RedTeleportCdMs = CraData.PierreRedTeleportCdMs;
        RedTeleport = null;
        RedSkillAfterLeftMs = 0;
        RedSkillAfterUid = 0;
        RedSkillForbidMs = 0;
        PendingAttacks.Clear();
    }

    public void EnterChest(int chestUid)
    {
        Phase = 3;
        SingleUid = chestUid;
        SingleMobId = CraData.PierreChestMob;
        RedUid = 0;
        BlueUid = 0;
        PendingReviveMobId = null;
        ReviveLeftMs = 0;
        RedTeleport = null;
        RedSkillAfterLeftMs = 0;
        RedSkillAfterUid = 0;
        PendingAttacks.Clear();
    }

    // One twin died in Phase 2. Returns true when both are dead (ready to spawn chest).
    public bool OnTwinDied(int mobUid, int mobId)
    {
        PendingAttacks.RemoveAll(a => a.MobUid == mobUid);
        if (RedTeleport?.MobUid == mobUid) RedTeleport = null;
        if (RedSkillAfterUid == mobUid) { RedSkillAfterLeftMs = 0; RedSkillAfterUid = 0; }
        if (mobUid == RedUid) RedUid = 0;
        else if (mobUid == BlueUid) BlueUid = 0;

        bool partnerAlive = RedUid > 0 || BlueUid > 0;
        if (!partnerAlive)
        {
            PendingReviveMobId = null;
            ReviveLeftMs = 0;
            return true;
        }
        PendingReviveMobId = mobId;
        ReviveLeftMs = CraData.PierreReviveDelayMs;
        return false;
    }

    public int? TickRevive(int ms)
    {
        if (Phase != 2 || PendingReviveMobId == null) return null;
        ReviveLeftMs -= ms;
        if (ReviveLeftMs > 0) return null;
        int id = PendingReviveMobId.Value;
        PendingReviveMobId = null;
        ReviveLeftMs = 0;
        return id;
    }

    public void Clear()
    {
        Phase = 0;
        Cleared = true;
        SingleUid = 0;
        RedUid = 0;
        BlueUid = 0;
        RedTeleport = null;
        RedSkillAfterLeftMs = 0;
        RedSkillAfterUid = 0;
        PendingAttacks.Clear();
    }

    public void Fail()
    {
        Phase = 0;
        Failed = true;
        SingleUid = 0;
        RedUid = 0;
        BlueUid = 0;
        RedTeleport = null;
        RedSkillAfterLeftMs = 0;
        RedSkillAfterUid = 0;
        PendingAttacks.Clear();
    }
}
