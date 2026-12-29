using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// The world objects of the skills: the events of the world that put effect nodes in (the handlers of the router; the nodes and their pools are SkillEffects') and the damage numbers' pool.
public partial class MushTownGame
{
    // The damage numbers and their freelist (the skill effects' pools are in SkillEffects: _effects).
    private readonly List<FloatingNumber> _numbers = new();
    private readonly Stack<FloatingNumber> _numberPool = new(); // freelists: spawn pops, removal pushes, live order untouched

    private void DropFx()
    {
        CancelRopeLift(); // our cast's clock is a node of the ropes: dropping it freezes the cast (an exit to the chars, a lost link, the cash shop)
        _effects.DropAll();
        ClearMoveFx();
        ClearUserEffects();
        _shake.Stop();
    }

    // One summon event of this map: a new summon (or the rest of one that runs, listed on entry, or one that followed its owner here) gets its look; a gone one takes the look away.
    // A summon this client already shows keeps its look (the same summon told twice: when its owner changed map, the broadcast and the entry list both carry it).
    // Only call this outside the tree step (it adds nodes).
    private void ApplySummon(SummonEvent e)
    {
        if (!e.Gone)
        {
            _combat.HiddenSummons.Show(e.Uid); // the summon is up again (the revive, or a map change): its look comes back and the icon is the look's again
            _effects.StartSummon(e); // one this client already shows keeps its look
            return;
        }
        var fx = _effects.Summons.FirstOrDefault(s => s.Uid == e.Uid);
        if (fx == null) return;
        if (_combat.Death.Dead && fx.Attacker == MyId && _wzSkills[e.Skill].Follows) _combat.HiddenSummons.Hide(fx.Uid, fx.Skill, fx.LifeMs, fx.TotalMs); // hidden by the death: the buff bar keeps it
        _effects.RemoveSummon(fx);
    }

    // Where Ifrit is and what it does now: its look eases to the place, turns and plays the attack. An act of a summon this client does not show (another map) is dropped.
    private void ApplySummonAct(SummonActEvent e) => _effects.Summons.FirstOrDefault(s => s.Uid == e.Uid)?.Act(e);

    // The zones, the summons, the pool blasts and the mist blasts a world has started or taken away since the last call (a pool and its totem come from one cast), the meteors of
    // Meteor Shower's passive that started to fall, and the cooldowns a cast ended early (the local world has one player, id 0: they are all ours).
    private void ApplyWorldFx(MobWorld world) => _events.Route(world.TakeEvents(LocalFxEvents));

    // The handlers of the events of the world (the server's, and a local world's: the same code runs for both), and the order each place applies them in (the order its loops had when each type had its own).
    // The events spawn objects, so the order of the types is the draw order of what they spawn.
    private readonly EventRouter _events = new();

    private static readonly Type[] NetEvents =
    {
        typeof(MarkEvent), typeof(MobDotEvent), typeof(DrainEvent), typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ZoneEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(ZoneBlastEvent),
        typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(CooldownCutEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent), typeof(BossStateEvent), typeof(BossPlatformsEvent), typeof(MobActionEvent), typeof(MobPowerEvent), typeof(AreaWarningEvent), typeof(GrabEvent), typeof(FixedHurtEvent), typeof(BossLeaveEvent), typeof(GolluxBombEvent), typeof(HazardSpawnEvent), typeof(HazardClearEvent), typeof(PlayerDebuffEvent), typeof(UserEffectEvent), typeof(PnoTrigramEvent), typeof(PapulatusRoomEvent),
    };

    private static readonly Type[] LocalFxEvents =
    {
        typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(CooldownCutEvent), typeof(ZoneEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(ZoneBlastEvent), typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent), typeof(BossStateEvent), typeof(BossPlatformsEvent), typeof(MobActionEvent), typeof(MobPowerEvent), typeof(AreaWarningEvent), typeof(GrabEvent), typeof(FixedHurtEvent), typeof(BossLeaveEvent), typeof(GolluxBombEvent), typeof(HazardSpawnEvent), typeof(HazardClearEvent), typeof(PlayerDebuffEvent), typeof(UserEffectEvent), typeof(PnoTrigramEvent), typeof(PapulatusRoomEvent), // what the world raises after the cast: the orbs a landed orb made, the orbs that were set going (the cast's own spawns are taken at the cast)
    };

