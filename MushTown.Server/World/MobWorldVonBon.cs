using MushTown.Shared;

namespace MushTown.Server;

// Chaos Von Bon (8910000 + realm soul 8910001) server AI and lifecycle on maps 105200510 / 105200520 (CRA-C3).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, VonBonFight> _vonBonFights = new();

    public VonBonFight? VonBonFightOf(int map) => _vonBonFights.GetValueOrDefault(RoomKey(map));

    // Triggered by double-clicking a clickable Reactor (Von Bon 1058017, Queen 1058019; reusable for Vellum 1058021).
    public bool TryClickReactor(int map, int reactorId)
    {
        if (map == CraData.VonBonMap && reactorId == CraData.VonBonReactor && !_vonBonFights.ContainsKey(map)
            && !(_rooms.TryGetValue(map, out var r) && r.Ended))
        {
            StartVonBonFight(map);
            return true;
        }
        if (map == CraData.QueenMap && reactorId == CraData.QueenReactor)
            return TryHitQueenReactor(map);
        if (map == CraData.VellumMap && reactorId == CraData.VellumReactor)
            return TryHitVellumReactor(map);
        return false;
    }

    // Triggered by swinging at Reactor 1058017 (-131, 454) in 105200510 (or directly by tests/local play).
    public bool TryTriggerVonBonReactor(int map, float x, float y)
    {
        if (map != CraData.VonBonMap || _vonBonFights.ContainsKey(map)) return false;
        if (_rooms.TryGetValue(map, out var r) && r.Ended) return false;
        if (Math.Abs(x - CraData.VonBonReactorX) > CraData.VonBonReactorTriggerRange) return false;
        if (Math.Abs(y - CraData.VonBonReactorY) > 160) return false;
        StartVonBonFight(map);
        return true;
    }

    public VonBonFight StartVonBonFight(int map)
    {
        if (_vonBonFights.TryGetValue(map, out var existing)) return existing;
        var vb = new VonBonFight(map);
        _vonBonFights[map] = vb;
        var boss = PlantVonBonMob(map, CraData.VonBonBossMob, CraData.VonBonBossStartX, CraData.VonBonGroundY, facingRight: false);
        vb.BossUid = boss.Uid;
        vb.ActionBusyMs = 1_200; // brief opening buffer so no 0ms ambush
        FightSpawn(boss, facingRight: false);
        if (_rooms.TryGetValue(map, out var room) && !room.Started)
            room.ReadyWaitMs = 0;
        Events.Raise(new BossStateEvent(map, boss.MobId, vb.Phase, BossFlags: vb.BossFlags));
        return vb;
    }

    private Mob PlantVonBonMob(int map, int mobId, float x, float y, bool facingRight)
    {
        var st = _assets.Mob(mobId);
        var m = Plant(_uids.NextMob(), mobId, map, x, y, st);
        m.Exp = 0;
        m.Rooted = true;
        m.Harmless = true;
        m.FacingRight = facingRight;
        AddMob(m);
        return m;
    }

    private void ClearVonBonOrbsAndShadows(VonBonFight vb)
    {
        foreach (var o in vb.Orbs)
            Events.Raise(new HazardClearEvent(o.HazardUid, vb.Map));
        vb.Orbs.Clear();
        foreach (var s in vb.Shadows)
        {
            _hazards.RemoveAll(h => h.Uid == s.HazardUid);
            Events.Raise(new HazardClearEvent(s.HazardUid, vb.Map));
        }
        vb.Shadows.Clear();
    }

    private void EndVonBonFight(VonBonFight vb, bool failed)
    {
        if (_rooms.TryGetValue(vb.Map, out var room)) room.Ended = true;
        ClearVonBonOrbsAndShadows(vb);
        ClearHazards(vb.Map); // clearAtomOnDead=1: removes clocks, cracks, collapse
        ClearHazards(CraData.VonBonRealmMap);
        var boss = LiveByUid(vb.BossUid);
        if (boss != null) RemoveFightMob(boss);
        var soul = LiveByUid(vb.SoulUid);
        if (soul != null) RemoveFightMob(soul);
        if (failed) vb.Fail();
        else vb.Clear();
        _vonBonFights.Remove(vb.Map);
        Events.Raise(new BossStateEvent(vb.Map, 0, 0, BossFlags: 0));
    }

    private void RaiseVonBonState(VonBonFight vb, List<(int id, int map, float x, float y)> roomPlayers)
    {
        var state = RoomState(vb.Map);
        Events.Raise(state);
        if (roomPlayers.Any(p => p.map == CraData.VonBonRealmMap))
            Events.Raise(state with { Map = CraData.VonBonRealmMap });
    }

    private void StartVonBonCollapse(VonBonFight vb, Mob boss, List<(int id, int map, float x, float y)> roomPlayers)
    {
        vb.CollapseActive = true;
        vb.CollapsePortalIdx = vb.Rng.Next(1, 10); // Wiki: Space-Time Collapse opens a single random portal (Pt01..Pt09)
        vb.CollapseLeftMs = CraData.VonBonCollapseDurationMs;
        vb.CollapseCdMs = CraData.VonBonCollapseIntervalMs;
        boss.Invincible = true;
        boss.Untouchable = true;
        ClearVonBonOrbsAndShadows(vb);
        vb.PendingAttacks.Clear();
        vb.ActionBusyMs = vb.CollapseLeftMs;
        EnsureVonBonRealmSoul(vb);
        vb.CollapseHazardUid = SpawnHazard(vb.Map, Net.HazardGround, "vonbon_collapse", boss.X, CraData.VonBonGroundY, boss.X, 1f, vb.CollapseLeftMs);
        // Floating purple shield loop during the 22s collapse window (player chooses to enter the open portal).
        Events.Raise(new MobActionEvent(boss.Uid, "skillAfter1"));
        RaiseVonBonState(vb, roomPlayers);
    }

    // Spawns the 800M soul 8910001 inside realm 105200520 even if no player has visited the realm yet.
    public void EnsureVonBonRealmSoul(VonBonFight vb)
    {
        if (!vb.CollapseActive) return;
        if (vb.SoulUid > 0 && LiveByUid(vb.SoulUid) != null) return;
        EnterMap(CraData.VonBonRealmMap);
        var soul = PlantVonBonMob(CraData.VonBonRealmMap, CraData.VonBonSoulMob, CraData.VonBonRealmSoulX, CraData.VonBonRealmGroundY, facingRight: false);
        vb.SoulUid = soul.Uid;
        vb.SoulSwingCdMs = 2_000;
        vb.SoulSwingWindupMs = 0;
        FightSpawn(soul, facingRight: false);
    }

    private void EndVonBonCollapse(VonBonFight vb, bool killedSoul, List<(int id, int map, float x, float y)> roomPlayers)
    {
        vb.CollapseActive = false;
        vb.CollapsePortalIdx = 0;
        vb.CollapseLeftMs = 0;
        if (vb.CollapseHazardUid > 0)
        {
            Events.Raise(new HazardClearEvent(vb.CollapseHazardUid, vb.Map));
            _hazards.RemoveAll(h => h.Uid == vb.CollapseHazardUid);
            vb.CollapseHazardUid = 0;
        }
        var soul = LiveByUid(vb.SoulUid);
        if (soul != null) RemoveFightMob(soul);
        vb.SoulUid = 0;
        vb.SoulOccupied = false;
        vb.SoulSwingWindupMs = 0;

        var boss = LiveByUid(vb.BossUid);
        if (boss != null)
        {
            boss.Invincible = false;
            boss.Untouchable = false;
        }
        if (killedSoul)
        {
            vb.VulnerableLeftMs = CraData.VonBonCollapseVulnerableMs;
            vb.ActionBusyMs = CraData.VonBonCollapseVulnerableMs;
            if (boss != null) Events.Raise(new MobActionEvent(boss.Uid, "skillFail"));
            // Send players inside 105200520 back to 105200510.
            foreach (var p in roomPlayers.Where(p => p.map == CraData.VonBonRealmMap))
                Events.Raise(new BossLeaveEvent(CraData.VonBonRealmMap, p.id, TargetMap: CraData.VonBonMap));
        }
        else
        {
            // Failed to kill Soul in time -> wipe everyone in the fight (100% ignoreInvincible).
            foreach (var p in roomPlayers)
                Events.Raise(new FixedHurtEvent(p.map, 100, Owner: p.id, IgnoreInvincible: true));
            foreach (var p in roomPlayers.Where(p => p.map == CraData.VonBonRealmMap))
                Events.Raise(new BossLeaveEvent(CraData.VonBonRealmMap, p.id, TargetMap: CraData.VonBonMap));
        }
        RaiseVonBonState(vb, roomPlayers);
    }

    private void TickVonBon(VonBonFight vb, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves)
    {
        if (vb.Phase == 0) return;
        if (RequireBossReady && (!_rooms.TryGetValue(vb.Map, out var room) || !room.Started)) return;
        var roomPlayers = _tickPlayers.Where(p => p.map is CraData.VonBonMap or CraData.VonBonRealmMap).ToList();
        var arenaHere = players.Where(p => p.map == vb.Map).ToList();
        var realmHere = players.Where(p => p.map == CraData.VonBonRealmMap).ToList();
        if (roomPlayers.Count == 0) return;

        var boss = LiveByUid(vb.BossUid);
        if (boss == null) return;

        int prevPhase = vb.Phase;
        int curPhase = vb.UpdatePhaseFromHp(boss.Hp, boss.MaxHp);
        if (curPhase != prevPhase) RaiseVonBonState(vb, roomPlayers);

        // Cooldowns & temporary states.
        vb.ActionBusyMs = Math.Max(0, vb.ActionBusyMs - ms);
        vb.SwingCdMs = Math.Max(0, vb.SwingCdMs - ms);
        vb.BallCdMs = Math.Max(0, vb.BallCdMs - ms);
        vb.StompCdMs = Math.Max(0, vb.StompCdMs - ms);
        vb.ShadowCdMs = Math.Max(0, vb.ShadowCdMs - ms);
        vb.CrackCdMs = Math.Max(0, vb.CrackCdMs - ms);
        vb.CollapseCdMs = Math.Max(0, vb.CollapseCdMs - ms);
        vb.TeleportCdMs = Math.Max(0, vb.TeleportCdMs - ms);
        vb.SoulSwingCdMs = Math.Max(0, vb.SoulSwingCdMs - ms);
        if (vb.StompInvincibleLeftMs > 0)
        {
            vb.StompInvincibleLeftMs = Math.Max(0, vb.StompInvincibleLeftMs - ms);
            if (vb.StompInvincibleLeftMs == 0 && !vb.CollapseActive)
            {
                boss.Invincible = false;
                boss.Untouchable = false;
            }
        }
        if (vb.VulnerableLeftMs > 0)
        {
            vb.VulnerableLeftMs = Math.Max(0, vb.VulnerableLeftMs - ms);
            if (vb.VulnerableLeftMs == 0)
            {
                Events.Raise(new MobActionEvent(boss.Uid, "stand"));
                RaiseVonBonState(vb, roomPlayers);
            }
        }

        // Track realm occupancy so entering 105200520 always gives a 2s safe grace buffer before the soul attacks.
        if (!_onMap.Contains(CraData.VonBonRealmMap))
        {
            vb.SoulOccupied = false;
            vb.SoulSwingWindupMs = 0;
        }
        else if (!vb.SoulOccupied)
        {
            vb.SoulOccupied = true;
            vb.SoulSwingCdMs = 2_000;
            vb.SoulSwingWindupMs = 0;
        }

        // Tick realm soul AI if players are inside 105200520.
        if (vb.CollapseActive && LiveByUid(vb.SoulUid) is { } soul && vb.SoulOccupied)
            TickVonBonSoul(vb, soul, ms, realmHere, moves);

        // Tick active Temporal Cracks (191/1 +15s/s, 191/2 -15s/s) even during collapse so timers expire cleanly.
        TickVonBonCracks(vb, boss, ms, roomPlayers);

        // Tick Space-Time Collapse timer.
        if (vb.CollapseActive)
        {
            vb.CollapseLeftMs -= ms;
            if (vb.CollapseLeftMs <= 0)
                EndVonBonCollapse(vb, killedSoul: false, roomPlayers);
            return;
        }

        // Tick active horizontal energy orbs (attack2) even while boss is bound.
        TickVonBonOrbs(vb, ms, arenaHere);
        // Tick shadow teleport return marks (184/1).
        TickVonBonShadows(vb, ms, arenaHere);

        // Erda Nova (Bind) pauses Von Bon's pending attacks, tornado, clocks, skills, and movement.
        if (boss.Statuses.Has(MobStatusKind.Bind)) return;

        // Tick delayed melee/stomp/orb casts.
        TickVonBonPendingAttacks(vb, ms, arenaHere);

        // Phase 4 (<=11%): falling 3-color clocks (ObtacleAtom 22/23/24) only while someone is in the main arena.
        if (vb.Phase == 4 && _onMap.Contains(vb.Map))
        {
            vb.ClockDropCdMs -= ms;
            if (vb.ClockDropCdMs <= 0)
            {
                vb.ClockDropCdMs += CraData.VonBonClockIntervalMs;
                SpawnVonBonClock(vb, arenaHere);
            }
        }

        if (vb.ActiveTornado != null)
        {
            TickVonBonTornado(vb, boss, ms, arenaHere);
            return;
        }

        if (arenaHere.Count == 0 || vb.VulnerableLeftMs > 0 || vb.ActionBusyMs > 0) return;
        var target = NearestLivePlayer(arenaHere, boss.X);
        if (target is not { } pl) return;
        float dx = pl.x - boss.X;
        bool faceRight = dx > 0;

        // Phase 4 (<=11%): Wing Tornado 5-hit combo (attack 3..7) + periodic teleport (170/14, skill6 + skillForbid 1200ms).
        if (vb.Phase == 4)
        {
            if (vb.TeleportCdMs == 0)
            {
                vb.TeleportCdMs = CraData.VonBonP4TeleportCdMs;
                boss.X = Math.Clamp(pl.x + (pl.x >= boss.X ? 120 : -120), CraData.VonBonFloorLeftX + 80, CraData.VonBonFloorRightX - 80);
                boss.FacingRight = pl.x >= boss.X;
                vb.ActionBusyMs = 1_200; // WZ 8910000 skill 5 (170/14) skillForbid=1200
                moves.Add(new Move(boss.Uid, vb.Map, boss.X, boss.Y, boss.FacingRight));
                Events.Raise(new MobActionEvent(boss.Uid, "skill6", (sbyte)(boss.FacingRight ? 1 : -1)));
                return;
            }
            boss.FacingRight = faceRight;
            vb.ActiveTornado = new VonBonFight.TornadoStep
            {
                Step = 3,
                DelayMs = VonBonFight.TornadoAfterMs[0],
                X = boss.X,
                Y = boss.Y,
            };
            vb.ActionBusyMs = VonBonFight.TornadoLockMs[0];
            Events.Raise(new MobActionEvent(boss.Uid, "attack4", (sbyte)(faceRight ? 1 : -1)));
            return;
        }

        // Phase 3 (<=41%): Space-Time Collapse (203/1).
        if (vb.Phase == 3 && vb.CollapseCdMs == 0)
        {
            StartVonBonCollapse(vb, boss, roomPlayers);
            return;
        }

        // Phase 1-3: Teleport (170/11, interval=6s, skill3 + skillForbid=1200ms).
        if (vb.TeleportCdMs == 0 && Math.Abs(dx) > 180)
        {
            vb.TeleportCdMs = CraData.VonBonTeleportCdMs;
            boss.X = Math.Clamp(pl.x + (pl.x >= boss.X ? 110 : -110), CraData.VonBonFloorLeftX + 80, CraData.VonBonFloorRightX - 80);
            boss.FacingRight = pl.x >= boss.X;
            vb.ActionBusyMs = 1_200; // WZ 8910000 skill 2 (170/11) skillForbid=1200
            moves.Add(new Move(boss.Uid, vb.Map, boss.X, boss.Y, boss.FacingRight));
            Events.Raise(new MobActionEvent(boss.Uid, "skill3", (sbyte)(boss.FacingRight ? 1 : -1)));
            return;
        }

        // Phase 1-2 (>41%): Temporal Cracks (191/1 +15s/s, 191/2 -15s/s).
        if (vb.Phase <= 2 && vb.CrackCdMs == 0)
        {
            vb.CrackCdMs = CraData.VonBonCrackIntervalMs;
            SpawnVonBonCrack(vb, boss);
            return;
        }

        // Phase 2-3 (<=71%): Shadow Teleport (184/1) & Ground Stomp (attack3, boss invincible, jump to dodge).
        if (vb.Phase >= 2 && vb.ShadowCdMs == 0)
        {
            vb.ShadowCdMs = CraData.VonBonShadowIntervalMs;
            vb.ActionBusyMs = CraData.VonBonShadowLockMs;
            int hUid = SpawnHazard(vb.Map, Net.HazardGround, "vonbon_shadow", pl.x, CraData.VonBonGroundY, pl.x, 1f, CraData.VonBonShadowDelayMs);
            vb.Shadows.Add(new VonBonFight.ShadowMark
            {
                HazardUid = hUid,
                PlayerId = pl.id,
                MarkX = pl.x,
                LeftMs = CraData.VonBonShadowDelayMs,
            });
            Events.Raise(new MobActionEvent(boss.Uid, "skill2"));
            return;
        }
        if (vb.Phase >= 2 && vb.StompCdMs == 0)
        {
            boss.FacingRight = faceRight;
            boss.Invincible = true;
            boss.Untouchable = true;
            vb.StompInvincibleLeftMs = CraData.VonBonStompLockMs;
            vb.ActionBusyMs = CraData.VonBonStompLockMs;
            vb.StompCdMs = CraData.VonBonStompLockMs + CraData.VonBonStompCdMs;
            Events.Raise(new MobActionEvent(boss.Uid, "attack3", (sbyte)(faceRight ? 1 : -1)));
            vb.PendingAttacks.Add(new VonBonFight.PendingAttack
            {
                MobUid = boss.Uid,
                AttackIndex = 2,
                DelayMs = CraData.VonBonStompAfterMs,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }

        // Energy Ball (attack2): 100% horizontal projectile.
        if (vb.BallCdMs == 0)
        {
            boss.FacingRight = faceRight;
            vb.ActionBusyMs = CraData.VonBonBallLockMs;
            vb.BallCdMs = CraData.VonBonBallLockMs + CraData.VonBonBallCdMs;
            Events.Raise(new MobActionEvent(boss.Uid, "attack2", (sbyte)(faceRight ? 1 : -1)));
            vb.PendingAttacks.Add(new VonBonFight.PendingAttack
            {
                MobUid = boss.Uid,
                AttackIndex = 1,
                DelayMs = CraData.VonBonBallAfterMs,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }

        // Staff Swing (attack1): 150% + Stun 3s.
        if (vb.SwingCdMs == 0 && Math.Abs(dx) <= 155)
        {
            boss.FacingRight = faceRight;
            vb.ActionBusyMs = CraData.VonBonSwingLockMs;
            vb.SwingCdMs = CraData.VonBonSwingLockMs + CraData.VonBonSwingCdMs;
            Events.Raise(new MobActionEvent(boss.Uid, "attack1", (sbyte)(faceRight ? 1 : -1)));
            vb.PendingAttacks.Add(new VonBonFight.PendingAttack
            {
                MobUid = boss.Uid,
                AttackIndex = 0,
                DelayMs = CraData.VonBonSwingAfterMs,
                X = boss.X,
                Y = boss.Y,
                FacingRight = faceRight,
            });
            return;
        }

        ChasePlayerHorizontally(boss, pl.x, ms, moves, speedScale: 1.0f, CraData.VonBonGroundY, CraData.VonBonFloorLeftX + 60, CraData.VonBonFloorRightX - 60);
    }

    private void TickVonBonSoul(VonBonFight vb, Mob soul, int ms, List<(int id, int map, float x, float y)> realmHere, List<Move> moves)
    {
        if (soul.Statuses.Has(MobStatusKind.Bind))
        {
            vb.SoulSwingWindupMs = 0;
            return;
        }
        var target = NearestLivePlayer(realmHere, soul.X);
        if (target is not { } pl)
        {
            vb.SoulSwingWindupMs = Math.Max(0, vb.SoulSwingWindupMs - ms);
            return;
        }
        float dx = pl.x - soul.X;
        if (vb.SoulSwingWindupMs > 0)
        {
            vb.SoulSwingWindupMs = Math.Max(0, vb.SoulSwingWindupMs - ms);
            if (vb.SoulSwingWindupMs == 0 && Math.Abs(dx) <= 155)
            {
                if (!Players.IsDead(pl.id) && !Players.IsInvincible(pl.id))
                {
                    Events.Raise(new FixedHurtEvent(CraData.VonBonRealmMap, 150, Owner: pl.id));
                    Events.Raise(new PlayerDebuffEvent(CraData.VonBonRealmMap, Net.DebuffSeal, 0, 3_000, soul.X, Owner: pl.id));
                }
            }
            return;
        }
        if (vb.SoulSwingCdMs == 0 && Math.Abs(dx) <= 155)
        {
            vb.SoulSwingCdMs = 3_000;
            vb.SoulSwingWindupMs = 700; // visible attack1 windup before damage/seal lands
            Events.Raise(new MobActionEvent(soul.Uid, "attack1", (sbyte)(dx > 0 ? 1 : -1)));
            return;
        }
        float step = Math.Max(40f, soul.Speed) * (ms / 1000f);
        soul.FacingRight = dx > 0;
        soul.X = Math.Clamp(Math.Abs(dx) <= step ? pl.x : soul.X + Math.Sign(dx) * step, CraData.VonBonRealmFloorLeftX + 60, CraData.VonBonRealmFloorRightX - 60);
        moves.Add(new Move(soul.Uid, CraData.VonBonRealmMap, soul.X, soul.Y, soul.FacingRight));
    }

    private void SpawnVonBonCrack(VonBonFight vb, Mob boss)
    {
        bool plus = vb.Rng.Next(2) == 0;
        string key = plus ? "vonbon_crack_plus" : "vonbon_crack_minus";
        float cx = Math.Clamp(boss.X + vb.Rng.Next(-220, 221), CraData.VonBonFloorLeftX + 120, CraData.VonBonFloorRightX - 120);
        int hUid = SpawnHazard(vb.Map, Net.HazardGround, key, cx, CraData.VonBonGroundY, cx, 1f, CraData.VonBonCrackDurationMs);
        vb.Cracks.Add(new VonBonFight.ActiveCrack
        {
            HazardUid = hUid,
            X = cx,
            LeftMs = CraData.VonBonCrackDurationMs,
            DeltaSecPerSec = plus ? CraData.VonBonCrackDeltaSec : -CraData.VonBonCrackDeltaSec,
        });
    }

    private void TickVonBonCracks(VonBonFight vb, Mob boss, int ms, List<(int id, int map, float x, float y)> roomPlayers)
    {
        if (!_rooms.TryGetValue(vb.Map, out var room)) return;
        for (int i = vb.Cracks.Count - 1; i >= 0; i--)
        {
            var c = vb.Cracks[i];
            c.LeftMs -= ms;
            c.TickMs += ms;
            while (c.TickMs >= 1_000)
            {
                c.TickMs -= 1_000;
                if (Math.Abs(boss.X - c.X) <= 201)
                {
                    room.LeftMs = Math.Clamp(room.LeftMs + c.DeltaSecPerSec * 1_000, 0, CraData.VonBonTimeLimitMs);
                    RaiseVonBonState(vb, roomPlayers);
                }
            }
            if (c.LeftMs <= 0) vb.Cracks.RemoveAt(i);
        }
    }

    private void TickVonBonOrbs(VonBonFight vb, int ms, List<(int id, int map, float x, float y)> arenaHere)
    {
        for (int i = vb.Orbs.Count - 1; i >= 0; i--)
        {
            var o = vb.Orbs[i];
            o.X += o.Dir * CraData.VonBonBallSpeed * (ms / 1000f);
            o.LeftMs -= ms;
            foreach (var (id, _, px, py) in arenaHere)
            {
                if (o.HitPlayers.Contains(id) || Players.IsDead(id) || Players.IsInvincible(id)) continue;
                // Orb flies at chest height (Y = ground - 50): jumping above or proning below dodges it!
                if (Math.Abs(px - o.X) <= 45 && !Players.IsProne(id) && py >= o.Y - 15 && py <= o.Y + 60)
                {
                    o.HitPlayers.Add(id);
                    Events.Raise(new FixedHurtEvent(vb.Map, 100, Owner: id));
                }
            }
            if (o.LeftMs <= 0 || o.X < CraData.VonBonFloorLeftX - 100 || o.X > CraData.VonBonFloorRightX + 100)
            {
                Events.Raise(new HazardClearEvent(o.HazardUid, vb.Map));
                vb.Orbs.RemoveAt(i);
            }
        }
    }

    private void TickVonBonShadows(VonBonFight vb, int ms, List<(int id, int map, float x, float y)> arenaHere)
    {
        for (int i = vb.Shadows.Count - 1; i >= 0; i--)
        {
            var s = vb.Shadows[i];
            s.LeftMs -= ms;
            if (s.LeftMs > 0) continue;
            vb.Shadows.RemoveAt(i);
            if (arenaHere.Any(p => p.id == s.PlayerId) && !Players.IsDead(s.PlayerId) && !Players.IsInvincible(s.PlayerId))
            {
                Events.Raise(new FixedHurtEvent(
                    vb.Map, 0, Owner: s.PlayerId,
                    Status: PlayerStatus.Slow, StatusMs: 3_000,
                    PullToX: (int)s.MarkX, PullMs: 300));
            }
        }
    }

    private void TickVonBonPendingAttacks(VonBonFight vb, int ms, List<(int id, int map, float x, float y)> arenaHere)
    {
        for (int i = vb.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var a = vb.PendingAttacks[i];
            a.DelayMs -= ms;
            if (a.DelayMs > 0) continue;
            vb.PendingAttacks.RemoveAt(i);

            if (a.AttackIndex == 1)
            {
                // Spawn horizontal energy orb (attack2, bulletSpeed=250).
                float dir = a.FacingRight ? 1f : -1f;
                float startX = a.X + dir * 85f;
                float orbY = CraData.VonBonGroundY - 50f;
                float endX = dir > 0 ? CraData.VonBonFloorRightX + 100f : CraData.VonBonFloorLeftX - 100f;
                int hUid = _nextHazardUid++;
                vb.Orbs.Add(new VonBonFight.ActiveOrb { HazardUid = hUid, X = startX, Y = orbY, Dir = dir, LeftMs = 8_000 });
                Events.Raise(new HazardSpawnEvent(hUid, vb.Map, Net.HazardOrb, "vonbon_ball", startX, orbY, endX, CraData.VonBonBallSpeed, 0, 100, -1, 0));
                continue;
            }
            if (a.AttackIndex == 2)
            {
                // Ground Stomp (attack3): full arena box (-818..833, -81..45). Jumping above ground dodges it!
                foreach (var (id, _, px, py) in arenaHere)
                {
                    if (Players.IsDead(id) || Players.IsInvincible(id)) continue;
                    if (px < a.X - 818 || px > a.X + 833) continue;
                    if (py < CraData.VonBonGroundY - 30) continue; // player jumped clear!
                    Events.Raise(new FixedHurtEvent(vb.Map, 100, Owner: id, ShakeForce: 220));
                }
                continue;
            }
            // Staff Swing (attack1): 150% + Stun 3s (lt -148..0).
            float left = a.FacingRight ? a.X : a.X - 148;
            float right = a.FacingRight ? a.X + 148 : a.X;
            foreach (var (id, _, px, py) in arenaHere)
            {
                if (Players.IsDead(id) || Players.IsInvincible(id)) continue;
                if (px < left || px > right || py < a.Y - 129 || py > a.Y + 14) continue;
                Events.Raise(new FixedHurtEvent(vb.Map, 150, Owner: id, Stun: true, Status: PlayerStatus.Stun, StatusMs: 3_000));
            }
        }
    }

    private void TickVonBonTornado(VonBonFight vb, Mob boss, int ms, List<(int id, int map, float x, float y)> arenaHere)
    {
        var t = vb.ActiveTornado!;
        t.DelayMs -= ms;
        if (t.DelayMs > 0) return;

        int idx = t.Step - 3;
        float halfW = idx == 0 ? 380f : 300f;
        foreach (var (id, _, px, py) in arenaHere)
        {
            if (Players.IsDead(id) || Players.IsInvincible(id)) continue;
            if (Math.Abs(px - boss.X) > halfW || py < boss.Y - 370 || py > boss.Y + 70) continue;
            sbyte kb = (sbyte)(px >= boss.X ? 1 : -1);
            Events.Raise(new FixedHurtEvent(vb.Map, 50, Owner: id, Status: PlayerStatus.Slow, StatusMs: 3_000, KnockDir: kb, ShakeForce: 150));
        }
        if (t.Step >= 7)
        {
            vb.ActiveTornado = null;
            return;
        }
        t.Step++;
        t.DelayMs = VonBonFight.TornadoAfterMs[t.Step - 3];
        vb.ActionBusyMs = VonBonFight.TornadoLockMs[t.Step - 3];
        Events.Raise(new MobActionEvent(boss.Uid, $"attack{t.Step + 1}", (sbyte)(boss.FacingRight ? 1 : -1)));
    }

    private void SpawnVonBonClock(VonBonFight vb, List<(int id, int map, float x, float y)> arenaHere)
    {
        int count = vb.Rng.Next(CraData.VonBonClockWaveMin, CraData.VonBonClockWaveMax + 1);
        float baseX = arenaHere.Count > 0 ? arenaHere[vb.Rng.Next(arenaHere.Count)].x : 0f;
        int minX = CraData.VonBonFloorLeftX + 60;
        int maxX = CraData.VonBonFloorRightX - 60;
        for (int i = 0; i < count; i++)
        {
            int roll = vb.Rng.Next(3);
            (string key, int pct) = roll switch
            {
                0 => ("atom_22", CraData.VonBonClockPurpleDmgPct),
                1 => ("atom_23", CraData.VonBonClockBlueDmgPct),
                _ => ("atom_24", CraData.VonBonClockGreenDmgPct),
            };
            float cx = i == 0
                ? Math.Clamp(baseX + vb.Rng.Next(-300, 301), minX, maxX)
                : vb.Rng.Next(minX, maxX + 1);
            SpawnHazard(vb.Map, Net.HazardAtom, key, cx, CraData.VonBonGroundY, startY: CraData.VonBonGroundY - 520, fallSpeed: 320f, warnMs: 0, damagePct: pct, hitHalfW: 48, hitHeight: 100);
        }
    }
}
