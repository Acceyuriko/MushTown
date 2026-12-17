using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// The world objects of the skills: the pools of the effect nodes, the events of the world that put them in (the handlers of the router) and the nodes themselves (balls, zones, summons).
public partial class MushTownGame
{
    // The live effect nodes and their freelists (spawn pops, removal pushes, live order untouched). They stay with the game and not with a
    // component: the spawn code is the skills' (ClientSkills views take the game), the node trees hang under _world, and the frame order
    // (SpawnImpacts runs in SweepAndLand, before the sweep and the net State; SpawnFloatEnds runs after the peer states) is the game's.
    private readonly List<FloatingNumber> _numbers = new();
    private readonly List<SkillFx> _fx = new(); // skill effects in flight: casts, hit sparks, landing specials
    private readonly Stack<FloatingNumber> _numberPool = new(); // freelists: spawn pops, removal pushes, live order untouched
    private readonly Stack<SkillFx> _fxPool = new();
    private readonly Dictionary<int, SkillFx> _crystals = new(); // Poison Chain's crystals that stand, by the server's number: the looping art of each
    private readonly List<SkillFx> _balls = new(); // balls in the air (Energy Bolt): each node holds a Projectile and a SkillFx
    private readonly Stack<SkillFx> _ballPool = new();
    private readonly Dictionary<int, SkillFx> _perched = new(); // the orbs that stand and wait for a mob (OrbSpawnEvent), by the id the server gave them; an OrbEvent with the id sets one going
    private readonly List<GroundZoneFx> _zones = new(); // ground zones on this map (Poison Mist): the looks the server's zones have here
    private readonly Stack<GroundZoneFx> _zonePool = new();
    private readonly List<SummonFx> _summonFx = new(); // summons on this map (Creeping Toxin's totem): the looks the server's summons have here
    private readonly Stack<SummonFx> _summonPool = new();
    private readonly List<FlameHazeFx> _haze = new(); // Flame Haze's special: the fire bursts on each mob a ball hit here
    private readonly Stack<FlameHazeFx> _hazePool = new();
    private readonly List<RopeFx> _ropes = new(); // the hook and chain of each Rope Lift cast on this map (ours and the peers')
    private readonly Stack<RopeFx> _ropePool = new();

    // Same contract as TakeNumber: the node enters the tree and the list here.
    private SkillFx TakeFx()
    {
        var f = _fxPool.TryPop(out var p) ? p : new GameObject().Add(new SkillFx());
        f.Reset();
        _world.AddChild(f.Owner);
        _fx.Add(f);
        return f;
    }

    private void DropFx()
    {
        CancelRopeLift(); // our cast's clock is a node of _ropes: dropping it freezes the cast (an exit to the chars, a lost link, the cash shop)
        PoolSweep.DropAll(_fx, _world, _fxPool);
        PoolSweep.DropAll(_balls, _world, _ballPool);
        _perched.Clear();
        PoolSweep.DropAll(_zones, _world, _zonePool);
        PoolSweep.DropAll(_summonFx, _world, _summonPool);
        PoolSweep.DropAll(_haze, _world, _hazePool);
        PoolSweep.DropAll(_ropes, _world, _ropePool);
        _crystals.Clear(); // their nodes went with _fx
    }

    // One summon event of this map: a new summon (or the rest of one that runs, listed on entry, or one that followed its owner here) gets its look; a gone one takes the look away.
    // A summon this client already shows keeps its look (the same summon told twice: when its owner changed map, the broadcast and the entry list both carry it).
    // Only call this outside the tree step (it adds nodes).
    private void ApplySummon(SummonEvent e)
    {
        if (!e.Gone) _combat.HiddenSummons.Show(e.Uid); // the summon is up again (the revive, or a map change): its look comes back and the icon is the look's again
        for (int i = _summonFx.Count - 1; i >= 0; i--)
        {
            if (_summonFx[i].Uid != e.Uid) continue;
            if (!e.Gone) return;
            var fx = _summonFx[i];
            if (_combat.Death.Dead && fx.Attacker == MyId && _wzSkills[e.Skill].Follows) _combat.HiddenSummons.Hide(fx.Uid, fx.Skill, fx.LifeMs, fx.TotalMs); // hidden by the death: the buff bar keeps it
            _world.RemoveChild(_summonFx[i].Owner);
            _summonPool.Push(_summonFx[i]);
            _summonFx.RemoveAt(i);
        }
        if (e.Gone) return;
        var s = _summonPool.TryPop(out var p) ? p : new GameObject().Add(new SummonFx());
        s.Start(e, _wzSkills[e.Skill]);
        _world.AddChild(s.Owner);
        _summonFx.Add(s);
    }

