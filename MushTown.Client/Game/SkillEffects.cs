using System.Diagnostics.CodeAnalysis;
using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// The live effect nodes of the skills and their freelists: casts, hit sparks, landing specials, balls and orbs, ground zones, summons, Flame Haze's bursts, Rope Lift's hooks and Poison Chain's crystals.
// The pools are private: the outside reads the lists (read-only) and spawns and drops through the methods here. Every node is a child of the game's world root, added at its end, so the tree step ticks it in spawn order.
// The game calls it at the same points as before (spawns from the handlers of the events, DropAll when the map goes, CollectDead in SweepAndLand); it does not tick by itself.
// Not here: the damage numbers (GameDamageNumbers), the event handlers that mix in game state, the aura of a toggle (it is the Fighter's state, not a pool).
internal sealed partial class SkillEffects : Component
{
    private readonly GameObject _world;
    private readonly Dictionary<int, WzSkillData> _wzSkills;
    private readonly Dictionary<int, MobArt> _mobs;
    private readonly TextureCache _textures;
    private readonly Random _rng;

    private readonly List<SkillFx> _fx = new(); // skill effects in flight: casts, hit sparks, landing specials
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

    internal SkillEffects(GameObject world, Dictionary<int, WzSkillData> wzSkills, Dictionary<int, MobArt> mobs, TextureCache textures, Random rng)
    {
        _world = world;
        _wzSkills = wzSkills;
        _mobs = mobs;
        _textures = textures;
        _rng = rng;
    }

    internal IReadOnlyList<SkillFx> Fx => _fx;
    internal IReadOnlyList<SkillFx> Balls => _balls;
    internal IReadOnlyList<GroundZoneFx> Zones => _zones;
    internal IReadOnlyList<SummonFx> Summons => _summonFx;
    internal IReadOnlyList<FlameHazeFx> Haze => _haze;
    internal IReadOnlyList<RopeFx> Ropes => _ropes;
    internal IReadOnlyDictionary<int, SkillFx> Perched => _perched;
    // What a skill view reads: the same tables and dice the game itself uses.
    internal IReadOnlyDictionary<int, WzSkillData> WzSkills => _wzSkills;
    internal IReadOnlyDictionary<int, MobArt> Mobs => _mobs;
    internal TextureCache Textures => _textures;
    internal Random Rng => _rng;
    // The opacity (0..1) a skill effect is drawn with, by the actor it is of (SkillFx.Actor): the settings window has one for my own effects and one for the others'. Solid until the game says otherwise.
    internal Func<int, float> Opacity = _ => 1f;

    // Plays the frames of one WZ art (hit, ball, special) with the origins and delays the WZ gives it.
    internal static List<string> ArtFrames(WzSkillData wz, string art) =>
        art switch { "ball" => wz.BallFrames, "special" => wz.SpecialFrames, "pre" or "start" => wz.Art[art].Frames, _ => wz.HitFrames };

    internal static void UseArt(SkillFx fx, WzSkillData wz, string art)
    {
        fx.Frames = ArtFrames(wz, art);
        fx.Origins = wz.Art[art].Origins;
        fx.Delays = wz.Art[art].Delays;
    }

    // Same contract as the numbers' pool: the node enters the tree and the list here.
    internal SkillFx TakeFx(int actor = SkillFx.LocalActor)
    {
        var f = _fxPool.TryPop(out var p) ? p : new GameObject().Add(new SkillFx());
        f.Reset();
        f.Actor = actor;
        _world.AddChild(f.Owner);
        _fx.Add(f);
        return f;
    }

    // One art plays once, centred on a place.
    internal void Plant(WzArt art, float x, float y, int actor = SkillFx.LocalActor)
    {
        var fx = TakeFx(actor);
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = x;
        fx.Y = y;
        fx.FacingRight = true;
    }

    // The end of a slow fall (WZ 2001012 special: three lists that play together) where the actor is, once. Its art is the
    // float child of Mana Wave (the start check proves it is there). Only call this outside the tree step (it adds nodes).
    internal void PlantFloatEnd(float x, float y, bool facingRight, int actor = SkillFx.LocalActor)
    {
        var floatSkill = _wzSkills[WzSkillData.ManaWave].Children.Single(c => c.SkillId == WzSkillData.ManaWaveFloat);
        foreach (var art in floatSkill.FloatArt("special"))
        {
            var fx = TakeFx(actor);
            fx.Frames = art.Frames;
            fx.Origins = art.Origins;
            fx.Delays = art.Delays;
            fx.X = x; fx.Y = y; fx.FacingRight = facingRight;
        }
    }

    internal void SpawnOnce(WzSkillData wz, string art, float x, float y, int waitMs, int actor = SkillFx.LocalActor)
    {
        var fx = TakeFx(actor);
        UseArt(fx, wz, art);
        fx.X = x; fx.Y = y; fx.FacingRight = false; fx.WaitMs = waitMs;
    }

