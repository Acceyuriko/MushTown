using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Creeping Toxin (211.img 2111013), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/CreepingToxin.cs.
// Rules (the code below is where each one lives):
//   Cast: the totem (a summon, SummonUnit) stands on the floor ToxinFrontPx in front of the caster for `time` seconds (longer by the summon duration %, SummonLife), and its pool (a spreading ground zone with the same wait and life) widens from the totem to
//   both sides in steps (GroundZone.Spread: the first at WzSkillData.ToxinFirstPoolMs, then WZ u px every WZ subTime ms, all 未核实 readings) as far as ToxinPoolLayout.Reach and no further than the platform goes
//   (SceneMath.PlatformSpan). The totem never blows up and the pool keeps its poison to the end. The pool does the work of a zone: no direct hit when it starts (the user, 2026-11-21) and no mob cap: its damage
//   is the DoT on every mob in it and the blasts. The pool keeps its poison when pools blow up (未核实: the user has not said). The pool is cut into pools (ToxinPoolLayout) that a fire hit blows up: a pool is
//   there when the spreading reaches its middle (Born, ms of the zone's age). A caster has one totem of a skill: a new one takes the old one away (未核实). No floor under the totem: nothing is made (the client
//   does not cast then and pays nothing).
//   Blast (the user, 2026-11-21): the box of a fire WZ skill (lt..rb at the cast place, mirrored by facing, the same box that finds its mobs) that touches a pool of the caster's Creeping Toxin blows that pool up,
//   whether or not a mob stands in it. A pool can blow up once it is `w2` ms old (1.5 s: the time since it came up). One cast blows up every ripe pool its box touches, all in this tick, and pays the MP once (the
//   first blast says paid; the rest, like the chain, are free). It is a Judged hit listener (the one place every WZ cast with a box passes, mobs or not); Ignite's wall, every DoT tick and the hits of a skill with
//   NoHitTriggers (Ifrit) never come here. Vertical (未核实, the developer's reading): the box touches a pool when it overlaps the cast area of Creeping Toxin round the totem (zone Top..Bottom: 85 up and 60
//   down from the feet), not only the floor line.
//   One pool blows up (the child skill 2111014): the mobs in the box lt..rb of the blast, centred on the middle of the pool and WzSkillData.ToxinBlastRisePx above the floor (the burst is in the air), take its damage %, attackCount hits, at most mobCount (the nearest first). The hits belong to
//   Creeping Toxin (its hit art and its id), the element is the one of the skill (poison), no DoT, and the numbers of the pool's Creeping Toxin (nbdR: +% against a mob that is not a boss). A mob that a pool blast
//   hit within `t` seconds before (WZ t 0.4: the world time of the last blast hit on that mob) takes u2 percent less FINAL damage from this blast (WZ u2 60: the final damage zone of this attack only); every blast
//   hit sets the time again. Then every ripe pool of the caster's whose puddle touches the box of this blast is set to blow up one chain wait later (WZ y of the blast, 60 x 10 ms, 未核实 unit), for free (the blast
//   event says paid false). The blasted pool itself grows back: it is there again after the wait of WZ y of Creeping Toxin (120 x 10 ms, 未核实 unit) and the steps from the totem, and ripe w2 ms after that.
//   Boost node (BoostSkill): its targetPlus_5th is added to the blast's mobCount (the Build of the totem's cast); its final damage, DEF ignored and crit rate are added in HitPipeline.
//   "Next to" is the developer's reading (未核实: WZ only says "nearby"): a pool whose puddle comes within the half width of the blast box (rb 190) of the middle of this pool. 未核实 too (the developer's readings,
//   WZ and the user say nothing): the chain runs only between pools of the same caster; the cut window of u2 is kept per caster (ToxinBlastLog); the damage uses the Build of the cast of Creeping Toxin (the
//   totem's moment), not the attributes of the fire hit that sets the blast off.
[ServerSkill(WzSkillData.CreepingToxin)]
internal sealed class CreepingToxinServer : SkillBehavior, IHitListener
{
    public HitStage Stage => HitStage.Judged;