    // Where Ifrit is and what it does now: its look eases to the place, turns and plays the attack. An act of a summon this client does not show (another map) is dropped.
    private void ApplySummonAct(SummonActEvent e) => _summonFx.Find(s => s.Uid == e.Uid)?.Act(e);

    // The zones, the summons, the pool blasts and the mist blasts a world has started or taken away since the last call (a pool and its totem come from one cast), the meteors of
    // Meteor Shower's passive that started to fall, and the cooldowns a cast ended early (the local world has one player, id 0: they are all ours).
    private void ApplyWorldFx(MobWorld world) => _events.Route(world.TakeEvents(LocalFxEvents));

    // The handlers of the events of the world (the server's, and a local world's: the same code runs for both), and the order each place applies them in (the order its loops had when each type had its own).
    // The events spawn objects, so the order of the types is the draw order of what they spawn.
    private readonly EventRouter _events = new();

    private static readonly Type[] NetEvents =
    {
        typeof(MarkEvent), typeof(MobDotEvent), typeof(DrainEvent), typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ZoneEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(ZoneBlastEvent),
        typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(CooldownCutEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent),
    };

    private static readonly Type[] LocalFxEvents =
    {
        typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(CooldownCutEvent), typeof(ZoneEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(ZoneBlastEvent), typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent), // what the world raises after the cast: the orbs a landed orb made, the orbs that were set going (the cast's own spawns are taken at the cast)
    };

