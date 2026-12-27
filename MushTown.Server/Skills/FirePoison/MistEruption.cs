using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Mist Eruption (212.img 2121003), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/MistEruption.cs.
// Rules (the code below is where each one lives):
//   Cast (OnCast): it explodes the caster's own Poison Mists (the rule of its WZ text: you cannot detonate another player's mists). The cast picks the nearby mists once (Pick) and tells the clients
//   which mists blow up and their middles then (Mark): the explosion's blank lead-in plays as the wind-up. The judge tick uses the same set (CastContext.Picked, CastWait.Picked).
//   Judge (OnJudge): every mob in each picked mist's own box takes the skill's damage: attackCount segments, at most mobCount nearest, through MobWorld.ResolveWz (so DEF ignored and the status rules
//   are the same as every other WZ skill; Mist Eruption has no DoT of its own). A started mist anywhere in the cast box blows up at once; there is no age check (WZ s2's meaning is not confirmed, and the
//   leader's call on 2026-11-21 is not to use it; the old wiki reads it as "2 sec after the mists are made", 未核实). No mist: no hits, and the cast itself still ends（领导 2026-11-21 已确认：能放、扣 MP 和冷却、不打怪）.
//   A picked mist that is gone by now is skipped, but the client already played its blast from the cast's ZoneBlast (no damage): known and acceptable, the price of scheme B (the blast starts at the cast,
//   the judge runs on the next tick).
//   A zone that is not a plain mist (SkillTraits.Detonable, Poison Nova's clouds too): Pick takes every Detonable zone of the caster and asks its skill's SkillBehavior.CanDetonate (a cloud ring is blown up only 1 s after it
//   set off), Mark asks Bursts for the places of the blasts and their numbers in the zone (default: the one burst 0 at the middle of the box; the clouds: one for each cloud that is still there, frozen at the cast, numbered like the cloud) and BlastSkill for the skill whose art the blast plays (default: this one; the clouds: their own c3), OnJudge asks Detonate for the hits (default: the rule above). Plain Poison Mist
//   takes the defaults, so its behaviour is unchanged. No skill id is named here.
//   Final damage: the target's DoT layers feed DoTLayerFinalPct through ResolveWz's FinalPctOf (per mob, each mob's own layers). WZ String h writes "explosions", but the numbers (+20/45/80/125% for 2..5)
//   are the DoT-layer table (查证 2026-11-21), so they are read as DoT layers; the wording difference is 未核实 in WZ. The old "by explosion count" and the z/w linear bonus do not exist and are not done
//   (ticket T-20261121204521). The target's DoT layers are the different DoT skills this attacker actually has on the mob; the detonated mist's own Poison Mist DoT is already on the mobs in its box from
//   its own ticks, so it counts as one layer without being forced in.
//   Cooldown: WZ String of Mist Eruption: "If the mist explodes successfully, the cooldown of Flame Haze will reset." The wiki does not say what successful is: the leader's call (2026-11-29, 未核实) is at
//   least one mist blown up AND at least one mob hit; a blast of empty mists resets nothing. The owner is told (Net.CooldownReset).
//   Hyper passives: damR and ignoreMobpdpR are added in HitPipeline (ResolveWz tags the hits with the skill). The boost node (BoostSkill, MushTown.Shared/Skill/BoostSkill.cs) adds its targetPlus_5th to mobCount here, and its final damage, DEF ignored and crit rate in HitPipeline.
//   Modifies Poison Mist: the passive of this skill raises Poison Mist's DoT percent when the caster learned it (the passive MistEruption.PoisonMistDot, WZ x = 300 at max level: the WZ table of Poison Mist itself still says
//   240); MobWorld.MakeDot asks it (Modifies, DotPct), so Poison Mist's cast and Flame Haze's mist both take it.
[ServerSkill(WzSkillData.MistEruption)]
internal sealed class MistEruptionServer : SkillBehavior
{
    public override int Modifies => WzSkillData.PoisonMist;

    public override int DotPct(Build build, int pct)
    {
        int learned = build.Passive(MistEruption.PoisonMistDot);
        return learned > 0 ? learned : pct;
    }

    public override bool OnCast(CastContext c)
    {
        c.Picked = Pick(c.World, c.Map, c.Wz, c.X, c.Y, c.FacingRight, c.Attacker);
        Mark(c.World, c.Wz.SkillId, c.Picked);
        return false; // the generic cast goes on: it waits for the attack frame and judges there
    }