    public int Order => 10;

    public override bool OnCast(CastContext c)
    {
        var w = c.World;
        var wz = c.Wz;
        var footholds = w.Tree.Maps[c.Map].Footholds;
        float x = ToxinPoolLayout.TotemX(c.X, c.FacingRight);
        var ground = SceneMath.GroundBelow(footholds, (int)x, (int)c.Y);
        if (ground == null) return true; // no floor: nothing is made
        int gy = SceneMath.FootholdY(ground, (int)x);
        w.RemoveSummonsOf(c.Attacker, wz.SkillId);
        int life = SummonLife.Ms(wz, c.Build), wait = wz.AttackDelayMs + MobWorld.TickMs, step = (int)wz.Value("subTime", wz.MaxLevel), stepPx = ToxinPoolLayout.StepPx(wz);
        int reach = ToxinPoolLayout.Reach(wz);
        var (edgeLeft, edgeRight) = SceneMath.PlatformSpan(footholds, (int)x, gy, reach);
        var zone = w.StartZone(c.Map, x, gy, true, c.Rng, c.Build, wz, c.Element, 0, c.Attacker, c.Dot, life, wait, 0,
            clipLeft: edgeLeft, clipRight: edgeRight, stepMs: step, reach: reach).Zone; // mobCount 0: no cap, the poison reaches every mob in the pool (WZ mobCount, attackCount and damage of Creeping Toxin are its blast's)
        zone.StepPx = stepPx;
        zone.FirstMs = WzSkillData.ToxinFirstPoolMs;
        var unit = new SummonUnit { Uid = w.Tree.Uids.NextSummon(), Map = c.Map, Attacker = c.Attacker, Skill = wz.SkillId, X = x, Y = gy, LifeMs = life, WaitMs = wait };
        var summon = new LiveSummon { Unit = unit, Wz = wz };
        var pools = new ToxinPools { World = w, Summon = summon, ZoneUid = zone.Uid, Build = c.Build, Rng = c.Rng };
        foreach (var (center, kind) in ToxinPoolLayout.Pieces(x, zone.FullLeft, zone.FullRight))
            pools.Pools.Add(new LivePool { Center = center, Width = WzSkillData.ToxinPoolWidths[kind], Born = WzSkillData.ToxinFirstPoolMs + ToxinPoolLayout.SpreadMs(center, x, step, stepPx) });
        w.AddSummon(summon, pools);
        w.Events.Raise(new SummonEvent(unit.Uid, wz.SkillId, c.Map, x, gy, life, wait, false, c.Attacker));
        return true;
    }

    // A fire hit that judged a box blows up the pools of the caster the box touches (not the hits of a skill with NoHitTriggers).
    public void OnHit(HitContext h)
    {
        if (h.Element != AttackElement.Fire || h.NoHitTriggers) return;
        h.Hits.AddRange(ToxinPools.Detonate(h.World, h.Map, h.Wz, h.OriginX, h.OriginY, h.FacingRight, h.Attacker));
    }
}

// The pools of one Creeping Toxin totem: a component of the totem's summon object (the summon, its pool zone and its numbers: the Build and the Rng are the cast's, kept for the blasts). The pools are the
// pieces of the pool (ToxinPoolLayout) that blow up one by one.
internal sealed class ToxinPools : Component, ISummonPart
{
    public MobWorld World = null!;
    public LiveSummon Summon = null!;
    public int ZoneUid; // the pool zone made with the totem, so that a totem taken away takes its pool with it
    public Build Build;
    public Random Rng = null!;
    public List<LivePool> Pools = new();

    // The world time of the last pool blast hit on a mob, for all the casters: a component of the world's root, made with the world.
    private static ToxinBlastLog LogOf(MobWorld w) => w.Tree.Root.Get<ToxinBlastLog>()!;

