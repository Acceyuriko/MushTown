using MushTown.Shared;

namespace MushTown.Server;

// Chaos Pink Bean (270051100) statue-phase AI, Throne support (8820100), 5 statues
// (8820214/216/220/224/227), Mini Bean (8820007), and Banish (270051200) (CPB-2).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, PinkBeanFight> _cpbFights = new();

    public PinkBeanFight? PinkBeanFightOf(int map) => _cpbFights.GetValueOrDefault(RoomKey(map));

    // CPB-1/CPB-2: Spawn throne Pink Bean (8820100, invincible while statues live) and 5 terminal statues at (5, -46).
    private void StartPinkBeanFight(int map)
    {
        if (_cpbFights.TryGetValue(map, out var existing) && existing.IsThroneUid(_cpbThroneUid) && LiveByUid(_cpbThroneUid) != null)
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
        foreach (int uid in f.MiniBeanUids.ToList())
            if (LiveByUid(uid) is { } mb) RemoveFightMob(mb);
        f.MiniBeanUids.Clear();
        f.MiniBeanActionCds.Clear();

        foreach (int uid in f.StatueUids.Values.ToList())
            if (LiveByUid(uid) is { } statue) RemoveFightMob(statue);
        f.StatueUids.Clear();
        f.StatueReflectLeftMs.Clear();
        f.RecomputeBossFlags();

        if (f.ThroneUid != 0 && LiveByUid(f.ThroneUid) is { } throne) RemoveFightMob(throne);
        f.ThroneUid = 0;

        foreach (int hUid in f.ActiveHazardUids.ToList())
            Events.Raise(new HazardClearEvent(hUid, f.Map));
        f.ActiveHazardUids.Clear();
        f.GreenMists.Clear();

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

        if (f.StatueUids.Count == 0 && !f.StatuesCleared)
        {
            f.StatuesCleared = true;
            // CPB-3 hook: once all 5 statues fall, ground body 8820212 replaces throne 8820100.
        }
        var roomPlayers = Players.Snapshot().Concat(_tickPlayers)
            .Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap)
            .DistinctBy(p => p.id)
            .ToList();
        RaisePinkBeanRoomState(f.Map, roomPlayers);
    }

    private void TickPinkBean(PinkBeanFight f, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves, List<(Hit hit, int attacker)> strikes)
    {
        if (ms <= 0 || f.Cleared || f.Failed) return;
        if (_rooms.TryGetValue(f.Map, out var room) && !room.Started) return;

        var battlePlayers = players.Where(p => p.map == f.Map && !Players.IsDead(p.id)).ToList();
        var roomPlayers = players.Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap).ToList();

        // Always tick active Ariel green mists & statue reflect timers even if the caster is bound/dead.
        TickPinkBeanMists(f, ms, battlePlayers);
        TickPinkBeanReflectTimers(f, ms, roomPlayers);

        if (battlePlayers.Count == 0) return;

        // Throne 8820100 support AI (200/102 summons 6 x 8820007, 114/3 heals alive statues).
        if (!f.StatuesCleared)
            TickPinkBeanThrone(f, ms, strikes);

        // Five statues AI (each freezes its own scheduling & pending attacks while bound).
        foreach (int sid in PinkBeanData.StatueIds)
        {
            if (!f.StatueUids.TryGetValue(sid, out int suid)) continue;
            var statue = LiveByUid(suid);
            if (statue == null || statue.Hp <= 0) continue;
            if (statue.Statuses.Has(MobStatusKind.Bind)) continue;
            TickPinkBeanStatue(f, statue, ms, battlePlayers, roomPlayers, strikes);
        }

        // Throne-summoned Mini Beans (8820007).
        TickPinkBeanMiniBeans(f, ms, battlePlayers);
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
                changed = true; // Mob.Statuses.Step(ms) expires MobStatusKind.Reflect on the same duration clock
            }
            else
            {
                f.StatueReflectLeftMs[mobId] = left;
            }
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
                // Rotate support animations S2, S4..S8 (100/8, 102/4, 103/3, 110/7, 111/6, 112/5).
                int[] supportActions = { 2, 4, 5, 6, 7, 8 };
                int act = supportActions[f.Rng.Next(supportActions.Length)];
                SetPinkBeanAction(throne, $"skill{act}");
            }
        }
    }

    public int CastThroneSummonMiniBeans(PinkBeanFight f, Mob throne)
    {
        f.ThroneSummonCdMs = PinkBeanData.ThroneSummonIntervalMs;
        SetPinkBeanAction(throne, "skill3");
        int canSpawn = Math.Min(PinkBeanData.ThroneMiniBeanCount, PinkBeanData.ThroneMiniBeanMaxAlive - f.MiniBeanUids.Count);
        if (canSpawn <= 0) return 0;
        var st = _assets.Mob(PinkBeanData.ThroneMiniBeanMob);
        int spawned = 0;
        for (int i = 0; i < canSpawn; i++)
        {
            float ox = -240f + i * 96f + f.Rng.Next(-16, 17);
            float sx = Math.Clamp(throne.X + ox, PinkBeanData.BattleLeftX + 60, PinkBeanData.BattleRightX - 60);
            var mb = Plant(_uids.NextMob(), PinkBeanData.ThroneMiniBeanMob, f.Map, sx, PinkBeanData.BattleGroundY, st);
            mb.MaxHp = PinkBeanData.ThroneMiniBeanMaxHp;
            mb.Hp = PinkBeanData.ThroneMiniBeanMaxHp;
            mb.Rooted = true;
            mb.Harmless = true;
            mb.FacingRight = false;
            f.MiniBeanUids.Add(mb.Uid);
            f.MiniBeanActionCds[mb.Uid] = PinkBeanData.MiniBeanStartCdMs;
            AddMob(mb);
            FightSpawn(mb, facingRight: false, firstAction: "fly");
            spawned++;
        }
        return spawned;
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

        // Advance this statue's pending attacks first.
        for (int i = f.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var p = f.PendingAttacks[i];
            if (p.SourceUid != statue.Uid) continue;
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            f.PendingAttacks.RemoveAt(i);
            ResolvePinkBeanPending(f, p, battlePlayers, roomPlayers);
        }

        // Tick statue-specific skill cooldowns.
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

        // Only start one new action/skill at a time per statue.
        if (f.PendingAttacks.Any(p => p.SourceUid == statue.Uid)) return;

        // Priority special skills per statue.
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

        if (skCd <= 0 && sid is PinkBeanData.RexMob or PinkBeanData.HuginMob or PinkBeanData.MuninMob)
        {
            f.StatueSkillCds[sid] = PinkBeanData.StatueSkillCdMs;
            f.StatueActionCds[sid] = PinkBeanData.StatueAttackCdMs;
            ActivateStatueReflect(f, statue, roomPlayers);
            if (sid == PinkBeanData.RexMob)
            {
                // Rex S1: 132/2 Reverse 15s + Reflect 15s.
                foreach (var pl in battlePlayers)
                    if (!Players.IsInvincible(pl.id))
                        Events.Raise(new FixedHurtEvent(f.Map, 0, Owner: pl.id, Status: PlayerStatus.Reverse, StatusMs: PinkBeanData.ReverseMs));
            }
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
        if (p.SourceMobId == PinkBeanData.ThroneMiniBeanMob)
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
                if (action == "attack1") // 1/1 + KB + Stun (NEVER Stun: true with Status: Stun!)
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.DeadlyAttackPct, Owner: playerId, Stun: false, Status: PlayerStatus.Stun, KnockDir: 1, StatusMs: PinkBeanData.StunMs));
                else if (action == "attack2") // Seal
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffSeal, 0, PinkBeanData.SealMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                else // attack3 Slow
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack3Pct, Owner: playerId, Status: PlayerStatus.Slow, StatusMs: PinkBeanData.SlowMs));
                break;

            case PinkBeanData.RexMob:
                if (action == "attack1") // 1/1 + KB + Zombify
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.DeadlyAttackPct, Owner: playerId, KnockDir: -1));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffZombify, PinkBeanData.ZombifyPotionPct, PinkBeanData.ZombifyMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                else if (action == "attack2") // Blind
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId, Status: PlayerStatus.Blind, StatusMs: PinkBeanData.BlindMs));
                else // attack3 Weakness (ticket requirement; plan notes WZ 125/9 Poison)
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack3Pct, Owner: playerId));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffWeakness, 0, PinkBeanData.WeaknessMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                break;

            case PinkBeanData.HuginMob:
                if (action == "attack1") // Fire + Slow
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId, Status: PlayerStatus.Slow, StatusMs: PinkBeanData.SlowMs));
                else // attack2 Feather columns + Zombify
                {
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueColumnPct, Owner: playerId));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffZombify, PinkBeanData.ZombifyPotionPct, PinkBeanData.ZombifyMs, PinkBeanData.StatueSpawnX, Owner: playerId));
                }
                break;

            case PinkBeanData.MuninMob:
                if (action == "attack1") // Ice + Reverse
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueAttack2Pct, Owner: playerId, Status: PlayerStatus.Reverse, StatusMs: PinkBeanData.MuninReverseMs));
                else // attack2 Columns + Stun (NEVER Stun: true with Status: Stun!)
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueColumnPct, Owner: playerId, Stun: false, Status: PlayerStatus.Stun, StatusMs: PinkBeanData.StunMs));
                break;

            case PinkBeanData.ArielMob:
                if (action == "attack1") // 40% + Blind (15 pick 7)
                    Events.Raise(new FixedHurtEvent(f.Map, PinkBeanData.StatueColumnPct, Owner: playerId, Status: PlayerStatus.Blind, StatusMs: PinkBeanData.BlindMs));
                else // attack2 1/1 + KB + Stun (15 pick 5, NEVER Stun: true with Status: Stun!)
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

    // Munin 129/2 Banish: interval=50s, prop=80%, count=1, box (-64,-150)..(58,44) relative to statue anchor.
    // Multiplayer-isolated: only the targeted player receives BossLeaveEvent(TargetMap: 270051200).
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
            strikes?.Add((new Hit(statue.Uid, f.Map, Damage: 0, HpLeft: statue.Hp, Exp: 0, Skill: 0, Mob: statue.MobId, Crit: false, Settle: true, MpGain: 0, Dot: true), 0));
            healed++;
        }
        return healed;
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
        // Reuse vellum_poison ground art tiled across the 100..550 green mist region.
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

    // Ariel 181/2 Pull (from 8820102): 3s duration, 30s CD, (-1100,-850)..(1100,100), counterable wind (Value = 1).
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

    private void TickPinkBeanMiniBeans(PinkBeanFight f, int ms, List<(int id, int map, float x, float y)> battlePlayers)
    {
        foreach (int uid in f.MiniBeanUids.ToList())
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

            bool near = battlePlayers.Any(p => Math.Abs(p.x - mb.X) <= 400);
            if (!near) continue;
            f.MiniBeanActionCds[uid] = PinkBeanData.MiniBeanAttackCdMs;
            string action = f.Rng.Next(2) == 0 ? "attack1" : "attack2";
            SetPinkBeanAction(mb, action);
            f.PendingAttacks.Add(new PinkBeanFight.PendingAttack
            {
                SourceUid = uid,
                SourceMobId = PinkBeanData.ThroneMiniBeanMob,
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
                if (pl.x < p.OriginX - 300 || pl.x > p.OriginX + 50 || pl.y < p.OriginY - 200 || pl.y > p.OriginY + 200) continue;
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
