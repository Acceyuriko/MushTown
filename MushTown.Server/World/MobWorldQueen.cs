using MushTown.Shared;

namespace MushTown.Server;

// Chaos Crimson Queen (Wrath 8920002 / Smile 8920000 / Joy 8920001, Heart 8920004, Mirror 8920005, Chest 8920006)
// server AI and lifecycle on map 105200710 (CRA-C5).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, QueenFight> _queenFights = new();
    private readonly Dictionary<int, int> _queenReactorHits = new();

    public QueenFight? QueenFightOf(int map) => _queenFights.GetValueOrDefault(map);

    public int QueenReactorHitsOf(int map) => _queenReactorHits.GetValueOrDefault(map);

    // Reactor 1058019 (41, 133): WZ 1058019.img steps 0->1->2->3->4 (blank), requiring 4 hits/clicks to wake Queen.
    public bool TryHitQueenReactor(int map)
    {
        if (map != CraData.QueenMap || _queenFights.ContainsKey(map)) return false;
        if (_rooms.TryGetValue(map, out var room) && room.Ended) return false;
        int hits = _queenReactorHits.GetValueOrDefault(map) + 1;
        _queenReactorHits[map] = hits;
        if (hits >= CraData.QueenReactorHitsRequired)
        {
            _queenReactorHits.Remove(map);
            StartQueenFight(map);
        }
        else
        {
            Events.Raise(new BossStateEvent(map, 0, 0, BossFlags: CraData.QueenReactorFlags(hidden: false, state: hits)));
        }
        return true;
    }

    public bool TryTriggerQueenReactor(int map, float x, float y)
    {
        if (map != CraData.QueenMap || _queenFights.ContainsKey(map)) return false;
        if (Math.Abs(x - CraData.QueenReactorX) > CraData.QueenReactorTriggerRange) return false;
        if (Math.Abs(y - CraData.QueenReactorY) > 160) return false;
        return TryHitQueenReactor(map);
    }

    public QueenFight StartQueenFight(int map)
    {
        if (_queenFights.TryGetValue(map, out var existing)) return existing;
        var q = new QueenFight(map);
        _queenFights[map] = q;
        var boss = PlantQueenMob(map, CraData.QueenWrathMob, CraData.QueenBossStartX, CraData.QueenGroundY, facingRight: false, CraData.QueenMaxHp, CraData.QueenMaxHp);
        q.BossUid = boss.Uid;
        FightSpawn(boss, facingRight: false, firstAction: "regen");
        if (_rooms.TryGetValue(map, out var room) && !room.Started)
            room.ReadyWaitMs = 0;
        Events.Raise(new BossStateEvent(map, q.FaceMobId, q.Phase, BossFlags: CraData.QueenFlagReactorHidden));
        return q;
    }

    private Mob PlantQueenMob(int map, int mobId, float x, float y, bool facingRight, long? hp = null, long? maxHp = null)
    {
        var st = _assets.Mob(mobId);
        var m = Plant(_uids.NextMob(), mobId, map, x, y, st);
        if (maxHp.HasValue) m.MaxHp = Math.Max(1, maxHp.Value);
        if (hp.HasValue) m.Hp = Math.Clamp(hp.Value, 1, m.MaxHp);
        m.Exp = 0;
        m.Rooted = true;
        m.Harmless = true;
        m.FacingRight = facingRight;
        if (mobId == CraData.QueenHeartMob)
        {
            m.MaxHp = CraData.QueenHeartMaxHp;
            m.Hp = CraData.QueenHeartMaxHp;
            m.FixedDamage = CraData.QueenHeartFixedDamage;
            m.Invincible = true; // WZ 8920004 invincible=1 (未核实: Wiki 称受击也引爆)
        }
        else if (mobId == CraData.QueenMirrorMob)
        {
            m.Speed = 0;
            m.MaxHp = CraData.QueenMirrorMaxHp;
            m.Hp = CraData.QueenMirrorMaxHp;
        }
        else if (mobId == CraData.QueenChestMob)
        {
            m.Speed = 0;
            m.MaxHp = CraData.QueenChestMaxHp;
            m.Hp = CraData.QueenChestMaxHp;
            m.FixedDamage = CraData.QueenChestFixedDamage;
        }
        AddMob(m);
        return m;
    }

    private void ClearQueenHearts(QueenFight q)
    {
        foreach (var h in q.Hearts)
        {
            var m = LiveByUid(h.Uid);
            if (m != null) RemoveFightMob(m);
        }
        q.Hearts.Clear();
    }

    private void ClearQueenMirror(QueenFight q)
    {
        if (q.SeducedPlayerId > 0)
            Events.Raise(new PlayerDebuffEvent(q.Map, Net.DebuffSeduce, 0, 0, 0, Owner: q.SeducedPlayerId));
        if (q.MirrorUid > 0)
        {
            var m = LiveByUid(q.MirrorUid);
            if (m != null) RemoveFightMob(m);
            q.MirrorUid = 0;
        }
        q.SeducedPlayerId = 0;
    }

    private void ClearQueenBlackHoles(QueenFight q)
    {
        foreach (var bh in q.BlackHoles)
            Events.Raise(new HazardClearEvent(bh.HazardUid, q.Map));
        q.BlackHoles.Clear();
    }

    private void ClearRoomBurns(int map)
    {
        foreach (var (id, pmap, _, _) in Players.Snapshot())
        {
            if (pmap != map) continue;
            Events.Raise(new PlayerDebuffEvent(map, Net.DebuffBurnClear, 0, 0, 0, Owner: id));
        }
    }

    private void EndQueenFight(QueenFight q, bool failed)
    {
        if (_rooms.TryGetValue(q.Map, out var room)) room.Ended = true;
        ClearQueenHearts(q);
        ClearQueenMirror(q);
        ClearQueenBlackHoles(q);
        ClearHazards(q.Map);
        ClearRoomBurns(q.Map);
        var boss = LiveByUid(q.BossUid);
        if (boss != null) RemoveFightMob(boss);
        if (failed) q.Fail();
        else q.Clear();
        _queenFights.Remove(q.Map);
        _queenReactorHits.Remove(q.Map);
        Events.Raise(new BossStateEvent(q.Map, 0, 0, BossFlags: 0));
    }

    private void SpawnQueenChest(QueenFight q, float x)
    {
        ClearQueenHearts(q);
        ClearQueenMirror(q);
        ClearQueenBlackHoles(q);
        ClearHazards(q.Map);
        ClearRoomBurns(q.Map);
        float chestX = Math.Clamp(x, CraData.QueenFloorLeftX + 120, CraData.QueenFloorRightX - 120);
        var chest = PlantQueenMob(q.Map, CraData.QueenChestMob, chestX, CraData.QueenGroundY, facingRight: false);
        q.EnterChest(chest.Uid);
        FightSpawn(chest, facingRight: false, firstAction: "regen");
        Events.Raise(RoomState(q.Map));
    }

    private void RotateQueenFace(QueenFight q, Mob current, int nextMobId, List<(int id, int map, float x, float y)> here)
    {
        float x = current.X, y = current.Y;
        long hp = current.Hp, maxHp = current.MaxHp;
        bool facing = NearestLivePlayer(here, x) is { } pl ? pl.x >= x : current.FacingRight;
        RemoveFightMob(current);
        var next = PlantQueenMob(q.Map, nextMobId, x, y, facing, hp: hp, maxHp: maxHp);
        q.BossUid = next.Uid;
        q.FaceMobId = nextMobId;
        q.FaceRotateLeftMs = CraData.QueenFaceRotateMs;
        q.ActionBusyMs = CraData.QueenRegenMs;
        q.InhaleNextAction = 0;
        q.InhaleStepMs = 0;
        q.PendingAttacks.Clear();
        if (nextMobId == CraData.QueenSmileMob)
        {
            q.MirrorCdMs = 0; // WZ/Wiki: summon mirror promptly upon switching to Smile
            q.HeartCdMs = 2_000;
        }
        else if (nextMobId == CraData.QueenJoyMob)
        {
            q.BlackHoleCdMs = 0;
        }
        FightSpawn(next, facingRight: facing, firstAction: "regen");
        Events.Raise(RoomState(q.Map));
    }

    private void TickQueen(QueenFight q, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves, List<(Hit hit, int attacker)> strikes)
    {
        if (q.Phase != 1) return;
        if (RequireBossReady && (!_rooms.TryGetValue(q.Map, out var room) || !room.Started)) return;
        var here = players.Where(pl => pl.map == q.Map).ToList();
        if (here.Count == 0) return;

        var boss = LiveByUid(q.BossUid);
        if (boss == null) return;

        // Tick cooldowns.
        q.ActionBusyMs = Math.Max(0, q.ActionBusyMs - ms);
        q.ClawCdMs = Math.Max(0, q.ClawCdMs - ms);
        q.FlameBreathCdMs = Math.Max(0, q.FlameBreathCdMs - ms);
        q.InhaleCdMs = Math.Max(0, q.InhaleCdMs - ms);
        q.MirrorCdMs = Math.Max(0, q.MirrorCdMs - ms);
        q.MirrorSeduceCdMs = Math.Max(0, q.MirrorSeduceCdMs - ms);
        q.HeartCdMs = Math.Max(0, q.HeartCdMs - ms);
        q.BlackHoleCdMs = Math.Max(0, q.BlackHoleCdMs - ms);

        // Live summons tick independently unless cleared by bindRemoveMob.
        TickQueenMirror(q, boss, ms, here, strikes);
        TickQueenBlackHoles(q, ms, here);

        // Erda Nova (Bind) checked BEFORE face rotation, summons, attacks, and chase!
        // WZ 8920000 bindRemoveMob=8920004: binding Smile Queen immediately clears all Heart Bombs.
        if (boss.Statuses.Has(MobStatusKind.Bind))
        {
            q.InhaleNextAction = 0;
            q.InhaleStepMs = 0;
            q.PendingAttacks.RemoveAll(a => a.Kind == 2); // cancel pending inhale damage (black holes tick independently)
            if (q.FaceMobId == CraData.QueenSmileMob && q.Hearts.Count > 0)
                ClearQueenHearts(q);
            return;
        }

        // Advance Joy inhale chain (attack2 -> 3 -> 4 -> 5 -> 6) so players clearly see the full inhale animation.
        if (q.FaceMobId == CraData.QueenJoyMob && q.InhaleNextAction is >= 3 and <= 6)
        {
            q.InhaleStepMs -= ms;
            if (q.InhaleStepMs <= 0)
            {
                int action = q.InhaleNextAction;
                Events.Raise(new MobActionEvent(boss.Uid, $"attack{action}", (sbyte)(q.InhaleFacingRight ? 1 : -1)));
                q.InhaleStepMs = action switch
                {
                    3 => CraData.QueenInhale3Ms,
                    4 => CraData.QueenInhale4Ms,
                    5 => CraData.QueenInhale5Ms,
                    _ => 0,
                };
                q.InhaleNextAction = action < 6 ? action + 1 : 0;
            }
        }

        TickQueenHearts(q, ms, here, moves);
        TickQueenPendingAttacks(q, ms, here);

        // 35s face rotation sharing 140B HP.
        q.FaceRotateLeftMs -= ms;
        if (q.FaceRotateLeftMs <= 0)
        {
            RotateQueenFace(q, boss, q.NextFaceMobId(), here);
            return;
        }

        if (q.ActionBusyMs > 0) return;
        var target = NearestLivePlayer(here, boss.X);
        if (target is not { } pl) return;

        switch (q.FaceMobId)
        {
            case CraData.QueenWrathMob:
                TickQueenWrath(q, boss, pl, ms, here, moves);
                break;
            case CraData.QueenSmileMob:
                TickQueenSmile(q, boss, pl, ms, here, moves);
                break;
            case CraData.QueenJoyMob:
                TickQueenJoy(q, boss, pl, ms, here, moves);
                break;
        }
    }

    private void TickQueenWrath(QueenFight q, Mob boss, (int id, int map, float x, float y) pl, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        float dx = pl.x - boss.X;
        bool faceRight = dx > 0;

        // MobSkill 183/1: 3-stack Burn (4,000/s per stack, interval=5s).
        q.BurnCdMs -= ms;
        if (q.BurnCdMs <= 0)
        {
            q.BurnCdMs += CraData.QueenBurnIntervalMs;
            foreach (var p in here)
            {
                if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
                Events.Raise(new PlayerDebuffEvent(q.Map, Net.DebuffBurnAdd, 1, CraData.QueenBurnDurationMs, 0, Owner: p.id));
            }
            Events.Raise(new MobActionEvent(boss.Uid, "skill1", (sbyte)(faceRight ? 1 : -1)));
            return;
        }

        // Flame Breath (attack2): 70,000 flat dmg shared across living players in breath, clears Burn stacks!
        if (q.FlameBreathCdMs == 0 && Math.Abs(dx) <= 780)
        {
            boss.FacingRight = faceRight;
            q.ActionBusyMs = CraData.QueenFlameBreathLockMs;
            q.FlameBreathCdMs = CraData.QueenFlameBreathLockMs + CraData.QueenFlameBreathCdMs;
            Events.Raise(new MobActionEvent(boss.Uid, "attack2", (sbyte)(faceRight ? 1 : -1)));
            q.PendingAttacks.Add(new QueenFight.PendingAttack
            {
                MobUid = boss.Uid,
                FaceMobId = boss.MobId,
                Kind = 1,
                DelayMs = CraData.QueenFlameBreathAfterMs,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }

        TryQueenClawOrChase(q, boss, pl, ms, moves);
    }

    private void TickQueenSmile(QueenFight q, Mob boss, (int id, int map, float x, float y) pl, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        // MobSkill 201/47: summon Alluring Mirror 8920005 (limit=1, 550M HP).
        if (q.MirrorUid == 0 && q.MirrorCdMs == 0)
        {
            q.MirrorCdMs = CraData.QueenMirrorIntervalMs;
            float mx = Math.Clamp(boss.X + (pl.x >= boss.X ? 220 : -220), CraData.QueenFloorLeftX + 120, CraData.QueenFloorRightX - 120);
            var mirror = PlantQueenMob(q.Map, CraData.QueenMirrorMob, mx, CraData.QueenGroundY, facingRight: false);
            q.MirrorUid = mirror.Uid;
            FightSpawn(mirror, facingRight: false, firstAction: "regen");
            Events.Raise(new MobActionEvent(boss.Uid, "skill1"));
            return;
        }

        // MobSkill 201/48: summon 12 Heart Bombs 8920004 (limit=50, interval=10s).
        if (q.HeartCdMs == 0 && q.Hearts.Count < 50)
        {
            q.HeartCdMs = CraData.QueenHeartIntervalMs;
            int spawnCount = Math.Min(CraData.QueenHeartCount, 50 - q.Hearts.Count);
            for (int i = 0; i < spawnCount; i++)
            {
                float hx = q.Rng.Next(CraData.QueenFloorLeftX + 100, CraData.QueenFloorRightX - 99);
                float hy = CraData.QueenGroundY - q.Rng.Next(40, 220);
                var heart = PlantQueenMob(q.Map, CraData.QueenHeartMob, hx, hy, facingRight: false);
                q.Hearts.Add(new QueenFight.ActiveHeart { Uid = heart.Uid });
                FightSpawn(heart, facingRight: false, firstAction: "regen");
            }
            Events.Raise(new MobActionEvent(boss.Uid, "skill2"));
            return;
        }

        TryQueenClawOrChase(q, boss, pl, ms, moves);
    }

    private void TickQueenJoy(QueenFight q, Mob boss, (int id, int map, float x, float y) pl, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        float dx = pl.x - boss.X;
        bool faceRight = dx > 0;

        // MobSkill 186/1: Black Hole under nearest player (5s, 10,000 dmg/s + pull). Lock skill1 (3420ms) so attack2 does not cut it off.
        if (q.BlackHoleCdMs == 0)
        {
            q.ActionBusyMs = CraData.QueenBlackHoleCastMs;
            q.BlackHoleCdMs = CraData.QueenBlackHoleIntervalMs;
            float bx = Math.Clamp(pl.x, CraData.QueenFloorLeftX + 120, CraData.QueenFloorRightX - 120);
            int hUid = SpawnHazard(q.Map, Net.HazardGround, "queen_blackhole", bx, CraData.QueenGroundY, CraData.QueenGroundY, 1f,
                warnMs: CraData.QueenBlackHoleDurationMs, hitHalfW: 250, hitHeight: 100, flatDamage: CraData.QueenBlackHoleDamage);
            q.BlackHoles.Add(new QueenFight.ActiveBlackHole { HazardUid = hUid, X = bx, LeftMs = CraData.QueenBlackHoleDurationMs });
            Events.Raise(new MobActionEvent(boss.Uid, "skill1", (sbyte)(faceRight ? 1 : -1)));
            return;
        }

        // Inhale Breath (attack2..6 5-hit combo + counterable wind pull Value=1).
        if (q.InhaleCdMs == 0 && Math.Abs(dx) <= 800)
        {
            boss.FacingRight = faceRight;
            q.ActionBusyMs = CraData.QueenInhaleChainTotalMs;
            q.InhaleCdMs = CraData.QueenInhaleChainTotalMs + CraData.QueenInhaleCdMs;
            q.InhaleNextAction = 3;
            q.InhaleStepMs = CraData.QueenInhaleLockMs;
            q.InhaleFacingRight = faceRight;
            Events.Raise(new MobActionEvent(boss.Uid, "attack2", (sbyte)(faceRight ? 1 : -1)));
            // Pull living players standing in front of Queen (lt(-800,-410)..rb(100,60)) with counterable wind pull (Value=1).
            foreach (var p in here)
            {
                if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
                float left = faceRight ? boss.X - 100 : boss.X - 800;
                float right = faceRight ? boss.X + 800 : boss.X + 100;
                if (p.x >= left && p.x <= right && p.y >= boss.Y - 410 && p.y <= boss.Y + 60)
                    Events.Raise(new PlayerDebuffEvent(q.Map, Net.DebuffPull, 1, CraData.QueenInhalePullMs, boss.X, Owner: p.id));
            }
            q.PendingAttacks.Add(new QueenFight.PendingAttack
            {
                MobUid = boss.Uid,
                FaceMobId = boss.MobId,
                Kind = 2,
                DelayMs = CraData.QueenInhaleAfterMs,
                HitsLeft = 5,
                HitIntervalMs = 200,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }

        TryQueenClawOrChase(q, boss, pl, ms, moves);
    }

    private void TryQueenClawOrChase(QueenFight q, Mob boss, (int id, int map, float x, float y) pl, int ms, List<Move> moves)
    {
        float dx = pl.x - boss.X;
        bool faceRight = dx > 0;
        if (q.ClawCdMs == 0 && Math.Abs(dx) <= 360)
        {
            boss.FacingRight = faceRight;
            q.ActionBusyMs = CraData.QueenClawLockMs;
            q.ClawCdMs = CraData.QueenClawLockMs + CraData.QueenClawCdMs;
            Events.Raise(new MobActionEvent(boss.Uid, "attack1", (sbyte)(faceRight ? 1 : -1)));
            q.PendingAttacks.Add(new QueenFight.PendingAttack
            {
                MobUid = boss.Uid,
                FaceMobId = boss.MobId,
                Kind = 0,
                DelayMs = CraData.QueenClawAfterMs,
                HitsLeft = CraData.QueenClawAttackCount,
                HitIntervalMs = 200,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }
        ChasePlayerHorizontally(boss, pl.x, ms, moves, speedScale: 1.0f, CraData.QueenGroundY, CraData.QueenFloorLeftX + 60, CraData.QueenFloorRightX - 60);
    }

    private void TickQueenMirror(QueenFight q, Mob boss, int ms, List<(int id, int map, float x, float y)> here, List<(Hit hit, int attacker)> strikes)
    {
        if (q.MirrorUid == 0) return;
        var mirror = LiveByUid(q.MirrorUid);
        if (mirror == null)
        {
            ClearQueenMirror(q);
            return;
        }
        if (q.MirrorSeduceCdMs == 0)
        {
            var victim = here.FirstOrDefault(p => !Players.IsDead(p.id) && !Players.IsInvincible(p.id));
            if (victim.id > 0)
            {
                q.MirrorSeduceCdMs = CraData.QueenMirrorSeduceIntervalMs;
                q.SeducedPlayerId = victim.id;
                Events.Raise(new PlayerDebuffEvent(q.Map, Net.DebuffSeduce, 0, CraData.QueenMirrorSeduceMs, mirror.X, Owner: victim.id));
            }
        }
        if (q.SeducedPlayerId > 0)
        {
            var p = here.FirstOrDefault(x => x.id == q.SeducedPlayerId);
            if (p.id > 0 && !Players.IsDead(p.id) && Math.Abs(p.x - mirror.X) <= 60)
            {
                // Touching Alluring Mirror kills the seduced player and heals Queen 20% MaxHP (28B).
                Events.Raise(new FixedHurtEvent(q.Map, 100, Owner: p.id, IgnoreInvincible: true));
                long heal = boss.MaxHp * CraData.QueenMirrorHealPct / 100;
                boss.Hp = Math.Min(boss.MaxHp, boss.Hp + heal);
                strikes.Add((new Hit(boss.Uid, boss.Map, 0, boss.Hp, 0, 0, boss.MobId, false, Settle: true, MpGain: 0, Dot: true), -1));
                Events.Raise(RoomState(q.Map));
                ClearQueenMirror(q);
            }
        }
    }

    private void TickQueenHearts(QueenFight q, int ms, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        for (int i = q.Hearts.Count - 1; i >= 0; i--)
        {
            var h = q.Hearts[i];
            h.LeftMs -= ms;
            var m = LiveByUid(h.Uid);
            if (m == null) { q.Hearts.RemoveAt(i); continue; }

            m.Y = Math.Max(CraData.QueenGroundY - 340, m.Y + h.Vy * (ms / 1000f));
            moves.Add(new Move(m.Uid, q.Map, m.X, m.Y, m.FacingRight));

            bool popped = false;
            foreach (var p in here)
            {
                if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
                if (Math.Abs(p.x - m.X) <= 75 && Math.Abs(p.y - m.Y) <= 75)
                {
                    sbyte kb = (sbyte)(p.x >= m.X ? 1 : -1);
                    Events.Raise(new FixedHurtEvent(q.Map, CraData.QueenHeartDmgPct, Owner: p.id, KnockDir: kb));
                    popped = true;
                    break;
                }
            }
            if (popped || h.LeftMs <= 0)
            {
                RemoveFightMob(m);
                q.Hearts.RemoveAt(i);
            }
        }
    }

    private void TickQueenBlackHoles(QueenFight q, int ms, List<(int id, int map, float x, float y)> here)
    {
        for (int i = q.BlackHoles.Count - 1; i >= 0; i--)
        {
            var bh = q.BlackHoles[i];
            bh.LeftMs -= ms;
            foreach (var p in here)
            {
                if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
                if (p.x >= bh.X - 267 && p.x <= bh.X + 231 && p.y >= CraData.QueenGroundY - 83 && p.y <= CraData.QueenGroundY + 57)
                    Events.Raise(new PlayerDebuffEvent(q.Map, Net.DebuffPull, 1, 300, bh.X, Owner: p.id));
            }
            if (bh.LeftMs <= 0) q.BlackHoles.RemoveAt(i);
        }
    }

    private void TickQueenPendingAttacks(QueenFight q, int ms, List<(int id, int map, float x, float y)> here)
    {
        for (int i = q.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var a = q.PendingAttacks[i];
            a.DelayMs -= ms;
            if (a.DelayMs > 0) continue;

            ResolveQueenAttack(q.Map, a, here);
            a.HitsLeft--;
            if (a.HitsLeft <= 0) q.PendingAttacks.RemoveAt(i);
            else a.DelayMs = a.HitIntervalMs;
        }
    }

    private void ResolveQueenAttack(int map, QueenFight.PendingAttack a, List<(int id, int map, float x, float y)> here)
    {
        if (a.Kind == 1)
        {
            // Wrath Flame Breath (lt(-793,-360)..rb(-111,81)): 70,000 flat dmg shared across victims, clears Burn stacks!
            float left = a.FacingRight ? a.X + 111 : a.X - 793;
            float right = a.FacingRight ? a.X + 793 : a.X - 111;
            var victims = here.Where(p => !Players.IsDead(p.id) && !Players.IsInvincible(p.id)
                && p.x >= left && p.x <= right && p.y >= a.Y - 360 && p.y <= a.Y + 81).ToList();
            if (victims.Count == 0) return;
            int sharedPct = Math.Max(1, CraData.QueenFlameBreathPct / victims.Count);
            int sharedDmg = Math.Max(1, CraData.QueenFlameBreathFixedDmg / victims.Count);
            foreach (var p in victims)
            {
                Events.Raise(new FixedHurtEvent(map, sharedPct, Owner: p.id));
                Events.Raise(new FixedHurtEvent(map, 0, Owner: p.id, FlatDamage: sharedDmg));
                Events.Raise(new PlayerDebuffEvent(map, Net.DebuffBurnClear, 0, 0, 0, Owner: p.id));
            }
            return;
        }
        if (a.Kind == 2)
        {
            // Joy 5-hit Inhale (lt(-210,-464)..rb(14,13)): 100% HP if caught in front.
            float left = a.FacingRight ? a.X - 14 : a.X - 210;
            float right = a.FacingRight ? a.X + 210 : a.X + 14;
            foreach (var p in here)
            {
                if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
                if (p.x >= left && p.x <= right && p.y >= a.Y - 464 && p.y <= a.Y + 13)
                    Events.Raise(new FixedHurtEvent(map, CraData.QueenInhalePct, Owner: p.id));
            }
            return;
        }
        // Claw (attack1, lt(-381,-168)..rb(206,8)): 20% + face-specific debuff (Wrath Blind 136, Smile Seal 120 3s, Joy Reverse 132).
        float cLeft = a.FacingRight ? a.X - 206 : a.X - 381;
        float cRight = a.FacingRight ? a.X + 381 : a.X + 206;
        foreach (var p in here)
        {
            if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
            if (p.x < cLeft || p.x > cRight || p.y < a.Y - 168 || p.y > a.Y + 8) continue;
            if (a.FaceMobId == CraData.QueenWrathMob)
                Events.Raise(new FixedHurtEvent(map, CraData.QueenClawPct, Owner: p.id, Status: PlayerStatus.Blind, StatusMs: 5_000));
            else if (a.FaceMobId == CraData.QueenSmileMob)
            {
                Events.Raise(new FixedHurtEvent(map, CraData.QueenClawPct, Owner: p.id));
                Events.Raise(new PlayerDebuffEvent(map, Net.DebuffSeal, 0, 3_000, a.X, Owner: p.id)); // WZ 3s (Wiki 5s; WZ wins)
            }
            else
                Events.Raise(new FixedHurtEvent(map, CraData.QueenClawPct, Owner: p.id, Status: PlayerStatus.Reverse, StatusMs: 5_000));
        }
    }
}
