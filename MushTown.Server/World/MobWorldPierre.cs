using MushTown.Shared;

namespace MushTown.Server;

// Chaos Pierre (8900000..003) server AI and lifecycle on map 105200610 (CRA-C4).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, PierreFight> _pierreFights = new();

    public PierreFight? PierreFightOf(int map) => _pierreFights.GetValueOrDefault(map);

    private void StartPierreFight(int map)
    {
        var p = new PierreFight(map);
        _pierreFights[map] = p;
        var boss = PlantPierreMob(map, CraData.PierrePurpleMob, CraData.PierreBossStartX, CraData.PierreGroundY, facingRight: false);
        p.SingleUid = boss.Uid;
        p.SingleMobId = CraData.PierrePurpleMob;
        p.ActionBusyMs = CraData.PierreRegenMs;
        FightSpawn(boss, facingRight: false);
        Events.Raise(new BossStateEvent(map, p.PrimaryMobId, p.Phase));
    }

    private Mob PlantPierreMob(int map, int mobId, float x, float y, bool facingRight, long? hp = null, long? maxHp = null)
    {
        var st = _assets.Mob(mobId);
        var m = Plant(_uids.NextMob(), mobId, map, x, y, st);
        if (maxHp.HasValue) m.MaxHp = Math.Max(1, maxHp.Value);
        if (hp.HasValue) m.Hp = Math.Clamp(hp.Value, 1, m.MaxHp);
        m.Exp = 0;
        m.Rooted = true;
        m.Harmless = true; // Blue spinning contact is judged in TickPierre so Seal 3s applies cleanly.
        m.FacingRight = facingRight;
        if (mobId == CraData.PierreChestMob)
        {
            m.Speed = 0;
            m.FixedDamage = CraData.PierreChestFixedDamage;
            m.MaxHp = CraData.PierreChestMaxHp;
            m.Hp = CraData.PierreChestMaxHp;
        }
        AddMob(m);
        return m;
    }

    private void EndPierreFight(PierreFight p, bool failed)
    {
        if (_rooms.TryGetValue(p.Map, out var room)) room.Ended = true;
        ClearHazards(p.Map);
        if (failed) p.Fail();
        else p.Clear();
        foreach (int uid in p.AllUids().ToList())
        {
            var m = LiveByUid(uid);
            if (m != null) RemoveFightMob(m);
        }
        ClearRoomPierreHats(p.Map);
        _pierreFights.Remove(p.Map);
        Events.Raise(new BossStateEvent(p.Map, 0, 0));
    }

    private void ClearRoomPierreHats(int map)
    {
        foreach (var (id, pmap, _, _) in Players.Snapshot())
        {
            if (pmap != map) continue;
            Players.SetPierreHat(id, BossRules.HatNone);
            Events.Raise(new PlayerDebuffEvent(map, Net.DebuffPierreHat, BossRules.HatNone, 0, 0, Owner: id));
        }
    }

    private void ApplyPierreHats(PierreFight p, List<(int id, int map, float x, float y)> here, bool forceAlternate = false)
    {
        int next = p.Rng.Next(2) == 0 ? BossRules.HatRed : BossRules.HatBlue;
        foreach (var pl in here)
        {
            if (Players.IsDead(pl.id) || Players.IsInvincible(pl.id)) continue;
            int hat = forceAlternate ? next : (p.Rng.Next(2) == 0 ? BossRules.HatRed : BossRules.HatBlue);
            next = hat == BossRules.HatRed ? BossRules.HatBlue : BossRules.HatRed;
            Players.SetPierreHat(pl.id, hat);
            Events.Raise(new PlayerDebuffEvent(p.Map, Net.DebuffPierreHat, hat, Fighter.PierreHatMs, 0, Owner: pl.id));
        }
    }

    private void TransformSinglePierre(PierreFight p, Mob current, int targetMobId, List<(int id, int map, float x, float y)> here)
    {
        float x = current.X, y = current.Y;
        long hp = current.Hp, maxHp = current.MaxHp;
        bool facing = current.FacingRight;
        if (targetMobId is CraData.PierreRedMob or CraData.PierreBlueMob && NearestLivePlayer(here, x) is { } pl)
            facing = pl.x >= x;
        RemoveFightMob(current);
        var next = PlantPierreMob(p.Map, targetMobId, x, y, facing, hp: hp, maxHp: maxHp);
        p.SingleUid = next.Uid;
        p.SingleMobId = targetMobId;
        p.PendingAttacks.Clear();
        p.RedTeleport = null;
        p.RedSkillAfterLeftMs = 0;
        p.RedSkillAfterUid = 0;
        p.ActionBusyMs = CraData.PierreTransformMs;
        if (targetMobId == CraData.PierreRedMob)
            p.RedTeleportCdMs = Math.Max(p.RedTeleportCdMs, 4_000);
        else if (targetMobId == CraData.PierreBlueMob)
        {
            p.BlueActionBusyMs = CraData.PierreTransformMs;
            p.BlueFireCdMs = 0; // immediately lay the first fire tile once spinning move begins
        }
        FightSpawn(next, facingRight: facing, firstAction: "transform");
        Events.Raise(RoomState(p.Map));
        if (targetMobId is CraData.PierreRedMob or CraData.PierreBlueMob)
            ApplyPierreHats(p, here);
    }

    private void TriggerPierreSplit(PierreFight p, Mob current, List<(int id, int map, float x, float y)> here)
    {
        float cx = current.X;
        long splitHp = Math.Max(1, current.Hp / CraData.PierreSplitHpShareDivisor); // 未核实: 分裂后各留剩余 HP 一半
        RemoveFightMob(current);
        float leftX = Math.Clamp(cx - 160, CraData.PierreFloorLeftX + 120, CraData.PierreFloorRightX - 120);
        float rightX = Math.Clamp(cx + 160, CraData.PierreFloorLeftX + 120, CraData.PierreFloorRightX - 120);
        var red = PlantPierreMob(p.Map, CraData.PierreRedMob, leftX, CraData.PierreGroundY, facingRight: true, hp: splitHp, maxHp: splitHp);
        var blue = PlantPierreMob(p.Map, CraData.PierreBlueMob, rightX, CraData.PierreGroundY, facingRight: false, hp: splitHp, maxHp: splitHp);
        p.EnterSplit(red.Uid, blue.Uid, splitHp);
        p.ActionBusyMs = 0;
        p.RedActionBusyMs = 0;
        p.BlueActionBusyMs = 0;
        FightSpawn(red, facingRight: true, firstAction: "regen");
        FightSpawn(blue, facingRight: false, firstAction: "regen");
        ApplyPierreHats(p, here, forceAlternate: true);
        Events.Raise(RoomState(p.Map));
    }

    private void SpawnPierreChest(PierreFight p, float x)
    {
        ClearHazards(p.Map);
        ClearRoomPierreHats(p.Map);
        float chestX = Math.Clamp(x, CraData.PierreFloorLeftX + 120, CraData.PierreFloorRightX - 120);
        var chest = PlantPierreMob(p.Map, CraData.PierreChestMob, chestX, CraData.PierreGroundY, facingRight: false);
        p.EnterChest(chest.Uid);
        FightSpawn(chest, facingRight: false, firstAction: "regen");
        Events.Raise(RoomState(p.Map));
    }

    private void TickPierre(PierreFight p, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves)
    {
        if (p.Phase is < 1 or > 2) return;
        if (RequireBossReady && (!_rooms.TryGetValue(p.Map, out var room) || !room.Started)) return;
        var here = players.Where(pl => pl.map == p.Map).ToList();
        if (here.Count == 0) return;

        // Tick cooldowns
        p.PurpleSwingCdMs = Math.Max(0, p.PurpleSwingCdMs - ms);
        p.PurplePushCdMs = Math.Max(0, p.PurplePushCdMs - ms);
        p.RedSwingCdMs = Math.Max(0, p.RedSwingCdMs - ms);
        p.RedTeleportCdMs = Math.Max(0, p.RedTeleportCdMs - ms);
        p.RedSkillForbidMs = Math.Max(0, p.RedSkillForbidMs - ms);
        p.ActionBusyMs = Math.Max(0, p.ActionBusyMs - ms);
        p.RedActionBusyMs = Math.Max(0, p.RedActionBusyMs - ms);
        p.BlueActionBusyMs = Math.Max(0, p.BlueActionBusyMs - ms);
        foreach (int k in p.BlueTouchCdMs.Keys.ToList())
        {
            int left = p.BlueTouchCdMs[k] - ms;
            if (left <= 0) p.BlueTouchCdMs.Remove(k);
            else p.BlueTouchCdMs[k] = left;
        }

        // Falling hats (DebuffEffect/CapEffect -> Petrify)
        p.HatDropCdMs -= ms;
        if (p.HatDropCdMs <= 0)
        {
            bool split = p.Phase == 2;
            p.HatDropCdMs += split ? CraData.PierreHatSplitIntervalMs : CraData.PierreHatIntervalMs;
            int count = split ? CraData.PierreHatSplitCount : CraData.PierreHatCount;
            SpawnPierreHats(p, here, count);
        }

        // Resolve delayed attacks (swing / push / red 3-hit combo) and 3-stage red teleport transitions.
        TickPierrePendingAttacks(p, ms, here);
        TickPierreRedTeleport(p, ms, moves);

        if (p.Phase == 1)
        {
            var boss = LiveByUid(p.SingleUid);
            if (boss == null) return;
            double hpPct = boss.MaxHp > 0 ? boss.Hp * 100.0 / boss.MaxHp : 0;

            // Erda Nova (Bind) freezes split, transform, movement, and attacks.
            if (boss.Statuses.Has(MobStatusKind.Bind)) return;

            // <= 31%: trigger split into Red + Blue twins (201/40)
            if (hpPct <= CraData.PierreSplitHpPct)
            {
                TriggerPierreSplit(p, boss, here);
                return;
            }

            // 70% - 31% HP: transform between Purple <-> Red/Blue (20s duration, 30s cd, shared HP; never repeats same color twice)
            if (p.SingleMobId == CraData.PierrePurpleMob)
            {
                p.TransformCdMs = Math.Max(0, p.TransformCdMs - ms);
                if (hpPct <= CraData.PierreTransHpOn && p.TransformCdMs == 0)
                {
                    int target = p.LastTransformMobId switch
                    {
                        CraData.PierreRedMob => CraData.PierreBlueMob,
                        CraData.PierreBlueMob => CraData.PierreRedMob,
                        _ => p.Rng.Next(2) == 0 ? CraData.PierreRedMob : CraData.PierreBlueMob,
                    };
                    p.LastTransformMobId = target;
                    p.TransformActiveLeftMs = CraData.PierreTransformDurationMs;
                    TransformSinglePierre(p, boss, target, here);
                    return;
                }
            }
            else
            {
                p.TransformActiveLeftMs -= ms;
                if (p.TransformActiveLeftMs <= 0)
                {
                    p.TransformCdMs = CraData.PierreTransformCooldownMs;
                    TransformSinglePierre(p, boss, CraData.PierrePurpleMob, here);
                    return;
                }
            }

            TickSinglePierreBehavior(p, boss, ms, here, moves);
        }
        else if (p.Phase == 2)
        {
            // Mutual revive after 5s if one twin died and partner survives (WZ linkMob reviveDelay=5, reviveHP=10)
            if (p.TickRevive(ms) is { } reviveMobId)
            {
                var partner = LiveByUid(p.RedUid > 0 ? p.RedUid : p.BlueUid);
                float rx = partner != null ? Math.Clamp(partner.X + (reviveMobId == CraData.PierreRedMob ? -140 : 140), CraData.PierreFloorLeftX + 120, CraData.PierreFloorRightX - 120) : CraData.PierreBossStartX;
                long reviveHp = Math.Max(1, p.SplitTwinMaxHp * CraData.PierreReviveHpPct / 100);
                var revived = PlantPierreMob(p.Map, reviveMobId, rx, CraData.PierreGroundY, facingRight: false, hp: reviveHp, maxHp: p.SplitTwinMaxHp);
                if (reviveMobId == CraData.PierreRedMob) p.RedUid = revived.Uid;
                else p.BlueUid = revived.Uid;
                FightSpawn(revived, facingRight: false, firstAction: "regen");
                Events.Raise(RoomState(p.Map));
            }

            // Split color swap timer (WZ 8900001/02 trans time=30, cooltime=60)
            var redTwin = LiveByUid(p.RedUid);
            var blueTwin = LiveByUid(p.BlueUid);
            bool anyBound = (redTwin?.Statuses.Has(MobStatusKind.Bind) == true) || (blueTwin?.Statuses.Has(MobStatusKind.Bind) == true);
            if (redTwin != null && blueTwin != null && !anyBound)
            {
                if (p.SplitSwapped)
                {
                    p.TransformActiveLeftMs -= ms;
                    if (p.TransformActiveLeftMs <= 0)
                    {
                        p.SplitSwapped = false;
                        p.TransformCdMs = CraData.PierreSplitTransformCooldownMs;
                        SwapTwinColors(p, here);
                    }
                }
                else
                {
                    p.TransformCdMs = Math.Max(0, p.TransformCdMs - ms);
                    if (p.TransformCdMs == 0)
                    {
                        p.SplitSwapped = true;
                        p.TransformActiveLeftMs = CraData.PierreSplitTransformDurationMs;
                        SwapTwinColors(p, here);
                    }
                }
            }

            if (LiveByUid(p.RedUid) is { } red && !red.Statuses.Has(MobStatusKind.Bind)) TickRedPierre(p, red, ms, here, moves, isSplit: true);
            if (LiveByUid(p.BlueUid) is { } blue && !blue.Statuses.Has(MobStatusKind.Bind)) TickBluePierre(p, blue, ms, here, moves, isSplit: true);
        }
    }

    private void SwapTwinColors(PierreFight p, List<(int id, int map, float x, float y)> here)
    {
        var oldRed = LiveByUid(p.RedUid);
        var oldBlue = LiveByUid(p.BlueUid);
        if (oldRed == null || oldBlue == null) return;
        float rx = oldRed.X, bx = oldBlue.X;
        long rHp = oldRed.Hp, rMax = oldRed.MaxHp;
        long bHp = oldBlue.Hp, bMax = oldBlue.MaxHp;
        bool rf = oldRed.FacingRight, bf = oldBlue.FacingRight;
        RemoveFightMob(oldRed);
        RemoveFightMob(oldBlue);
        var newBlue = PlantPierreMob(p.Map, CraData.PierreBlueMob, rx, CraData.PierreGroundY, rf, hp: rHp, maxHp: rMax);
        var newRed = PlantPierreMob(p.Map, CraData.PierreRedMob, bx, CraData.PierreGroundY, bf, hp: bHp, maxHp: bMax);
        p.BlueUid = newBlue.Uid;
        p.RedUid = newRed.Uid;
        p.RedTeleport = null;
        p.RedSkillAfterLeftMs = 0;
        p.RedSkillAfterUid = 0;
        p.ActionBusyMs = CraData.PierreTransformMs;
        p.RedActionBusyMs = CraData.PierreTransformMs;
        p.BlueActionBusyMs = CraData.PierreTransformMs;
        p.BlueFireCdMs = 0;
        p.PendingAttacks.Clear();
        FightSpawn(newBlue, rf, firstAction: "transform");
        FightSpawn(newRed, bf, firstAction: "transform");
        ApplyPierreHats(p, here, forceAlternate: true);
        Events.Raise(RoomState(p.Map));
    }

    private void TickSinglePierreBehavior(PierreFight p, Mob boss, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        switch (boss.MobId)
        {
            case CraData.PierrePurpleMob:
                TickPurplePierre(p, boss, ms, here, moves);
                break;
            case CraData.PierreRedMob:
                TickRedPierre(p, boss, ms, here, moves, isSplit: false);
                break;
            case CraData.PierreBlueMob:
                TickBluePierre(p, boss, ms, here, moves, isSplit: false);
                break;
        }
    }

    private void TickPurplePierre(PierreFight p, Mob boss, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        var target = NearestLivePlayer(here, boss.X);
        if (target is not { } pl) return;
        float dx = pl.x - boss.X;
        bool faceRight = dx > 0;
        if (p.ActionBusyMs > 0) return;

        // Attack 1 (Umbrella Push): 70% + knockback + Stun 2s (WZ action=1680ms, cd 5s after end, lt -286..67)
        if (p.PurplePushCdMs == 0 && Math.Abs(dx) <= 270)
        {
            boss.FacingRight = faceRight;
            p.ActionBusyMs = CraData.PierrePurplePushLockMs;
            p.PurplePushCdMs = CraData.PierrePurplePushLockMs + 5_000;
            Events.Raise(new MobActionEvent(boss.Uid, "attack2", (sbyte)(faceRight ? 1 : -1)));
            p.PendingAttacks.Add(new PierreFight.PendingAttack
            {
                MobUid = boss.Uid,
                MobId = boss.MobId,
                AttackIndex = 1,
                DelayMs = 660,
                HitsLeft = 1,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }
        // Attack 0 (Umbrella Swing): 50% + Reverse 1s (WZ action=1050ms, cd 1s after end, lt -256..60)
        if (p.PurpleSwingCdMs == 0 && Math.Abs(dx) <= 240)
        {
            boss.FacingRight = faceRight;
            p.ActionBusyMs = CraData.PierrePurpleSwingLockMs;
            p.PurpleSwingCdMs = CraData.PierrePurpleSwingLockMs + 1_000;
            Events.Raise(new MobActionEvent(boss.Uid, "attack1", (sbyte)(faceRight ? 1 : -1)));
            p.PendingAttacks.Add(new PierreFight.PendingAttack
            {
                MobUid = boss.Uid,
                MobId = boss.MobId,
                AttackIndex = 0,
                DelayMs = 630,
                HitsLeft = 1,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }
        ChasePlayerHorizontally(boss, pl.x, ms, moves, speedScale: 1.0f, CraData.PierreGroundY, CraData.PierreFloorLeftX + 60, CraData.PierreFloorRightX - 60);
    }

    private void TickPierreRedTeleport(PierreFight p, int ms, List<Move> moves)
    {
        if (p.RedTeleport is { } tp)
        {
            if (LiveByUid(tp.MobUid)?.Statuses.Has(MobStatusKind.Bind) == true) return;
            tp.LeftMs -= ms;
            if (tp.LeftMs <= 0)
            {
                p.RedTeleport = null;
                var boss = LiveByUid(tp.MobUid);
                if (boss != null)
                {
                    // Stage 2 (attack2 1260ms): reappear at LOCKED old coordinates (not live player pos) and swing 3 hits.
                    float targetX = Math.Clamp(tp.LockX + tp.SideOffset, CraData.PierreFloorLeftX + 80, CraData.PierreFloorRightX - 80);
                    boss.X = targetX;
                    boss.Y = CraData.PierreGroundY;
                    boss.FacingRight = tp.SideOffset < 0; // always face the locked target point
                    moves.Add(new Move(boss.Uid, p.Map, boss.X, boss.Y, boss.FacingRight));
                    if (tp.IsSplit) p.RedActionBusyMs = CraData.PierreRedComboLockMs;
                    else p.ActionBusyMs = CraData.PierreRedComboLockMs;
                    p.RedSkillAfterUid = boss.Uid;
                    p.RedSkillAfterIsSplit = tp.IsSplit;
                    p.RedSkillAfterLeftMs = CraData.PierreRedComboLockMs;
                    Events.Raise(new MobActionEvent(boss.Uid, "attack2", (sbyte)(boss.FacingRight ? 1 : -1)));
                    p.PendingAttacks.Add(new PierreFight.PendingAttack
                    {
                        MobUid = boss.Uid,
                        MobId = boss.MobId,
                        AttackIndex = 1,
                        DelayMs = 180,
                        HitsLeft = 3,
                        HitIntervalMs = 200,
                        X = boss.X,
                        Y = boss.Y,
                        FacingRight = boss.FacingRight,
                    });
                }
            }
        }
        else if (p.RedSkillAfterLeftMs > 0)
        {
            if (LiveByUid(p.RedSkillAfterUid)?.Statuses.Has(MobStatusKind.Bind) == true) return;
            p.RedSkillAfterLeftMs -= ms;
            if (p.RedSkillAfterLeftMs <= 0)
            {
                p.RedSkillAfterLeftMs = 0;
                var boss = LiveByUid(p.RedSkillAfterUid);
                p.RedSkillAfterUid = 0;
                if (boss != null)
                {
                    // Stage 3 (skillAfter1 1080ms + skillForbid 2160ms).
                    if (p.RedSkillAfterIsSplit) p.RedActionBusyMs = CraData.PierreRedSkillAfterMs;
                    else p.ActionBusyMs = CraData.PierreRedSkillAfterMs;
                    p.RedSkillForbidMs = CraData.PierreRedSkillForbidMs;
                    Events.Raise(new MobActionEvent(boss.Uid, "skillAfter1"));
                }
            }
        }
    }

    private void TickRedPierre(PierreFight p, Mob boss, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves, bool isSplit)
    {
        var target = NearestLivePlayer(here, boss.X);
        if (target is not { } pl) return;
        float dx = pl.x - boss.X;
        bool faceRight = dx > 0;
        if (p.RedTeleport != null || p.RedSkillAfterLeftMs > 0) return;
        int busy = isSplit ? p.RedActionBusyMs : p.ActionBusyMs;
        if (busy > 0) return;

        // Stage 1 (skill1 1080ms vanish telegraph): lock player X in place; NO teleport and NO damage yet.
        if (p.RedTeleportCdMs == 0 && p.RedSkillForbidMs == 0)
        {
            p.RedTeleportCdMs = CraData.PierreRedTeleportCdMs;
            int offset = pl.x >= boss.X ? 90 : -90;
            p.RedTeleport = new PierreFight.PendingTeleport
            {
                MobUid = boss.Uid,
                LeftMs = CraData.PierreRedVanishMs,
                LockX = pl.x,
                SideOffset = offset,
                IsSplit = isSplit,
            };
            if (isSplit) p.RedActionBusyMs = CraData.PierreRedVanishMs;
            else p.ActionBusyMs = CraData.PierreRedVanishMs;
            Events.Raise(new MobActionEvent(boss.Uid, "skill1", (sbyte)(faceRight ? 1 : -1)));
            return;
        }
        // Attack 0 (Red umbrella swing): 50% + Slow 3s (WZ action=780ms, cd 1s after end, after 300ms)
        if (p.RedSwingCdMs == 0 && Math.Abs(dx) <= 210)
        {
            boss.FacingRight = faceRight;
            if (isSplit) p.RedActionBusyMs = CraData.PierreRedSwingLockMs;
            else p.ActionBusyMs = CraData.PierreRedSwingLockMs;
            p.RedSwingCdMs = CraData.PierreRedSwingLockMs + 1_000;
            Events.Raise(new MobActionEvent(boss.Uid, "attack1", (sbyte)(faceRight ? 1 : -1)));
            p.PendingAttacks.Add(new PierreFight.PendingAttack
            {
                MobUid = boss.Uid,
                MobId = boss.MobId,
                AttackIndex = 0,
                DelayMs = 300,
                HitsLeft = 1,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }
        ChasePlayerHorizontally(boss, pl.x, ms, moves, speedScale: 1.0f, CraData.PierreGroundY, CraData.PierreFloorLeftX + 60, CraData.PierreFloorRightX - 60);
    }

    private void TickBluePierre(PierreFight p, Mob boss, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves, bool isSplit)
    {
        if (boss.Statuses.Has(MobStatusKind.Bind)) return;
        int busy = isSplit ? p.BlueActionBusyMs : Math.Max(p.ActionBusyMs, p.BlueActionBusyMs);
        if (busy > 0) return;

        var target = NearestLivePlayer(here, boss.X);
        bool moved = false;
        if (target is { } pl)
            moved = ChasePlayerHorizontally(boss, pl.x, ms, moves, speedScale: 1.0f, CraData.PierreGroundY, CraData.PierreFloorLeftX + 60, CraData.PierreFloorRightX - 60);

        // Passive 202/1 -> 131/16 fire trail every 1s lasting 4s (6,000 flat dmg/s) — only while actually spinning (moving).
        if (moved)
        {
            p.BlueFireCdMs -= ms;
            if (p.BlueFireCdMs <= 0)
            {
                p.BlueFireCdMs += CraData.PierreFireTrailIntervalMs;
                SpawnHazard(
                    p.Map,
                    Net.HazardGround,
                    "pierre_fire",
                    boss.X,
                    CraData.PierreGroundY,
                    startY: CraData.PierreGroundY,
                    fallSpeed: 1f,
                    warnMs: CraData.PierreFireTrailDurationMs,
                    hitHalfW: CraData.PierreFireTrailHalfW,
                    hitHeight: 55,
                    flatDamage: CraData.PierreFireTrailDamage);
            }
        }

        // Body contact attack: Seal 3s (120/11) + touch damage
        foreach (var (id, _, px, py) in here)
        {
            if (Players.IsDead(id) || Players.IsInvincible(id) || p.BlueTouchCdMs.ContainsKey(id)) continue;
            if (Math.Abs(px - boss.X) <= 75 && py >= boss.Y - 120 && py <= boss.Y + 14)
            {
                p.BlueTouchCdMs[id] = 1_000;
                Events.Raise(new FixedHurtEvent(p.Map, 30, Owner: id)); // 未核实: 蓝帽陀螺碰撞百分比
                Events.Raise(new PlayerDebuffEvent(p.Map, Net.DebuffSeal, 0, 3_000, boss.X, Owner: id));
            }
        }
    }

    private void TickPierrePendingAttacks(PierreFight p, int ms, List<(int id, int map, float x, float y)> here)
    {
        for (int i = p.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var a = p.PendingAttacks[i];
            if (LiveByUid(a.MobUid)?.Statuses.Has(MobStatusKind.Bind) == true) continue;
            a.DelayMs -= ms;
            if (a.DelayMs > 0) continue;

            ResolvePierreAttack(p.Map, a, here);
            a.HitsLeft--;
            if (a.HitsLeft <= 0) p.PendingAttacks.RemoveAt(i);
            else a.DelayMs = a.HitIntervalMs;
        }
    }

    private void ResolvePierreAttack(int map, PierreFight.PendingAttack a, List<(int id, int map, float x, float y)> here)
    {
        int ltX, rbX, ltY, rbY, pct, statusMs = 0;
        PlayerStatus? status = null;
        sbyte knock = 0;
        if (a.MobId == CraData.PierrePurpleMob && a.AttackIndex == 0)
        {
            ltX = -256; rbX = 60; ltY = -112; rbY = 11; pct = 50; status = PlayerStatus.Reverse; statusMs = 1_000;
        }
        else if (a.MobId == CraData.PierrePurpleMob && a.AttackIndex == 1)
        {
            ltX = -286; rbX = 67; ltY = -112; rbY = 22; pct = 70; status = PlayerStatus.Stun; statusMs = 2_000; knock = (sbyte)(a.FacingRight ? 1 : -1);
        }
        else if (a.MobId == CraData.PierreRedMob && a.AttackIndex == 0)
        {
            ltX = -219; rbX = 32; ltY = -108; rbY = 1; pct = 50; status = PlayerStatus.Slow; statusMs = 3_000;
        }
        else // Red attack 1 (3-hit combo)
        {
            ltX = -220; rbX = 0; ltY = -155; rbY = 20; pct = 50;
        }

        float left = a.FacingRight ? a.X - rbX : a.X + ltX;
        float right = a.FacingRight ? a.X - ltX : a.X + rbX;
        float top = a.Y + ltY, bottom = a.Y + rbY;
        foreach (var (id, _, px, py) in here)
        {
            if (Players.IsDead(id) || Players.IsInvincible(id)) continue;
            if (px < left || px > right || py < top || py > bottom) continue;
            Events.Raise(new FixedHurtEvent(
                map, pct, Owner: id,
                Stun: status == PlayerStatus.Stun,
                Status: status,
                StatusMs: statusMs,
                KnockDir: knock,
                ShakeForce: knock != 0 ? 180 : 0));
        }
    }

    private void SpawnPierreHats(PierreFight p, List<(int id, int map, float x, float y)> here, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float baseX = here[p.Rng.Next(here.Count)].x;
            float offset = p.Rng.Next(-220, 221);
            float hx = Math.Clamp(baseX + offset, CraData.PierreFloorLeftX + 60, CraData.PierreFloorRightX - 60);
            SpawnHazard(
                p.Map,
                Net.HazardDebuff,
                "debuff_cap",
                hx,
                CraData.PierreGroundY,
                startY: CraData.PierreGroundY,
                fallSpeed: 1f,
                warnMs: CraData.PierreHatWarnMs,
                status: PlayerStatus.Petrify,
                statusMs: Fighter.PetrifyMs,
                hitHalfW: 48,
                hitHeight: 154);
        }
    }

    private bool ChasePlayerHorizontally(Mob boss, float targetX, int ms, List<Move> moves, float speedScale, int groundY, int minX, int maxX)
    {
        float dx = targetX - boss.X;
        if (Math.Abs(dx) < 12f) return false;
        float speed = Math.Max(40f, boss.Speed * speedScale);
        float step = speed * (ms / 1000f);
        boss.FacingRight = dx > 0;
        float nextX = Math.Abs(dx) <= step ? targetX : boss.X + Math.Sign(dx) * step;
        float clampedX = Math.Clamp(nextX, minX, maxX);
        bool moved = Math.Abs(clampedX - boss.X) > 0.01f || Math.Abs(groundY - boss.Y) > 0.01f;
        boss.X = clampedX;
        boss.Y = groundY;
        if (moved) moves.Add(new Move(boss.Uid, boss.Map, boss.X, boss.Y, boss.FacingRight));
        return moved;
    }

    private (int id, int map, float x, float y)? NearestLivePlayer(List<(int id, int map, float x, float y)> here, float x)
    {
        (int id, int map, float x, float y)? best = null;
        float bestDist = float.MaxValue;
        foreach (var pl in here)
        {
            if (Players.IsDead(pl.id)) continue;
            float d = Math.Abs(pl.x - x);
            if (d < bestDist) { bestDist = d; best = pl; }
        }
        return best;
    }
}
