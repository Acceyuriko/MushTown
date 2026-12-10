using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Poison Nova (40002.img 400021028), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/PoisonNova.cs.
// Rules (the code below is where each one lives):
//   Cast: a ground zone (SkillTraits.Clouds) at the caster's feet that starts at the body action's attack frame (the first tick after it, like Poison Mist) and stays until its last cloud is gone (NovaFlight.ZoneLifeMs).
//   The cast makes no hit itself. The zone is the ring of NovaFlight.Clouds (15) clouds: each flies from the caster's chest to its own end (NovaFlight, a pure function of the zone's age, so the clients
//   draw the same clouds from the one zone event), stands there NovaFlight.LingerMs and is gone (video, T-20261201161934: a cloud lives for its flight and about 0.7 s more, so the clouds are gone one after another,
//   the fast ones first; a gone cloud hits nothing and a blow-up does not take it). The numbers are read at the cast, at the level of the caster's V node (LevelIn).
//   Hit (Strike, on every tick the zone is up): a mob whose body touches the box of a cloud (WZ shootobj bodyWH, 120 x 120, round the cloud's centre) and has not been struck by this cast yet is struck now: WZ
//   attackCount (12) hits of the damage % of the cast, and the DoT of the cast (WZ dot, dotInterval, dotTime: one DoT of this skill per mob, the usual rule) goes on it. "Enemies can only be struck by one
//   poisonous cloud" (WZ String, and shootobj hitLimitEveryMob): a mob is struck once per cast whatever the number of clouds that reach it. No mob cap (WZ has none for the cast).
//   Mist Eruption (SkillTraits.Detonable; MistEruption.cs asks CanDetonate, Bursts and Detonate here): the zone can be blown up WZ w (1) second after it started, not before. Its clouds stop where they are at the cast
//   (Frozen: no more hits from them) and the blast art plays on each cloud's centre. On the judge tick each cloud explodes: the mobs in the box of the child 400021029 (lt(-90,-90) rb(90,90)) round the cloud's
//   centre, nearest first, take the child's damage % (WZ 675+27*x, at the level of this node) attackCount (12) times, with these limits: at most the child's mobCount (12) mobs for each cloud (one explosion is one
//   attack of the child; decided 2026-12-03, with "each cloud explodes on its own"), and a mob takes at most WZ u (3) explosions over all the clouds ("Explosion damage from poisonous clouds can apply up to 3 times
//   for each enemy"). The hits are Poison Nova's (its hit art, its id); the child's own hit art is not used (未核实). The zone goes with the blow-up (a Gone event).
//   Mist Eruption picks the zone by the bounding rectangle of the whole ring (NovaFlight.Bounds, the empty middle included; the user, 2026-12-03: fine).
//   The explosion takes nothing of Mist Eruption's: no final damage by the target's DoT layers and no hyper passive of Mist Eruption (HitPipeline adds the hyper passives by the id of the skill the hit is tagged
//   with, and the explosion is tagged Poison Nova), and no hyper of Poison Nova's own either: only Poison Nova's own damage counts (the user, 2026-12-03).
//   Every cloud explodes on its own (Detonate: one ResolveWz for each cloud, so each explosion rolls its own crit and damage), and the u count is per explosion.
[ServerSkill(WzSkillData.PoisonNova)]
internal sealed class PoisonNovaServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var wz = c.Wz;
        var live = c.World.StartZone(c.Map, c.X, c.Y, true, c.Rng, c.Build, wz, c.Element, c.Pct, c.Attacker, c.Dot, NovaFlight.ZoneLifeMs(wz), wz.AttackDelayMs + MobWorld.TickMs, 0, box: NovaFlight.Bounds(wz));
        live.Own = Strike;
        live.Owner.Add(new NovaClouds { World = c.World });
        return true;
    }

    // The clouds have flown for the zone's age: every mob a cloud's box touches that this cast has not struck yet is struck.
    private static List<MobWorld.Hit> Strike(LiveZone z)
    {
        var c = z.Cast;
        var state = z.Owner.Get<NovaClouds>()!;
        if (state.Frozen != null) return new List<MobWorld.Hit>(); // a Mist Eruption has picked it: the clouds only wait to explode
        var (hw, hh) = NovaFlight.Half(c.Wz);
        var struck = new List<Mob>();
        for (int i = 0; i < NovaFlight.Clouds; i++)
        {
            if (z.Zone.AgeMs >= NovaFlight.LifeMs(c.Wz, i, c.CasterX, c.CasterY)) continue; // this cloud is gone
            var (cx, cy) = NovaFlight.Center(c.Wz, i, c.CasterX, c.CasterY, z.Zone.AgeMs);
            foreach (var m in state.World.Lives)
                if (m.Map == c.Map && !state.Struck.Contains(m.Uid) && m.X >= cx - hw && m.X <= cx + hw && m.Y >= cy - hh && m.Y - m.BodyH <= cy + hh)
                {
                    state.Struck.Add(m.Uid);
                    struck.Add(m);
                }
        }
        if (struck.Count == 0) return new List<MobWorld.Hit>();
        return state.World.ResolveWz(struck, c.Map, c.Rng, c.Build, c.Wz, c.Element, (int)c.Wz.Value("attackCount", c.Build), c.Pct, c.Attacker, c.Dot, c.CasterX, c.CasterY);
    }

    public override bool CanDetonate(LiveZone z) =>
        z.Zone.AgeMs >= (int)(z.Cast.Wz.Value("w", z.Cast.Build) * 1000) && z.Owner.Get<NovaClouds>()!.Frozen == null;

    // The clouds stop here: their centres now are where the blasts play and where the explosions are.
    public override List<(int Index, float X, float Y)>? Bursts(LiveZone z)
    {
        var c = z.Cast;
        var state = z.Owner.Get<NovaClouds>()!;
        state.Frozen = Enumerable.Range(0, NovaFlight.Clouds).Where(i => z.Zone.AgeMs < NovaFlight.LifeMs(c.Wz, i, c.CasterX, c.CasterY)) // the clouds that are still there
            .Select(i => { var (x, y) = NovaFlight.Center(c.Wz, i, c.CasterX, c.CasterY, z.Zone.AgeMs); return (i, x, y); }).ToList();
        return state.Frozen;
    }

    public override int BlastSkill(int eruption) => WzSkillData.PoisonNova; // the burst of the cloud is Poison Nova's own art (c3)

    public override List<MobWorld.Hit>? Detonate(LiveZone z, CastContext c)
    {
        var nova = z.Cast.Wz;
        var child = nova.Children.Single(k => k.SkillId == WzSkillData.PoisonNovaBurst);
        int level = nova.LevelIn(c.Build); // the child has no level of its own: it reads the node's (WzSkillData.LevelIn)
        int pct = (int)child.Value("damage", level), segments = (int)child.Value("attackCount", level), mobCap = SkillBoost.TargetCount(c.Build, nova.SkillId, (int)child.Value("mobCount", level)), each = (int)nova.Value("u", level);
        var taken = new Dictionary<Mob, int>(); // the explosions each mob has taken, over all the clouds
        var hits = new List<MobWorld.Hit>();
        foreach (var (_, cx, cy) in z.Owner.Get<NovaClouds>()!.Frozen!)
        {
            var inBox = c.World.Lives.Where(m => m.Map == c.Map && child.InBodyRect(m.X - cx, m.Y - cy, m.BodyH, true))
                .OrderBy(m => (m.X - cx) * (m.X - cx) + (m.Y - cy) * (m.Y - cy)).ToList();
            var targets = new List<Mob>(); // this cloud's mobs: at most mobCap
            foreach (var m in inBox)
            {
                int n = taken.GetValueOrDefault(m);
                if (n >= each || targets.Count >= mobCap) continue;
                taken[m] = n + 1;
                targets.Add(m);
            }
            if (targets.Count > 0) hits.AddRange(c.World.ResolveWz(targets, c.Map, c.Rng, c.Build, nova, c.Element, segments, pct, c.Attacker, null, c.X, c.Y));
        }
        return hits;
    }
}

// The state of one Poison Nova zone, a component of the zone's object: the mobs this cast has struck (a mob is struck once), the numbers and places of the clouds once a Mist Eruption has picked the zone (null before), and
// the world the clouds judge in (the behavior holds no state of its own).
internal sealed class NovaClouds : Component
{
    public MobWorld World = null!;
    public HashSet<int> Struck = new();
    public List<(int Index, float X, float Y)>? Frozen;
}
