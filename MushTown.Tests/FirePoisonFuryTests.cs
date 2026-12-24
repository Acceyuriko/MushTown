using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Elemental Fury (40002.img 400021066, a V skill; T-20261201161935): Ifrit's storm. Shares the helpers of FirePoisonCombatTests (Ifrit's data and runs). The numbers are the WZ ones.
public partial class FirePoisonCombatTests
{
    private const int Fury = WzSkillData.ElementalFury;

    // Elemental Fury as 40002.img writes it: damage 200+8*x grows with the level, the rest is fixed (6 hits on 12 mobs, 3 s, 0.6 s a Fervent Drain layer (x 600 is the same in ms), 1000 MP, 60 s cooldown). The box is Ifrit's
    // 2121005 summon/attack2/info/range, lt(-375,-540) rb(425,15). Fire/Poison has fire for it (elemAttr f).
    private static WzSkillData FuryData()
    {
        var data = new WzSkillData { SkillId = Fury, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true, ElemAttr = "f", Name = "Elemental Fury" };
        foreach (var (key, formula) in new[] { ("mpCon", "1000"), ("cooltime", "60"), ("damage", "200+8*x"), ("x", "600"), ("t", "0.6"), ("attackCount", "6"), ("mobCount", "12"), ("y", "3") })
            data.Common[key] = SkillFormula.Levels(formula, data.MaxLevel);
        data.Vectors["lt"] = new[] { -375, -540 };
        data.Vectors["rb"] = new[] { 425, 15 };
        return data;
    }

    private static Build FuryAt(int level) => (Steady with { CritPct = 0 }).WithPassive(WzSkillData.LevelKey(Fury), level);

    // Ifrit and Elemental Fury, and the mobs at the given places. Ifrit's attack2 numbers: the first volley 1560 ms after the cast, then one every 150 ms.
    private static MobWorld FuryWorld(TempAssets assets, params (int x, int y)[] mobs)
    {
        FuryAssets(assets);
        return World(assets, mobs);
    }

    private static void FuryAssets(TempAssets assets, string stormGap = "150")
    {
        var ifrit = IfritData();
        ifrit.Info["stormAttackAfter"] = "1560";
        ifrit.Info["stormGap"] = stormGap; // WZ 2121005 summon/attack2/info x: the time between two volleys
        ifrit.Info["repeat"] = "27";
        ifrit.Art["attack2Special"] = new WzArt { Delays = new[] { 100 }.Concat(Enumerable.Repeat(90, 14)).ToArray() }; // the last art of the storm as the export has it: 1360 ms
        assets.AddWzSkill(ifrit);
        assets.AddWzSkill(FuryData());
        assets.AddWzSkill(IgniteData());
        assets.AddWzSkill(MeteorPassiveData());
    }

