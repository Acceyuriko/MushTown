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

    private void TickPapulatus(PapulatusFight f, int ms, List<(int id, int map, float x, float y)> players)
    {
        if (f.Cleared || f.Failed) return;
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
            if (f.ActiveLaserPair >= 0 || f.AlarmLeftMs > 0)
            {
                f.ActiveLaserPair = -1;
                f.LaserTimeLeftMs = 0;
                f.LaserBlock0 = f.LaserBlock1 = -1;
                f.AlarmLeftMs = 0;
                f.AlarmTickAccMs = 0;
                ClearPapulatusClockwork(f);
                dirty = true;
            }
        }
        else
        {
            dirty |= TickPapulatusLasers(f, ms, here);
            dirty |= TickPapulatusAlarm(f, ms, here);
        }

        f.BroadcastCdMs -= ms;
        if (dirty || f.BroadcastCdMs <= 0)
        {
            f.BroadcastCdMs = 100;
            Events.Raise(f.ToRoomEvent());
        }
    }

    private static bool TickPapulatusCranes(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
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
                float left = spec.X + PapulatusData.CraneLtX;
                float right = spec.X + PapulatusData.CraneRbX;
                float top = spec.Y + cs.OffsetY + PapulatusData.CraneLtY;
                float bottom = spec.Y + cs.OffsetY + PapulatusData.CraneRbY;
                foreach (var p in here)
                {
                    if (f.CraneReleaseCds.ContainsKey(p.id) || f.IsPlayerGrabbed(p.id)) continue;
                    float cy = p.y + PapulatusData.PlayerBodyCenterOffsetY;
                    if (p.x >= left && p.x <= right && cy >= top && cy <= bottom)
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

    private bool TickPapulatusAlarm(PapulatusFight f, int ms, List<(int id, float x, float y)> here)
    {
        bool dirty = false;
        if (f.AlarmLeftMs <= 0)
        {
            f.AlarmCooldownMs -= ms;
            if (f.AlarmCooldownMs <= 0)
            {
                f.AlarmLeftMs = PapulatusData.AlarmDurationMs;
                f.AlarmCooldownMs = PapulatusData.AlarmIntervalMs;
                f.AlarmTickAccMs = 0;
                f.ClockworkSpawnCdMs = 0;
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
        var st = _assets.Mob(PapulatusData.Phase2Mob);
        var p2 = Plant(_uids.NextMob(), PapulatusData.Phase2Mob, f.Map, m.X, m.Y, st);
        p2.MaxHp = PapulatusData.Phase2MaxHp;
        p2.Hp = PapulatusData.Phase2MaxHp;
        p2.Rooted = true;
        p2.Harmless = true; // CPAP-5 wires Phase 2 attacks/skills
        p2.FacingRight = m.FacingRight;
        f.Phase2Uid = p2.Uid;
        AddMob(p2);
        FightSpawn(p2, facingRight: p2.FacingRight, firstAction: "fly");
        Events.Raise(new BossStateEvent(f.Map, PapulatusData.Phase2Mob, 2, BossFlags: f.BossFlags));
    }

    private void OnPapulatusPhase2Died(PapulatusFight f, Mob m)
    {
        if (!f.IsPhase2Uid(m.Uid)) return;
        f.Phase2Uid = 0;
        f.Clear();
        f.ActiveLaserPair = -1;
        f.AlarmLeftMs = 0;
        ClearPapulatusClockwork(f);
        if (_rooms.TryGetValue(f.Map, out var room))
        {
            room.LeftMs = PapulatusData.PostKillCountdownMs;
            room.Ended = true;
        }
        // CPAP-6 adds drops/8500022.json and wires DropKill(m, rng, attacker, build).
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
        f.AlarmLeftMs = 0;
        f.LaserExplosionMs = 0;
        foreach (var c in f.Cranes) { c.HolderPlayerId = -1; c.HoldLeftMs = 0; c.OffsetY = 0; }
        f.CraneReleaseCds.Clear();
        ClearPapulatusClockwork(f);
        ClearHazards(f.Map);
        _cpapFights.Remove(f.Map);
        Events.Raise(new BossStateEvent(f.Map, 0, 0, BossFlags: 0));
    }
}
