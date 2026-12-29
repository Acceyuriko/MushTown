using MushTown.Shared;

namespace MushTown.Server;

// Chaos Pink Bean (270051100) statue-phase AI (CPB-2), ground body 8820212 3-bar AI (CPB-3),
// Chaos Mini Bean (8820107), Throne Mini Bean (8820007), and Banish (270051200).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, PinkBeanFight> _cpbFights = new();

    public PinkBeanFight? PinkBeanFightOf(int map) => _cpbFights.GetValueOrDefault(RoomKey(map));

    // CPB-1/CPB-2: Spawn throne Pink Bean (8820100, invincible while statues live) and 5 terminal statues at (5, -46).
    private void StartPinkBeanFight(int map)
    {
        if (_cpbFights.TryGetValue(map, out var existing) && (existing.BodyUid != 0 || (existing.IsThroneUid(_cpbThroneUid) && LiveByUid(_cpbThroneUid) != null)))
            return;

        var fight = new PinkBeanFight(map);
        var throneSt = _assets.Mob(PinkBeanData.ThroneMob);
        var throne = Plant(_uids.NextMob(), PinkBeanData.ThroneMob, map, PinkBeanData.StatueSpawnX, PinkBeanData.StatueSpawnY, throneSt);
        throne.MaxHp = 1;
        throne.Hp = 1;
        throne.Rooted = true;
        throne.Harmless = true;
        throne.Invincible = true; // statues guard the throne until all 5 fall (CPB-3 drops body 8820212)
        throne.Untouchable = true;
        throne.FacingRight = false;
        _cpbThroneUid = throne.Uid;
        fight.ThroneUid = throne.Uid;
        AddMob(throne);
        FightSpawn(throne, facingRight: false, firstAction: "stand");

        _cpbStatueUids.Clear();
        foreach (int sid in PinkBeanData.StatueIds)
        {
            var st = _assets.Mob(sid);
            var statue = Plant(_uids.NextMob(), sid, map, PinkBeanData.StatueSpawnX, PinkBeanData.StatueSpawnY, st);
            long maxHp = PinkBeanData.StatueMaxHp(sid);
            statue.MaxHp = maxHp;
            statue.Hp = maxHp;
            statue.Rooted = true;
            statue.Harmless = true; // statue damage is handled by scripted attacks below
            statue.FacingRight = false;
            _cpbStatueUids.Add(statue.Uid);
            fight.StatueUids[sid] = statue.Uid;
            AddMob(statue);
            FightSpawn(statue, facingRight: false, firstAction: "stand");
        }
        _cpbFights[map] = fight;
        Events.Raise(new BossStateEvent(map, PinkBeanData.ThroneMob, 1, BossFlags: 0));
    }

    private void ClearPinkBeanMobs()
    {
        if (_cpbThroneUid != 0 && LiveByUid(_cpbThroneUid) is { } throne) RemoveFightMob(throne);
        _cpbThroneUid = 0;
        foreach (int uid in _cpbStatueUids)
            if (LiveByUid(uid) is { } statue) RemoveFightMob(statue);
        _cpbStatueUids.Clear();
    }

    public void EndPinkBeanFight(PinkBeanFight f, bool failed)
    {
        if (failed) f.Fail();
        else f.Clear();

        f.PendingAttacks.Clear();
        foreach (int uid in f.ChaosMiniBeanUids.ToList())
            if (LiveByUid(uid) is { } cmb) RemoveFightMob(cmb);
        f.ChaosMiniBeanUids.Clear();
        foreach (int uid in f.MiniBeanUids.ToList())
            if (LiveByUid(uid) is { } mb) RemoveFightMob(mb);
        f.MiniBeanUids.Clear();
        f.MiniBeanActionCds.Clear();

        if (f.BodyUid != 0 && LiveByUid(f.BodyUid) is { } body) RemoveFightMob(body);
        f.BodyUid = 0;
        f.BodyStage = 0;
        f.BodyReflectLeftMs = 0;
        f.BodyAnimLockMs = 0;
        f.BodyTeleportLeftMs = 0;

        foreach (int uid in f.StatueUids.Values.ToList())
            if (LiveByUid(uid) is { } statue) RemoveFightMob(statue);
        f.StatueUids.Clear();
        f.StatueReflectLeftMs.Clear();
        f.RecomputeBossFlags();

        if (f.ThroneUid != 0 && LiveByUid(f.ThroneUid) is { } throne) RemoveFightMob(throne);
        f.ThroneUid = 0;

        ClearPinkBeanMists(f);

        ClearHazards(f.Map);
        ClearHazards(PinkBeanData.BanishMap);
        foreach (var drop in _drops.Live<GroundDrop>().Where(d => d.Map == PinkBeanData.BanishMap).ToList())
            _drops.Remove(drop);

        _cpbThroneUid = 0;
        _cpbStatueUids.Clear();
        _cpbFights.Remove(f.Map);

        Events.Raise(new BossStateEvent(f.Map, 0, 0, BossFlags: 0));
        Events.Raise(new BossStateEvent(PinkBeanData.BanishMap, 0, 0, BossFlags: 0));
    }

    private void RaisePinkBeanRoomState(int battleMap, List<(int id, int map, float x, float y)> roomPlayers)
    {
        var state = RoomState(battleMap);
        Events.Raise(state);
        if (roomPlayers.Any(p => p.map == PinkBeanData.BanishMap))
            Events.Raise(state with { Map = PinkBeanData.BanishMap });
    }

    private void OnPinkBeanStatueDied(PinkBeanFight f, int uid)
    {
        int mobId = f.RemoveStatue(uid);
        _cpbStatueUids.Remove(uid);
        if (mobId == 0) return;

        var roomPlayers = Players.Snapshot().Concat(_tickPlayers)
            .Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap)
            .DistinctBy(p => p.id)
            .ToList();

        if (f.StatueUids.Count == 0 && !f.StatuesCleared)
        {
            f.StatuesCleared = true;
            SpawnPinkBeanBody(f, stage: 1, PinkBeanData.StatueSpawnX, PinkBeanData.BattleGroundY, facingRight: false);
            RaisePinkBeanRoomState(f.Map, roomPlayers);
            return;
        }
        RaisePinkBeanRoomState(f.Map, roomPlayers);
    }

    // CPB-3: Remove throne 8820100 (no grave, no drop) and spawn ground body 8820212 at the requested HP bar stage (1/2/3).
    public Mob SpawnPinkBeanBody(PinkBeanFight f, int stage, float x, float y, bool facingRight)
    {
        if (f.ThroneUid != 0 && LiveByUid(f.ThroneUid) is { } throne)
            RemoveFightMob(throne);
        f.ThroneUid = 0;
        _cpbThroneUid = 0;
        if (f.BodyUid != 0 && LiveByUid(f.BodyUid) is { } prevBody)
            RemoveFightMob(prevBody);
        f.BodyUid = 0;
        f.PendingAttacks.Clear();
        f.BodyReflectLeftMs = 0;
        f.BodyAnimLockMs = 0;
        f.BodyTeleportLeftMs = 0;
        ClearPinkBeanMists(f); // Clear lingering Ariel 131/4 green mists when transitioning to ground body.

        int clamped = Math.Clamp(stage, 1, PinkBeanData.BodyPhaseHps.Length);
        var st = _assets.Mob(PinkBeanData.BodyMob);
        var body = Plant(_uids.NextMob(), PinkBeanData.BodyMob, f.Map, x, y, st);
        long maxHp = PinkBeanData.BodyPhaseHps[clamped - 1];
        body.MaxHp = maxHp;
        body.Hp = maxHp;
        body.Rooted = true;
        body.Harmless = true;
        body.FacingRight = facingRight;
        f.StatuesCleared = true;
        f.BodyUid = body.Uid;
        f.BodyStage = clamped;
        f.BodyActionCdMs = PinkBeanData.BodyStartCdMs;
        f.RecomputeBossFlags();
        AddMob(body);
        FightSpawn(body, facingRight: facingRight, firstAction: "stand");
        return body;
    }

    // CPB-3 Red-line: Bars 1 (12.6B) and 2 (23.1B) advance to the next bar with NO DropKill and NO Ended=true.
    // Only Bar 3 (33.6B) drops loot, sets 5m ClearedMs countdown, sets Ended=true, and cleans up via EndPinkBeanFight.
    private void OnPinkBeanBodyDied(PinkBeanFight f, Mob m, Random rng, int attacker, Build build)
    {
        f.PendingAttacks.RemoveAll(p => p.SourceUid == m.Uid);
        f.BodyReflectLeftMs = 0;
        f.BodyTeleportLeftMs = 0;

        if (f.BodyStage < 3)
        {
            // Must set m.Hp = 1 BEFORE HitPipeline reads m.Hp to emit the Hit frame, otherwise HpLeft=0 triggers die1 + cpb_body_die.
            // Remove the old bar entity silently via FightTake while spawning the fresh next bar.
            m.Hp = 1;
            FightTake(m);
            int nextStage = f.BodyStage + 1;
            SpawnPinkBeanBody(f, nextStage, m.X, m.Y, m.FacingRight);
            var roomPlayers = Players.Snapshot().Concat(_tickPlayers)
                .Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap)
                .DistinctBy(p => p.id)
                .ToList();
            RaisePinkBeanRoomState(f.Map, roomPlayers);
            return;
        }

        // Bar 3 defeated: real DropKill + 5m loot countdown + Ended=true + full cleanup.
        DropKill(m, rng, attacker, build);
        if (_rooms.TryGetValue(f.Map, out var room))
        {
            room.LeftMs = BossRoomState.ClearedMs;
            room.Ended = true;
        }
        var clearPlayers = Players.Snapshot().Concat(_tickPlayers)
            .Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap)
            .DistinctBy(p => p.id)
            .ToList();
        EndPinkBeanFight(f, failed: false);
        // Immediately broadcast the 5m ClearedMs loot countdown to both BattleMap and BanishMap (CPB-3 r2 P2).
        RaisePinkBeanRoomState(f.Map, clearPlayers);
    }

    private void TickPinkBean(PinkBeanFight f, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves, List<(Hit hit, int attacker)> strikes)
    {
        if (ms <= 0 || f.Cleared || f.Failed) return;
        if (_rooms.TryGetValue(f.Map, out var room) && !room.Started) return;

        var battlePlayers = players.Where(p => p.map == f.Map && !Players.IsDead(p.id)).ToList();
        var roomPlayers = players.Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap).ToList();

        // Always tick active Ariel green mists & reflect timers even if the caster is bound/dead.
        TickPinkBeanMists(f, ms, battlePlayers);
        TickPinkBeanReflectTimers(f, ms, roomPlayers);

        if (battlePlayers.Count == 0) return;

        if (!f.StatuesCleared)
        {
            TickPinkBeanThrone(f, ms, strikes);
            foreach (int sid in PinkBeanData.StatueIds)
            {
                if (!f.StatueUids.TryGetValue(sid, out int suid)) continue;
                var statue = LiveByUid(suid);
                if (statue == null || statue.Hp <= 0) continue;
                if (statue.Statuses.Has(MobStatusKind.Bind)) continue;
                TickPinkBeanStatue(f, statue, ms, battlePlayers, roomPlayers, strikes);
            }
        }
        else if (f.BodyUid != 0 && LiveByUid(f.BodyUid) is { Hp: > 0 } body)
        {
            TickPinkBeanBody(f, body, ms, battlePlayers, roomPlayers, moves);
        }

        // Throne-summoned Mini Beans (8820007) and body-summoned Chaos Mini Beans (8820107).
        TickPinkBeanMiniBeans(f, f.MiniBeanUids, PinkBeanData.ThroneMiniBeanMob, ms, battlePlayers);
        TickPinkBeanMiniBeans(f, f.ChaosMiniBeanUids, PinkBeanData.ChaosMiniBeanMob, ms, battlePlayers);
    }

    private void TickPinkBeanMists(PinkBeanFight f, int ms, List<(int id, int map, float x, float y)> battlePlayers)
    {
        for (int i = f.GreenMists.Count - 1; i >= 0; i--)
        {
            var mist = f.GreenMists[i];
            mist.LifeLeftMs -= ms;
            mist.TickAccMs += ms;
            while (mist.TickAccMs >= PinkBeanData.ArielMistTickMs)
            {
                mist.TickAccMs -= PinkBeanData.ArielMistTickMs;
                foreach (var p in battlePlayers)
                {
                    if (Players.IsInvincible(p.id)) continue;
                    if (p.x < mist.LeftX || p.x > mist.RightX) continue;
                    if (p.y < mist.TopY || p.y > mist.BottomY + 14) continue;
                    Events.Raise(new FixedHurtEvent(f.Map, 0, Owner: p.id, FlatDamage: PinkBeanData.ArielMistDamage));
                }
            }
            if (mist.LifeLeftMs <= 0)
            {
                foreach (int hUid in mist.HazardUids)
                {
                    f.ActiveHazardUids.Remove(hUid);
                    Events.Raise(new HazardClearEvent(hUid, f.Map));
                }
                f.GreenMists.RemoveAt(i);
            }
        }
    }

    private void TickPinkBeanReflectTimers(PinkBeanFight f, int ms, List<(int id, int map, float x, float y)> roomPlayers)
    {
        bool changed = false;
        foreach (int mobId in f.StatueReflectLeftMs.Keys.ToList())
        {
            int left = f.StatueReflectLeftMs[mobId] - ms;
            if (left <= 0)
            {
                f.StatueReflectLeftMs.Remove(mobId);
                changed = true;
            }
            else
            {
                f.StatueReflectLeftMs[mobId] = left;
            }
        }
        if (f.BodyReflectLeftMs > 0)
        {
            f.BodyReflectLeftMs = Math.Max(0, f.BodyReflectLeftMs - ms);
            if (f.BodyReflectLeftMs == 0) changed = true;
        }
        if (changed)
        {
            f.RecomputeBossFlags();
            RaisePinkBeanRoomState(f.Map, roomPlayers);
        }
    }

    private void TickPinkBeanThrone(PinkBeanFight f, int ms, List<(Hit hit, int attacker)>? strikes)
    {
        var throne = LiveByUid(f.ThroneUid);
        if (throne == null || throne.Statuses.Has(MobStatusKind.Bind)) return;

        f.ThroneSummonCdMs = Math.Max(0, f.ThroneSummonCdMs - ms);
        f.ThroneSkillCdMs = Math.Max(0, f.ThroneSkillCdMs - ms);

        // S3: 200/102 summon 6 x 8820007 (strictly distinct from CPB-3 ground 8820107).
        if (f.ThroneSummonCdMs <= 0 && f.MiniBeanUids.Count < PinkBeanData.ThroneMiniBeanMaxAlive)
        {
            f.ThroneSkillCdMs = PinkBeanData.ThroneSkillIntervalMs;
            CastThroneSummonMiniBeans(f, throne);
            return;
        }

        // S1: 114/3 support heal for alive statues (plus S2/S4..S8 action telegraph cycle).
        if (f.ThroneSkillCdMs <= 0)
        {
            f.ThroneSkillCdMs = PinkBeanData.ThroneSkillIntervalMs;
            int roll = f.Rng.Next(3);
            if (roll == 0)
            {
                SetPinkBeanAction(throne, "skill1");
                HealAlivePinkBeanStatues(f, PinkBeanData.ThroneHealAmount, strikes);
            }
            else
            {
                int[] supportActions = { 2, 4, 5, 6, 7, 8 };
                int act = supportActions[f.Rng.Next(supportActions.Length)];
                SetPinkBeanAction(throne, $"skill{act}");
            }
        }
    }

    public int CastThroneSummonMiniBeans(PinkBeanFight f, Mob throne, List<(int id, int map, float x, float y)>? battlePlayers = null)
    {
        f.ThroneSummonCdMs = PinkBeanData.ThroneSummonIntervalMs;
        SetPinkBeanAction(throne, "skill3");
        int canSpawn = Math.Min(PinkBeanData.ThroneMiniBeanCount, PinkBeanData.ThroneMiniBeanMaxAlive - f.MiniBeanUids.Count);
        if (canSpawn <= 0) return 0;
        var players = battlePlayers ?? Players.Snapshot().Concat(_tickPlayers).Where(p => p.map == f.Map && !Players.IsDead(p.id)).DistinctBy(p => p.id).ToList();
        var st = _assets.Mob(PinkBeanData.ThroneMiniBeanMob);
        int spawned = 0;
        for (int i = 0; i < canSpawn; i++)
        {
            float ox = -240f + i * 96f + f.Rng.Next(-16, 17);
            float sx = Math.Clamp(throne.X + ox, PinkBeanData.BattleLeftX + 60, PinkBeanData.BattleRightX - 60);
            bool faceRight = players.Count > 0 && players.OrderBy(p => Math.Abs(p.x - sx)).First().x >= sx;
            var mb = Plant(_uids.NextMob(), PinkBeanData.ThroneMiniBeanMob, f.Map, sx, PinkBeanData.BattleGroundY, st);
            mb.MaxHp = PinkBeanData.ThroneMiniBeanMaxHp;
            mb.Hp = PinkBeanData.ThroneMiniBeanMaxHp;
            mb.Rooted = true;
            mb.Harmless = true;
            mb.FacingRight = faceRight;
            f.MiniBeanUids.Add(mb.Uid);
            f.MiniBeanActionCds[mb.Uid] = PinkBeanData.MiniBeanStartCdMs;
            AddMob(mb);
            FightSpawn(mb, facingRight: faceRight, firstAction: "fly");
            spawned++;
        }
        return spawned;
    }

    // CPB-3 Ground body 8820212 AI: S2 intentionally omitted (no WZ info/skill reference).
    private void TickPinkBeanBody(
        PinkBeanFight f,
        Mob body,
        int ms,
        List<(int id, int map, float x, float y)> battlePlayers,
        List<(int id, int map, float x, float y)> roomPlayers,
        List<Move> moves)
    {
        // Bind check at top: clear in-flight A3 (clearAreaWarningOnBind=1) and freeze scheduling/anim lock/teleport/pending hits.
        if (body.Statuses.Has(MobStatusKind.Bind))
        {
            f.ClearPendingA3(body.Uid);
            return;
        }

        // Advance body's pending attacks (A1..A4) even while animation lock is running (e.g. A3 hits at 4250ms > 2400ms lock).
        for (int i = f.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var p = f.PendingAttacks[i];
            if (p.SourceUid != body.Uid) continue;
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            f.PendingAttacks.RemoveAt(i);
            ResolvePinkBeanBodyPending(f, p, battlePlayers);
        }

        // Complete pending S6 teleport (170/8) while animation lock holds movement until skillAfter6 completes.
        if (f.BodyTeleportLeftMs > 0)
        {
            f.BodyTeleportLeftMs = Math.Max(0, f.BodyTeleportLeftMs - ms);
            if (f.BodyTeleportLeftMs == 0)
            {
                body.X = Math.Clamp(f.BodyTeleportTargetX, PinkBeanData.BattleLeftX + 60, PinkBeanData.BattleRightX - 60);
                body.Y = PinkBeanData.BattleGroundY;
                if (battlePlayers.Count > 0)
                {
                    var nearest = battlePlayers.OrderBy(p => Math.Abs(p.x - body.X)).First();
                    body.FacingRight = nearest.x >= body.X;
                }
                SetPinkBeanAction(body, "skillAfter6");
                moves.Add(new Move(body.Uid, f.Map, body.X, body.Y, body.FacingRight));
            }
        }

        if (f.BodyAnimLockMs > 0)
            f.BodyAnimLockMs = Math.Max(0, f.BodyAnimLockMs - ms);

        f.BodyActionCdMs = Math.Max(0, f.BodyActionCdMs - ms);
        f.BodyA4CdMs = Math.Max(0, f.BodyA4CdMs - ms);
        f.BodyS1CdMs = Math.Max(0, f.BodyS1CdMs - ms);
        f.BodyS3CdMs = Math.Max(0, f.BodyS3CdMs - ms);
        f.BodyS4CdMs = Math.Max(0, f.BodyS4CdMs - ms);
        f.BodyS5CdMs = Math.Max(0, f.BodyS5CdMs - ms);
        f.BodyS6CdMs = Math.Max(0, f.BodyS6CdMs - ms);
        f.BodyS7CdMs = Math.Max(0, f.BodyS7CdMs - ms);

        // Lock movement & new casts while animation is still playing (prevents sliding/moonwalk mid-swing).
        if (f.BodyAnimLockMs > 0 || f.BodyTeleportLeftMs > 0) return;

        // Chase nearest player horizontally while no attack/skill animation or pending non-A3 hit is in flight.
        bool busy = f.PendingAttacks.Any(p => p.SourceUid == body.Uid && p.Action != "attack3");
        var nearestTarget = battlePlayers.OrderBy(p => Math.Abs(p.x - body.X)).First();
        if (!busy)
        {
            float dx = nearestTarget.x - body.X;
            if (Math.Abs(dx) > 40f)
            {
                bool right = dx > 0f;
                float step = PinkBeanData.BodyWalkSpeedPxPerSec * (ms / 1000f);
                body.X = Math.Clamp(body.X + (right ? Math.Min(step, dx) : Math.Max(-step, dx)), PinkBeanData.BattleLeftX + 60, PinkBeanData.BattleRightX - 60);
                body.FacingRight = right;
                moves.Add(new Move(body.Uid, f.Map, body.X, body.Y, body.FacingRight));
            }
        }

        if (f.PendingAttacks.Any(p => p.SourceUid == body.Uid) || f.BodyActionCdMs > 0) return;

        // Always face nearest player BEFORE starting any attack or skill (fixes backwards casting).
        body.FacingRight = nearestTarget.x >= body.X;

        int hpPct = body.MaxHp > 0 ? (int)(body.Hp * 100L / body.MaxHp) : 100;

        // S1 (201/9): HP <= 80%, CD 60s -> summon 12 x 8820107 Chaos Mini Beans (distinct from 8820007).
        if (hpPct <= PinkBeanData.BodyS1HpPct && f.BodyS1CdMs <= 0 && f.ChaosMiniBeanUids.Count < PinkBeanData.ChaosMiniBeanMaxAlive)
        {
            f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
            CastBodySummonChaosMiniBeans(f, body, battlePlayers);
            return;
        }
        // S3 (133/13): HP <= 80%, CD 60s -> Zombify 60s (-50% potion efficiency).
        if (hpPct <= PinkBeanData.BodyS3HpPct && f.BodyS3CdMs <= 0)
        {
            f.BodyS3CdMs = PinkBeanData.BodyS3IntervalMs;
            f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
            f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs("skill3");
            SetPinkBeanAction(body, "skill3");
            foreach (var pl in battlePlayers)
                if (!Players.IsInvincible(pl.id))
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffZombify, PinkBeanData.ZombifyPotionPct, PinkBeanData.BodyS3ZombifyMs, body.X, Owner: pl.id));
            return;
        }
        // S4 (132/12): Reverse 10s (CD 30s). No WZ 145 reflect on ground body 8820212.
        if (f.BodyS4CdMs <= 0)
        {
            f.BodyS4CdMs = PinkBeanData.BodyS4IntervalMs;
            f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
            ActivateBodyS4Reverse(f, body, battlePlayers);
            return;
        }
        // S5 (128/30): Seduce 4s (CD 180s).
        if (f.BodyS5CdMs <= 0)
        {
            f.BodyS5CdMs = PinkBeanData.BodyS5IntervalMs;
            f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
            f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs("skill5");
            SetPinkBeanAction(body, "skill5");
            foreach (var pl in battlePlayers)
                if (!Players.IsInvincible(pl.id))
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffSeduce, 0, PinkBeanData.BodyS5SeduceMs, body.X, Owner: pl.id));
            return;
        }
        // S6 (170/8): Teleport (skill6 600ms -> skillAfter6 1680ms).
        if (f.BodyS6CdMs <= 0)
        {
            f.BodyS6CdMs = PinkBeanData.BodyS6IntervalMs;
            f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
            f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs("skill6");
            var target = battlePlayers[f.Rng.Next(battlePlayers.Count)];
            f.BodyTeleportLeftMs = PinkBeanData.BodyS6DelayMs;
            f.BodyTeleportTargetX = target.x;
            SetPinkBeanAction(body, "skill6");
            return;
        }
        // S7 (172/4): Ribbon Pig morph 5s (CD 300s).
        if (f.BodyS7CdMs <= 0)
        {
            f.BodyS7CdMs = PinkBeanData.BodyS7IntervalMs;
            f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
            f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs("skill7");
            SetPinkBeanAction(body, "skill7");
            foreach (var pl in battlePlayers)
                if (!Players.IsInvincible(pl.id))
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffPig, 2, PinkBeanData.BodyS7PigMs, body.X, Owner: pl.id));
            return;
        }
        // S8 (138/4): [未核实] exact control semantics unavailable in WZ; intentionally skipped.

        // Attacks A1..A4 (A4 takes priority when off 10s cooltime).
        f.BodyActionCdMs = PinkBeanData.BodyAttackCdMs;
        if (f.BodyA4CdMs <= 0)
        {
            f.BodyA4CdMs = PinkBeanData.BodyA4CdMs;
            ScheduleBodyAttack(f, body, 4);
            return;
        }
        int pick = f.Rng.Next(1, 4); // 1, 2, or 3
        ScheduleBodyAttack(f, body, pick);
    }

    public int CastBodySummonChaosMiniBeans(PinkBeanFight f, Mob body, List<(int id, int map, float x, float y)>? battlePlayers = null)
    {
        f.BodyS1CdMs = PinkBeanData.BodyS1IntervalMs;
        f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs("skill1");
        SetPinkBeanAction(body, "skill1");
        int canSpawn = Math.Min(PinkBeanData.ChaosMiniBeanCount, PinkBeanData.ChaosMiniBeanMaxAlive - f.ChaosMiniBeanUids.Count);
        if (canSpawn <= 0) return 0;
        var players = battlePlayers ?? Players.Snapshot().Concat(_tickPlayers).Where(p => p.map == f.Map && !Players.IsDead(p.id)).DistinctBy(p => p.id).ToList();
        var st = _assets.Mob(PinkBeanData.ChaosMiniBeanMob);
        int spawned = 0;
        for (int i = 0; i < canSpawn; i++)
        {
            float ox = -330f + i * 60f + f.Rng.Next(-14, 15);
            float sx = Math.Clamp(body.X + ox, PinkBeanData.BattleLeftX + 60, PinkBeanData.BattleRightX - 60);
            bool faceRight = players.Count > 0 && players.OrderBy(p => Math.Abs(p.x - sx)).First().x >= sx;
            var cmb = Plant(_uids.NextMob(), PinkBeanData.ChaosMiniBeanMob, f.Map, sx, PinkBeanData.BattleGroundY, st);
            cmb.MaxHp = PinkBeanData.MiniBeanMaxHp;
            cmb.Hp = PinkBeanData.MiniBeanMaxHp;
            cmb.Rooted = true;
            cmb.Harmless = true;
            cmb.FacingRight = faceRight;
            f.ChaosMiniBeanUids.Add(cmb.Uid);
            f.MiniBeanActionCds[cmb.Uid] = PinkBeanData.MiniBeanStartCdMs;
            AddMob(cmb);
            FightSpawn(cmb, facingRight: faceRight, firstAction: "fly");
            spawned++;
        }
        return spawned;
    }

    // S4 (132/12): Reverse 10s (no WZ 145 reflect on ground body 8820212).
    public void ActivateBodyS4Reverse(
        PinkBeanFight f,
        Mob body,
        List<(int id, int map, float x, float y)> battlePlayers)
    {
        f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs("skill4");
        SetPinkBeanAction(body, "skill4");
        foreach (var pl in battlePlayers)
            if (!Players.IsInvincible(pl.id))
                Events.Raise(new FixedHurtEvent(f.Map, 0, Owner: pl.id, Status: PlayerStatus.Reverse, StatusMs: PinkBeanData.BodyS4ReverseMs));
    }

    public PinkBeanFight.PendingAttack ScheduleBodyAttack(PinkBeanFight f, Mob body, int actionNum)
    {
        string action = $"attack{actionNum}";
        f.BodyAnimLockMs = PinkBeanData.BodyAnimLockMs(action);
        SetPinkBeanAction(body, action);
        var pending = new PinkBeanFight.PendingAttack
        {
            SourceUid = body.Uid,
            SourceMobId = PinkBeanData.BodyMob,
            Action = action,
            DelayMs = actionNum switch
            {
                1 => PinkBeanData.BodyA1AfterMs,
                2 => PinkBeanData.BodyA2AfterMs,
                3 => PinkBeanData.BodyA3AfterMs,
                _ => PinkBeanData.BodyA4AfterMs,
            },
            OriginX = (int)body.X,
            OriginY = (int)body.Y,
        };

        if (actionNum == 3)
        {
            var data = _assets.MobData(PinkBeanData.BodyMob);
            var atk3 = data?.Attacks?.FirstOrDefault(a => a.Action == 3);
            if (atk3?.Range is { AreaCount: > 0, AttackCount: > 0, LtX: int rltX, RbX: int rrbX, LtY: int rltY, RbY: int rrbY } range)
            {
                int colW = Math.Max(1, rrbX - rltX);
                var cols = PinkBeanData.PickColumnXs((int)body.X, range.Start, range.AreaCount, range.AttackCount, colW, f.Rng);
                pending.ColumnXs = cols;
                pending.ColumnHalfW = colW / 2;
                pending.ColumnTopOffset = rltY;
                pending.ColumnBottomOffset = rrbY;
                foreach (int cx in cols)
                    Events.Raise(new AreaWarningEvent(body.Uid, "attack3", cx, PinkBeanData.BattleGroundY));
            }
        }

        f.PendingAttacks.Add(pending);
        return pending;
    }

    private void ResolvePinkBeanBodyPending(PinkBeanFight f, PinkBeanFight.PendingAttack p, List<(int id, int map, float x, float y)> battlePlayers)
    {
        if (p.Action == "attack3")
        {
            foreach (var pl in battlePlayers)
            {
                if (Players.IsInvincible(pl.id)) continue;
                bool hit = p.ColumnXs.Any(cx =>
                    Math.Abs(pl.x - cx) <= p.ColumnHalfW &&
                    pl.y >= PinkBeanData.BattleGroundY + p.ColumnTopOffset &&
                    pl.y <= PinkBeanData.BattleGroundY + p.ColumnBottomOffset + 14);
                if (!hit) continue;
                Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.BodyA3Pct, Owner: pl.id));
            }
            return;
        }

        var (ltX, ltY, rbX, rbY) = p.Action switch
        {
            "attack1" => (-400, -600, 400, 0),
            "attack2" => (-800, -600, 800, 600),
            _ => (-1000, -600, 1000, 250),
        };
        foreach (var pl in battlePlayers)
        {
            if (Players.IsInvincible(pl.id)) continue;
            if (pl.x < p.OriginX + ltX || pl.x > p.OriginX + rbX || pl.y < p.OriginY + ltY || pl.y > p.OriginY + rbY + 14) continue;
            switch (p.Action)
            {
                case "attack1":
                    // 30% + Stun (NEVER Stun: true with Status: PlayerStatus.Stun).
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.BodyA1Pct, Owner: pl.id, Stun: false, Status: PlayerStatus.Stun, StatusMs: PinkBeanData.StunMs));
                    break;
                case "attack2":
                    // Strong knockback roar (±800 x ±600).
                    sbyte dir = pl.x >= p.OriginX ? (sbyte)1 : (sbyte)-1;
                    Events.Raise(new FixedHurtEvent(f.Map, 0, Owner: pl.id, KnockDir: dir));
                    break;
                default:
                    // A4: 1/1 deadlyAttack (Pct: 99) + 120/10 Seal.
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.DeadlyAttackPct, Owner: pl.id));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffSeal, 0, PinkBeanData.SealMs, p.OriginX, Owner: pl.id));
                    break;
            }
        }
    }

    private void TickPinkBeanStatue(
        PinkBeanFight f,
        Mob statue,
        int ms,
        List<(int id, int map, float x, float y)> battlePlayers,
        List<(int id, int map, float x, float y)> roomPlayers,
        List<(Hit hit, int attacker)>? strikes)
    {
        int sid = statue.MobId;

        for (int i = f.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var p = f.PendingAttacks[i];
            if (p.SourceUid != statue.Uid) continue;
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            f.PendingAttacks.RemoveAt(i);
            ResolvePinkBeanPending(f, p, battlePlayers, roomPlayers);
        }

        if (sid == PinkBeanData.MuninMob) f.MuninBanishCdMs = Math.Max(0, f.MuninBanishCdMs - ms);
        if (sid == PinkBeanData.ArielMob)
        {
            f.ArielHealCdMs = Math.Max(0, f.ArielHealCdMs - ms);
            f.ArielMistCdMs = Math.Max(0, f.ArielMistCdMs - ms);
            f.ArielPullCdMs = Math.Max(0, f.ArielPullCdMs - ms);
        }

        int actCd = Math.Max(0, f.StatueActionCds.GetValueOrDefault(sid) - ms);
        int skCd = Math.Max(0, f.StatueSkillCds.GetValueOrDefault(sid) - ms);
        f.StatueActionCds[sid] = actCd;
        f.StatueSkillCds[sid] = skCd;

        if (f.PendingAttacks.Any(p => p.SourceUid == statue.Uid)) return;

        if (sid == PinkBeanData.MuninMob && f.MuninBanishCdMs <= 0 && TryScheduleMuninBanish(f, statue, battlePlayers))
            return;

        if (sid == PinkBeanData.ArielMob)
        {
            if (f.ArielHealCdMs <= 0)
            {
                f.ArielHealCdMs = PinkBeanData.ArielHealIntervalMs;
                f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
                SetPinkBeanAction(statue, "skill2");
                HealAlivePinkBeanStatues(f, PinkBeanData.ArielHealAmount, strikes);
                return;
            }
            if (f.ArielMistCdMs <= 0)
            {
                f.ArielMistCdMs = PinkBeanData.ArielMistIntervalMs;
                f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
                SetPinkBeanAction(statue, "skill2");
                SpawnArielGreenMist(f);
                return;
            }
            if (f.ArielPullCdMs <= 0)
            {
                f.ArielPullCdMs = PinkBeanData.ArielPullIntervalMs;
                f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
                TriggerArielPull(f, statue, battlePlayers);
                return;
            }
        }

        if (skCd <= 0 && sid == PinkBeanData.RexMob)
        {
            // Rex S1: 132/2 Reverse 15s (no WZ 145 reflect on Rex).
            f.StatueSkillCds[sid] = PinkBeanData.StatueSkillCdMs;
            f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
            SetPinkBeanAction(statue, "skill1");
            foreach (var pl in battlePlayers)
                if (!Players.IsInvincible(pl.id))
                    Events.Raise(new FixedHurtEvent(f.Map, 0, Owner: pl.id, Status: PlayerStatus.Reverse, StatusMs: PinkBeanData.ReverseMs));
            return;
        }
        if (skCd <= 0 && sid is PinkBeanData.HuginMob or PinkBeanData.MuninMob or PinkBeanData.ArielMob)
        {
            // Hugin (145/15, 145/10), Munin (145/15), and Ariel (145/13) Reflect.
            f.StatueSkillCds[sid] = PinkBeanData.StatueSkillCdMs;
            f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
            ActivateStatueReflect(f, statue, roomPlayers);
            return;
        }

        if (actCd > 0) return;
        f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
        ScheduleStatueAttack(f, statue);
    }

    private void ScheduleStatueAttack(PinkBeanFight f, Mob statue)
    {
        int sid = statue.MobId;
        var data = _assets.MobData(sid);
        if (data?.Attacks == null || data.Attacks.Count == 0) return;
        var atk = data.Attacks[f.Rng.Next(data.Attacks.Count)];
        string action = $"attack{atk.Action}";
        SetPinkBeanAction(statue, action);

        var pending = new PinkBeanFight.PendingAttack
        {
            SourceUid = statue.Uid,
            SourceMobId = sid,
            Action = action,
            DelayMs = Math.Max(100, atk.AttackAfter > 0 ? atk.AttackAfter : 1000),
            OriginX = (int)statue.X,
            OriginY = (int)statue.Y,
        };

        if (atk.Range is { AreaCount: > 0, AttackCount: > 0, LtX: int rltX, RbX: int rrbX, LtY: int rltY, RbY: int rrbY } range)
        {
            int colW = Math.Max(1, rrbX - rltX);
            var cols = PinkBeanData.PickColumnXs((int)statue.X, range.Start, range.AreaCount, range.AttackCount, colW, f.Rng);
            pending.ColumnXs = cols;
            pending.ColumnHalfW = colW / 2;
            pending.ColumnTopOffset = rltY;
            pending.ColumnBottomOffset = rrbY;
            foreach (int cx in cols)
                Events.Raise(new AreaWarningEvent(statue.Uid, action, cx, PinkBeanData.BattleGroundY));
        }

        f.PendingAttacks.Add(pending);
    }

    private void ResolvePinkBeanPending(
        PinkBeanFight f,
        PinkBeanFight.PendingAttack p,
        List<(int id, int map, float x, float y)> battlePlayers,
        List<(int id, int map, float x, float y)> roomPlayers)
    {
        if (p.SourceMobId is PinkBeanData.ThroneMiniBeanMob or PinkBeanData.ChaosMiniBeanMob)
        {
            ResolveMiniBeanAttack(f, p, battlePlayers);
            return;
        }

        if (p.ColumnXs.Length > 0)
        {
            foreach (var pl in battlePlayers)
            {
                if (Players.IsInvincible(pl.id)) continue;
                bool hit = p.ColumnXs.Any(cx =>
                    Math.Abs(pl.x - cx) <= p.ColumnHalfW &&
                    pl.y >= PinkBeanData.BattleGroundY + p.ColumnTopOffset &&
                    pl.y <= PinkBeanData.BattleGroundY + p.ColumnBottomOffset + 14);
                if (!hit) continue;
                ApplyStatueHit(f, p.SourceMobId, p.Action, pl.id);
            }
            return;
        }

        var data = _assets.MobData(p.SourceMobId);
        var atk = data?.Attacks?.FirstOrDefault(a => $"attack{a.Action}" == p.Action);
        if (atk?.Range is not { LtX: int rltX, RbX: int rrbX, LtY: int rltY, RbY: int rrbY }) return;
        float left = p.OriginX + rltX;
        float right = p.OriginX + rrbX;
        float top = p.OriginY + rltY;
        float bottom = p.OriginY + rrbY;
        foreach (var pl in battlePlayers)
        {
            if (Players.IsInvincible(pl.id)) continue;
            if (pl.x < left || pl.x > right || pl.y < top || pl.y > bottom + 14) continue;
            ApplyStatueHit(f, p.SourceMobId, p.Action, pl.id);
        }
    }

    private void ApplyStatueHit(PinkBeanFight f, int mobId, string action, int playerId)
    {
        switch (mobId)
        {
            case PinkBeanData.SolomonMob:
                if (action == "attack1")
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.DeadlyAttackPct, Owner: playerId, Stun: false, Status: PlayerStatus.Stun, KnockDir: 1, StatusMs: PinkBeanData.StunMs));
                else if (action == "attack2")
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffSeal, 0, PinkBeanData.SealMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                else
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack3Pct, Owner: playerId, Status: PlayerStatus.Slow, StatusMs: PinkBeanData.SlowMs));
                break;

            case PinkBeanData.RexMob:
                if (action == "attack1")
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.DeadlyAttackPct, Owner: playerId, KnockDir: -1));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffZombify, PinkBeanData.ZombifyPotionPct, PinkBeanData.ZombifyMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                else if (action == "attack2")
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId, Status: PlayerStatus.Blind, StatusMs: PinkBeanData.BlindMs));
                else
                    // Rex A3: WZ 125/9 Poison (aligned with plans/2026-12-28-pink-bean.md).
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack3Pct, Owner: playerId, Status: PlayerStatus.Poison, StatusMs: Fighter.PoisonMs));
                break;

            case PinkBeanData.HuginMob:
                if (action == "attack1")
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId, Status: PlayerStatus.Slow, StatusMs: PinkBeanData.SlowMs));
                else
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueColumnPct, Owner: playerId));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffZombify, PinkBeanData.ZombifyPotionPct, PinkBeanData.ZombifyMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                break;

            case PinkBeanData.MuninMob:
                if (action == "attack1")
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId, Status: PlayerStatus.Reverse, StatusMs: PinkBeanData.MuninReverseMs));
                else
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueColumnPct, Owner: playerId, Stun: false, Status: PlayerStatus.Stun, StatusMs: PinkBeanData.StunMs));
                break;

            case PinkBeanData.ArielMob:
                if (action == "attack1")
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueColumnPct, Owner: playerId, Status: PlayerStatus.Blind, StatusMs: PinkBeanData.BlindMs));
                else
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.DeadlyAttackPct, Owner: playerId, Stun: false, Status: PlayerStatus.Stun, KnockDir: 1, StatusMs: PinkBeanData.StunMs));
                break;
        }
    }

    public void ActivateStatueReflect(PinkBeanFight f, Mob statue, List<(int id, int map, float x, float y)> roomPlayers)
    {
        SetPinkBeanAction(statue, "skill1");
        f.StatueReflectLeftMs[statue.MobId] = PinkBeanData.StatueReflectDurationMs;
        statue.Statuses.Add(MobStatusKind.Reflect, PinkBeanData.StatueReflectDamagePct, PinkBeanData.StatueReflectDurationMs);
        f.RecomputeBossFlags();
        RaisePinkBeanRoomState(f.Map, roomPlayers);
    }

    public bool TryScheduleMuninBanish(PinkBeanFight f, Mob munin, List<(int id, int map, float x, float y)> battlePlayers)
    {
        float left = PinkBeanData.StatueSpawnX + PinkBeanData.MuninBanishLeft;
        float right = PinkBeanData.StatueSpawnX + PinkBeanData.MuninBanishRight;
        float top = PinkBeanData.StatueSpawnY + PinkBeanData.MuninBanishTop;
        float bottom = PinkBeanData.StatueSpawnY + PinkBeanData.MuninBanishBottom;
        var candidates = battlePlayers
            .Where(p => !Players.IsInvincible(p.id) && p.x >= left && p.x <= right && p.y >= top && p.y <= bottom + 14)
            .ToList();
        if (candidates.Count == 0) return false;

        f.MuninBanishCdMs = PinkBeanData.MuninBanishIntervalMs;
        if (f.Rng.Next(100) >= PinkBeanData.MuninBanishProp) return false;

        SetPinkBeanAction(munin, "skill1");
        var target = candidates[f.Rng.Next(candidates.Count)];
        Events.Raise(new BossLeaveEvent(f.Map, target.id, TargetMap: PinkBeanData.BanishMap));
        return true;
    }

    public int HealAlivePinkBeanStatues(PinkBeanFight f, long amount, List<(Hit hit, int attacker)>? strikes = null)
    {
        if (amount <= 0) return 0;
        int healed = 0;
        foreach (int suid in f.StatueUids.Values)
        {
            var statue = LiveByUid(suid);
            if (statue == null || statue.Hp <= 0 || statue.Hp >= statue.MaxHp) continue;
            statue.Hp = Math.Min(statue.MaxHp, statue.Hp + amount);
            // attacker: -1 prevents solo player (id == 0) from displaying a stray "0" damage number.
            strikes?.Add((new Hit(statue.Uid, f.Map, Damage: 0, HpLeft: statue.Hp, Exp: 0, Skill: 0, Mob: statue.MobId, Crit: false, Settle: true, MpGain: 0, Dot: true), -1));
            healed++;
        }
        return healed;
    }

    private void ClearPinkBeanMists(PinkBeanFight f)
    {
        foreach (int hUid in f.ActiveHazardUids.ToList())
            Events.Raise(new HazardClearEvent(hUid, f.Map));
        f.ActiveHazardUids.Clear();
        f.GreenMists.Clear();
    }

    public PinkBeanFight.GreenMist SpawnArielGreenMist(PinkBeanFight f)
    {
        var mist = new PinkBeanFight.GreenMist
        {
            LeftX = PinkBeanData.ArielMistLeft,
            RightX = PinkBeanData.ArielMistRight,
            TopY = PinkBeanData.ArielMistTop,
            BottomY = PinkBeanData.ArielMistBottom,
            LifeLeftMs = PinkBeanData.ArielMistDurationMs,
        };
        for (int x = mist.LeftX + 60; x <= mist.RightX - 30; x += 110)
        {
            int hUid = _nextHazardUid++;
            mist.HazardUids.Add(hUid);
            f.ActiveHazardUids.Add(hUid);
            Events.Raise(new HazardSpawnEvent(
                hUid, f.Map, Net.HazardGround, "vellum_poison",
                x, PinkBeanData.BattleGroundY, PinkBeanData.BattleGroundY,
                1f, PinkBeanData.ArielMistDurationMs, 0, -1, PinkBeanData.ArielMistDurationMs));
        }
        f.GreenMists.Add(mist);
        return mist;
    }

    public int TriggerArielPull(PinkBeanFight f, Mob ariel, List<(int id, int map, float x, float y)> battlePlayers)
    {
        SetPinkBeanAction(ariel, "skill1");
        int pulled = 0;
        foreach (var pl in battlePlayers)
        {
            if (Players.IsInvincible(pl.id)) continue;
            if (pl.x < PinkBeanData.StatueSpawnX + PinkBeanData.ArielPullLeft ||
                pl.x > PinkBeanData.StatueSpawnX + PinkBeanData.ArielPullRight ||
                pl.y < PinkBeanData.StatueSpawnY + PinkBeanData.ArielPullTop ||
                pl.y > PinkBeanData.StatueSpawnY + PinkBeanData.ArielPullBottom)
                continue;
            Events.Raise(new PlayerDebuffEvent(
                f.Map, Net.DebuffPull, Value: 1, Ms: PinkBeanData.ArielPullDurationMs,
                TargetX: PinkBeanData.StatueSpawnX, Owner: pl.id));
            pulled++;
        }
        return pulled;
    }

    private void TickPinkBeanMiniBeans(PinkBeanFight f, List<int> list, int mobId, int ms, List<(int id, int map, float x, float y)> battlePlayers)
    {
        foreach (int uid in list.ToList())
        {
            var mb = LiveByUid(uid);
            if (mb == null || mb.Hp <= 0)
            {
                f.RemoveMiniBean(uid);
                continue;
            }
            if (mb.Statuses.Has(MobStatusKind.Bind)) continue;

            for (int i = f.PendingAttacks.Count - 1; i >= 0; i--)
            {
                var p = f.PendingAttacks[i];
                if (p.SourceUid != uid) continue;
                p.DelayMs -= ms;
                if (p.DelayMs > 0) continue;
                f.PendingAttacks.RemoveAt(i);
                ResolveMiniBeanAttack(f, p, battlePlayers);
            }

            int cd = Math.Max(0, f.MiniBeanActionCds.GetValueOrDefault(uid) - ms);
            f.MiniBeanActionCds[uid] = cd;
            if (cd > 0 || f.PendingAttacks.Any(p => p.SourceUid == uid)) continue;

            var near = battlePlayers.Where(p => Math.Abs(p.x - mb.X) <= 400).OrderBy(p => Math.Abs(p.x - mb.X)).ToList();
            if (near.Count == 0) continue;
            mb.FacingRight = near[0].x >= mb.X;
            f.MiniBeanActionCds[uid] = PinkBeanData.MiniBeanAttackCdMs;
            string action = f.Rng.Next(2) == 0 ? "attack1" : "attack2";
            SetPinkBeanAction(mb, action);
            f.PendingAttacks.Add(new PinkBeanFight.PendingAttack
            {
                SourceUid = uid,
                SourceMobId = mobId,
                Action = action,
                DelayMs = action == "attack1" ? 600 : 1350,
                OriginX = (int)mb.X,
                OriginY = (int)mb.Y,
            });
        }
    }

    private void ResolveMiniBeanAttack(PinkBeanFight f, PinkBeanFight.PendingAttack p, List<(int id, int map, float x, float y)> battlePlayers)
    {
        foreach (var pl in battlePlayers)
        {
            if (Players.IsInvincible(pl.id)) continue;
            if (p.Action == "attack1")
            {
                float dx = pl.x - (p.OriginX - 10);
                float dy = pl.y - (p.OriginY - 65);
                if (dx * dx + dy * dy > 400f * 400f) continue;
                Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.MiniBeanA1Pct, Owner: pl.id));
            }
            else
            {
                bool facingRight = LiveByUid(p.SourceUid)?.FacingRight ?? false;
                float minX = facingRight ? p.OriginX - 50 : p.OriginX - 300;
                float maxX = facingRight ? p.OriginX + 300 : p.OriginX + 50;
                if (pl.x < minX || pl.x > maxX || pl.y < p.OriginY - 200 || pl.y > p.OriginY + 200) continue;
                Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.MiniBeanA2Pct, Owner: pl.id));
            }
        }
    }

    private void SetPinkBeanAction(Mob mob, string action)
    {
        mob.Pose?.Play(action);
        Events.Raise(new MobActionEvent(mob.Uid, action, mob.FacingRight ? (sbyte)1 : (sbyte)-1));
    }
}