    public override List<MobWorld.Hit>? OnJudge(CastContext c)
    {
        var w = c.World;
        var wz = c.Wz;
        int mobCount = SkillBoost.TargetCount(c.Build, wz.SkillId, (int)wz.Value("mobCount", wz.MaxLevel)); // a boost node and the Inner Ability add mobs
        int attackCount = (int)wz.Value("attackCount", wz.MaxLevel);
        int activations = Math.Max(1, (int)wz.Value("q", wz.MaxLevel)); // WZ q=2: each mist explodes twice (2 x 10 = 20 hits)
        int segments = attackCount * activations;
        Func<Mob, double> dotLayerBonus = m => DoTLayerFinalPct(m.Statuses.DotCount(c.Attacker));
        var hits = new List<MobWorld.Hit>();
        foreach (var live in c.Picked!)
        {
            var z = live.Zone;
            if (z.Over || live.Owner.Dead) continue; // ran out or another cast blew it up between the cast and this tick
            var own = ServerSkills.Default.Find(live.Cast.Wz.SkillId)?.Detonate(live, c); // a zone that blows up its own way (Poison Nova's clouds)
            if (own != null) hits.AddRange(own);
            else
            {
                var targets = new List<(float dist2, Mob m)>();
                foreach (var m in w.Lives)
                {
                    if (m.Map != c.Map || !z.Contains(m)) continue;
                    float dx = m.X - z.OriginX, dy = m.Y - z.OriginY;
                    targets.Add((dx * dx + dy * dy, m));
                }
                targets.Sort((a, b) => a.dist2.CompareTo(b.dist2));
                hits.AddRange(w.ResolveWz(targets.Take(mobCount).Select(t => t.m).ToList(), c.Map, c.Rng, c.Build, wz, c.Element, segments, c.Pct, c.Attacker, null, c.X, c.Y, dotLayerBonus));
            }
            w.Events.Raise(new ZoneEvent(z.Uid, live.Cast.Wz.SkillId, z.Map, z.FullLeft, z.FullRight, z.OriginY, 0, 0, true));
            w.Tree.Zones.Remove(live);
        }
        if (hits.Count > 0) w.Events.Raise(new CooldownResetEvent(WzSkillData.FlameHaze, c.Attacker));
        return hits;
    }

    // The caster's own started Poison Mists whose box touches the cast box (Mist Eruption's lt..rb round the feet ox, oy), nearest the cast first, at most WZ y of them.
    private static List<LiveZone> Pick(MobWorld w, int map, WzSkillData wz, float ox, float oy, bool facingRight, int attacker)
    {
        var lt = wz.Vectors["lt"];
        var rb = wz.Vectors["rb"];
        float left = facingRight ? ox - rb[0] : ox + lt[0], right = facingRight ? ox - lt[0] : ox + rb[0];
        float top = oy + lt[1], bottom = oy + rb[1];
        var picked = new List<LiveZone>();
        foreach (var live in w.Tree.Zones.Live<LiveZone>())
        {
            var z = live.Zone;
            if (z.Map != map || z.Attacker != attacker || !live.Cast.Wz.Traits.HasFlag(SkillTraits.Detonable)
                || z.WaitMs > 0 || z.Over || ServerSkills.Default.Find(live.Cast.Wz.SkillId)?.CanDetonate(live) == false) continue;
            if (z.Right < left || z.Left > right || z.Bottom < top || z.Top > bottom) continue; // the mist box touches the cast box
            picked.Add(live);
        }
        picked.Sort((a, b) =>
        {
            float ax = a.Zone.OriginX - ox, ay = a.Zone.OriginY - oy;
            float bx = b.Zone.OriginX - ox, by = b.Zone.OriginY - oy;
            return (ax * ax + ay * ay).CompareTo(bx * bx + by * by);
        });
        int maxMists = (int)wz.Value("y", wz.MaxLevel);
        if (picked.Count > maxMists) picked.RemoveRange(maxMists, picked.Count - maxMists);
        return picked;
    }

    // Tells clients which mists this cast will blow up and the middle of each, at the cast: the blast art starts now, its frame 0 is a 360 ms blank lead-in (the wind-up), the explosion shows from about
    // 360 ms and is bright a few frames later, and the judge tick damages the mobs at the action's attack frame (420 ms) on the next tick (~520 ms). The middle is the mist's own box centre, like GroundZoneFx.
    private static void Mark(MobWorld w, int skill, List<LiveZone> picked)
    {
        foreach (var live in picked)
        {
            var z = live.Zone;
            var behavior = ServerSkills.Default.Find(live.Cast.Wz.SkillId);
            var bursts = behavior?.Bursts(live); // a zone with more than one place to blow up at (Poison Nova's clouds)
            if (bursts == null)
            {
                var lt = live.Cast.Wz.Vectors["lt"];
                var rb = live.Cast.Wz.Vectors["rb"];
                bursts = new() { (0, z.FullLeft + (z.FullRight - z.FullLeft) / 2, z.OriginY + lt[1] + (rb[1] - lt[1]) / 2) };
            }
            int art = behavior?.BlastSkill(skill) ?? skill;
            foreach (var (index, cx, cy) in bursts) w.Events.Raise(new ZoneBlastEvent(art, z.Map, cx, cy, z.Uid, index, live.Cast.Attacker));
        }
    }

    // The final-damage bonus by the target's DoT layers (WZ String h: +20% for 2, +45% for 3, +80% for 4, +125% for 5, capped at 5 layers).
    private static double DoTLayerFinalPct(int layers) => layers switch
    {
        2 => 20,
        3 => 45,
        4 => 80,
        >= 5 => 125,
        _ => 0,
    };
}