    // What the shop entry throws away (the shop shows nothing of the map).
    private static readonly Type[] ShopDiscardedEvents =
    {
        typeof(MarkEvent), typeof(MobDotEvent), typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ZoneEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(MeteorDropEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent), typeof(BossStateEvent), typeof(BossPlatformsEvent), typeof(MobActionEvent), typeof(MobPowerEvent), typeof(AreaWarningEvent), typeof(GrabEvent), typeof(FixedHurtEvent), typeof(BossLeaveEvent), typeof(GolluxBombEvent), typeof(HazardSpawnEvent), typeof(HazardClearEvent), typeof(PlayerDebuffEvent), typeof(UserEffectEvent), typeof(PnoTrigramEvent), typeof(PapulatusRoomEvent),
    };

    private void RegisterWorldEvents()
    {
        _events.On<MarkEvent>(mk => // my own Empirical Knowledge stacks on a mob (only ever sent to me)
        {
            if (mk.Stacks > 0) _markStacks[mk.Uid] = mk.Stacks;
            else _markStacks.Remove(mk.Uid);
        });
        _events.On<MobDotEvent>(dot => // a skill's DoT came on a mob or left it (sent to everyone)
        {
            if (!_mobs.TryGetValue(dot.Uid, out var mob)) return; // another map's mob, or one that is gone
            if (!_mobDots.TryGetValue(dot.Uid, out var skills)) _mobDots[dot.Uid] = skills = new List<int>();
            if (dot.On && !skills.Contains(dot.Skill)) skills.Add(dot.Skill);
            else if (!dot.On) skills.Remove(dot.Skill);
            SyncBound(dot.Uid, mob, skills); // a bind locks the mob's pose and draws its aura
        });
        _events.On<DrainEvent>(dr => _drainLayers = dr.Stacks); // my Elemental Drain layers near me (only ever sent to me)
        _events.On<BallEvent>(b =>
        {
            if (b.Map == _mapSession.Id) _effects.SpawnBall(b.Skill, b.FromX, b.FromY, b.ToX, b.ToY, b.DelayMs, actor: b.Attacker); // another map's ball: not shown here
        });
        _events.On<OrbSpawnEvent>(o =>
        {
            if (o.Map == _mapSession.Id) _effects.SpawnPerches(o); // another map's orbs: not shown here
        });
        _events.On<OrbEvent>(o =>
        {
            if (o.Map == _mapSession.Id) _effects.SpawnOrbs(o); // another map's orbs: not shown here
        });
        _events.On<ZoneEvent>(z =>
        {
            if (z.Map == _mapSession.Id) _effects.StartZone(z); // another map's zone: not shown here
        });
        _events.On<SummonEvent>(s =>
        {
            if (s.Map == _mapSession.Id) ApplySummon(s); // another map's summon: not shown here
        });
        _events.On<SummonActEvent>(ApplySummonAct);
        _events.On<PoolBlastEvent>(ApplyPoolBlast);
        _events.On<ZoneBlastEvent>(ApplyZoneBlast);
        _events.On<MeteorDropEvent>(ApplyMeteorDrop);
        _events.On<BossStateEvent>(ApplyBossState); // a boss fight's stage on this map: the body's look follows (see GameMobs)
        _events.On<BossPlatformsEvent>(ApplyBossPlatforms); // the Zakum side platforms stand or go with the flame and the body's charges (see GameMobs)
        _events.On<MobActionEvent>(ApplyMobAction); // a mob plays an action once: the Zakum arms' slam and clap (see GameMobs)
        _events.On<MobPowerEvent>(ApplyMobPower); // a mob does more body damage for a while: the Boogie's power-up (see GameMobs)
        _events.On<AreaWarningEvent>(ApplyAreaWarning); // the Zakum body's box and rocks on the ground (see GameMobs)
        _events.On<GrabEvent>(ApplyGrab); // a Zakum arm has me in its hand, or lets me go (see GameMobs)
        _events.On<FixedHurtEvent>(ApplyFixedHurt); // a boss attack that takes a share of the max HP landed on me (see GameCombat)
        _events.On<BossLeaveEvent>(e =>
        {
            if (e.Map != _mapSession.Id && !(e.TargetMap == GolluxHeadMap && _mapSession.Id == GolluxHeartMap)) return;
            _bossLeaveDue = true;
            _bossLeaveTargetMap = e.TargetMap;
        }); // the boss room sends me to its lobby or reward map (see GameDeath)
        _events.On<GolluxBombEvent>(ApplyGolluxBomb); // Gollux P2 171/7 reverse bomb countdown
        _events.On<HazardSpawnEvent>(ApplyHazardSpawn);
        _events.On<HazardClearEvent>(ApplyHazardClear);
        _events.On<PlayerDebuffEvent>(ApplyPlayerDebuff);
        _events.On<UserEffectEvent>(ApplyUserEffect);
        _events.On<PnoTrigramEvent>(ApplyPnoTrigram);
        _events.On<PapulatusRoomEvent>(ApplyPapulatusRoom);
        _events.On<ChainPoisonEvent>(ApplyChainPoison);
        _events.On<ChainCrystalEvent>(ApplyChainCrystal);
        _events.On<CooldownResetEvent>(cr => _combat.Fighter.Cooldowns[cr.Skill] = 0); // my own cooldown, ended by my Mist Eruption (only ever sent to me)
        _events.On<CooldownCutEvent>(cc => _combat.Fighter.Cooldowns[cc.Skill] = Math.Max(0, _combat.Fighter.Cooldowns.GetValueOrDefault(cc.Skill) - cc.Ms)); // my own cooldown cut by Erda Shower's hits (only ever sent to me)
    }

