using MushTown.Shared;

namespace MushTown.Server;

// Chaos Vellum (8930000 200B HP + Tail 8930001) server AI and lifecycle on map 105200810 (CRA-C6).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, VellumFight> _vellumFights = new();

    public VellumFight? VellumFightOf(int map) => _vellumFights.GetValueOrDefault(map);

    // Reactor 1058021 (-190, 450): 1 click or attack summons Chaos Vellum (guarded by BossRoomState.Ended).
    public bool TryHitVellumReactor(int map)
    {
        if (map != CraData.VellumMap || _vellumFights.ContainsKey(map)) return false;
        if (_rooms.TryGetValue(map, out var room) && room.Ended) return false;
        StartVellumFight(map);
        return true;
    }

    public bool TryTriggerVellumReactor(int map, float x, float y)
    {
        if (map != CraData.VellumMap || _vellumFights.ContainsKey(map)) return false;
        if (Math.Abs(x - CraData.VellumReactorX) > CraData.VellumReactorTriggerRange) return false;
        if (Math.Abs(y - CraData.VellumReactorY) > 180) return false;
        return TryHitVellumReactor(map);
    }

    public VellumFight StartVellumFight(int map)
    {
        if (_vellumFights.TryGetValue(map, out var existing)) return existing;
        var v = new VellumFight(map);
        _vellumFights[map] = v;
        var boss = PlantVellumMob(map, CraData.VellumBossMob, CraData.VellumBossStartX, CraData.VellumGroundY, facingRight: false);
        v.BossUid = boss.Uid;
        SetVellumBurrowed(v, boss, burrowed: true, burrowMs: 1_200);
        FightSpawn(boss, facingRight: false, firstAction: "move");
        if (_rooms.TryGetValue(map, out var room) && !room.Started)
            room.ReadyWaitMs = 0;
        Events.Raise(new BossStateEvent(map, boss.MobId, v.Phase, BossFlags: v.BossFlags));
        return v;
    }

    private Mob PlantVellumMob(int map, int mobId, float x, float y, bool facingRight)
    {
        var st = _assets.Mob(mobId);
        var m = Plant(_uids.NextMob(), mobId, map, x, y, st);
        if (mobId == CraData.VellumBossMob)
        {
            m.MaxHp = CraData.VellumMaxHp;
            m.Hp = CraData.VellumMaxHp;
        }
        m.Exp = 0;
        m.Rooted = true;
        m.Harmless = true;
        m.FacingRight = facingRight;
        AddMob(m);
        return m;
    }

    private static void SetVellumBurrowed(VellumFight v, Mob boss, bool burrowed, int burrowMs = 0)
    {
        v.Burrowed = burrowed;
        v.BurrowLeftMs = burrowed ? Math.Max(0, burrowMs) : 0;
        boss.Invincible = burrowed;
        boss.Untouchable = burrowed;
    }

    private void ClearVellumTails(VellumFight v)
    {
        foreach (var t in v.Tails)
        {
            var m = LiveByUid(t.Uid);
            if (m != null) RemoveFightMob(m);
        }
        v.Tails.Clear();
        v.PendingTails.Clear();
    }

    private void ClearVellumWarningsAndBreath(VellumFight v, Mob? boss = null)
    {
        bool hadWarn = v.DeepBreathWarn;
        bool hadBreath = hadWarn || v.PendingAttacks.Any(a => a.IsDeepBreath) || v.CurrentChainIndex is 8 or 9 or 10 || v.NextChainIndex is 9 or 10 or 11;
        v.DeepBreathWarn = false;
        v.PendingAttacks.RemoveAll(a => a.IsPoisonWarning || a.IsDeepBreath);
        v.CurrentChainIndex = -1;
        v.NextChainIndex = -1;
        v.NextChainDelayMs = 0;
        if (hadBreath && boss != null)
            Events.Raise(new MobActionEvent(boss.Uid, "stand", (sbyte)(boss.FacingRight ? 1 : -1)));
        if (hadWarn) Events.Raise(RoomState(v.Map));
    }

    private void EndVellumFight(VellumFight v, bool failed)
    {
        if (_rooms.TryGetValue(v.Map, out var room)) room.Ended = true;
        ClearVellumTails(v);
        ClearHazards(v.Map);
        var boss = LiveByUid(v.BossUid);
        if (boss != null) RemoveFightMob(boss);
        if (failed) v.Fail();
        else v.Clear();
        _vellumFights.Remove(v.Map);
        Events.Raise(new BossStateEvent(v.Map, 0, 0, BossFlags: 0));
    }

    private void TickVellum(VellumFight v, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves)
    {
        if (v.Phase == 0) return;
        if (RequireBossReady && (!_rooms.TryGetValue(v.Map, out var room) || !room.Started)) return;
        var here = players.Where(pl => pl.map == v.Map).ToList();
        if (here.Count == 0) return;

        var boss = LiveByUid(v.BossUid);
        if (boss == null) return;

        v.UpdatePhase(boss.Hp, boss.MaxHp);

        // Cooldowns tick regardless of bind/burrow.
        v.FullEmergeCdMs = Math.Max(0, v.FullEmergeCdMs - ms);
        v.PartialEmergeCdMs = Math.Max(0, v.PartialEmergeCdMs - ms);
        v.FireballCdMs = Math.Max(0, v.FireballCdMs - ms);
        v.LeapCdMs = Math.Max(0, v.LeapCdMs - ms);
        v.PoisonCdMs = Math.Max(0, v.PoisonCdMs - ms);
        v.DeepBreathCdMs = Math.Max(0, v.DeepBreathCdMs - ms);
        v.ActionBusyMs = Math.Max(0, v.ActionBusyMs - ms);

        // 5s Stalactites (Effect/DebuffEffect.img/DropStone) fall throughout the fight.
        v.StoneCdMs -= ms;
        if (v.StoneCdMs <= 0)
        {
            v.StoneCdMs += CraData.VellumStoneIntervalMs;
            SpawnVellumStalactites(v, here);
        }

        // WZ 8930000: bindRemoveMob=8930001, clearAreaWarningOnBind=1, stopByBossBind=1.
        // Check bind BEFORE tail ticking, chain progression, poison warnings, and deep breath!
        if (boss.Statuses.Has(MobStatusKind.Bind))
        {
            if (v.Tails.Count > 0 || v.PendingTails.Count > 0)
                ClearVellumTails(v);
            if (v.DeepBreathWarn || v.PendingAttacks.Any(a => a.IsPoisonWarning || a.IsDeepBreath) || v.NextChainIndex is 13 or 14 or 15 or 9 or 10 or 11)
                ClearVellumWarningsAndBreath(v, boss);
            return;
        }

        TickVellumTails(v, ms, here);
        TickVellumPendingAttacks(v, boss, ms, here);

        // Advance active attack chain (Fireballs 1->4->2->3->5, Poison 12->13->14->15, Deep Breath 8->9->10->11).
        if (v.NextChainIndex >= 0)
        {
            v.NextChainDelayMs -= ms;
            if (v.NextChainDelayMs <= 0)
            {
                int nextIdx = v.NextChainIndex;
                v.NextChainIndex = -1;
                StartVellumAttack(v, boss, nextIdx, here, moves);
            }
            return;
        }

        if (v.ActionBusyMs > 0) return;

        // If emerged and finished a chain/attack, burrow back underground with afterDelay.
        if (!v.Burrowed)
        {
            int delay = v.CurrentChainIndex switch
            {
                0 => CraData.VellumFullEmergeDelayMs,
                6 => CraData.VellumPartialEmergeDelayMs,
                5 => 4_000,
                7 => CraData.VellumLeapDelayMs,
                15 => CraData.VellumPoisonDelayMs,
                11 => CraData.VellumDeepBreathDelayMs,
                _ => 2_500,
            };
            SetVellumBurrowed(v, boss, burrowed: true, burrowMs: delay);
            v.CurrentChainIndex = -1;
            Events.Raise(new MobActionEvent(boss.Uid, "move", (sbyte)(boss.FacingRight ? 1 : -1)));
            return;
        }

        v.BurrowLeftMs = Math.Max(0, v.BurrowLeftMs - ms);
        if (v.BurrowLeftMs > 0) return;

        var target = NearestLivePlayer(here, boss.X);
        if (target is not { } pl) return;

        // Choose next attack by HP phase and cooldown priority.
        if (v.Phase >= 4 && v.DeepBreathCdMs == 0)
        {
            StartVellumDeepBreath(v, boss, pl, moves);
            return;
        }
        if (v.Phase >= 3 && v.PoisonCdMs == 0)
        {
            v.PoisonCdMs = CraData.VellumPoisonCdMs;
            PlaceVellumAt(boss, ClampVellumX(pl.x), pl.x >= boss.X, moves);
            StartVellumAttack(v, boss, 12, here, moves);
            return;
        }
        if (v.Phase >= 2 && v.LeapCdMs == 0)
        {
            v.LeapCdMs = CraData.VellumLeapCdMs;
            PlaceVellumAt(boss, ClampVellumX(pl.x + 180), facingRight: false, moves);
            StartVellumAttack(v, boss, 7, here, moves);
            return;
        }
        if (v.FireballCdMs == 0)
        {
            v.FireballCdMs = CraData.VellumFireballCdMs;
            float spawnX = ClampVellumX(pl.x + (pl.x < -360 ? 500 : -500));
            PlaceVellumAt(boss, spawnX, facingRight: pl.x >= spawnX, moves);
            StartVellumAttack(v, boss, 1, here, moves);
            return;
        }
        if (v.FullEmergeCdMs == 0)
        {
            v.FullEmergeCdMs = CraData.VellumFullEmergeCdMs;
            PlaceVellumAt(boss, ClampVellumX(pl.x), pl.x >= boss.X, moves);
            StartVellumAttack(v, boss, 0, here, moves);
            return;
        }
        if (v.PartialEmergeCdMs == 0)
        {
            v.PartialEmergeCdMs = CraData.VellumPartialEmergeCdMs;
            PlaceVellumAt(boss, ClampVellumX(pl.x), pl.x >= boss.X, moves);
            StartVellumAttack(v, boss, 6, here, moves);
        }
    }

    private static float ClampVellumX(float x) =>
        Math.Clamp(x, CraData.VellumFloorLeftX + 120, CraData.VellumFloorRightX - 120);

    private static void PlaceVellumAt(Mob boss, float x, bool facingRight, List<Move> moves)
    {
        boss.X = x;
        boss.Y = CraData.VellumGroundY;
        boss.FacingRight = facingRight;
        moves.Add(new Move(boss.Uid, boss.Map, boss.X, boss.Y, boss.FacingRight));
    }

    private void StartVellumDeepBreath(VellumFight v, Mob boss, (int id, int map, float x, float y) pl, List<Move> moves)
    {
        v.DeepBreathCdMs = CraData.VellumDeepBreathCdMs;
        // WZ 170/13 mobTeleport: pick the corner farthest from the player.
        bool leftCorner = Math.Abs(pl.x - CraData.VellumLeftCornerX) >= Math.Abs(pl.x - CraData.VellumRightCornerX);
        float cornerX = leftCorner ? CraData.VellumLeftCornerX : CraData.VellumRightCornerX;
        PlaceVellumAt(boss, cornerX, facingRight: leftCorner, moves);
        v.DeepBreathWarn = true;
        Events.Raise(RoomState(v.Map));
        StartVellumAttack(v, boss, 8, new List<(int, int, float, float)> { pl }, moves);
    }

    public void StartVellumAttack(VellumFight v, Mob boss, int attackIndex, List<(int id, int map, float x, float y)> here, List<Move> moves)
    {
        var data = _assets.Mob(CraData.VellumBossMob).Boxes?.Data;
        var atk = data?.Attacks?.FirstOrDefault(a => a.Index == attackIndex);
        if (atk == null) return;

        string actionName = $"attack{atk.Action}";
        var seq = data!.Actions.FirstOrDefault(a => a.Name == actionName);
        int lockMs = attackIndex == 9
            ? CraData.VellumDeepBreathRepeatMs // WZ attack10/repeatFrameTime = 4210ms (~4.2s laser loop)
            : seq != null ? seq.Frames.Sum(f => f.Delay) : 2_000;
        int hitDelay = attackIndex == 9
            ? 450 // fire initial laser tick early; keep looping full 4210ms without 720ms early exit
            : atk.AttackAfter > 0 ? atk.AttackAfter : Math.Max(400, lockMs / 2);

        SetVellumBurrowed(v, boss, burrowed: false);
        v.CurrentChainIndex = attackIndex;
        v.ActionBusyMs = lockMs;
        Events.Raise(new MobActionEvent(boss.Uid, actionName, (sbyte)(boss.FacingRight ? 1 : -1)));

        int[]? areaXs = null;
        bool isPoison = attackIndex is 13 or 14 or 15;
        bool isDeepBreath = attackIndex is 9 or 10;

        if (isPoison && atk.Range != null)
        {
            int count = Math.Max(1, atk.Range.AttackCount > 0 ? atk.Range.AttackCount : atk.Range.AreaCount);
            int span = Math.Max(1, atk.Range.AreaCount > 0 ? atk.Range.AreaCount : count);
            int spacing = Math.Max(90, (atk.Range.RbX ?? 0) - (atk.Range.LtX ?? 0));
            var pool = Enumerable.Range(atk.Range.Start, span).ToList();
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = v.Rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            areaXs = pool.Take(count)
                .Select(slot => (int)ClampVellumX(boss.X + slot * spacing))
                .OrderBy(x => x)
                .ToArray();
            foreach (int ax in areaXs)
                PlayAreaWarning(boss.Uid, actionName, ax, CraData.VellumGroundY);
        }

        // Apply bidirectional resistible suction centered at Vellum's mouth X during windup (attack9) and full 4210ms laser loop (attack10).
        if (attackIndex is 8 or 9)
        {
            int pullMs = attackIndex == 9 ? CraData.VellumDeepBreathRepeatMs : lockMs + 400;
            float mouthX = CraData.VellumMouthX(boss.X, boss.FacingRight);
            foreach (var p in here)
            {
                if (Players.IsDead(p.id) || Players.IsInvincible(p.id)) continue;
                Events.Raise(new PlayerDebuffEvent(v.Map, Net.DebuffPull, 1, pullMs, mouthX, Owner: p.id));
            }
        }

        // Queue tail summons (WZ callSkill 201/49).
        int tailCount = attackIndex switch
        {
            0 or 6 or 11 or 12 => 1,
            2 or 3 or 4 or 13 or 14 or 15 => 2,
            _ => 0,
        };
        for (int i = 0; i < tailCount; i++)
        {
            float tx = i < here.Count
                ? ClampVellumX(here[i].x + (i == 0 ? 0 : v.Rng.Next(-180, 181)))
                : ClampVellumX(boss.X + v.Rng.Next(-420, 421));
            v.PendingTails.Add(new VellumFight.PendingTail { DelayMs = CraData.VellumTailSummonDelayMs, X = tx });
        }

        v.PendingAttacks.Add(new VellumFight.PendingAttack
        {
            AttackIndex = attackIndex,
            DelayMs = hitDelay,
            X = boss.X,
            Y = boss.Y,
            FacingRight = boss.FacingRight,
            IsPoisonWarning = isPoison,
            IsDeepBreath = isDeepBreath,
            AreaXs = areaXs,
        });
        // Queue periodic beam checks across the entire 4210ms attack10 repeatFrameTime so players are pulled & swept the whole duration.
        if (attackIndex == 9)
        {
            for (int t = hitDelay + 500; t < lockMs; t += 500)
                v.PendingAttacks.Add(new VellumFight.PendingAttack
                {
                    AttackIndex = attackIndex,
                    DelayMs = t,
                    X = boss.X,
                    Y = boss.Y,
                    FacingRight = boss.FacingRight,
                    IsDeepBreath = true,
                });
        }

        // Chain transitions follow WZ AfterAttack index directly:
        // Fireballs: 1 -> 4 -> 2 -> 3 -> 5
        // Poison:    12 -> 13 -> 14 -> 15
        // Breath:    8 -> 9 -> 10 -> 11
        if (atk.AfterAttack > 0)
        {
            v.NextChainIndex = atk.AfterAttack;
            v.NextChainDelayMs = lockMs;
        }
        else
        {
            v.NextChainIndex = -1;
            v.NextChainDelayMs = 0;
        }
    }

    private void TickVellumPendingAttacks(VellumFight v, Mob boss, int ms, List<(int id, int map, float x, float y)> here)
    {
        for (int i = v.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var p = v.PendingAttacks[i];
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            v.PendingAttacks.RemoveAt(i);
            ResolveVellumAttack(v, boss, p, here);
        }
    }

    private void ResolveVellumAttack(VellumFight v, Mob boss, VellumFight.PendingAttack p, List<(int id, int map, float x, float y)> here)
    {
        var data = _assets.Mob(CraData.VellumBossMob).Boxes?.Data;
        var atk = data?.Attacks?.FirstOrDefault(a => a.Index == p.AttackIndex);
        if (atk == null) return;

        // Deep breath finisher (attack12): clear warning flag.
        if (p.AttackIndex == 11)
        {
            if (v.DeepBreathWarn)
            {
                v.DeepBreathWarn = false;
                Events.Raise(RoomState(v.Map));
            }
            return;
        }

        // Poison spray (attack14..16): damage in warned columns + spawn 4s vellum_poison pools (8,000/s).
        if (p.IsPoisonWarning && p.AreaXs != null && atk.Range != null)
        {
            foreach (int ax in p.AreaXs)
            {
                SpawnHazard(v.Map, Net.HazardGround, "vellum_poison", ax, CraData.VellumGroundY, CraData.VellumGroundY, 1f,
                    warnMs: CraData.VellumPoisonDurationMs, hitHalfW: 80, hitHeight: 60, flatDamage: CraData.VellumPoisonDamage);
            }
            foreach (var pl in here)
            {
                if (Players.IsDead(pl.id) || Players.IsInvincible(pl.id)) continue;
                bool hit = p.AreaXs.Any(ax => pl.x >= ax + atk.Range.LtX && pl.x <= ax + atk.Range.RbX && pl.y >= p.Y + atk.Range.LtY && pl.y <= p.Y + atk.Range.RbY);
                if (hit)
                    Events.Raise(new FixedHurtEvent(v.Map, atk.FixDamR, Owner: pl.id, Status: PlayerStatus.Poison, StatusMs: CraData.VellumPoisonDurationMs));
            }
            return;
        }

        // Deep breath laser (attack10 & attack11): refresh bidirectional suction toward mouth + lethal dmg outside 635px safe zone under Vellum.
        if (p.IsDeepBreath)
        {
            float mouthX = CraData.VellumMouthX(p.X, p.FacingRight);
            foreach (var pl in here)
            {
                if (Players.IsDead(pl.id) || Players.IsInvincible(pl.id)) continue;
                if (p.AttackIndex == 9)
                    Events.Raise(new PlayerDebuffEvent(v.Map, Net.DebuffPull, 1, 700, mouthX, Owner: pl.id));
                if (InVellumBeamSafeZone(p.X, pl.x)) continue;
                if (InVellumBeamPullRange(p.X, p.FacingRight, pl.x, pl.y))
                    Events.Raise(new FixedHurtEvent(v.Map, 0, Owner: pl.id, FlatDamage: CraData.VellumDeepBreathDamage));
            }
            return;
        }

        if (atk.Range == null) return;
        int ltX = atk.Range.LtX ?? 0, ltY = atk.Range.LtY ?? 0, rbX = atk.Range.RbX ?? 0, rbY = atk.Range.RbY ?? 0;
        if (ltX == 0 && rbX == 0 && ltY == 0 && rbY == 0) return;
        // Raw art faces left; flip X box symmetrically when facing right.
        float left = p.FacingRight ? p.X - rbX : p.X + ltX;
        float right = p.FacingRight ? p.X - ltX : p.X + rbX;
        float top = p.Y + ltY;
        float bottom = p.Y + rbY;
        // WZ attack1 (idx=0) has no disease field; per Wiki, full emerge inflicts Stun 3s.
        PlayerStatus? status = atk.Disease == 123 || p.AttackIndex == 0 ? PlayerStatus.Stun : null;
        int statusMs = status == PlayerStatus.Stun ? 3_000 : 0;
        foreach (var pl in here)
        {
            if (Players.IsDead(pl.id) || Players.IsInvincible(pl.id)) continue;
            if (pl.x < left || pl.x > right || pl.y < top || pl.y > bottom) continue;
            sbyte kb = atk.Knockback ? (sbyte)(pl.x >= p.X ? 1 : -1) : (sbyte)0;
            Events.Raise(new FixedHurtEvent(v.Map, atk.FixDamR, Owner: pl.id, Stun: status == PlayerStatus.Stun, Status: status, StatusMs: statusMs, KnockDir: kb));
        }
    }

    // Safe zone directly underneath Vellum's body (WZ attack10 rb.x = -635 mirrored symmetrically when facing right).
    public static bool InVellumBeamSafeZone(float bossX, float playerX) =>
        Math.Abs(playerX - bossX) < CraData.VellumDeepBreathSafeX;

    public static bool InVellumBeamPullRange(float bossX, bool facingRight, float playerX, float playerY)
    {
        if (playerY < CraData.VellumGroundY - 1300 || playerY > CraData.VellumGroundY + 70) return false;
        if (InVellumBeamSafeZone(bossX, playerX)) return false;
        return facingRight ? playerX >= bossX + CraData.VellumDeepBreathSafeX : playerX <= bossX - CraData.VellumDeepBreathSafeX;
    }

    private void SpawnVellumStalactites(VellumFight v, List<(int id, int map, float x, float y)> here)
    {
        int count = here.Count > 0 ? Math.Min(4, 2 + v.Rng.Next(0, 3)) : 2;
        for (int i = 0; i < count; i++)
        {
            float sx = i == 0 && here.Count > 0
                ? ClampVellumX(here[v.Rng.Next(here.Count)].x + v.Rng.Next(-80, 81))
                : v.Rng.Next(CraData.VellumFloorLeftX + 120, CraData.VellumFloorRightX - 119);
            SpawnHazard(v.Map, Net.HazardDebuff, "debuff_stone", sx, CraData.VellumGroundY, CraData.VellumGroundY, 1f,
                warnMs: CraData.VellumStoneWarnMs, status: PlayerStatus.Stun, statusMs: 3_000, hitHalfW: 52, hitHeight: 163);
        }
    }

    private void TickVellumTails(VellumFight v, int ms, List<(int id, int map, float x, float y)> here)
    {
        for (int i = v.PendingTails.Count - 1; i >= 0; i--)
        {
            var pt = v.PendingTails[i];
            pt.DelayMs -= ms;
            if (pt.DelayMs > 0) continue;
            v.PendingTails.RemoveAt(i);
            var tail = PlantVellumMob(v.Map, CraData.VellumTailMob, pt.X, CraData.VellumGroundY, facingRight: false);
            tail.Pose?.Play("attack1");
            v.Tails.Add(new VellumFight.ActiveTail { Uid = tail.Uid, X = pt.X });
            FightSpawn(tail, facingRight: false, firstAction: "attack1");
        }

        for (int i = v.Tails.Count - 1; i >= 0; i--)
        {
            var t = v.Tails[i];
            var m = LiveByUid(t.Uid);
            if (m == null) { v.Tails.RemoveAt(i); continue; }
            t.HitDelayMs -= ms;
            if (!t.HitDone && t.HitDelayMs <= 0)
            {
                t.HitDone = true;
                foreach (var pl in here)
                {
                    if (Players.IsDead(pl.id) || Players.IsInvincible(pl.id)) continue;
                    if (pl.x >= t.X - 157 && pl.x <= t.X + 147 && pl.y >= CraData.VellumGroundY - 387 && pl.y <= CraData.VellumGroundY)
                        Events.Raise(new FixedHurtEvent(v.Map, CraData.VellumTailDmgPct, Owner: pl.id));
                }
            }
            t.LeftMs -= ms;
            if (t.LeftMs <= 0)
            {
                RemoveFightMob(m);
                v.Tails.RemoveAt(i);
            }
        }
    }
}