    // The totem goes: its pool blasts that are waiting go (they would blow up pools that are gone). Taken away early (the owner left), its pool zone goes too; one whose time is over has its zone ended by its own time.
    public void Leaves(bool timeUp)
    {
        foreach (var b in World.Tree.Blasts.Live<PoolBlast>().Where(b => b.Pools == this).ToList()) World.Tree.Blasts.Remove(b);
        if (timeUp) return;
        var live = World.FindZone(ZoneUid);
        if (live == null) return;
        var zone = live.Zone;
        World.Events.Raise(new ZoneEvent(zone.Uid, live.Cast.Wz.SkillId, zone.Map, zone.FullLeft, zone.FullRight, zone.OriginY, 0, 0, true));
        World.Tree.Zones.Remove(live);
    }

    // The fire box (lt..rb at (ox, oy), mirrored by facing) of a hit by the attacker touches pools of his: every ripe one it touches blows up, the first one paid.
    public static List<MobWorld.Hit> Detonate(MobWorld w, int map, WzSkillData fire, float ox, float oy, bool facingRight, int attacker)
    {
        var lt = fire.Vectors["lt"];
        var rb = fire.Vectors["rb"];
        float left = facingRight ? ox - rb[0] : ox + lt[0], right = facingRight ? ox - lt[0] : ox + rb[0];
        float top = oy + lt[1], bottom = oy + rb[1];
        var touched = new List<(ToxinPools Pools, int Index)>();
        foreach (var t in w.Tree.Summons.Live<ToxinPools>())
        {
            if (t.Summon.Unit.Attacker != attacker || t.Summon.Unit.Map != map) continue;
            var zone = w.FindZone(t.ZoneUid)!.Zone; // a totem and its pool go together
            if (zone.Bottom < top || zone.Top > bottom) continue;
            for (int i = 0; i < t.Pools.Count; i++)
            {
                var pool = t.Pools[i];
                if (t.IsRipe(zone, pool) && pool.Center + pool.Width / 2f >= left && pool.Center - pool.Width / 2f <= right) touched.Add((t, i));
            }
        }
        foreach (var (t, i) in touched) t.Pools[i].Queued = true; // all set first: the blast of one does not set off another that this hit blows up itself
        var hits = new List<MobWorld.Hit>();
        for (int k = 0; k < touched.Count; k++) hits.AddRange(touched[k].Pools.Explode(touched[k].Index, attacker, k == 0));
        return hits;
    }

    // A pool is ripe when it has been there `w2` ms (WZ w2, 1500) and is not spent or set off already.
    private bool IsRipe(GroundZone zone, LivePool pool) =>
        !pool.Queued && zone.AgeMs - pool.Born >= (int)Summon.Wz.Value("w2", Summon.Wz.MaxLevel);