    // A ball node with its art, in the world and in the list of balls.
    internal SkillFx TakeBall(int skill, int actor = SkillFx.LocalActor)
    {
        if (!_ballPool.TryPop(out var fx))
        {
            var o = new GameObject();
            var flight = o.Add(new Projectile());
            fx = o.Add(new SkillFx());
            fx.Flight = flight;
        }
        fx.Reset();
        fx.Actor = actor;
        _world.AddChild(fx.Owner);
        _balls.Add(fx);
        fx.Skill = skill;
        fx.Loop = true;
        UseArt(fx, _wzSkills[skill], "ball");
        return fx;
    }

    // A ball in the air: one node with a Projectile (the attack-frame delay and flight) and a SkillFx (the looping art
    // that follows it). Our own cast, a peer's cast and the shots all come through here (the local world or the Ball message).
    internal SkillFx SpawnBall(int skill, float fromX, float fromY, float toX, float toY, int delayMs, (float X, float Y)[]? path = null, int seed = 0, SkillFx? parked = null, int actor = SkillFx.LocalActor)
    {
        var fx = parked ?? TakeBall(skill, actor); // an orb that waited keeps the actor it came up with
        fx.FacingRight = toX >= fromX;
        fx.Flight!.Launch(fromX, fromY, toX, toY, delayMs, _wzSkills[skill].Curve, path, seed);
        var wz = _wzSkills[skill];
        if (!wz.Art.ContainsKey("pre")) return fx;
        // A skill whose orb comes up and goes with a flash (DoT Punisher): the ring plays where the orb comes up, in the last startDelay ms of the wait (an orb sent on at once has no ring; a parked orb had its ring when it came
        // up), the flash where it sets off. Neither is flipped: the flame streak of the flash lies flat whatever way the orb goes.
        int rise = wz.Motion.StartDelayMs;
        if (parked == null && delayMs >= rise) SpawnOnce(wz, "pre", fromX, fromY, delayMs - rise, fx.Actor);
        SpawnOnce(wz, "start", fromX, fromY, delayMs, fx.Actor);
        return fx;
    }

    // The orbs of one OrbSpawnEvent: each stands where it came up (a skill with a ring plays the ring there first), shows when it may leave, and is gone when its life runs out unless an OrbEvent sets it going.
    internal void SpawnPerches(OrbSpawnEvent e)
    {
        var wz = _wzSkills[e.Skill];
        foreach (var id in _perched.Where(p => p.Value.Owner.Dead || !p.Value.Flight!.Parked).Select(p => p.Key).ToList()) _perched.Remove(id); // the orbs whose life ran out (or that went) are not waited for any more
        foreach (var o in e.Orbs)
        {
            var fx = TakeBall(e.Skill, e.Attacker);
            fx.Flight!.Perch(o.X, o.Y, o.ReadyMs, o.LifeMs, wz.Curve, o.Id);
            _perched[o.Id] = fx;
            if (wz.Art.ContainsKey("pre") && o.ReadyMs >= wz.Motion.StartDelayMs) SpawnOnce(wz, "pre", o.X, o.Y, o.ReadyMs - wz.Motion.StartDelayMs, e.Attacker);
        }
    }

    // The orbs of one OrbEvent: each flies the AtomFlight path of its seed, the same one the server counted the landing time of; a skill with a curve (Megiddo Flame) flies the Bezier curve of its seed, and the end of it
    // follows the mob the orb was sent for (it keeps the offset the event aimed at, the body centre over the mob's feet; a mob that is gone leaves the end where it was).
    internal void SpawnOrbs(OrbEvent e)
    {
        var wz = _wzSkills[e.Skill];
        foreach (var o in e.Orbs)
        {
            SkillFx? parked = o.Id != 0 && _perched.Remove(o.Id, out var p) && p.Flight!.Parked && p.Flight.PerchId == o.Id ? p : null; // the orb that waited for this one (gone by now: a new one)
            if (wz.Curve == null)
            {
                SpawnBall(e.Skill, o.FromX, o.FromY, o.ToX, o.ToY, o.DelayMs, AtomFlight.Path(wz.Motion, o.FromX, o.FromY, o.ToX, o.ToY, o.Seed), 0, parked, e.Attacker);
                continue;
            }
            var fx = SpawnBall(e.Skill, o.FromX, o.FromY, o.ToX, o.ToY, o.DelayMs, null, o.Seed, parked, e.Attacker);
            if (!_mobs.TryGetValue(o.TargetUid, out var aimed)) continue; // not on this client (yet): the ball goes to the place it was aimed at
            float dx = o.ToX - aimed.X, dy = o.ToY - aimed.Y;
            fx.Flight!.Chase = () => _mobs.TryGetValue(o.TargetUid, out var mob) ? (mob.X + dx, mob.Y + dy) : null;
        }
    }