    private static void CastFury(MobWorld world, Build build, int attacker = 1) =>
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Fury, (int)FuryData().Value("damage", build), attacker);

    // The Fury hits (not the DoT) of each 100 ms tick of the run, by the ms the tick ended at; the acts of Ifrit are told too.
    private static (Dictionary<int, List<MobWorld.Hit>> furyHits, List<MobWorld.Hit> all, List<SummonActEvent> acts) FuryRun(MobWorld world, int ms)
    {
        var furyHits = new Dictionary<int, List<MobWorld.Hit>>();
        var all = new List<MobWorld.Hit>();
        var acts = new List<SummonActEvent>();
        for (int t = 100; t <= ms; t += 100)
        {
            var hits = world.Tick(100, PlayerAt(0)).Strikes.Select(s => s.hit).ToList();
            all.AddRange(hits);
            if (hits.Any(h => h.Skill == Fury && !h.Dot)) furyHits[t] = hits.Where(h => h.Skill == Fury && !h.Dot).ToList();
            acts.AddRange(world.TakeSummonActs());
        }
        return (furyHits, all, acts);
    }

    // The WZ numbers at the level of the node: 200+8*x %, 1000 MP, 60 s, 6 hits on 12 mobs. The skill has an effect now (no NoEffectYet), needs Ifrit and (unlike Ifrit) its hits set things off.
    [TestMethod]
    public void Fury_NumbersAtTheNodeLevel_Traits()
    {
        var data = FuryData();
        Assert.AreEqual((208.0, 280.0, 440.0), (data.Value("damage", FuryAt(1)), data.Value("damage", FuryAt(10)), data.Value("damage", FuryAt(30))));
        Assert.AreEqual((1000.0, 60.0, 6.0, 12.0, 3.0, 0.6, 600.0), (data.Value("mpCon", 30), data.Value("cooltime", 30), data.Value("attackCount", 30), data.Value("mobCount", 30), data.Value("y", 30), data.Value("t", 30), data.Value("x", 30)));
        Assert.AreEqual(SkillTraits.NeedsIfrit | SkillTraits.SummonDamage, SkillRegistry.Default.Find(Fury)!.Traits);
        Assert.IsFalse(data.IsSingleTarget, "it has a box");
    }

    // No Ifrit up: the cast does nothing (no act, no hit, now or later).
    [TestMethod]
    public void Fury_WithNoIfrit_DoesNothing()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100), (100, 100));
        CastFury(world, FuryAt(30));
        var (furyHits, all, acts) = FuryRun(world, 6000);
        Assert.AreEqual(0, furyHits.Count + all.Count + acts.Count);
    }

    // With Ifrit: it turns to the caster's side and plays the storm (a Fury act at the cast), the first volley is made 1560 ms after the cast (in the tick that ends at 1600) and its hits land one tick later (1700), then one every 150 ms (the WZ stormGap)
    // until the storm is over 3 s after the cast (WZ y; the lead-in to the first volley is part of it): 10 volleys, the last made at 2910 ms. A tick (100 ms) has at most one volley, so they land on 10 ticks (the ticks hold 150 ms on average: 200, 100, 200, 100 ms apart).
    // A volley is 6 hits on each mob of the box. At 3000 ms the storm is over: its last art plays (FuryEnd, 1360 ms), then Ifrit is free again.
    [TestMethod]
    public void Fury_WithIfrit_TenVolleys_SixHitsEach_ThenIfritIsFreeAgain()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100), (100, 100), (150, 100));
        CastIfrit(world);
        world.TakeSummonActs();
        CastFury(world, FuryAt(30));
        var first = world.TakeSummonActs().Last();
        Assert.AreEqual(((byte)SummonMode.Fury, true), (first.Mode, first.FacingRight));
        var (furyHits, _, acts) = FuryRun(world, 7000);
        CollectionAssert.AreEqual(new[] { 1700, 1900, 2000, 2200, 2300, 2500, 2600, 2800, 2900, 3100 }, furyHits.Keys.ToArray());
        Assert.IsTrue(furyHits.Values.All(v => v.Count == 3 * 6 && v.All(h => h.Damage > 0)));
        CollectionAssert.AreEqual(new[] { (byte)SummonMode.FuryEnd, (byte)SummonMode.Attack }, acts.Select(x => x.Mode).Take(2).ToArray(), "the last art of the storm plays, then Ifrit attacks with attack1 again (a mob is in its box)");
    }

    // Ifrit's own attack does not run in the storm: from the cast to its end no attack1 hit of Ifrit lands and no Attack act is told.
    [TestMethod]
    public void Fury_IfritDoesNotAttackWithAttack1InTheStorm()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100), (100, 100));
        CastIfrit(world);
        CastFury(world, FuryAt(30));
        world.TakeSummonActs();
        var (_, all, acts) = FuryRun(world, 4300); // the storm (3000 ms) and its last art (1360 ms) end at 4360
        Assert.AreEqual(0, all.Count(h => h.Skill == Ifrit));
        Assert.IsFalse(acts.Any(a => a.Mode == (byte)SummonMode.Attack));
    }

    // The hits of Fury set off what a hit of the character's own fire skill sets off (the user's call, 2026-12-03): Ignite's wall, Creeping Toxin's pool blasts (the pools are ripe, the volley's box touches them) and
    // Meteor Shower's passive, the attacker being the caster and the element fire. Ifrit's own attack1 (the same build, no Fury) sets off none of them.
    [TestMethod]
    public void Fury_Hits_SetOffIgnitePoolBlastsAndMeteor_IfritsAttack1StillDoesNot()
    {
        foreach (bool fury in new[] { true, false })
        {
            using var assets = new TempAssets();
            FuryAssets(assets);
            assets.AddWzSkill(ToxinData());
            var (world, _) = ToxinRun(assets, Floor, 0, 6500, (100, 100), (150, 100)); // the pools of the totem at x 0 are ripe (caster 0)
            var fire = FuryAt(30).WithPassive(MushTown.Skills.Ignite.Prop, 100).WithPassive(MeteorPassive.Prop, 100);
            CastIfrit(world, fire, 0);
            if (fury) CastFury(world, fire, 0);
            world.TakeZones();
            var (blasts, zones, drops) = (0, 0, 0);
            for (int t = 0; t < (fury ? 3000 : 3500); t += 100) // the fury: the volleys; no fury: Ifrit's attack1 has landed (2380 ms)
            {
                world.Tick(100, new());
                blasts += world.TakePoolBlasts().Count;
                zones += world.TakeZones().Count(z => z.Skill == Ignite);
                drops += world.TakeMeteorDrops().Count;
            }
            Assert.AreEqual(fury, blasts > 0, $"pool blasts, fury {fury}");
            Assert.AreEqual(fury, zones > 0, $"Ignite wall, fury {fury}");
            Assert.AreEqual(fury, drops > 0, $"meteors, fury {fury}");
        }
    }

    // An attack1 that Ifrit had already started when the cast came still lands (its animation is cut, its damage and DoT come as always); the storm is not changed by it.
    [TestMethod]
    public void Fury_CastAfterIfritStartedAnAttack_ThatAttackStillLands()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100), (100, 100), (150, 100));
        CastIfrit(world);
        IfritRun(world, 1500, 0); // attack1 started at 1300 ms and lands at 2380
        CastFury(world, FuryAt(30));
        var (furyHits, all, _) = FuryRun(world, 5000);
        Assert.AreEqual(9, all.Count(h => h.Skill == Ifrit && !h.Dot), "3 hits on each of 3 mobs");
        Assert.IsTrue(all.Any(h => h.Skill == Ifrit && h.Dot), "and its DoT ticks");
        Assert.AreEqual(10, furyHits.Count, "the ten volleys come as always");
    }

    // At most WZ mobCount (12) mobs a volley: with 14 mobs in the box 12 are hit, 6 times each; the two farthest of the box centre are not.
    [TestMethod]
    public void Fury_HitsAtMostTwelveMobs()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, Enumerable.Range(0, 14).Select(i => (-150 + i * 20, 100)).ToArray());
        CastIfrit(world);
        CastFury(world, FuryAt(30));
        var volley = FuryRun(world, 1700).furyHits.Single().Value;
        Assert.AreEqual(12 * 6, volley.Count);
        Assert.AreEqual(12, volley.Select(h => h.Uid).Distinct().Count());
        Assert.IsTrue(volley.GroupBy(h => h.Uid).All(g => g.Count() == 6));
    }

    // Each Fervent Drain layer the caster has at the cast (Fervent Drain learned: the DoT stacks of his on the mobs round him) adds WZ t (0.6 s) to the storm: 4 more volleys each (150 ms apart). Three mobs poisoned by
    // Ifrit's first attack are 3 layers (the layers count the DoT of each mob): the storm lasts 4.8 s from the cast, 22 volleys (the last made at 4710 ms). The same cast without Fervent Drain learned has none: 3 s, 10 volleys.
    [TestMethod]
    public void Fury_EveryFerventDrainLayer_AddsFourVolleys()
    {
        foreach (var (learned, volleys) in new[] { (true, 22), (false, 10) })
        {
            using var assets = new TempAssets();
            var world = FuryWorld(assets, (50, 100), (100, 100), (150, 100));
            CastIfrit(world);
            IfritRun(world, 2600, 0); // Ifrit's first attack landed at 2400 ms: its DoT (2 s) is on the three mobs
            Assert.AreEqual(3, world.DrainLayers(7, 0, 100, 5, 1), "three DoT stacks round the caster");
            var build = FuryAt(30).WithPassive(ElementalDrain.Max, 5);
            if (learned) build = build.WithPassive(FerventDrain.Pct, 5);
            CastFury(world, build);
            var (furyHits, _, _) = FuryRun(world, 8000);
            Assert.AreEqual(volleys, furyHits.Count, $"Fervent Drain learned: {learned}");
        }
    }

    // The damage % is the level of the node: the same cast at node level 30 (440%) hits harder than at level 1 (208%), in the WZ ratio.
    [TestMethod]
    public void Fury_DamageFollowsTheNodeLevel()
    {
        var totals = new List<long>();
        foreach (int level in new[] { 1, 30 })
        {
            using var assets = new TempAssets();
            var world = FuryWorld(assets, (50, 100));
            CastIfrit(world);
            CastFury(world, FuryAt(level));
            totals.Add(FuryRun(world, 1700).furyHits.Single().Value.Sum(h => h.Damage));
        }
        Assert.AreEqual(440.0 / 208.0, (double)totals[1] / totals[0], 0.02);
    }

    // The storm ends when the caster dies: the volleys that are not made yet are dropped, and it does not come back with the revive.
    [TestMethod]
    public void Fury_CasterDies_TheStormIsOver()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100));
        CastIfrit(world);
        CastFury(world, FuryAt(30));
        FuryRun(world, 1000);
        world.SetDead(1, true);
        world.TakeSummonActs();
        var (furyHits, _, _) = FuryRun(world, 2000);
        world.SetDead(1, false);
        var (later, _, acts) = FuryRun(world, 6000);
        Assert.AreEqual(0, furyHits.Count + later.Count);
        Assert.IsFalse(acts.Any(a => a.Mode == (byte)SummonMode.Fury));
    }

    // The storm ends when the caster changes map: Ifrit comes along standing (Stand act), the volleys that are not made yet are dropped (a mob stands where it comes down), and no Fury or FuryEnd act is told after it.
    [TestMethod]
    public void Fury_CasterChangesMap_TheStormIsOver()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100));
        assets.AddMap(8, """[{"MobId":100000,"X":440,"Cy":100}]""", Floor); // a mob where Ifrit comes down: a storm that went on would hit it
        world.EnterMap(8);
        CastIfrit(world);
        CastFury(world, FuryAt(30));
        FuryRun(world, 1000);
        world.TakeSummonActs();
        world.CancelSummons(1, keepFollowers: true); // what the server does when the State of the owner says another map
        var elsewhere = new List<(int id, int map, float x, float y)> { (1, 8, 500, 100) };
        var hits = new List<MobWorld.Hit>();
        var acts = new List<SummonActEvent>();
        for (int t = 0; t < 7000; t += 100)
        {
            hits.AddRange(world.Tick(100, elsewhere).Strikes.Select(s => s.hit));
            acts.AddRange(world.TakeSummonActs());
        }
        Assert.AreEqual(0, hits.Count(h => h.Skill == Fury));
        Assert.IsFalse(acts.Any(a => a.Mode == (byte)SummonMode.Fury || a.Mode == (byte)SummonMode.FuryEnd));
        Assert.AreEqual((byte)SummonMode.Stand, acts.First().Mode);
    }

    // The time between two volleys is Ifrit's WZ attack2 info x (150 ms), not the Fury skill's common x (600): with 300 there are 5 volleys in the 3 s (1560, 1860, 2160, 2460, 2760).
    [TestMethod]
    public void Fury_TheGapBetweenVolleysIsIfritsWzInfoX()
    {
        using var assets = new TempAssets();
        FuryAssets(assets, "300");
        var world = World(assets, (50, 100));
        CastIfrit(world);
        CastFury(world, FuryAt(30));
        Assert.AreEqual(5, FuryRun(world, 6000).furyHits.Count);
    }

    // The box of the volleys is the caster's (the user's call, 2026-12-03): Ifrit comes to the caster's place at the cast, so the box lt(-375)..rb(425) round it, mirrored by the way the caster faces (the front is 375, the back 425),
    // does not depend on where Ifrit stood before (60 px behind him when he came up: the old box reached only 315 in front of him). Mobs at 50, 150, 300, 350 in front and 150, 400 behind are hit, the ones at 400, 500, 700 in front
    // and 450 behind are not; the same both ways round, and whether the caster faces the side Ifrit came up on or turned round after.
    [TestMethod]
    public void Fury_TheBoxIsTheCasters_WhereverIfritStoodBefore()
    {
        int[] front = { 50, 150, 300, 350, 400, 500, 700 }, back = { 150, 400, 450 };
        foreach (var (ifritFacesRight, castFacesRight) in new[] { (true, true), (true, false), (false, true), (false, false) })
        {
            using var assets = new TempAssets();
            int sign = castFacesRight ? 1 : -1;
            var world = FuryWorld(assets, front.Select(d => (sign * d, 100)).Concat(back.Select(d => (-sign * d, 100))).ToArray());
            var mobAt = world.MobsOn(7).ToDictionary(m => m.Uid, m => (int)m.X);
            world.SkillStrike(7, 0, 100, ifritFacesRight, new Random(1), Mage, Ifrit, 150, 1); // Ifrit comes up 60 px behind the way he faced
            for (int t = 0; t < 1500; t += 100) world.Tick(100, PlayerAt(0));
            world.SkillStrike(7, 0, 100, castFacesRight, new Random(1), FuryAt(30), Fury, (int)FuryData().Value("damage", FuryAt(30)), 1);
            var (furyHits, _, _) = FuryRun(world, 4000);
            var hit = furyHits.Values.SelectMany(v => v).Select(h => h.Uid).ToHashSet();
            foreach (var (uid, x) in mobAt)
            {
                int ahead = x * sign; // + in front of the caster, - behind
                Assert.AreEqual(ahead > 0 ? ahead <= 375 : -ahead <= 425, hit.Contains(uid), $"mob {ahead} px ahead, Ifrit came up facing {(ifritFacesRight ? "right" : "left")}, caster faces {(castFacesRight ? "right" : "left")}");
            }
        }
    }

    // Ifrit goes to the caster's place at the cast (x and feet) and turns the way he faces, and stands on that place for the storm: the reference shows it on the caster, on the ground. The act of the storm tells that place.
    [TestMethod]
    public void Fury_IfritComesToTheCastersPlace()
    {
        using var assets = new TempAssets();
        var world = FuryWorld(assets, (50, 100));
        CastIfrit(world);
        for (int t = 0; t < 1500; t += 100) world.Tick(100, PlayerAt(0));
        world.TakeSummonActs();
        world.SkillStrike(7, 0, 100, false, new Random(1), FuryAt(30), Fury, (int)FuryData().Value("damage", FuryAt(30)), 1);
        var fury = world.TakeSummonActs().Single(a => a.Mode == (byte)SummonMode.Fury);
        Assert.AreEqual((0f, 100f, false), (fury.X, fury.Y, fury.FacingRight));
        Assert.IsTrue(FuryRun(world, 3000).acts.All(a => a.X == 0f && a.Y == 100f), "it holds still there for the whole storm");
    }
}