    // One pool of a zone blew up: the pool plays its end2 art, the blast art (Art["blast"], the effect of the child skill 2111014 of Creeping Toxin) plays once where it stood, and the
    // player whose cast it is pays the MP of the blast when this blast is the one his fire hit started (the ones it sets off next to it are free; the MP never goes below 0).
    private void ApplyPoolBlast(PoolBlastEvent e)
    {
        var wz = _wzSkills[WzSkillData.CreepingToxin];
        if (e.Paid && e.Attacker == MyId && _save?.Slots[_slot] is { } chara) // first, whatever the zone looks like here: the blast was paid for
        {
            var child = wz.Children.Single(c => c.SkillId == WzSkillData.CreepingToxinBlast);
            // The level of the character (WzLv: a skill of his own job stands at its max level, no skill points). Not enough MP: the blast still happens and the MP goes to 0 (the user agreed).
            chara.Mp = Math.Max(0, chara.Mp - SkillCost.BlastMp(child, WzLv(wz), (int)_stats.IntValue(StatKey.MP_COST_PCT)));
        }
        if (e.Map != _mapSession.Id) return;
        var zone = _effects.Zones.FirstOrDefault(z => z.Uid == e.Zone);
        if (zone == null) return;
        zone.Explode(e.Index);
        var art = wz.Art["blast"];
        var (x, y) = zone.PieceAt(e.Index); // the blast art is centred on the middle of the pool, ToxinBlastRisePx above its feet (the video, T-20261201181801; WZ gives no place)
        var fx = _effects.TakeFx(e.Attacker);
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = x; fx.Y = y - WzSkillData.ToxinBlastRisePx; fx.FacingRight = true; // in the air, where the server's damage box is centred
    }