    // One zone event of this map: a new zone (or the rest of one that runs, listed on entry) gets its look (the one with the same id is replaced); a gone one takes the look away.
    // Only call this outside the tree step (it adds nodes).
    internal void StartZone(ZoneEvent e)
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

    // A new summon gets its look. A summon this client already shows keeps its look (the same summon told twice: when its owner changed map, the broadcast and the entry list both carry it).
    // Only call this outside the tree step (it adds nodes).
    internal void StartSummon(SummonEvent e)
    {
        if (_summonFx.Any(s => s.Uid == e.Uid)) return;
        var s = _summonPool.TryPop(out var p) ? p : new GameObject().Add(new SummonFx());
        s.Start(e, _wzSkills[e.Skill]);
        _world.AddChild(s.Owner);
        _summonFx.Add(s);
    }

    internal void RemoveSummon(SummonFx fx)
    {
        _world.RemoveChild(fx.Owner);
        _summonPool.Push(fx);
        _summonFx.Remove(fx);
    }

    // One hook and chain enters the tree and the list (the cast of ours, or of a peer).
    internal RopeFx TakeRope(float x, float startY, float targetY, int actor = SkillFx.LocalActor)
    {
        var r = _ropePool.TryPop(out var p) ? p : new GameObject().Add(new RopeFx());
        r.Start(x, startY, targetY);
        r.Actor = actor;
        _world.AddChild(r.Owner);
        _ropes.Add(r);
        return r;
    }

    // The fire bursts of Flame Haze on a mob: its body is halfW wide on each side of the middle and bodyH high. The haze rolls its places with the game's dice.
    internal void StartHaze(WzSkillData wz, float centerX, float feetY, float halfW, int bodyH, int actor = SkillFx.LocalActor)
    {
        var haze = _hazePool.TryPop(out var p) ? p : new GameObject().Add(new FlameHazeFx());
        haze.Start(wz, centerX, feetY, halfW, bodyH, _rng);
        haze.Actor = actor;
        _world.AddChild(haze.Owner);
        _haze.Add(haze);
    }

    // Poison Chain's crystal that stands (its node is in Fx): the next state of the same number takes it away.
    internal void StandCrystal(int uid, SkillFx stand) => _crystals[uid] = stand;

    internal bool TakeCrystal(int uid, [MaybeNullWhen(false)] out SkillFx stand) => _crystals.Remove(uid, out stand);

    // Every pool, when the map goes. The order is the order the game had: the balls before the orbs that point at them, the crystals (they point at nodes of the effects) last.
    // Rope Lift's own cast must be cancelled before this (its clock is a node of the ropes): the game does that first.
    internal void DropAll()
    {
        PoolSweep.DropAll(_fx, _world, _fxPool);
        PoolSweep.DropAll(_balls, _world, _ballPool);
        _perched.Clear();
        PoolSweep.DropAll(_zones, _world, _zonePool);
        PoolSweep.DropAll(_summonFx, _world, _summonPool);
        PoolSweep.DropAll(_haze, _world, _hazePool);
        PoolSweep.DropAll(_ropes, _world, _ropePool);
        _crystals.Clear(); // their nodes went with _fx
    }

    // The landing special of every ball that arrived this step: one explosion at the end point (also when nothing was
    // there). The damage numbers come from the judge in the same step or later, never before. It must run before the
    // sweep takes the arrived ball away (the game calls it at the start of SweepAndLand). Only call this outside the tree step (it adds nodes).
    internal void SpawnImpacts()
    {
        foreach (var b in _balls)
        {
            if (!b.Flight!.Arrived) continue;
            if (ClientSkills.Default.For(b.Skill).Landed(this, b.Flight.ToX, b.Flight.ToY, b.Actor)) continue; // the skill shows its own landing (Flame Haze's bursts)
            var spark = TakeFx(b.Actor);
            UseArt(spark, _wzSkills[b.Skill], "special");
            spark.X = b.Flight.ToX; spark.Y = b.Flight.ToY; spark.FacingRight = true;
        }
    }

    // The dead nodes of every pool, after the tree step. The damage numbers are swept by the game before this.
    internal void CollectDead()
    {
        PoolSweep.CollectDead(_fx, _world, _fxPool);
        PoolSweep.CollectDead(_balls, _world, _ballPool);
        PoolSweep.CollectDead(_zones, _world, _zonePool);
        PoolSweep.CollectDead(_summonFx, _world, _summonPool);
        PoolSweep.CollectDead(_haze, _world, _hazePool);
        PoolSweep.CollectDead(_ropes, _world, _ropePool);
    }
}