    // One pool blows up: see the header. Returns the hits of the blast.
    public List<MobWorld.Hit> Explode(int index, int attacker, bool paid)
    {
        var w = World;
        var wz = Summon.Wz;
        var child = wz.Children.Single(c => c.SkillId == WzSkillData.CreepingToxinBlast);
        var u = Summon.Unit;
        var pool = Pools[index];
        var zone = w.FindZone(ZoneUid)!.Zone;
        pool.Queued = false; // it grows back: after the wait (WZ y) and the spreading from the totem, and it is ripe again w2 ms later
        pool.Born = zone.AgeMs + (int)wz.Value("y", wz.MaxLevel) * WzSkillData.ToxinWzUnitMs + ToxinPoolLayout.SpreadMs(pool.Center, u.X, zone.StepMs, zone.StepPx);
        w.Events.Raise(new PoolBlastEvent(ZoneUid, index, u.Map, attacker, paid));
        float centerY = u.Y - WzSkillData.ToxinBlastRisePx; // the blast bursts in the air: its box and its art are centred here (the client draws it at the same place)
        var targets = w.Lives.Where(m => m.Map == u.Map && child.InBodyRect(m.X - pool.Center, m.Y - centerY, m.BodyH, true))
            .OrderBy(m => (m.X - pool.Center) * (m.X - pool.Center) + (m.Y - centerY) * (m.Y - centerY)).Take(SkillBoost.TargetCount(Build, wz.SkillId, (int)child.Value("mobCount", child.MaxLevel))).ToList(); // a boost node and the Inner Ability add mobs
        long window = (long)(wz.Value("t", wz.MaxLevel) * 1000);
        double cut = wz.Value("u2", wz.MaxLevel);
        var last = LogOf(w).Last;
        foreach (var old in last.Where(kv => w.Tree.Clock.NowMs - kv.Value > window).Select(kv => kv.Key).ToList()) last.Remove(old); // a time past the window cuts nothing: drop it
        var chained = targets.Where(m => last.ContainsKey((attacker, m.Uid))).Select(m => m.Uid).ToHashSet();
        var hits = w.Pipeline.Resolve(targets, new HitPipeline.Attack
        {
            Build = Build,
            Rng = Rng,
            Attacker = attacker,
            Skill = wz.SkillId,
            Pct = (int)child.Value("damage", child.MaxLevel),
            Element = wz.Element(),
            Segments = (int)child.Value("attackCount", child.MaxLevel),
            Magic = true,
            OnItsOwn = true, // the totem's pool blows up: not the player's own cast
            NormalPct = MobWorld.NormalPctOf(wz, Build),
            SkillList = child.SkillList, // the blast's own skillList (WZ gives the child node one)
            FinalPctOf = m => chained.Contains(m.Uid) ? -cut : 0,
            Map = u.Map,
            CasterX = u.X,
            CasterY = u.Y,
        });
        foreach (var m in targets) last[(attacker, m.Uid)] = w.Tree.Clock.NowMs;
        float reach = child.Vectors["rb"][0];
        int chainMs = (int)child.Value("y", child.MaxLevel) * WzSkillData.ToxinWzUnitMs;
        foreach (var other in w.Tree.Summons.Live<ToxinPools>())
        {
            if (other.Summon.Unit.Attacker != attacker || other.Summon.Unit.Map != u.Map) continue;
            var otherZone = w.FindZone(other.ZoneUid)!.Zone;
            for (int j = 0; j < other.Pools.Count; j++)
            {
                var near = other.Pools[j];
                if (!other.IsRipe(otherZone, near) || Math.Abs(near.Center - pool.Center) - near.Width / 2f > reach) continue;
                near.Queued = true;
                w.Tree.Blasts.Add(new PoolBlast { Pools = other, Index = j, DueMs = chainMs, Attacker = attacker, Due = w.BlastDue });
            }
        }
        return hits;
    }
}

// One pool: where it stands (the middle and the width of its puddle), when it is there (Born, ms of the zone's age: the spreading reaches it, or it grows back after a blast) and
// whether it is already set to blow up.
internal sealed class LivePool
{
    public float Center;
    public int Width;
    public int Born;
    public bool Queued;
}

// A pool that a blast next to it set off: it blows up after DueMs (the chain wait, WZ y of the blast).
internal sealed class PoolBlast : SimComponent
{
    public ToxinPools Pools = null!;
    public int Index;
    public int DueMs;
    public int Attacker;
    public Action<PoolBlast> Due = null!;

    public override void Step(int ms)
    {
        DueMs -= ms;
        if (DueMs > 0) return;
        Owner.Dead = true;
        Due(this);
    }
}

// The time of the last pool blast that hit a mob, for each (caster, mob uid): the blasts of one caster cut each other, not those of another (未核实, the developer's reading).
internal sealed class ToxinBlastLog : Component
{
    public readonly Dictionary<(int Attacker, int Uid), long> Last = new();
}