    // A mist a Mist Eruption cast will blow up: its blast art starts on the mist's middle, at the cast. Its frame 0 is a 360 ms blank lead-in (the wind-up);
    // the explosion shows from about 360 ms and is bright a few frames later, while the server damages the mobs at the action's attack frame (420 ms) on the
    // next tick (~520 ms). Only call this outside the tree step (it adds nodes).
    private void ApplyZoneBlast(ZoneBlastEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        var blast = _wzSkills[e.Skill];
        bool cloud = blast.Traits.HasFlag(SkillTraits.Clouds);
        var art = blast.Art[cloud ? "c3" : "blast"]; // a cloud plays its own c3: the yellow cloud for 660 ms, then the burst (the video)
        if (cloud) _effects.Zones.FirstOrDefault(z => z.Uid == e.Zone)?.Blow(e.Index); // the flying cloud stops here: c3 plays it from now on (a client that entered after the cast has no blast events)
        var fx = _effects.TakeFx(e.Attacker);
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = e.X;
        fx.Y = e.Y;
        fx.FacingRight = true;
    }

    // Poison Chain's poison on a mob: its layers (the mark over the head says x<layers>, 0 takes it away), and an explosion plays its burst on the mob (child 400021103): the first explosion of a mob (it had 1 layer) plays hit0,
    // the ones after it (and the additional one) hit1 (the video: the first burst is the small blue ring, every later one the bright one with the white star). Blast 3: the poison just spread to the mob: child 400021102's effect plays on it
    // (WZ gives the art no place to play: it is the one art of the spread that is left, 未核实).
    // Another map's mob is not here: nothing to show. Only call this outside the tree step (it adds nodes).
    private void ApplyChainPoison(ChainPoisonEvent e)
    {
        if (!_mobs.TryGetValue(e.Uid, out var m)) return;
        int before = m.ChainLayers;
        m.ChainLayers = e.Layers;
        if (e.Blast == 0) return;
        var children = _wzSkills[WzSkillData.PoisonChain].Children;
        var art = e.Blast == 3 ? children.Single(k => k.SkillId == WzSkillData.PoisonChainMark).Art["effect"] : children.Single(k => k.SkillId == WzSkillData.PoisonChainBlast).Art[before <= 1 ? "hit0" : "hit1"];
        var (burstX, burstY) = m.Aim;
        _effects.Plant(art, burstX, burstY, e.Attacker);
    }

    // A Poison Chain crystal (the art of SecondAtom 38, kept on the skill: crystalStart, crystal, crystalEnd, crystalEnd2): it comes up with its start art and then stands, looping, where the server says; it goes with the end art that
    // fits how: it spread to a mob (state 2) or its time was over (state 0). Another map's crystal is not here. Only call this outside the tree step (it adds nodes).
    private void ApplyChainCrystal(ChainCrystalEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        var wz = _wzSkills[WzSkillData.PoisonChain];
        if (e.State == 1)
        {
            _effects.Plant(wz.Art["crystalStart"], e.X, e.Y, e.Attacker);
            var stand = _effects.TakeFx(e.Attacker);
            var art = wz.Art["crystal"];
            stand.Frames = art.Frames;
            stand.Origins = art.Origins;
            stand.Delays = art.Delays;
            stand.Loop = true;
            stand.WaitMs = wz.Art["crystalStart"].Delays.Sum(); // it stands when its start art is over
            stand.X = e.X;
            stand.Y = e.Y;
            stand.FacingRight = true;
            _effects.StandCrystal(e.Uid, stand);
            return;
        }
        if (!_effects.TakeCrystal(e.Uid, out var gone)) return; // this client never saw it stand (it came into the map after): no end art either
        gone.Owner.Dead = true;
        _effects.Plant(wz.Art[e.State == 2 ? "crystalEnd2" : "crystalEnd"], e.X, e.Y, e.Attacker); // endEff2 is the burst, endEff the fade (looked at, 未核实)
    }

    // The balls and orbs a local world threw at the cast just made (the world's own events later go through ApplyWorldFx).
    private void SpawnLaunches(MobWorld world)
    {
        foreach (var l in world.TakeLaunches()) _effects.SpawnBall(l.Skill, l.FromX, l.FromY, l.ToX, l.ToY, l.DelayMs, actor: l.Attacker);
        foreach (var s in world.TakeOrbSpawns()) _effects.SpawnPerches(s);
        foreach (var o in world.TakeOrbs()) _effects.SpawnOrbs(o);
    }
}
