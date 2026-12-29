using MushTown.Shared;

namespace MushTown.Server;

// Normal Cygnus (8850011, 63B HP) server AI, 6 body attacks, 11% heal, 171/1 reverse bomb,
// 133/8 Zombify, 172/1 Ribbon Pig morph, and 129/13 Banish to 271040300 Scrubby Garden (CYG-2).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, CygnusFight> _cygnusFights = new();

    public CygnusFight? CygnusFightOf(int map) => _cygnusFights.GetValueOrDefault(RoomKey(map));

    public bool IsCygnusBossAlive => _cygnusBossUid != 0 && LiveByUid(_cygnusBossUid) != null;

    private void StartCygnusFight(int map)
    {
        if (_cygnusBossUid != 0 && LiveByUid(_cygnusBossUid) != null) return;
        var fight = new CygnusFight(map);
        _cygnusFights[map] = fight;
        var st = _assets.Mob(CygnusData.BossMob);
        var m = Plant(_uids.NextMob(), CygnusData.BossMob, map, CygnusData.BossStartX, CygnusData.BossGroundY, st);
        m.MaxHp = CygnusData.BossMaxHp;
        m.Hp = CygnusData.BossMaxHp;
        m.Rooted = true;
        m.Harmless = true; // scripted attacks/skills handled by TickCygnus
        m.FacingRight = false;
        _cygnusBossUid = m.Uid;
        fight.BossUid = m.Uid;
        AddMob(m);
        FightSpawn(m, facingRight: false, firstAction: "stand");
        Events.Raise(new BossStateEvent(map, CygnusData.BossMob, 1, BossFlags: fight.BossFlags));
    }

    private void EndCygnusFight(CygnusFight c, bool failed)
    {
        ClearCygnusOrbsAndFires(c);
        ClearCygnusBombs(c);
        ClearCygnusBanishKnights(c);
        ClearCygnusSummons(c);
        ClearHazards(c.Map);
        ClearHazards(CygnusData.BanishMap);
        foreach (var drop in _drops.Live<GroundDrop>().Where(d => d.Map == CygnusData.BanishMap).ToList())
            _drops.Remove(drop);
        var boss = LiveByUid(c.BossUid);
        if (boss != null)
        {
            boss.Invincible = false;
            RemoveFightMob(boss);
        }
        if (failed) c.Fail();
        else c.Clear();
        _cygnusFights.Remove(c.Map);
        _cygnusBossUid = 0;
        Events.Raise(new BossStateEvent(c.Map, 0, 0, BossFlags: 0));
        Events.Raise(new BossStateEvent(CygnusData.BanishMap, 0, 0, BossFlags: 0));
    }

    private void ClearCygnusSummons(CygnusFight c)
    {
        if (c.ShinsooUid != 0 && LiveByUid(c.ShinsooUid) is { } sh) RemoveFightMob(sh);
        c.ShinsooUid = 0;
        c.ShinsooShieldLeftMs = 0;
        foreach (int uid in c.SingleKnightUids)
            if (LiveByUid(uid) is { } k) RemoveFightMob(k);
        c.SingleKnightUids.Clear();
        foreach (int uid in c.GroupKnightUids)
            if (LiveByUid(uid) is { } k) RemoveFightMob(k);
        c.GroupKnightUids.Clear();
        c.GroupMihileUid = 0;
        c.MihileReflectLeftMs = 0;
        foreach (int uid in c.BattleKnightUids)
            if (LiveByUid(uid) is { } k) RemoveFightMob(k);
        c.BattleKnightUids.Clear();
    }

    private void ClearCygnusShinsooShield(CygnusFight c)
    {
        bool had = c.ShinsooShieldLeftMs > 0;
        c.ShinsooShieldLeftMs = 0;
        if (LiveByUid(c.BossUid) is { } boss) boss.Invincible = false;
        if (had)
            RaiseCygnusRoomState(c.Map, Players.Snapshot().Concat(_tickPlayers).Where(p => p.map is CygnusData.BattleMap or CygnusData.BanishMap).DistinctBy(p => p.id).ToList());
    }

    private void ClearCygnusOrbsAndFires(CygnusFight c)
    {
        foreach (var o in c.Orbs)
            Events.Raise(new HazardClearEvent(o.HazardUid, c.Map));
        c.Orbs.Clear();
        foreach (var f in c.Fires)
            Events.Raise(new HazardClearEvent(f.HazardUid, c.Map));
        c.Fires.Clear();
    }

    private void ClearCygnusBombs(CygnusFight c)
    {
        foreach (int pid in c.Bombs.Keys.ToList())
            Events.Raise(new GolluxBombEvent(c.Map, 0, pid));
        c.Bombs.Clear();
    }

    private void ClearCygnusBanishKnights(CygnusFight c)
    {
        foreach (int uid in c.BanishKnightUids)
        {
            var k = LiveByUid(uid);
            if (k != null) RemoveFightMob(k);
        }
        c.BanishKnightUids.Clear();
    }

    private void ClearCygnusWarnings(CygnusFight c)
    {
        c.PendingAttacks.Clear();
    }

    public void SpawnCygnusBanishKnights(CygnusFight c)
    {
        if (c.BanishKnightUids.Count > 0 || !_maps.IsSpawned(CygnusData.BanishMap)) return;
        int n = CygnusData.BanishKnightIds.Length;
        float span = CygnusData.BanishRightX - CygnusData.BanishLeftX;
        for (int i = 0; i < n; i++)
        {
            int mobId = CygnusData.BanishKnightIds[i];
            float x = CygnusData.BanishLeftX + span * (i + 0.5f) / n;
            var k = Plant(_uids.NextMob(), mobId, CygnusData.BanishMap, x, CygnusData.BanishGroundY, _assets.Mob(mobId));
            k.Exp = 0;
            k.FacingRight = i < n / 2;
            AddMob(k);
            c.BanishKnightUids.Add(k.Uid);
            FightSpawn(k, facingRight: k.FacingRight);
        }
        Events.Raise(RoomState(c.Map) with { Map = CygnusData.BanishMap });
    }

    private void TickCygnus(CygnusFight c, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves, List<(Hit hit, int attacker)> strikes)
    {
        if (c.Phase == 0) return;
        if (RequireBossReady && (!_rooms.TryGetValue(c.Map, out var room) || !room.Started)) return;
        var boss = LiveByUid(c.BossUid);
        if (boss == null) return;

        var arenaHere = players.Where(p => p.map == c.Map && !Players.IsDead(p.id)).ToList();
        var roomPlayers = _tickPlayers.Where(p => p.map is CygnusData.BattleMap or CygnusData.BanishMap).ToList();

        // Always tick active orbs, fires, reverse bombs, Shinsoo, and Mihile reflect even if Cygnus is bound.
        TickCygnusOrbs(c, ms, arenaHere);
        TickCygnusFires(c, ms, arenaHere);
        TickCygnusBombs(c, ms, roomPlayers);
        TickCygnusShinsoo(c, boss, ms, roomPlayers, strikes);
        TickCygnusMihileReflect(c, ms, roomPlayers);

        // Cooldowns tick down continuously.
        if (c.ActionBusyMs > 0) c.ActionBusyMs = Math.Max(0, c.ActionBusyMs - ms);
        if (c.Attack1CdMs > 0) c.Attack1CdMs = Math.Max(0, c.Attack1CdMs - ms);
        if (c.Attack2CdMs > 0) c.Attack2CdMs = Math.Max(0, c.Attack2CdMs - ms);
        if (c.Attack3CdMs > 0) c.Attack3CdMs = Math.Max(0, c.Attack3CdMs - ms);
        if (c.Attack4CdMs > 0) c.Attack4CdMs = Math.Max(0, c.Attack4CdMs - ms);
        if (c.Attack6CdMs > 0) c.Attack6CdMs = Math.Max(0, c.Attack6CdMs - ms);
        if (c.HealCdMs > 0) c.HealCdMs = Math.Max(0, c.HealCdMs - ms);
        if (c.BombCdMs > 0) c.BombCdMs = Math.Max(0, c.BombCdMs - ms);
        if (c.ZombifyCdMs > 0) c.ZombifyCdMs = Math.Max(0, c.ZombifyCdMs - ms);
        if (c.PigCdMs > 0) c.PigCdMs = Math.Max(0, c.PigCdMs - ms);
        if (c.BanishCdMs > 0) c.BanishCdMs = Math.Max(0, c.BanishCdMs - ms);
        if (c.ShinsooCdMs > 0) c.ShinsooCdMs = Math.Max(0, c.ShinsooCdMs - ms);
        if (c.SingleSummonCdMs > 0) c.SingleSummonCdMs = Math.Max(0, c.SingleSummonCdMs - ms);
        if (c.BattleKnightCdMs > 0) c.BattleKnightCdMs = Math.Max(0, c.BattleKnightCdMs - ms);

        // Bind check at top BEFORE pending attack resolution, healing, banish, or new casts!
        if (boss.Statuses.Has(MobStatusKind.Bind))
        {
            ClearCygnusWarnings(c);
            return;
        }

        // Resolve pending attacks whose attackAfter elapsed.
        for (int i = c.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var p = c.PendingAttacks[i];
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            c.PendingAttacks.RemoveAt(i);
            ResolveCygnusAttack(c, boss, p, arenaHere);
        }

        if (arenaHere.Count == 0 || c.ActionBusyMs > 0) return;

        var target = arenaHere.OrderBy(p => Math.Abs(p.x - boss.X)).First();
        boss.FacingRight = target.x > boss.X;
        double hpPct = boss.MaxHp > 0 ? boss.Hp * 100.0 / boss.MaxHp : 0;

        // 1. Self-heal 114/43 (hp <= 11%, interval 30s, +30,000,000 HP).
        if (hpPct <= CygnusData.HealHpPct && c.HealCdMs <= 0 && boss.Hp < boss.MaxHp)
        {
            TriggerCygnusHeal(c, boss, strikes);
            return;
        }

        // 1b. Group-summon 5 Chief Knights 200/222 (hp <= 20%, summonOnce = 1, 6.3B HP each).
        if (hpPct <= CygnusData.GroupSummonHpPct && !c.GroupSummoned)
        {
            SummonCygnusGroupKnights(c, boss);
            return;
        }

        // 1c. Summon Shinsoo 200/223 (hp <= 80%, interval 120s, 2.1B HP).
        if (hpPct <= CygnusData.ShinsooHpPct && c.ShinsooCdMs <= 0 && c.ShinsooUid == 0)
        {
            SummonCygnusShinsoo(c, boss);
            return;
        }

        // 1d. Single-summon Chief Knight 200/221 (hp <= 70%, interval 30s, limit 5, 2.1B HP each).
        if (hpPct <= CygnusData.SingleSummonHpPct && c.SingleSummonCdMs <= 0 && c.SingleSummonCount < CygnusData.SingleSummonLimit)
        {
            SummonCygnusSingleKnight(c, boss);
            return;
        }

        // 1e. Summon Advanced Knights 200/228 (hp <= 80%, interval 120s, A*3/B*2/C*2/D*2/E*3 = 12 cap).
        if (hpPct <= CygnusData.BattleKnightHpPct && c.BattleKnightCdMs <= 0 && c.BattleKnightUids.Count < CygnusData.MaxBattleKnights)
        {
            SummonCygnusBattleKnights(c, boss);
            return;
        }

        // 2. Banish 129/13 (only when banish map isn't already holding knights).
        if (c.BanishCdMs <= 0 && c.BanishKnightUids.Count == 0)
        {
            TriggerCygnusBanish(c, boss, target, roomPlayers);
            return;
        }

        // 3. Zombify 133/8 (hp <= 50%, interval 60s, -50% potion efficiency for 10s).
        if (hpPct <= CygnusData.ZombifyHpPct && c.ZombifyCdMs <= 0)
        {
            TriggerCygnusZombify(c, boss, arenaHere);
            return;
        }

        // 4. Ribbon Pig Morph 172/1 (5s, reduced speed/jump, move/jump only).
        if (c.PigCdMs <= 0)
        {
            TriggerCygnusPigMorph(c, boss, arenaHere);
            return;
        }

        // 5. Reverse Bomb 171/1 (10s countdown -> 20,000 dmg + 5s stun).
        if (c.BombCdMs <= 0 && !c.Bombs.ContainsKey(target.id))
        {
            TriggerCygnusBomb(c, boss, target.id);
            return;
        }

        // 6. Body attacks (attack1, attack2, attack3, attack4, attack6; attack5 is onlyFsm/Chief Knight trigger).
        if (c.Attack4CdMs <= 0) { StartCygnusAttack(c, boss, 3, target); return; }
        if (c.Attack3CdMs <= 0) { StartCygnusAttack(c, boss, 2, target); return; }
        if (c.Attack6CdMs <= 0) { StartCygnusAttack(c, boss, 5, target); return; }
        if (c.Attack1CdMs <= 0) { StartCygnusAttack(c, boss, 0, target); return; }
        if (c.Attack2CdMs <= 0) { StartCygnusAttack(c, boss, 1, target); return; }

        // Gently walk toward the player when between attacks.
        float dx = target.x - boss.X;
        if (Math.Abs(dx) > 120f)
        {
            float step = 60f * (ms / 1000f);
            boss.X = Math.Clamp(boss.X + Math.Sign(dx) * Math.Min(step, Math.Abs(dx)), CygnusData.BattleLeftX + 60, CygnusData.BattleRightX - 60);
            moves.Add(new Move(boss.Uid, boss.Map, boss.X, boss.Y, boss.FacingRight));
        }
    }

    public void TriggerCygnusHeal(CygnusFight c, Mob boss, List<(Hit hit, int attacker)>? strikes = null)
    {
        c.HealCdMs = CygnusData.HealCdMs;
        c.ActionBusyMs = CygnusData.HealLockMs;
        boss.Hp = Math.Min(boss.MaxHp, boss.Hp + CygnusData.HealAmount);
        Events.Raise(new MobActionEvent(boss.Uid, "skill7", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        strikes?.Add((new Hit(boss.Uid, boss.Map, 0, boss.Hp, 0, 0, boss.MobId, false, Settle: true, MpGain: 0, Dot: true), -1));
    }

    public void TriggerCygnusBomb(CygnusFight c, Mob boss, int playerId)
    {
        c.BombCdMs = CygnusData.BombCdMs;
        c.ActionBusyMs = CygnusData.BombLockMs;
        c.Bombs[playerId] = new CygnusFight.ActiveBomb { PlayerId = playerId, LeftMs = CygnusData.BombDurationMs, LastShownSec = 10 };
        Events.Raise(new MobActionEvent(boss.Uid, "skill7", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        Events.Raise(new GolluxBombEvent(c.Map, CygnusData.BombDurationMs, playerId));
    }

    public void TriggerCygnusZombify(CygnusFight c, Mob boss, List<(int id, int map, float x, float y)> arenaHere)
    {
        c.ZombifyCdMs = CygnusData.ZombifyCdMs;
        c.ActionBusyMs = CygnusData.ZombifyLockMs;
        Events.Raise(new MobActionEvent(boss.Uid, "skill3", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        foreach (var p in arenaHere)
        {
            if (Players.IsInvincible(p.id)) continue;
            Events.Raise(new PlayerDebuffEvent(c.Map, Net.DebuffZombify, CygnusData.ZombifyPotionPct, CygnusData.ZombifyDurationMs, boss.X, Owner: p.id));
        }
    }

    public void TriggerCygnusPigMorph(CygnusFight c, Mob boss, List<(int id, int map, float x, float y)> arenaHere)
    {
        c.PigCdMs = CygnusData.PigCdMs;
        c.ActionBusyMs = CygnusData.PigLockMs;
        Events.Raise(new MobActionEvent(boss.Uid, "skill4", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        foreach (var p in arenaHere)
        {
            if (Players.IsInvincible(p.id)) continue;
            Events.Raise(new PlayerDebuffEvent(c.Map, Net.DebuffPig, 2, CygnusData.PigDurationMs, boss.X, Owner: p.id));
        }
    }

    public void TriggerCygnusBanish(CygnusFight c, Mob boss, (int id, int map, float x, float y) target, List<(int id, int map, float x, float y)> roomPlayers)
    {
        c.BanishCdMs = CygnusData.BanishCdMs;
        c.ActionBusyMs = CygnusData.BanishLockMs;
        Events.Raise(new MobActionEvent(boss.Uid, "skill1", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        if (Players.IsInvincible(target.id)) return;
        SpawnCygnusBanishKnights(c);
        Events.Raise(new BossLeaveEvent(c.Map, target.id, TargetMap: CygnusData.BanishMap));
        RaiseCygnusRoomState(c.Map, roomPlayers);
    }

    // Also callable by CYG-3 when a single-summon Chief Knight is defeated (90% Dark Genesis).
    public void StartCygnusGenesis(CygnusFight c, Mob boss)
    {
        StartCygnusAttack(c, boss, 4, (0, c.Map, boss.X, boss.Y));
    }

    public void StartCygnusAttack(CygnusFight c, Mob boss, int attackIndex, (int id, int map, float x, float y) target)
    {
        string action = $"attack{attackIndex + 1}";
        int afterMs, lockMs;
        int[]? areaXs = null;

        switch (attackIndex)
        {
            case 0: // attack1: 100% pillars (5 around arena/target)
                afterMs = CygnusData.Attack1AfterMs;
                lockMs = CygnusData.Attack1LockMs;
                c.Attack1CdMs = CygnusData.Attack1CdMs;
                areaXs = PickPillarXs(5, boss.X, c.Rng);
                break;
            case 1: // attack2: 100% horizontal Dark Ball (HazardOrb)
                afterMs = CygnusData.Attack2AfterMs;
                lockMs = CygnusData.Attack2LockMs;
                c.Attack2CdMs = CygnusData.Attack2CdMs;
                break;
            case 2: // attack3: 131/13 Phoenix Flames (2 ground fires, 10k/s for 5s)
                afterMs = CygnusData.Attack3AfterMs;
                lockMs = CygnusData.Attack3LockMs;
                c.Attack3CdMs = CygnusData.Attack3CdMs;
                areaXs = new[]
                {
                    (int)Math.Clamp(target.x - 180, CygnusData.BattleLeftX + 200, CygnusData.BattleRightX - 200),
                    (int)Math.Clamp(target.x + 220, CygnusData.BattleLeftX + 200, CygnusData.BattleRightX - 200),
                };
                break;
            case 3: // attack4: 10% + 173/1 Black Tornado (4s trap, 2k/s DoT, jump-dodgeable)
                afterMs = CygnusData.Attack4AfterMs;
                lockMs = CygnusData.Attack4LockMs;
                c.Attack4CdMs = CygnusData.Attack4CdMs;
                areaXs = PickPillarXs(4, target.x, c.Rng);
                break;
            case 4: // attack5: 90% Dark Genesis (nearly full-map 11 pillars)
                afterMs = CygnusData.Attack5AfterMs;
                lockMs = CygnusData.Attack5LockMs;
                areaXs = BuildEvenPillarXs(11);
                break;
            default: // attack6: 100% random pillars (8 columns)
                afterMs = CygnusData.Attack6AfterMs;
                lockMs = CygnusData.Attack6LockMs;
                c.Attack6CdMs = CygnusData.Attack6CdMs;
                areaXs = PickPillarXs(8, target.x, c.Rng);
                break;
        }

        c.ActionBusyMs = lockMs;
        Events.Raise(new MobActionEvent(boss.Uid, action, boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        if (areaXs != null)
            foreach (int ax in areaXs)
                Events.Raise(new AreaWarningEvent(boss.Uid, action, ax, CygnusData.BossGroundY));
        c.PendingAttacks.Add(new CygnusFight.PendingAttack
        {
            AttackIndex = attackIndex,
            DelayMs = afterMs,
            X = boss.X,
            Y = boss.Y,
            FacingRight = boss.FacingRight,
            AreaXs = areaXs,
        });
    }

    private void ResolveCygnusAttack(CygnusFight c, Mob boss, CygnusFight.PendingAttack p, List<(int id, int map, float x, float y)> arenaHere)
    {
        switch (p.AttackIndex)
        {
            case 0: // attack1: 100% pillars
                HitCygnusColumns(c, p.AreaXs, 110, CygnusData.Attack1DamPct, arenaHere);
                break;
            case 1: // attack2: horizontal Dark Ball (HazardOrb)
                SpawnCygnusDarkBall(c, p.X, p.FacingRight);
                break;
            case 2: // attack3: Phoenix Flames ground fire (10,000/s for 5s)
                if (p.AreaXs != null)
                    foreach (int fx in p.AreaXs)
                    {
                        int uid = _nextHazardUid++;
                        Events.Raise(new HazardSpawnEvent(uid, c.Map, Net.HazardGround, "cygnus_fire", fx, CygnusData.BossGroundY, CygnusData.BossGroundY, 1f, 0, 0, -1, 0));
                        c.Fires.Add(new CygnusFight.ActiveFire { HazardUid = uid, X = fx, Y = CygnusData.BossGroundY });
                    }
                break;
            case 3: // attack4: Black Tornado (10% + 173/1 trap 4s, jump-dodgeable)
                if (p.AreaXs == null) break;
                foreach (var pl in arenaHere)
                {
                    if (Players.IsInvincible(pl.id)) continue;
                    // Jumping at impact dodges the tornado!
                    if (pl.y < CygnusData.BossGroundY - CygnusData.TornadoDodgeHeightPx) continue;
                    if (!p.AreaXs.Any(tx => Math.Abs(pl.x - tx) <= CygnusData.TornadoHalfWidth)) continue;
                    Events.Raise(new FixedHurtEvent(c.Map, CygnusData.Attack4DamPct, Owner: pl.id));
                    Events.Raise(new PlayerDebuffEvent(c.Map, Net.DebuffTornado, CygnusData.TornadoTickDamage, CygnusData.TornadoDurationMs, p.X, Owner: pl.id));
                }
                break;
            case 4: // attack5: 90% Dark Genesis
                HitCygnusColumns(c, p.AreaXs, 110, CygnusData.Attack5DamPct, arenaHere);
                break;
            case 5: // attack6: 100% random pillars
                HitCygnusColumns(c, p.AreaXs, 110, CygnusData.Attack6DamPct, arenaHere);
                break;
        }
    }

    private void HitCygnusColumns(CygnusFight c, int[]? xs, int halfW, int damPct, List<(int id, int map, float x, float y)> arenaHere)
    {
        if (xs == null || xs.Length == 0) return;
        foreach (var pl in arenaHere)
        {
            if (Players.IsInvincible(pl.id)) continue;
            if (xs.Any(x => Math.Abs(pl.x - x) <= halfW))
                Events.Raise(new FixedHurtEvent(c.Map, damPct, Owner: pl.id));
        }
    }

    private void SpawnCygnusDarkBall(CygnusFight c, float bossX, bool facingRight)
    {
        int uid = _nextHazardUid++;
        float startX = bossX + (facingRight ? 55f : -55f);
        float endX = facingRight ? CygnusData.BattleRightX + 120f : CygnusData.BattleLeftX - 120f;
        float y = CygnusData.BossGroundY - 56f;
        c.Orbs.Add(new CygnusFight.ActiveOrb { HazardUid = uid, X = startX, Y = y, EndX = endX, FacingRight = facingRight });
        Events.Raise(new HazardSpawnEvent(uid, c.Map, Net.HazardOrb, "cygnus_ball", startX, y, endX, CygnusData.DarkBallSpeedPxPerSec, 0, CygnusData.Attack2DamPct, -1, 0));
    }

    private void TickCygnusOrbs(CygnusFight c, int ms, List<(int id, int map, float x, float y)> arenaHere)
    {
        float step = CygnusData.DarkBallSpeedPxPerSec * (ms / 1000f);
        for (int i = c.Orbs.Count - 1; i >= 0; i--)
        {
            var o = c.Orbs[i];
            float dx = o.EndX - o.X;
            if (Math.Abs(dx) <= step)
            {
                Events.Raise(new HazardClearEvent(o.HazardUid, c.Map));
                c.Orbs.RemoveAt(i);
                continue;
            }
            float prevX = o.X;
            o.X += Math.Sign(dx) * step;
            float segMin = Math.Min(prevX, o.X) - CygnusData.DarkBallHitRadius;
            float segMax = Math.Max(prevX, o.X) + CygnusData.DarkBallHitRadius;
            foreach (var pl in arenaHere)
            {
                if (o.HitPlayers.Contains(pl.id) || Players.IsInvincible(pl.id)) continue;
                if (pl.x >= segMin && pl.x <= segMax && Math.Abs(pl.y - CygnusData.BossGroundY) <= CygnusData.DarkBallHitHeight)
                {
                    o.HitPlayers.Add(pl.id);
                    Events.Raise(new FixedHurtEvent(c.Map, CygnusData.Attack2DamPct, Owner: pl.id));
                }
            }
        }
    }

    private void TickCygnusFires(CygnusFight c, int ms, List<(int id, int map, float x, float y)> arenaHere)
    {
        for (int i = c.Fires.Count - 1; i >= 0; i--)
        {
            var f = c.Fires[i];
            f.LeftMs -= ms;
            f.TickMs += ms;
            if (f.TickMs >= CygnusData.PhoenixFireTickMs)
            {
                f.TickMs -= CygnusData.PhoenixFireTickMs;
                foreach (var pl in arenaHere)
                {
                    if (Players.IsInvincible(pl.id)) continue;
                    if (Math.Abs(pl.x - f.X) <= CygnusData.PhoenixFireHalfWidth && pl.y >= f.Y - 60)
                        Events.Raise(new FixedHurtEvent(c.Map, 0, Owner: pl.id, FlatDamage: CygnusData.PhoenixFireDamage));
                }
            }
            if (f.LeftMs <= 0)
            {
                Events.Raise(new HazardClearEvent(f.HazardUid, c.Map));
                c.Fires.RemoveAt(i);
            }
        }
    }

    private void TickCygnusBombs(CygnusFight c, int ms, List<(int id, int map, float x, float y)> roomPlayers)
    {
        foreach (int pid in c.Bombs.Keys.ToList())
        {
            var b = c.Bombs[pid];
            var holder = roomPlayers.FirstOrDefault(p => p.id == pid);
            if (holder.id != pid || Players.IsDead(pid))
            {
                c.Bombs.Remove(pid);
                Events.Raise(new GolluxBombEvent(c.Map, 0, pid));
                continue;
            }
            b.LeftMs -= ms;
            if (b.LeftMs <= 0)
            {
                c.Bombs.Remove(pid);
                Events.Raise(new GolluxBombEvent(c.Map, 0, pid));
                if (!Players.IsInvincible(pid))
                    Events.Raise(new FixedHurtEvent(holder.map, 0, Owner: pid, Stun: true, StatusMs: CygnusData.BombStunMs, FlatDamage: CygnusData.BombDamage, IgnoreInvincible: false));
                continue;
            }
            int sec = (b.LeftMs + 999) / 1000;
            if (sec != b.LastShownSec)
            {
                b.LastShownSec = sec;
                Events.Raise(new GolluxBombEvent(holder.map, b.LeftMs, pid));
            }
        }
    }

    private static int[] BuildEvenPillarXs(int count)
    {
        var xs = new int[count];
        float left = CygnusData.BattleLeftX + 60f, right = CygnusData.BattleRightX - 60f;
        for (int i = 0; i < count; i++)
            xs[i] = count == 1 ? 0 : (int)(left + (right - left) * i / (count - 1));
        return xs;
    }

    private static int[] PickPillarXs(int count, float center, Random rng)
    {
        var xs = new int[count];
        int half = count / 2;
        for (int i = 0; i < count; i++)
        {
            float baseX = center + (i - half) * 200f + rng.Next(-40, 41);
            xs[i] = (int)Math.Clamp(baseX, CygnusData.BattleLeftX + 80, CygnusData.BattleRightX - 80);
        }
        return xs;
    }

    // 200/223: Summon Shinsoo (8850010, 2.1B HP, heals +21M every 30s & grants Cygnus 10s shield every 10s).
    public Mob? SummonCygnusShinsoo(CygnusFight c, Mob boss)
    {
        if (c.ShinsooUid != 0) return null;
        c.ShinsooCdMs = CygnusData.ShinsooCdMs;
        c.ActionBusyMs = 1_440;
        float x = Math.Clamp(boss.X + 180f, CygnusData.BattleLeftX + 120, CygnusData.BattleRightX - 120);
        var s = Plant(_uids.NextMob(), CygnusData.ShinsooMob, c.Map, x, CygnusData.BossGroundY, _assets.Mob(CygnusData.ShinsooMob));
        s.MaxHp = CygnusData.ShinsooMaxHp;
        s.Hp = CygnusData.ShinsooMaxHp;
        s.Exp = 0;
        s.FacingRight = false;
        AddMob(s);
        c.ShinsooUid = s.Uid;
        c.ShinsooHealCdMs = CygnusData.ShinsooHealCdMs;
        c.ShinsooShieldCdMs = 0;
        Events.Raise(new MobActionEvent(boss.Uid, "skill2", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        FightSpawn(s, facingRight: false);
        return s;
    }

    // 200/221: Summon 1 Chief Knight (8850000..004, 2.1B HP each, limit 5; killing one triggers 90% Dark Genesis).
    public Mob? SummonCygnusSingleKnight(CygnusFight c, Mob boss)
    {
        if (c.SingleSummonCount >= CygnusData.SingleSummonLimit) return null;
        c.SingleSummonCdMs = CygnusData.SingleSummonCdMs;
        c.ActionBusyMs = 1_440;
        int mobId = CygnusData.SingleKnightIds[c.SingleSummonCount % CygnusData.SingleKnightIds.Length];
        c.SingleSummonCount++;
        float x = Math.Clamp(boss.X + (c.Rng.Next(0, 2) == 0 ? -240f : 240f), CygnusData.BattleLeftX + 100, CygnusData.BattleRightX - 100);
        var k = Plant(_uids.NextMob(), mobId, c.Map, x, CygnusData.BossGroundY, _assets.Mob(mobId));
        k.MaxHp = CygnusData.SingleKnightMaxHp;
        k.Hp = CygnusData.SingleKnightMaxHp;
        k.Exp = 0;
        k.FacingRight = x < boss.X;
        AddMob(k);
        c.SingleKnightUids.Add(k.Uid);
        Events.Raise(new MobActionEvent(boss.Uid, "skill5", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        FightSpawn(k, facingRight: k.FacingRight);
        return k;
    }

    // 200/222: One-time summon of all 5 Chief Knights (8850005..009, 6.3B HP each, summonOnce = 1).
    public int SummonCygnusGroupKnights(CygnusFight c, Mob boss)
    {
        if (c.GroupSummoned) return 0;
        c.GroupSummoned = true;
        c.ActionBusyMs = 1_440;
        int n = CygnusData.GroupKnightIds.Length;
        float span = 900f;
        float startX = Math.Clamp(boss.X - span / 2f, CygnusData.BattleLeftX + 100, CygnusData.BattleRightX - span - 100);
        for (int i = 0; i < n; i++)
        {
            int mobId = CygnusData.GroupKnightIds[i];
            float x = startX + span * i / (n - 1);
            var k = Plant(_uids.NextMob(), mobId, c.Map, x, CygnusData.BossGroundY, _assets.Mob(mobId));
            k.MaxHp = CygnusData.GroupKnightMaxHp;
            k.Hp = CygnusData.GroupKnightMaxHp;
            k.Exp = 0;
            k.FacingRight = i < n / 2;
            AddMob(k);
            c.GroupKnightUids.Add(k.Uid);
            if (mobId == CygnusData.GroupMihileMob) c.GroupMihileUid = k.Uid;
            FightSpawn(k, facingRight: k.FacingRight);
        }
        Events.Raise(new MobActionEvent(boss.Uid, "skill5", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        return n;
    }

    // 200/228: Summon Advanced Knights wave (A*3/B*2/C*2/D*2/E*3 = 12 cap on battle map).
    public int SummonCygnusBattleKnights(CygnusFight c, Mob boss)
    {
        int room = CygnusData.MaxBattleKnights - c.BattleKnightUids.Count;
        if (room <= 0) return 0;
        c.BattleKnightCdMs = CygnusData.BattleKnightCdMs;
        c.ActionBusyMs = 1_440;
        int count = Math.Min(room, CygnusData.BattleKnightWave.Length);
        float span = CygnusData.BattleRightX - CygnusData.BattleLeftX - 200f;
        for (int i = 0; i < count; i++)
        {
            int mobId = CygnusData.BattleKnightWave[i];
            float x = CygnusData.BattleLeftX + 100f + span * (i + 0.5f) / count;
            var k = Plant(_uids.NextMob(), mobId, c.Map, x, CygnusData.BossGroundY, _assets.Mob(mobId));
            k.Exp = 0;
            k.FacingRight = x < boss.X;
            AddMob(k);
            c.BattleKnightUids.Add(k.Uid);
            FightSpawn(k, facingRight: k.FacingRight);
        }
        Events.Raise(new MobActionEvent(boss.Uid, "skill2", boss.FacingRight ? (sbyte)1 : (sbyte)-1));
        return count;
    }

    private void TickCygnusShinsoo(CygnusFight c, Mob boss, int ms, List<(int id, int map, float x, float y)> roomPlayers, List<(Hit hit, int attacker)> strikes)
    {
        if (c.ShinsooShieldLeftMs > 0)
        {
            c.ShinsooShieldLeftMs = Math.Max(0, c.ShinsooShieldLeftMs - ms);
            if (c.ShinsooShieldLeftMs == 0)
            {
                boss.Invincible = false;
                RaiseCygnusRoomState(c.Map, roomPlayers);
            }
        }
        if (c.ShinsooUid == 0) return;
        var shinsoo = LiveByUid(c.ShinsooUid);
        if (shinsoo == null)
        {
            c.ShinsooUid = 0;
            ClearCygnusShinsooShield(c);
            return;
        }
        c.ShinsooHealCdMs = Math.Max(0, c.ShinsooHealCdMs - ms);
        c.ShinsooShieldCdMs = Math.Max(0, c.ShinsooShieldCdMs - ms);

        // 114/42: heal Cygnus + living summons by WZ x=21,000,000 every 30s.
        if (c.ShinsooHealCdMs <= 0)
        {
            c.ShinsooHealCdMs = CygnusData.ShinsooHealCdMs;
            Events.Raise(new MobActionEvent(shinsoo.Uid, "skill1", shinsoo.FacingRight ? (sbyte)1 : (sbyte)-1));
            foreach (int uid in new[] { c.BossUid, c.ShinsooUid }.Concat(c.SingleKnightUids).Concat(c.GroupKnightUids))
            {
                var ally = LiveByUid(uid);
                if (ally == null || ally.Hp >= ally.MaxHp) continue;
                ally.Hp = Math.Min(ally.MaxHp, ally.Hp + CygnusData.ShinsooHealAmount);
                strikes.Add((new Hit(ally.Uid, ally.Map, 0, ally.Hp, 0, 0, ally.MobId, false, Settle: true, MpGain: 0, Dot: true), -1));
            }
        }

        // 146/1: grant Cygnus 10s invincibility shield every 10s.
        if (c.ShinsooShieldCdMs <= 0)
        {
            c.ShinsooShieldCdMs = CygnusData.ShinsooShieldCdMs;
            c.ShinsooShieldLeftMs = CygnusData.ShinsooShieldDurationMs;
            boss.Invincible = true;
            Events.Raise(new MobActionEvent(shinsoo.Uid, "skill2", shinsoo.FacingRight ? (sbyte)1 : (sbyte)-1));
            RaiseCygnusRoomState(c.Map, roomPlayers);
        }
    }

    private void TickCygnusMihileReflect(CygnusFight c, int ms, List<(int id, int map, float x, float y)> roomPlayers)
    {
        if (c.MihileReflectLeftMs > 0)
        {
            c.MihileReflectLeftMs = Math.Max(0, c.MihileReflectLeftMs - ms);
            if (c.MihileReflectLeftMs == 0)
                RaiseCygnusRoomState(c.Map, roomPlayers);
        }
        if (c.GroupMihileUid == 0) return;
        var mihile = LiveByUid(c.GroupMihileUid);
        if (mihile == null)
        {
            c.GroupMihileUid = 0;
            if (c.MihileReflectLeftMs > 0)
            {
                c.MihileReflectLeftMs = 0;
                RaiseCygnusRoomState(c.Map, roomPlayers);
            }
            return;
        }
        c.MihileReflectCdMs = Math.Max(0, c.MihileReflectCdMs - ms);
        if (c.MihileReflectCdMs <= 0)
        {
            c.MihileReflectCdMs = CygnusData.MihileReflectCdMs;
            c.MihileReflectLeftMs = CygnusData.MihileReflectDurationMs;
            mihile.Statuses.Add(MobStatusKind.Reflect, CygnusData.MihileReflectDamage, CygnusData.MihileReflectDurationMs);
            RaiseCygnusRoomState(c.Map, roomPlayers);
        }
    }
}