    // What the shop entry throws away (the shop shows nothing of the map).
    private static readonly Type[] ShopDiscardedEvents =
    {
        typeof(MarkEvent), typeof(MobDotEvent), typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ZoneEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(MeteorDropEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent),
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
            SyncBound(mob, skills); // a bind locks the mob's pose and draws its aura
        });
        _events.On<DrainEvent>(dr => _drainLayers = dr.Stacks); // my Elemental Drain layers near me (only ever sent to me)
        _events.On<BallEvent>(b =>
        {
            if (b.Map == _mapSession.Id) SpawnBall(b.Skill, b.FromX, b.FromY, b.ToX, b.ToY, b.DelayMs); // another map's ball: not shown here
        });
        _events.On<OrbSpawnEvent>(o =>
        {
            if (o.Map == _mapSession.Id) SpawnPerches(o); // another map's orbs: not shown here
        });
        _events.On<OrbEvent>(o =>
        {
            if (o.Map == _mapSession.Id) SpawnOrbs(o); // another map's orbs: not shown here
        });
        _events.On<ZoneEvent>(z =>
        {
            if (z.Map == _mapSession.Id) ApplyZone(z); // another map's zone: not shown here
        });
        _events.On<SummonEvent>(s =>
        {
            if (s.Map == _mapSession.Id) ApplySummon(s); // another map's summon: not shown here
        });
        _events.On<SummonActEvent>(ApplySummonAct);
        _events.On<PoolBlastEvent>(ApplyPoolBlast);
        _events.On<ZoneBlastEvent>(ApplyZoneBlast);
        _events.On<MeteorDropEvent>(ApplyMeteorDrop);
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
        var zone = _zones.Find(z => z.Uid == e.Zone);
        if (zone == null) return;
        zone.Explode(e.Index);
        var art = wz.Art["blast"];
        var (x, y) = zone.PieceAt(e.Index); // the blast art is centred on the middle of the pool, ToxinBlastRisePx above its feet (the video, T-20261201181801; WZ gives no place)
        var fx = TakeFx();
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = x; fx.Y = y - WzSkillData.ToxinBlastRisePx; fx.FacingRight = true; // in the air, where the server's damage box is centred
    }

    // One summon: the frame of its list that plays, on its WZ origin at the feet (mirrored when it faces right).
    private void DrawSummon(SummonFx s)
    {
        if (!s.Started) return;
        DrawFxFrame(s.Now.Frames[s.Frame], s.Now.Origins[s.Frame], MathF.Round(s.X), MathF.Round(s.Y), s.FacingRight);
    }

    // One zone event of this map: a new zone (or the rest of one that runs, listed on entry) gets its look; a gone one takes the look away.
    // Only call this outside the tree step (it adds nodes).
    private void ApplyZone(ZoneEvent e)
    {
        for (int i = _zones.Count - 1; i >= 0; i--)
        {
            if (_zones[i].Uid != e.Uid) continue;
            _world.RemoveChild(_zones[i].Owner);
            _zonePool.Push(_zones[i]);
            _zones.RemoveAt(i);
        }
        if (e.Gone) return;
        var z = _zonePool.TryPop(out var p) ? p : new GameObject().Add(new GroundZoneFx());
        z.Start(e, _wzSkills[e.Skill]);
        _world.AddChild(z.Owner);
        _zones.Add(z);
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
        if (cloud) _zones.Find(z => z.Uid == e.Zone)?.Blow(e.Index); // the flying cloud stops here: c3 plays it from now on (a client that entered after the cast has no blast events)
        var fx = TakeFx();
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = e.X;
        fx.Y = e.Y;
        fx.FacingRight = true;
    }

    // One art plays once, centred on a place.
    private void PlantFx(WzArt art, float x, float y)
    {
        var fx = TakeFx();
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = x;
        fx.Y = y;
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
        PlantFx(art, m.X, m.Y - m.Frames[0].OriginY / 2f);
    }

    // A Poison Chain crystal (the art of SecondAtom 38, kept on the skill: crystalStart, crystal, crystalEnd, crystalEnd2): it comes up with its start art and then stands, looping, where the server says; it goes with the end art that
    // fits how: it spread to a mob (state 2) or its time was over (state 0). Another map's crystal is not here. Only call this outside the tree step (it adds nodes).
    private void ApplyChainCrystal(ChainCrystalEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        var wz = _wzSkills[WzSkillData.PoisonChain];
        if (e.State == 1)
        {
            PlantFx(wz.Art["crystalStart"], e.X, e.Y);
            var stand = TakeFx();
            var art = wz.Art["crystal"];
            stand.Frames = art.Frames;
            stand.Origins = art.Origins;
            stand.Delays = art.Delays;
            stand.Loop = true;
            stand.WaitMs = wz.Art["crystalStart"].Delays.Sum(); // it stands when its start art is over
            stand.X = e.X;
            stand.Y = e.Y;
            stand.FacingRight = true;
            _crystals[e.Uid] = stand;
            return;
        }
        if (!_crystals.Remove(e.Uid, out var gone)) return; // this client never saw it stand (it came into the map after): no end art either
        gone.Owner.Dead = true;
        PlantFx(wz.Art[e.State == 2 ? "crystalEnd2" : "crystalEnd"], e.X, e.Y); // endEff2 is the burst, endEff the fade (looked at, 未核实)
    }

    // The tiles of every zone that has started: each element is a looping WZ frame on its WZ origin (see GroundZoneFx).
    private void DrawZones()
    {
        if (_shot.NoFx) return; // --nofx: the body alone (Flame Haze's mist zone is its skill effect too)
        foreach (var z in _zones)
        {
            if (!z.Started) continue;
            for (int i = 0; i < z.Count; i++)
            {
                if (!z.Shown[i]) continue;
                var o = z.Arts[i]!.Origins[z.Frame[i]];
                _spriteBatch.Draw(_textures[z.Arts[i]!.Frames[z.Frame[i]]], new Vector2(MathF.Round(z.X[i] - _camera.X), MathF.Round(z.Y[i] - _camera.Y)), null, Color.White * z.Opacity, 0, new Vector2(o[0], o[1]), 1, SpriteEffects.None, 0);
            }
        }
    }

    // A ball in the air: one node with a Projectile (the attack-frame delay and flight) and a SkillFx (the looping art
    // that follows it). Our own cast, a peer's cast and the shots all come through here (the local world or the Ball message).
    private SkillFx SpawnBall(int skill, float fromX, float fromY, float toX, float toY, int delayMs, (float X, float Y)[]? path = null, int seed = 0, SkillFx? parked = null)
    {
        var fx = parked ?? TakeBall(skill);
        fx.FacingRight = toX >= fromX;
        fx.Flight!.Launch(fromX, fromY, toX, toY, delayMs, _wzSkills[skill].Curve, path, seed);
        var wz = _wzSkills[skill];
        if (!wz.Art.ContainsKey("pre")) return fx;
        // A skill whose orb comes up and goes with a flash (DoT Punisher): the ring plays where the orb comes up, in the last startDelay ms of the wait (an orb sent on at once has no ring; a parked orb had its ring when it came
        // up), the flash where it sets off. Neither is flipped: the flame streak of the flash lies flat whatever way the orb goes.
        int rise = wz.Motion.StartDelayMs;
        if (parked == null && delayMs >= rise) SpawnOnce(wz, "pre", fromX, fromY, delayMs - rise);
        SpawnOnce(wz, "start", fromX, fromY, delayMs);
        return fx;
    }

    // A ball node with its art, in the world and in the list of balls.
    private SkillFx TakeBall(int skill)
    {
        if (!_ballPool.TryPop(out var fx))
        {
            var o = new GameObject();
            var flight = o.Add(new Projectile());
            fx = o.Add(new SkillFx());
            fx.Flight = flight;
        }
        fx.Reset();
        _world.AddChild(fx.Owner);
        _balls.Add(fx);
        fx.Skill = skill;
        fx.Loop = true;
        UseArt(fx, _wzSkills[skill], "ball");
        return fx;
    }

    // The orbs of one OrbSpawnEvent: each stands where it came up (a skill with a ring plays the ring there first), shows when it may leave, and is gone when its life runs out unless an OrbEvent sets it going.
    private void SpawnPerches(OrbSpawnEvent e)
    {
        var wz = _wzSkills[e.Skill];
        foreach (var id in _perched.Where(p => p.Value.Owner.Dead || !p.Value.Flight!.Parked).Select(p => p.Key).ToList()) _perched.Remove(id); // the orbs whose life ran out (or that went) are not waited for any more
        foreach (var o in e.Orbs)
        {
            var fx = TakeBall(e.Skill);
            fx.Flight!.Perch(o.X, o.Y, o.ReadyMs, o.LifeMs, wz.Curve, o.Id);
            _perched[o.Id] = fx;
            if (wz.Art.ContainsKey("pre") && o.ReadyMs >= wz.Motion.StartDelayMs) SpawnOnce(wz, "pre", o.X, o.Y, o.ReadyMs - wz.Motion.StartDelayMs);
        }
    }

    // The orbs of one OrbEvent: each flies the AtomFlight path of its seed, the same one the server counted the landing time of; a skill with a curve (Megiddo Flame) flies the Bezier curve of its seed, and the end of it
    // follows the mob the orb was sent for (it keeps the offset the event aimed at, the body centre over the mob's feet; a mob that is gone leaves the end where it was).
    private void SpawnOrbs(OrbEvent e)
    {
        var wz = _wzSkills[e.Skill];
        foreach (var o in e.Orbs)
        {
            SkillFx? parked = o.Id != 0 && _perched.Remove(o.Id, out var p) && p.Flight!.Parked && p.Flight.PerchId == o.Id ? p : null; // the orb that waited for this one (gone by now: a new one)
            if (wz.Curve == null)
            {
                SpawnBall(e.Skill, o.FromX, o.FromY, o.ToX, o.ToY, o.DelayMs, AtomFlight.Path(wz.Motion, o.FromX, o.FromY, o.ToX, o.ToY, o.Seed), 0, parked);
                continue;
            }
            var fx = SpawnBall(e.Skill, o.FromX, o.FromY, o.ToX, o.ToY, o.DelayMs, null, o.Seed, parked);
            if (!_mobs.TryGetValue(o.TargetUid, out var aimed)) continue; // not on this client (yet): the ball goes to the place it was aimed at
            float dx = o.ToX - aimed.X, dy = o.ToY - aimed.Y;
            fx.Flight!.Chase = () => _mobs.TryGetValue(o.TargetUid, out var mob) ? (mob.X + dx, mob.Y + dy) : null;
        }
    }

    // The balls and orbs a local world threw at the cast just made (the world's own events later go through ApplyWorldFx).
    private void SpawnLaunches(MobWorld world)
    {
        foreach (var l in world.TakeLaunches()) SpawnBall(l.Skill, l.FromX, l.FromY, l.ToX, l.ToY, l.DelayMs);
        foreach (var s in world.TakeOrbSpawns()) SpawnPerches(s);
        foreach (var o in world.TakeOrbs()) SpawnOrbs(o);
    }

    private void SpawnOnce(WzSkillData wz, string art, float x, float y, int waitMs)
    {
        var fx = TakeFx();
        UseArt(fx, wz, art);
        fx.X = x; fx.Y = y; fx.FacingRight = false; fx.WaitMs = waitMs;
    }
}
