using MushTown.Shared;

namespace MushTown.Server;

// Chaos Papulatus (220080300) Reactor 2201004 summon, single-shot orb transition, and basic phase chain (CPAP-1).
// Complex crane/laser/alarm/heal-wheel/mirror/bomb mechanics arrive in CPAP-2..5; drops/8500022.json arrives in CPAP-6.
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
    }

    private void TickPapulatus(PapulatusFight f, int ms)
    {
        if (f.Cleared || f.Failed) return;
        if (f.OrbUid != 0 && !f.Phase1Started)
        {
            f.OrbTimerMs -= ms;
            if (f.OrbTimerMs <= 0)
                StartPapulatusPhase1(f);
        }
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
        if (_rooms.TryGetValue(f.Map, out var room))
        {
            room.LeftMs = PapulatusData.PostKillCountdownMs;
            room.Ended = true;
        }
        // CPAP-6 adds drops/8500022.json and wires DropKill(m, rng, attacker, build).
        Events.Raise(new BossStateEvent(f.Map, 0, 0, BossFlags: f.BossFlags));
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
        ClearHazards(f.Map);
        _cpapFights.Remove(f.Map);
        Events.Raise(new BossStateEvent(f.Map, 0, 0, BossFlags: 0));
    }
}
