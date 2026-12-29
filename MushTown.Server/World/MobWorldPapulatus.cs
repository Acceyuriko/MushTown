using MushTown.Shared;

namespace MushTown.Server;

// Chaos Papulatus (220080300) Reactor 2201004 summon, single-shot orb transition,
// and independent room mechanisms (CPAP-2: 6 cranes, 4 blocking laser pairs, alarm + clockwork rain).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, PapulatusFight> _cpapFights = new();

    public PapulatusFight? PapulatusFightOf(int map) => _cpapFights.GetValueOrDefault(map);

    private PapulatusFight EnsurePapulatusFight(int map)
    {
        if (!_cpapFights.TryGetValue(map, out var fight))
            _cpapFights[map] = fight = new PapulatusFight(map);
        return fight;
    }

    // Drops 1 x 4031179 inside Reactor 2201004 box to spawn time sphere 8500020 (removeAfter=6s or kill -> exactly one 8500021).
    public bool TryTriggerPapulatusReactor(int map, float x, float y, string tab, int itemId, int count)
    {
        if (map != PapulatusData.BattleMap || tab != "etc" || itemId != PapulatusData.CrackedPieceItemId || count != 1)
            return false;
        if (!_maps.IsSpawned(map)) return false;
        if (_rooms.GetValueOrDefault(map) is { Ended: true }) return false;
        var reactor = _maps[map].Reactors.FirstOrDefault(r => r.Id == PapulatusData.ReactorId);
        if (reactor == null || !reactor.Contains(x, y)) return false;

        var fight = EnsurePapulatusFight(map);
        if (fight.ReactorTriggered || fight.Phase1Started || fight.Cleared || fight.Failed) return false;

        fight.ReactorTriggered = true;
        var st = _assets.Mob(PapulatusData.OrbMob);
        var orb = Plant(_uids.NextMob(), PapulatusData.OrbMob, map, PapulatusData.OrbSpawnX, PapulatusData.GroundY, st);
        orb.MaxHp = PapulatusData.OrbMaxHp;
        orb.Hp = PapulatusData.OrbMaxHp;
        orb.Rooted = true;
        orb.Harmless = true;
        orb.FacingRight = false;
        fight.OrbUid = orb.Uid;
        fight.OrbTimerMs = PapulatusData.OrbRemoveAfterMs;
        AddMob(orb);
        FightSpawn(orb, facingRight: false, firstAction: "stand");
        Events.Raise(new BossStateEvent(map, PapulatusData.OrbMob, 0, BossFlags: fight.BossFlags));
        return true;
    }

    // Single-shot transition from time sphere 8500020 (kill or 6s expiry) into Phase 1 clock robot 8500021.
    private void StartPapulatusPhase1(PapulatusFight f)
    {
        if (f.Phase1Started || f.Cleared || f.Failed) return;
        f.Phase1Started = true;
        if (f.OrbUid != 0 && LiveByUid(f.OrbUid) is { } orb)
            RemoveFightMob(orb);
        f.OrbUid = 0;
        f.OrbTimerMs = 0;

        var st = _assets.Mob(PapulatusData.Phase1Mob);
        var p1 = Plant(_uids.NextMob(), PapulatusData.Phase1Mob, f.Map, PapulatusData.OrbSpawnX, PapulatusData.GroundY, st);
        p1.MaxHp = PapulatusData.Phase1MaxHp;
        p1.Hp = PapulatusData.Phase1MaxHp;
        p1.Rooted = true;
        p1.Harmless = true; // CPAP-3 wires Phase 1 attacks/skills
        p1.FacingRight = false;
        f.Phase1Uid = p1.Uid;
        AddMob(p1);
        FightSpawn(p1, facingRight: false, firstAction: "stand");
        Events.Raise(new BossStateEvent(f.Map, PapulatusData.Phase1Mob, 1, BossFlags: f.BossFlags));
        Events.Raise(f.ToRoomEvent());
    }

    private void TickPapulatus(PapulatusFight f, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves)
    {
        if (f.Cleared || f.Failed) return;
        if (RequireBossReady && (!_rooms.TryGetValue(f.Map, out var room) || !room.Started)) return;
        if (f.OrbUid != 0 && !f.Phase1Started)
        {
            f.OrbTimerMs -= ms;
            if (f.OrbTimerMs <= 0)
                StartPapulatusPhase1(f);
            return;
        }
        if (!f.Phase1Started) return;

        var here = players.Where(p => p.map == f.Map && !Players.IsDead(p.id)).Select(p => (p.id, p.x, p.y)).ToList();
        bool dirty = false;

        if (f.LaserExplosionMs > 0)
        {
            f.LaserExplosionMs = Math.Max(0, f.LaserExplosionMs - ms);
            dirty = true;
        }

        // Cranes run independently of Phase 1/2 AND independently of PauseLaserAndAlarm.
        dirty |= TickPapulatusCranes(f, ms, here);

        if (f.PauseLaserAndAlarm)
        {
            if (f.ActiveLaserPair >= 0 || f.CastingAlarm || f.ClockworkHazardUids.Count > 0)
            {
                if (f.CastingAlarm && !f.SleepRouletteActive)
                    PlayPapulatusAlarm(f, f.Phase2Uid != 0 ? "fly" : "stand");
                PausePapulatusMechanisms(f);
                dirty = true;
            }
        }
        else
        {
            dirty |= TickPapulatusLasers(f, ms, here);
            dirty |= TickPapulatusAlarm(f, ms, here);
        }

        // Prune expired/removed clockwork hazard UIDs so the set stays bounded.
        if (f.ClockworkHazardUids.Count > 0)
            f.ClockworkHazardUids.RemoveWhere(uid => !_hazards.Any(h => h.Uid == uid));

        // CPAP-3 P1 Robot AI, pending A1/A2 attacks, S5 cracks (8500014), & S1 dual-timer curse
        if (f.Phase1Uid != 0 && LiveByUid(f.Phase1Uid) is { } p1)
            dirty |= TickPapulatusP1(f, p1, ms, here, moves);

        // CPAP-5 P2 Flying Body AI, clockwork orbs, mirror images (8500013), absorb & 5s bomb DPS check
        if (f.Phase2Uid != 0 && LiveByUid(f.Phase2Uid) is { } p2)
            dirty |= TickPapulatusP2(f, p2, ms, here, moves);

        dirty |= TickPapulatusProjectiles(f, ms, here);

        f.BroadcastCdMs -= ms;
        if (dirty || f.BroadcastCdMs <= 0)
        {
            f.BroadcastCdMs = 100;
            Events.Raise(f.ToRoomEvent());
        }
    }

    private bool TickPapulatusCranes(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        bool dirty = false;
        foreach (int pid in f.CraneReleaseCds.Keys.ToList())
        {
            int left = f.CraneReleaseCds[pid] - ms;
            if (left <= 0) f.CraneReleaseCds.Remove(pid);
            else f.CraneReleaseCds[pid] = left;
        }

        for (int i = 0; i < PapulatusData.Cranes.Length; i++)
        {
            var spec = PapulatusData.Cranes[i];
            var cs = f.Cranes[i];
            if (cs.HolderPlayerId >= 0)
            {
                bool stillAlive = here.Any(p => p.id == cs.HolderPlayerId);
                cs.HoldLeftMs -= ms;
                if (!stillAlive || cs.HoldLeftMs <= 0)
                {
                    if (stillAlive) f.CraneReleaseCds[cs.HolderPlayerId] = spec.ReleaseMs;
                    cs.HolderPlayerId = -1;
                    cs.HoldLeftMs = 0;
                    dirty = true;
                }
            }

            cs.PhaseMs += ms;
            switch (cs.Phase)
            {
                case PapulatusFight.CranePhase.IdleUp:
                    cs.OffsetY = 0f;
                    if (cs.PhaseMs >= spec.IdleUpMs) { cs.Phase = PapulatusFight.CranePhase.MoveDown; cs.PhaseMs = 0; dirty = true; }
                    break;
                case PapulatusFight.CranePhase.MoveDown:
                    float downT = Math.Clamp(cs.PhaseMs / (float)spec.MoveDownMs, 0f, 1f);
                    cs.OffsetY = downT * spec.MoveBoundY;
                    if (cs.PhaseMs >= spec.MoveDownMs) { cs.Phase = PapulatusFight.CranePhase.IdleDown; cs.PhaseMs = 0; dirty = true; }
                    break;
                case PapulatusFight.CranePhase.IdleDown:
                    cs.OffsetY = spec.MoveBoundY;
                    if (cs.PhaseMs >= spec.IdleDownMs) { cs.Phase = PapulatusFight.CranePhase.MoveUp; cs.PhaseMs = 0; dirty = true; }
                    break;
                case PapulatusFight.CranePhase.MoveUp:
                    float upT = Math.Clamp(cs.PhaseMs / (float)spec.MoveUpMs, 0f, 1f);
                    cs.OffsetY = (1f - upT) * spec.MoveBoundY;
                    if (cs.PhaseMs >= spec.MoveUpMs) { cs.Phase = PapulatusFight.CranePhase.IdleUp; cs.PhaseMs = 0; dirty = true; }
                    break;
            }

            if (cs.HolderPlayerId < 0)
            {
                int offsetY = (int)Math.Round(cs.OffsetY); // same pixel as PapulatusRoomEvent
                foreach (var p in here)
                {
                    if (f.CraneReleaseCds.ContainsKey(p.id) || f.IsPlayerGrabbed(p.id)) continue;
                    if (spec.Catches(offsetY, BoxOf(p.id, p.x, p.y)))
                    {
                        cs.HolderPlayerId = p.id;
                        cs.HoldLeftMs = spec.HoldMs;
                        dirty = true;
                        break;
                    }
                }
            }
        }
        return dirty;
    }

    public void ActivatePapulatusLaserPair(PapulatusFight f, int pairIndex)
    {
        if (pairIndex < 0 || pairIndex >= PapulatusData.LaserPairs.Length) return;
        var pair = PapulatusData.LaserPairs[pairIndex];
        f.ActiveLaserPair = pairIndex;
        f.LaserTimeLeftMs = pair.DurationMs;
        f.LaserAngle0 = PapulatusData.LaserObjs[pair.Obj0].AngleBaseDeg;
        f.LaserAngle1 = PapulatusData.LaserObjs[pair.Obj1].AngleBaseDeg;
        f.LaserLen0 = PapulatusData.LaserRbX;
        f.LaserLen1 = PapulatusData.LaserRbX;
        f.LaserBlock0 = -1;
        f.LaserBlock1 = -1;
        f.LaserExplodedThisPair = false;
    }

    private bool TickPapulatusLasers(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        bool dirty = false;
        if (f.ActiveLaserPair < 0)
        {
            f.LaserCooldownMs -= ms;
            if (f.LaserCooldownMs <= 0)
            {
                int idx = PapulatusData.LaserPairCycle[f.LaserCycleIdx % PapulatusData.LaserPairCycle.Length];
                f.LaserCycleIdx++;
                ActivatePapulatusLaserPair(f, idx);
                dirty = true;
            }
            return dirty;
        }

        var pair = PapulatusData.LaserPairs[f.ActiveLaserPair];
        var obj0 = PapulatusData.LaserObjs[pair.Obj0];
        var obj1 = PapulatusData.LaserObjs[pair.Obj1];
        float dtSec = ms / 1000f;
        f.LaserAngle0 += obj0.AnglePerSecDeg * dtSec;
        f.LaserAngle1 += obj1.AnglePerSecDeg * dtSec;

        var c0 = PapulatusData.LaserRayClip(obj0, f.LaserAngle0, here);
        var c1 = PapulatusData.LaserRayClip(obj1, f.LaserAngle1, here);
        if (f.LaserBlock0 != c0.BlockerId || f.LaserBlock1 != c1.BlockerId) dirty = true;
        f.LaserLen0 = c0.EndLen;
        f.LaserBlock0 = c0.BlockerId;
        f.LaserLen1 = c1.EndLen;
        f.LaserBlock1 = c1.BlockerId;

        var s0 = PapulatusData.LaserWorldSegment(obj0, f.LaserAngle0, c0.EndLen);
        var s1 = PapulatusData.LaserWorldSegment(obj1, f.LaserAngle1, c1.EndLen);
        if (!f.LaserExplodedThisPair && PapulatusData.LaserSegmentsIntersect(s0.StartX, s0.StartY, s0.EndX, s0.EndY, s1.StartX, s1.StartY, s1.EndX, s1.EndY))
        {
            f.LaserExplodedThisPair = true;
            f.LaserExplosionMs = 1_500;
            foreach (var p in here)
                Events.Raise(new FixedHurtEvent(f.Map, PapulatusData.LaserExplosionDamagePct, p.id, ShakeForce: 300));
            f.ActiveLaserPair = -1;
            f.LaserTimeLeftMs = 0;
            f.LaserCooldownMs = PapulatusData.LaserCooldownMs;
            return true;
        }

        f.LaserTimeLeftMs -= ms;
        if (f.LaserTimeLeftMs <= 0)
        {
            f.ActiveLaserPair = -1;
            f.LaserBlock0 = f.LaserBlock1 = -1;
            f.LaserCooldownMs = PapulatusData.LaserCooldownMs;
            dirty = true;
        }
        return dirty;
    }

    private void PausePapulatusMechanisms(PapulatusFight f)
    {
        f.ActiveLaserPair = -1;
        f.LaserTimeLeftMs = 0;
        f.LaserBlock0 = f.LaserBlock1 = -1;
        f.AlarmLeftMs = f.AlarmFinishLeftMs = f.AlarmTickAccMs = 0;
        ClearPapulatusClockwork(f);
    }

    private void PlayPapulatusAlarm(PapulatusFight f, string action)
    {
        var boss = LiveByUid(f.Phase2Uid != 0 ? f.Phase2Uid : f.Phase1Uid)!;
        boss.Pose?.Play(action);
        // A phase change and alarm boundary can share a tick. Actions are delivered before spawns.
        int spawn = _spawns.FindIndex(s => s.Uid == boss.Uid);
        if (spawn >= 0) _spawns[spawn] = _spawns[spawn] with { FirstAction = action, RegenElapsedMs = 0 };
        Events.Raise(new MobActionEvent(boss.Uid, action, (sbyte)(boss.FacingRight ? 1 : -1)));
    }

    private bool TickPapulatusAlarm(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        bool dirty = false;
        if (f.AlarmLeftMs <= 0)
        {
            f.AlarmFinishLeftMs = Math.Max(0, f.AlarmFinishLeftMs - ms);
            f.AlarmCooldownMs -= ms;
            if (f.AlarmCooldownMs <= 0)
            {
                f.AlarmLeftMs = PapulatusData.AlarmDurationMs;
                f.AlarmCooldownMs = PapulatusData.AlarmIntervalMs;
                f.AlarmTickAccMs = 0;
                f.ClockworkSpawnCdMs = 0;
                f.P1AnimLockMs = f.P2AnimLockMs = 0;
                PlayPapulatusAlarm(f, f.AlarmPose.Action);
                dirty = true;
            }
            return dirty;
        }

        f.AlarmLeftMs = Math.Max(0, f.AlarmLeftMs - ms);
        f.AlarmTickAccMs += ms;
        while (f.AlarmTickAccMs >= PapulatusData.AlarmTickMs)
        {
            f.AlarmTickAccMs -= PapulatusData.AlarmTickMs;
            foreach (var p in here)
                Events.Raise(new FixedHurtEvent(f.Map, PapulatusData.AlarmDamagePct, p.id));
        }

        f.ClockworkSpawnCdMs -= ms;
        if (f.ClockworkSpawnCdMs <= 0)
        {
            f.ClockworkSpawnCdMs = PapulatusData.ClockworkSpawnIntervalMs;
            string artKey = (f.ClockworkIndex++ % 2 == 0) ? "atom_60" : "atom_61";
            float x = -900f + (float)(f.Rng.NextDouble() * 1900.0);
            int uid = SpawnHazard(
                f.Map, Net.HazardAtom, artKey, x, PapulatusData.GroundY,
                startY: PapulatusData.ClockworkStartY,
                fallSpeed: PapulatusData.ClockworkFallSpeedPxPerSec,
                damagePct: PapulatusData.ClockworkDamagePct,
                status: PlayerStatus.Stun,
                statusMs: PapulatusData.ClockworkStunMs,
                hitHalfW: PapulatusData.ClockworkHitHalfW,
                hitHeight: PapulatusData.ClockworkHitHeight);
            f.ClockworkHazardUids.Add(uid);
        }

        if (f.AlarmLeftMs == 0)
        {
            f.AlarmTickAccMs = 0;
            f.AlarmFinishLeftMs = PapulatusData.AlarmFinishMs;
            PlayPapulatusAlarm(f, f.AlarmPose.Action);
            dirty = true;
        }
        return dirty;
    }

    private void ClearPapulatusClockwork(PapulatusFight f)
    {
        foreach (int uid in f.ClockworkHazardUids)
        {
            int removed = _hazards.RemoveAll(h => h.Uid == uid);
            if (removed > 0) Events.Raise(new HazardClearEvent(uid, f.Map));
        }
        f.ClockworkHazardUids.Clear();
    }

    private bool TickPapulatusP1(PapulatusFight f, Mob boss, int ms, List<(int id, float x, float y)> here, List<Move> moves)
    {
        bool dirty = false;

        f.RouletteCooldownMs = Math.Max(0, f.RouletteCooldownMs - ms);

        // Bind check at top: cancel A1 blue clocks (clearAreaWarningOnBind=1), A2 pending smash, and remove 8500014 cracks (bindRemoveMob).
        if (boss.Statuses.Has(MobStatusKind.Bind))
        {
            if (f.PendingP1Attacks.Count > 0 || f.Cracks.Count > 0 || f.P1AnimLockMs > 0)
            {
                ClearPapulatusP1WarningsAndCracks(f);
                f.P1AnimLockMs = 0;
                dirty = true;
            }
            return dirty;
        }

        dirty |= TickPapulatusCurse(f, ms, here);
        dirty |= TickPapulatusCracks(f, ms, here);

        for (int i = f.PendingP1Attacks.Count - 1; i >= 0; i--)
        {
            var p = f.PendingP1Attacks[i];
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            f.PendingP1Attacks.RemoveAt(i);
            ResolvePapulatusP1Pending(f, p, here);
            dirty = true;
        }

        if (f.SleepRouletteActive)
        {
            dirty |= TickPapulatusRoulette(f, boss, ms);
            return dirty;
        }

        if (f.RouletteCooldownMs == 0 && boss.Hp > 0 && boss.Hp * 100L <= boss.MaxHp * PapulatusData.RouletteTriggerHpPct)
        {
            StartPapulatusRoulette(f, boss);
            return true;
        }

        f.P1A1CdMs = Math.Max(0, f.P1A1CdMs - ms);
        f.P1A2CdMs = Math.Max(0, f.P1A2CdMs - ms);
        f.P1S5CdMs = Math.Max(0, f.P1S5CdMs - ms);
        f.P1S1CdMs = Math.Max(0, f.P1S1CdMs - ms);
        f.P1ActionCdMs = Math.Max(0, f.P1ActionCdMs - ms);

        if (f.CastingAlarm) return dirty;
        if (f.P1AnimLockMs > 0)
        {
            f.P1AnimLockMs = Math.Max(0, f.P1AnimLockMs - ms);
            return dirty;
        }

        if (here.Count == 0) return dirty;
        var nearest = here.OrderBy(p => Math.Abs(p.x - boss.X)).First();

        if (f.P1ActionCdMs <= 0)
        {
            int hpPct = (int)(boss.Hp * 100L / Math.Max(1L, boss.MaxHp));
            byte curseKind = hpPct <= PapulatusData.CurseStunHpMaxPct ? PapulatusData.CurseStun
                : hpPct >= PapulatusData.CurseSealHpMinPct && hpPct <= PapulatusData.CurseSealHpMaxPct ? PapulatusData.CurseSeal
                : PapulatusData.CurseNone;
            if (curseKind != PapulatusData.CurseNone && f.P1S1CdMs <= 0 && f.CursePlayerMs.Count == 0)
            {
                boss.FacingRight = nearest.x >= boss.X;
                CastPapulatusCurse(f, boss, here, curseKind);
                return true;
            }
            if (f.P1S5CdMs <= 0 && f.Cracks.Count == 0)
            {
                boss.FacingRight = nearest.x >= boss.X;
                CastPapulatusCracks(f, boss);
                return true;
            }
            if (f.P1A1CdMs <= 0)
            {
                boss.FacingRight = nearest.x >= boss.X;
                CastPapulatusBlueClocks(f, boss);
                return true;
            }
            if (f.P1A2CdMs <= 0 && Math.Abs(nearest.x - boss.X) <= 360f)
            {
                boss.FacingRight = nearest.x >= boss.X;
                CastPapulatusSmash(f, boss);
                return true;
            }
        }

        // Ground chase toward nearest alive player (only when unlocked).
        float dx = nearest.x - boss.X;
        if (Math.Abs(dx) > 40f)
        {
            float step = PapulatusData.P1WalkSpeedPxPerSec * (ms / 1000f);
            boss.FacingRight = dx > 0;
            boss.X = Math.Clamp(boss.X + Math.Sign(dx) * Math.Min(step, Math.Abs(dx)), -900f, 1000f);
            boss.Y = PapulatusData.GroundY;
            moves.Add(new Move(boss.Uid, f.Map, boss.X, boss.Y, boss.FacingRight));
        }
        return dirty;
    }

    public void CastPapulatusBlueClocks(PapulatusFight f, Mob boss)
    {
        var xs = PinkBeanData.PickColumnXs((int)boss.X, PapulatusData.P1A1ColumnStart, PapulatusData.P1A1AreaCount, PapulatusData.P1A1AttackCount, PapulatusData.P1A1ColWidth, f.Rng);
        f.P1A1CdMs = PapulatusData.P1A1CooldownMs;
        f.P1ActionCdMs = PapulatusData.P1ActionCooldownMs;
        f.P1AnimLockMs = PapulatusData.P1AnimLockMs("attack1");
        Events.Raise(new MobActionEvent(boss.Uid, "attack1", (sbyte)(boss.FacingRight ? 1 : -1)));
        foreach (int cx in xs)
            Events.Raise(new AreaWarningEvent(boss.Uid, "attack1", cx, PapulatusData.GroundY));
        f.PendingP1Attacks.Add(new PapulatusFight.PendingP1Attack
        {
            SourceUid = boss.Uid,
            Action = "attack1",
            DelayMs = PapulatusData.P1A1AfterMs,
            ColumnXs = xs,
            OriginX = boss.X,
            OriginY = boss.Y,
            FacingRight = boss.FacingRight,
        });
    }

    public void CastPapulatusSmash(PapulatusFight f, Mob boss)
    {
        f.P1A2CdMs = PapulatusData.P1A2CooldownMs;
        f.P1ActionCdMs = PapulatusData.P1ActionCooldownMs;
        f.P1AnimLockMs = PapulatusData.P1AnimLockMs("attack2");
        Events.Raise(new MobActionEvent(boss.Uid, "attack2", (sbyte)(boss.FacingRight ? 1 : -1)));
        f.PendingP1Attacks.Add(new PapulatusFight.PendingP1Attack
        {
            SourceUid = boss.Uid,
            Action = "attack2",
            DelayMs = PapulatusData.P1A2AfterMs,
            OriginX = boss.X,
            OriginY = boss.Y,
            FacingRight = boss.FacingRight,
        });
    }

    public void CastPapulatusCracks(PapulatusFight f, Mob boss)
    {
        f.P1S5CdMs = PapulatusData.P1S5CooldownMs;
        f.P1ActionCdMs = PapulatusData.P1ActionCooldownMs;
        f.P1AnimLockMs = PapulatusData.P1AnimLockMs("skill5");
        Events.Raise(new MobActionEvent(boss.Uid, "skill5", (sbyte)(boss.FacingRight ? 1 : -1)));
        var crackSt = _assets.Mob(PapulatusData.CrackInTimeMob);
        foreach (var (x, y) in PapulatusData.CrackSpawnPoints)
        {
            var crack = Plant(_uids.NextMob(), PapulatusData.CrackInTimeMob, f.Map, x, y, crackSt);
            crack.Rooted = true;
            crack.Untouchable = true;
            crack.Invincible = true;
            crack.Harmless = true; // damage handled by TickPapulatusCracks
            crack.FacingRight = false;
            AddMob(crack);
            FightSpawn(crack, facingRight: false, firstAction: "stand");
            f.Cracks.Add(new PapulatusFight.CrackInstance { Uid = crack.Uid, X = x, Y = y, LifeLeftMs = PapulatusData.P1S5LifetimeMs });
        }
    }

    public void CastPapulatusCurse(PapulatusFight f, Mob boss, List<(int id, float x, float y)> here, byte curseKind)
    {
        f.CurseKind = curseKind;
        f.BossCurseMs = curseKind == PapulatusData.CurseStun ? PapulatusData.CurseStunBossMs : PapulatusData.CurseSealBossMs;
        f.P1S1CdMs = curseKind == PapulatusData.CurseStun ? PapulatusData.CurseStunCooldownMs : PapulatusData.CurseSealCooldownMs;
        f.P1ActionCdMs = PapulatusData.P1ActionCooldownMs;
        f.P1AnimLockMs = PapulatusData.P1AnimLockMs("skill1");
        Events.Raise(new MobActionEvent(boss.Uid, "skill1", (sbyte)(boss.FacingRight ? 1 : -1)));

        int minSec = curseKind == PapulatusData.CurseStun ? 15 : 10;
        int maxSec = curseKind == PapulatusData.CurseStun ? 40 : 20;
        f.CursePlayerMs.Clear();
        foreach (var p in here)
            f.CursePlayerMs[p.id] = f.Rng.Next(minSec, maxSec + 1) * 1000;

        // Clear previous curse timer mobs and spawn 5 x 8500007 (×2) + 2 x 8500008 (÷2).
        ClearPapulatusCurseMobs(f);
        foreach (var (mobId, x, y) in PapulatusData.CurseTimerLandings(_maps[f.Map].Footholds))
        {
            var st = _assets.Mob(mobId);
            var m = Plant(_uids.NextMob(), mobId, f.Map, x, y, st);
            m.Rooted = true;
            m.Harmless = true;
            AddMob(m);
            FightSpawn(m, facingRight: false, firstAction: "stand");
            f.CurseMobUids.Add(m.Uid);
        }
    }

    private void ResolvePapulatusP1Pending(PapulatusFight f, PapulatusFight.PendingP1Attack p, List<(int id, float x, float y)> here)
    {
        if (p.Action == "attack1")
        {
            foreach (var pl in here)
            {
                bool hit = p.ColumnXs.Any(cx =>
                    Math.Abs(pl.x - cx) <= PapulatusData.P1A1ColHalfW
                    && pl.y >= PapulatusData.GroundY + PapulatusData.P1A1TopOffset
                    && pl.y <= PapulatusData.GroundY + PapulatusData.P1A1BottomOffset);
                if (hit)
                    Events.Raise(new FixedHurtEvent(f.Map, PapulatusData.P1A1DamagePct, pl.id, ShakeForce: 200));
            }
        }
        else if (p.Action == "attack2")
        {
            float left = p.OriginX + (p.FacingRight ? -PapulatusData.P1A2RbX : PapulatusData.P1A2LtX);
            float right = p.OriginX + (p.FacingRight ? -PapulatusData.P1A2LtX : PapulatusData.P1A2RbX);
            foreach (var pl in here)
            {
                if (pl.x >= left && pl.x <= right && pl.y >= p.OriginY + PapulatusData.P1A2LtY && pl.y <= p.OriginY + PapulatusData.P1A2RbY)
                {
                    int knock = pl.x >= p.OriginX ? 1 : -1;
                    Events.Raise(new FixedHurtEvent(f.Map, PapulatusData.P1A2DamagePct, pl.id, KnockDir: (sbyte)knock, ShakeForce: 220));
                }
            }
        }
    }

    private bool TickPapulatusCracks(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        bool dirty = false;
        foreach (int pid in f.CrackHitCds.Keys.ToList())
        {
            int left = f.CrackHitCds[pid] - ms;
            if (left <= 0) f.CrackHitCds.Remove(pid);
            else f.CrackHitCds[pid] = left;
        }
        for (int i = f.Cracks.Count - 1; i >= 0; i--)
        {
            var c = f.Cracks[i];
            c.LifeLeftMs -= ms;
            var live = LiveByUid(c.Uid);
            if (live == null || c.LifeLeftMs <= 0)
            {
                if (live != null) RemoveFightMob(live);
                f.Cracks.RemoveAt(i);
                dirty = true;
                continue;
            }
            foreach (var pl in here)
            {
                if (f.CrackHitCds.ContainsKey(pl.id)) continue;
                if (Math.Abs(pl.x - c.X) <= PapulatusData.P1S5HalfW
                    && pl.y >= c.Y + PapulatusData.P1S5TopOffset
                    && pl.y <= c.Y + PapulatusData.P1S5BottomOffset)
                {
                    f.CrackHitCds[pl.id] = PapulatusData.P1S5TouchCooldownMs;
                    Events.Raise(new FixedHurtEvent(f.Map, PapulatusData.P1S5DamagePct, pl.id, ShakeForce: 250));
                }
            }
        }
        return dirty;
    }

    private bool TickPapulatusCurse(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        bool dirty = false;
        if (f.BossCurseMs > 0)
        {
            f.BossCurseMs = Math.Max(0, f.BossCurseMs - ms);
            dirty = true;
        }
        foreach (int pid in f.CursePlayerMs.Keys.ToList())
        {
            if (!here.Any(p => p.id == pid)) // dead or left battle map -> clear curse
            {
                f.CursePlayerMs.Remove(pid);
                dirty = true;
                continue;
            }
            int next = f.CursePlayerMs[pid] - ms;
            if (next <= 0)
            {
                f.CursePlayerMs.Remove(pid);
                if (f.CurseKind == PapulatusData.CurseStun)
                    Events.Raise(new FixedHurtEvent(f.Map, 0, pid, Status: PlayerStatus.Stun, StatusMs: PapulatusData.CurseStunDurationMs));
                else
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffSeal, 1, PapulatusData.CurseSealDurationMs, 0, Owner: pid));
                dirty = true;
            }
            else
            {
                f.CursePlayerMs[pid] = next;
                dirty = true;
            }
        }
        if (f.BossCurseMs == 0 && f.CursePlayerMs.Count == 0 && f.CurseKind != PapulatusData.CurseNone)
        {
            f.CurseKind = PapulatusData.CurseNone;
            ClearPapulatusCurseMobs(f);
        }
        return dirty;
    }

    public bool ApplyPapulatusTimeItem(int playerId, int map, int itemId)
    {
        if (map != PapulatusData.BattleMap || !PapulatusData.IsInstantPickupItem(itemId)) return false;
        if (!_cpapFights.TryGetValue(map, out var f)) return false;
        if (PapulatusData.IsTimeTravelItem(itemId))
        {
            if (!f.SleepRouletteActive) return false;
            int addMin = PapulatusData.TimeTravelMinutes(itemId);
            if (addMin <= 0) return false;
            f.RouletteMinutes = (short)((f.RouletteMinutes + addMin) % PapulatusData.RouletteTotalMinutes);
            Events.Raise(f.ToRoomEvent());
            return true;
        }
        if (!f.CursePlayerMs.TryGetValue(playerId, out int cur)) return false;
        int next = itemId == PapulatusData.TimeDoubleItemId
            ? Math.Min(PapulatusData.CurseMaxPlayerMs, cur * 2)
            : Math.Max(PapulatusData.CurseMinPlayerMs, cur / 2);
        f.CursePlayerMs[playerId] = next;
        Events.Raise(f.ToRoomEvent());
        return true;
    }

    public void StartPapulatusRoulette(PapulatusFight f, Mob boss)
    {
        if (f.SleepRouletteActive || f.RouletteCooldownMs > 0 || f.Cleared || f.Failed) return;
        f.RouletteCooldownMs = PapulatusData.RouletteCooldownMs;
        f.EnterSleepRoulette();
        PausePapulatusMechanisms(f);
        boss.Pose?.Play("stand");
        ClearPapulatusP1WarningsAndCracks(f);
        f.P1AnimLockMs = 0;

        boss.Untouchable = true;
        Events.Raise(new MobActionEvent(boss.Uid, "sleep", (sbyte)(boss.FacingRight ? 1 : -1)));

        // Build 6-sector heal pool guaranteeing at least one 0% and one 100%, filled from config.json heal_Mission values.
        var pool = PapulatusData.RouletteHealPool;
        var sectors = new byte[PapulatusData.RouletteSectorCount];
        sectors[0] = 0;
        sectors[1] = 100;
        for (int i = 2; i < sectors.Length; i++)
            sectors[i] = pool[f.Rng.Next(pool.Length)];
        for (int i = sectors.Length - 1; i > 0; i--)
        {
            int j = f.Rng.Next(i + 1);
            (sectors[i], sectors[j]) = (sectors[j], sectors[i]);
        }
        f.RoulettePcts = sectors;
        f.RouletteSealedMask = 0;
        f.RouletteMinutes = (short)(f.Rng.Next(PapulatusData.RouletteSectorCount) * PapulatusData.RouletteMinutesPerSector);
        f.RouletteLeftMs = PapulatusData.RouletteDurationMs;

        for (int slot = 0; slot < PapulatusData.DarkstarSpawns.Length; slot++)
            SpawnPapulatusDarkstar(f, slot);
        Events.Raise(f.ToRoomEvent());
    }

    public bool TrySealPapulatusSector(int map, int playerId, float x, float y)
    {
        if (map != PapulatusData.BattleMap || Players.IsDead(playerId)) return false;
        if (!_cpapFights.TryGetValue(map, out var f) || !f.SleepRouletteActive) return false;
        if (!PapulatusData.IsNearTimeGate(x, y)) return false;
        int sector = f.RouletteSector;
        byte bit = (byte)(1 << sector);
        if ((f.RouletteSealedMask & bit) != 0) return false;

        f.RouletteSealedMask |= bit;
        if (f.RouletteSealedMask == PapulatusData.RouletteAllSealedMask && LiveByUid(f.Phase1Uid) is { } boss)
            EndPapulatusRoulette(f, boss);
        else
            Events.Raise(f.ToRoomEvent());
        return true;
    }

    private bool TickPapulatusRoulette(PapulatusFight f, Mob boss, int ms)
    {
        f.RouletteLeftMs = Math.Max(0, f.RouletteLeftMs - ms);
        if (f.RouletteLeftMs == 0 || f.RouletteSealedMask == PapulatusData.RouletteAllSealedMask)
        {
            EndPapulatusRoulette(f, boss);
            return true;
        }
        for (int slot = 0; slot < f.DarkstarDueMs.Length; slot++)
        {
            if (f.DarkstarDueMs[slot] == 0 || f.DarkstarDueMs[slot] > _world.Clock.NowMs) continue;
            f.DarkstarDueMs[slot] = 0;
            SpawnPapulatusDarkstar(f, slot);
        }
        return true;
    }

    private void SpawnPapulatusDarkstar(PapulatusFight f, int slot)
    {
        var (mobId, x, y) = PapulatusData.DarkstarSpawns[slot];
        var ds = Plant(_uids.NextMob(), mobId, f.Map, x, y, _assets.Mob(mobId));
        ds.Rooted = true;
        ds.FacingRight = x < 0;
        AddMob(ds);
        f.DarkstarSlots.Add(ds.Uid, slot);
        FightSpawn(ds, facingRight: ds.FacingRight, firstAction: "stand");
    }

    private void EndPapulatusRoulette(PapulatusFight f, Mob boss)
    {
        int maxPct = 0;
        for (int i = 0; i < PapulatusData.RouletteSectorCount; i++)
        {
            if ((f.RouletteSealedMask & (1 << i)) == 0 && f.RoulettePcts[i] > maxPct)
                maxPct = f.RoulettePcts[i];
        }
        if (maxPct > 0)
        {
            long heal = boss.MaxHp * maxPct / 100L;
            boss.Hp = Math.Min(boss.MaxHp, boss.Hp + heal);
            _strikes.Add((new Hit(boss.Uid, boss.Map, 0, boss.Hp, 0, 0, boss.MobId, false, Settle: true, MpGain: 0, Dot: true), -1));
        }

        boss.Untouchable = false;
        ClearPapulatusRoulette(f);
        Events.Raise(new MobActionEvent(boss.Uid, "wakeup", (sbyte)(boss.FacingRight ? 1 : -1)));
        f.P1AnimLockMs = PapulatusData.P1AnimLockMs("wakeup");
        Events.Raise(f.ToRoomEvent());
    }

    private void ClearPapulatusRoulette(PapulatusFight f, bool leavingPhase = false)
    {
        f.SleepRouletteActive = false;
        f.PauseLaserAndAlarm = false;
        f.RouletteLeftMs = 0;
        f.RouletteMinutes = 0;
        f.RouletteSealedMask = 0;
        Array.Clear(f.RoulettePcts);
        if (leavingPhase) f.RouletteCooldownMs = 0;
        foreach (int uid in f.RouletteMobUids)
            if (LiveByUid(uid) is { } mob) RemoveFightMob(mob);
        f.DarkstarSlots.Clear();
        Array.Clear(f.DarkstarDueMs);
        foreach (var d in _drops.Live<GroundDrop>().Where(d => d.Map == f.Map &&
            (PapulatusData.IsTimeTravelItem(d.Id) || leavingPhase && PapulatusData.IsInstantTimeItem(d.Id))).ToList())
        {
            _drops.Remove(d);
            (_inTick ? _takes : _pendingTakes).Add((d.Uid, d.Map));
        }
    }

    private void OnPapulatusRouletteMobDied(PapulatusFight f, Mob m, int attacker)
    {
        // The fight owns these boss-flagged summons. Never put them in the five-minute grave queue.
        f.DarkstarSlots.Remove(m.Uid, out int slot);
        f.DarkstarDueMs[slot] = _world.Clock.NowMs + RespawnMs;
        int itemId = m.MobId == PapulatusData.LowDarkstarMob
            ? 2437659 + f.Rng.Next(3)
            : 2437662 + f.Rng.Next(3);
        var data = _maps[m.Map];
        AddDrop(data, m.Map, m.X, FeetOnFloor(m), m.X, m.Y - 24f, "use", DropKind.Item, itemId, 1, 0, owner: attacker);
    }

    private void ClearPapulatusP1WarningsAndCracks(PapulatusFight f)
    {
        f.PendingP1Attacks.Clear();
        foreach (var c in f.Cracks)
            if (LiveByUid(c.Uid) is { } mob) RemoveFightMob(mob);
        f.Cracks.Clear();
        f.CrackHitCds.Clear();
    }

    private void ClearPapulatusCurseMobs(PapulatusFight f)
    {
        foreach (int uid in f.CurseMobUids)
            if (LiveByUid(uid) is { } mob) RemoveFightMob(mob);
        f.CurseMobUids.Clear();
    }

    private void OnPapulatusCurseMobDied(PapulatusFight f, Mob m, int attacker)
    {
        f.CurseMobUids.Remove(m.Uid);
        int itemId = m.MobId == PapulatusData.CurseTimerMobA ? PapulatusData.TimeDoubleItemId : PapulatusData.TimeHalfItemId;
        var data = _maps[m.Map];
        AddDrop(data, m.Map, m.X, FeetOnFloor(m), m.X, m.Y - 24f, "use", DropKind.Item, itemId, 1, 0, owner: attacker);
    }

    private void OnPapulatusOrbDied(PapulatusFight f, int uid)
    {
        if (!f.IsOrbUid(uid)) return;
        f.OrbUid = 0;
        StartPapulatusPhase1(f);
    }

    private void OnPapulatusPhase1Died(PapulatusFight f, Mob m)
    {
        if (!f.IsPhase1Uid(m.Uid)) return;
        f.Phase1Uid = 0;
        if (f.Cleared || f.Failed) return;

        // Room mechanisms (cranes, lasers, and remaining alarm timer) explicitly persist across P1 -> P2!
        ClearPapulatusP1WarningsAndCracks(f);
        ClearPapulatusCurseMobs(f);
        ClearPapulatusRoulette(f, leavingPhase: true);
        f.CursePlayerMs.Clear();
        f.BossCurseMs = 0;
        f.CurseKind = PapulatusData.CurseNone;
        f.P1AnimLockMs = 0;
        var st = _assets.Mob(PapulatusData.Phase2Mob);
        var p2 = Plant(_uids.NextMob(), PapulatusData.Phase2Mob, f.Map, m.X, m.Y, st);
        p2.MaxHp = PapulatusData.Phase2MaxHp;
        p2.Hp = PapulatusData.Phase2MaxHp;
        p2.Rooted = true;
        p2.Harmless = true; // damage/skills handled by TickPapulatusP2
        p2.FacingRight = m.FacingRight;
        f.Phase2Uid = p2.Uid;
        AddMob(p2);
        var (action, elapsed) = f.CastingAlarm ? f.AlarmPose : ("fly", 0);
        p2.Pose?.Play(action);
        if (elapsed > 0) p2.Pose?.Step(elapsed, false, false);
        FightSpawn(p2, p2.FacingRight, action, elapsed);
        Events.Raise(new BossStateEvent(f.Map, PapulatusData.Phase2Mob, 2, BossFlags: f.BossFlags));
    }

    private bool TickPapulatusP2(PapulatusFight f, Mob boss, int ms, List<(int id, float x, float y)> here, List<Move> moves)
    {
        bool dirty = false;

        if (f.BombResultFxMs > 0)
        {
            f.BombResultFxMs = Math.Max(0, f.BombResultFxMs - ms);
            if (f.BombResultFxMs == 0) { f.BombResult = PapulatusData.BombResultNone; dirty = true; }
        }

        if (f.BombLeftMs > 0)
        {
            long dealt = f.BombStartBossHp - boss.Hp;
            long threshold = boss.MaxHp * PapulatusData.BombDamageThresholdPct / 100L;
            if (dealt >= threshold)
            {
                f.BombLeftMs = 0;
                f.BombResult = PapulatusData.BombResultSuccess;
                f.BombResultFxMs = PapulatusData.BombResultShowMs;
                dirty = true;
            }
            else
            {
                f.BombLeftMs = Math.Max(0, f.BombLeftMs - ms);
                if (f.BombLeftMs == 0)
                {
                    f.BombResult = PapulatusData.BombResultFail;
                    f.BombResultFxMs = PapulatusData.BombResultShowMs;
                    if (!f.CastingAlarm) Events.Raise(new MobActionEvent(boss.Uid, "skill3", (sbyte)(boss.FacingRight ? 1 : -1)));
                    foreach (var p in here)
                    {
                        foreach (var c in f.Cranes)
                            if (c.HolderPlayerId == p.id) { c.HolderPlayerId = -1; c.HoldLeftMs = 0; }
                        var spot = PapulatusData.TeleportSpots[f.Rng.Next(PapulatusData.TeleportSpots.Length)];
                        Events.Raise(new FixedHurtEvent(f.Map, PapulatusData.BombFailDamagePct, p.id, ShakeForce: 260));
                        Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffTeleport, spot.Y, PapulatusData.TeleportFxMs, spot.X, Owner: p.id));
                    }
                }
                dirty = true;
            }
        }

        // Mirror images (8500013) drift in air and fire clockwork orbs independently of P2 anim lock.
        dirty |= TickPapulatusMirrors(f, ms, here, moves);

        if (boss.Statuses.Has(MobStatusKind.Bind))
        {
            f.P2AnimLockMs = 0;
            return dirty;
        }

        f.P2A1CdMs = Math.Max(0, f.P2A1CdMs - ms);
        f.P2S1CdMs = Math.Max(0, f.P2S1CdMs - ms);
        f.P2S2CdMs = Math.Max(0, f.P2S2CdMs - ms);
        f.P2S4CdMs = Math.Max(0, f.P2S4CdMs - ms);
        f.P2ActionCdMs = Math.Max(0, f.P2ActionCdMs - ms);

        if (f.CastingAlarm) return dirty;
        if (f.P2AnimLockMs > 0)
        {
            f.P2AnimLockMs = Math.Max(0, f.P2AnimLockMs - ms);
            return dirty;
        }

        if (here.Count == 0) return dirty;
        var nearest = here.OrderBy(p => Math.Abs(p.x - boss.X)).First();

        if (f.P2ActionCdMs <= 0)
        {
            boss.FacingRight = nearest.x >= boss.X;
            if (f.P2S4CdMs <= 0 && f.BombLeftMs <= 0)
            {
                CastPapulatusBomb(f, boss);
                return true;
            }
            if (f.P2S2CdMs <= 0 && f.BombLeftMs <= 0 && f.MirrorImageUids.Count > 0)
            {
                CastPapulatusAbsorb(f, boss);
                return true;
            }
            if (f.P2S1CdMs <= 0 && f.MirrorImageUids.Count < PapulatusData.MirrorImageMaxCount)
            {
                CastPapulatusMirrors(f, boss);
                return true;
            }
            if (f.P2A1CdMs <= 0)
            {
                CastPapulatusClockworkOrb(f, boss, nearest.x, nearest.y);
                return true;
            }
        }

        // Airborne chase toward nearest alive player.
        float targetY = Math.Clamp(nearest.y + PapulatusData.P2HoverOffsetY, -260f, 140f);
        float dx = nearest.x - boss.X;
        float dy = targetY - boss.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist > 45f)
        {
            float step = Math.Min(dist, PapulatusData.P2FlySpeedPxPerSec * (ms / 1000f));
            boss.FacingRight = dx >= 0;
            boss.X = Math.Clamp(boss.X + (dx / dist) * step, -900f, 1000f);
            boss.Y = Math.Clamp(boss.Y + (dy / dist) * step, -280f, 160f);
            moves.Add(new Move(boss.Uid, f.Map, boss.X, boss.Y, boss.FacingRight));
        }
        return dirty;
    }

    public int CastPapulatusClockworkOrb(PapulatusFight f, Mob source, float targetX, float targetY, bool isBoss = true)
    {
        bool right = targetX >= source.X;
        source.FacingRight = right;
        if (isBoss)
        {
            f.P2A1CdMs = PapulatusData.P2A1CooldownMs;
            f.P2ActionCdMs = PapulatusData.P2ActionCooldownMs;
            f.P2AnimLockMs = PapulatusData.P2AnimLockMs("attack1");
        }
        Events.Raise(new MobActionEvent(source.Uid, "attack1", (sbyte)(right ? 1 : -1)));
        float endX = source.X + (right ? PapulatusData.P2OrbTravelDist : -PapulatusData.P2OrbTravelDist);
        float orbY = Math.Clamp(targetY - 32f, -260f, PapulatusData.GroundY - 24f);
        int uid = _nextHazardUid++;
        f.Projectiles.Add(new PapulatusFight.P2Projectile
        {
            Uid = uid,
            X = source.X,
            Y = orbY,
            EndX = endX,
            Speed = PapulatusData.P2OrbSpeedPxPerSec,
            DamagePct = PapulatusData.P2A1DamagePct,
        });
        Events.Raise(new HazardSpawnEvent(
            uid, f.Map, Net.HazardOrb, PapulatusData.ClockworkOrbArt,
            source.X, orbY, endX, PapulatusData.P2OrbSpeedPxPerSec,
            0, PapulatusData.P2A1DamagePct, -1, 0));
        return uid;
    }

    public int CastPapulatusMirrors(PapulatusFight f, Mob boss)
    {
        f.P2S1CdMs = PapulatusData.P2S1CooldownMs;
        f.P2ActionCdMs = PapulatusData.P2ActionCooldownMs;
        f.P2AnimLockMs = PapulatusData.P2AnimLockMs("skill1");
        Events.Raise(new MobActionEvent(boss.Uid, "skill1", (sbyte)(boss.FacingRight ? 1 : -1)));
        int toSpawn = Math.Max(0, PapulatusData.MirrorImageMaxCount - f.MirrorImageUids.Count);
        var st = _assets.Mob(PapulatusData.MirrorImageMob);
        for (int i = 0; i < toSpawn; i++)
        {
            float ox = -240f + i * 160f;
            float sx = Math.Clamp(boss.X + ox, -860f, 920f);
            float sy = Math.Clamp(boss.Y - 40f + (i % 2) * 50f, -260f, 120f);
            var mirror = Plant(_uids.NextMob(), PapulatusData.MirrorImageMob, f.Map, sx, sy, st);
            mirror.FacingRight = ox < 0;
            mirror.Rooted = true;
            mirror.Harmless = true;
            AddMob(mirror);
            FightSpawn(mirror, facingRight: mirror.FacingRight, firstAction: "fly");
            f.MirrorImageUids.Add(mirror.Uid);
            f.MirrorAttackCds[mirror.Uid] = PapulatusData.MirrorAttackCooldownMs / 2 + i * 700;
        }
        return toSpawn;
    }

    public int CastPapulatusAbsorb(PapulatusFight f, Mob boss)
    {
        f.P2S2CdMs = PapulatusData.P2S2CooldownMs;
        f.P2ActionCdMs = PapulatusData.P2ActionCooldownMs;
        f.P2AnimLockMs = PapulatusData.P2AnimLockMs("skill2");
        Events.Raise(new MobActionEvent(boss.Uid, "skill2", (sbyte)(boss.FacingRight ? 1 : -1)));
        int absorbed = 0;
        foreach (int uid in f.MirrorImageUids)
        {
            if (LiveByUid(uid) is { } m)
            {
                RemoveFightMob(m);
                absorbed++;
            }
        }
        f.MirrorImageUids.Clear();
        f.MirrorAttackCds.Clear();
        if (absorbed > 0)
        {
            long heal = boss.MaxHp * (absorbed * PapulatusData.MirrorAbsorbHealPct) / 100L;
            boss.Hp = Math.Min(boss.MaxHp, boss.Hp + heal);
            _strikes.Add((new Hit(boss.Uid, boss.Map, 0, boss.Hp, 0, 0, boss.MobId, false, Settle: true, MpGain: 0, Dot: true), -1));
        }
        return absorbed;
    }

    public void CastPapulatusBomb(PapulatusFight f, Mob boss)
    {
        f.P2S4CdMs = PapulatusData.P2S4CooldownMs;
        f.P2ActionCdMs = PapulatusData.P2ActionCooldownMs;
        f.P2AnimLockMs = PapulatusData.P2AnimLockMs("skill4");
        f.BombStartBossHp = boss.Hp;
        f.BombLeftMs = PapulatusData.BombDurationMs;
        f.BombResult = PapulatusData.BombResultNone;
        f.BombResultFxMs = 0;
        Events.Raise(new MobActionEvent(boss.Uid, "skill4", (sbyte)(boss.FacingRight ? 1 : -1)));
        Events.Raise(f.ToRoomEvent());
    }

    private bool TickPapulatusMirrors(PapulatusFight f, int ms, List<(int id, float x, float y)> here, List<Move> moves)
    {
        bool dirty = false;
        for (int i = f.MirrorImageUids.Count - 1; i >= 0; i--)
        {
            int uid = f.MirrorImageUids[i];
            if (LiveByUid(uid) is not { } m)
            {
                f.MirrorImageUids.RemoveAt(i);
                f.MirrorAttackCds.Remove(uid);
                continue;
            }
            if (here.Count == 0) continue;
            var nearest = here.OrderBy(p => Math.Abs(p.x - m.X)).First();
            float targetY = Math.Clamp(nearest.y - 80f + (i % 2) * 35f, -260f, 120f);
            float dx = nearest.x - m.X;
            float dy = targetY - m.Y;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > 140f)
            {
                float step = Math.Min(dist, PapulatusData.MirrorFlySpeedPxPerSec * (ms / 1000f));
                m.FacingRight = dx >= 0;
                m.X = Math.Clamp(m.X + (dx / dist) * step, -880f, 960f);
                m.Y = Math.Clamp(m.Y + (dy / dist) * step, -260f, 140f);
                moves.Add(new Move(m.Uid, f.Map, m.X, m.Y, m.FacingRight));
            }
            int cd = f.MirrorAttackCds.GetValueOrDefault(uid, PapulatusData.MirrorAttackCooldownMs) - ms;
            if (cd <= 0)
            {
                f.MirrorAttackCds[uid] = PapulatusData.MirrorAttackCooldownMs;
                CastPapulatusClockworkOrb(f, m, nearest.x, nearest.y, isBoss: false);
                dirty = true;
            }
            else f.MirrorAttackCds[uid] = cd;
        }
        return dirty;
    }

    private bool TickPapulatusProjectiles(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        if (f.Projectiles.Count == 0) return false;
        bool dirty = false;
        for (int i = f.Projectiles.Count - 1; i >= 0; i--)
        {
            var pr = f.Projectiles[i];
            float dx = pr.EndX - pr.X;
            float step = pr.Speed * (ms / 1000f);
            float nextX = Math.Abs(dx) <= step ? pr.EndX : pr.X + Math.Sign(dx) * step;
            float minX = Math.Min(pr.X, nextX) - PapulatusData.P2OrbHitRadius;
            float maxX = Math.Max(pr.X, nextX) + PapulatusData.P2OrbHitRadius;
            bool hit = false;
            foreach (var p in here)
            {
                float py = p.y + PapulatusData.PlayerBodyCenterOffsetY;
                if (p.x >= minX && p.x <= maxX && Math.Abs(py - pr.Y) <= PapulatusData.P2OrbHitRadius)
                {
                    Events.Raise(new FixedHurtEvent(f.Map, pr.DamagePct, p.id));
                    hit = true;
                }
            }
            pr.X = nextX;
            if (hit || Math.Abs(pr.EndX - pr.X) <= 0.5f)
            {
                f.Projectiles.RemoveAt(i);
                Events.Raise(new HazardClearEvent(pr.Uid, f.Map));
                dirty = true;
            }
        }
        return dirty;
    }

    private void ClearPapulatusMirrors(PapulatusFight f)
    {
        foreach (int uid in f.MirrorImageUids)
            if (LiveByUid(uid) is { } m) RemoveFightMob(m);
        f.MirrorImageUids.Clear();
        f.MirrorAttackCds.Clear();
    }

    private void ClearPapulatusProjectiles(PapulatusFight f)
    {
        foreach (var pr in f.Projectiles)
            Events.Raise(new HazardClearEvent(pr.Uid, f.Map));
        f.Projectiles.Clear();
    }

    private void OnPapulatusPhase2Died(PapulatusFight f, Mob m, Random rng, int attacker, Build build)
    {
        if (!f.IsPhase2Uid(m.Uid)) return;
        f.Phase2Uid = 0;
        f.Clear();
        DropKill(m, rng, attacker, build);
        f.ActiveLaserPair = -1;
        f.LaserBlock0 = f.LaserBlock1 = -1;
        f.LaserExplosionMs = 0;
        f.AlarmLeftMs = f.AlarmFinishLeftMs = f.AlarmTickAccMs = 0;
        f.BombLeftMs = 0;
        f.BombResult = PapulatusData.BombResultNone;
        f.BombResultFxMs = 0;
        f.P2AnimLockMs = 0;
        foreach (var c in f.Cranes) { c.HolderPlayerId = -1; c.HoldLeftMs = 0; c.OffsetY = 0; }
        f.CraneReleaseCds.Clear();
        ClearPapulatusClockwork(f);
        ClearPapulatusMirrors(f);
        ClearPapulatusProjectiles(f);
        ClearHazards(f.Map);
        if (_rooms.TryGetValue(f.Map, out var room))
        {
            room.LeftMs = PapulatusData.PostKillCountdownMs;
            room.Ended = true;
        }
        Events.Raise(new BossStateEvent(f.Map, 0, 0, LeftMs: PapulatusData.PostKillCountdownMs, BossFlags: f.BossFlags));
        Events.Raise(f.ToRoomEvent());
    }

    public void EndPapulatusFight(PapulatusFight f, bool failed)
    {
        if (failed) f.Fail();
        else f.Clear();

        if (f.OrbUid != 0 && LiveByUid(f.OrbUid) is { } orb) RemoveFightMob(orb);
        if (f.Phase1Uid != 0 && LiveByUid(f.Phase1Uid) is { } p1) RemoveFightMob(p1);
        if (f.Phase2Uid != 0 && LiveByUid(f.Phase2Uid) is { } p2) RemoveFightMob(p2);
        f.OrbUid = 0;
        f.Phase1Uid = 0;
        f.Phase2Uid = 0;
        f.OrbTimerMs = 0;
        f.ActiveLaserPair = -1;
        f.AlarmLeftMs = f.AlarmFinishLeftMs = f.AlarmTickAccMs = 0;
        f.LaserExplosionMs = 0;
        foreach (var c in f.Cranes) { c.HolderPlayerId = -1; c.HoldLeftMs = 0; c.OffsetY = 0; }
        f.CraneReleaseCds.Clear();
        ClearPapulatusP1WarningsAndCracks(f);
        ClearPapulatusCurseMobs(f);
        ClearPapulatusRoulette(f, leavingPhase: true);
        f.CursePlayerMs.Clear();
        f.BossCurseMs = 0;
        f.CurseKind = PapulatusData.CurseNone;
        f.P1AnimLockMs = 0;
        ClearPapulatusClockwork(f);
        ClearPapulatusMirrors(f);
        ClearPapulatusProjectiles(f);
        f.BombLeftMs = 0;
        f.BombResult = PapulatusData.BombResultNone;
        f.BombResultFxMs = 0;
        f.P2AnimLockMs = 0;
        ClearHazards(f.Map);
        _cpapFights.Remove(f.Map);
        Events.Raise(new BossStateEvent(f.Map, 0, 0, BossFlags: 0));
        Events.Raise(f.ToRoomEvent());
    }
}
