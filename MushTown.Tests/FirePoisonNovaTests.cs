using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Poison Nova (40002.img 400021028, a V skill; T-20261201161934): a ring of 15 flying poison clouds, and Mist Eruption blowing them up. Shares the helpers of FirePoisonCombatTests. The numbers are the WZ ones.
public partial class FirePoisonCombatTests
{
    private const int Nova = WzSkillData.PoisonNova;

    // Poison Nova as 40002.img writes it: damage 250+10*x, 12 hits, a DoT of 300+12*x for 10 s every 1 s, w 1 s, u 3, MP 500, cooldown 25 s, poison; the shootobj: the chest (0,-170), the box 120 x 120 and the 15 ends
    // p1..p15 with their v (3, 4, 5 round). Its child 400021029 (one cloud's explosion) has damage 675+27*x, 12 mobs, 12 hits and the box lt(-90,-90) rb(90,90). speedV > 0 gives every cloud that v instead (slow
    // clouds stay round the chest, where many boxes overlap).
    private static WzSkillData NovaData(int speedV = 0)
    {
        var data = new WzSkillData { SkillId = Nova, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true, ElemAttr = "s", AttackDelayMs = 540, Name = "Poison Nova" };
        foreach (var (key, formula) in new[] { ("mpCon", "500"), ("cooltime", "25"), ("damage", "250+10*x"), ("attackCount", "12"), ("dot", "300+12*x"), ("dotInterval", "1"), ("dotTime", "10"), ("w", "1"), ("y", "12"), ("x", "12"), ("u", "3") })
            data.Common[key] = SkillFormula.Levels(formula, data.MaxLevel);
        data.Vectors["start"] = new[] { 0, -170 };
        data.Vectors["bodyWH"] = new[] { 120, 120 };
        var ends = new[] { (0, -720), (223, -672), (408, -538), (523, -340), (547, -113), (476, 105), (323, 275), (114, 368), (-114, 368), (-323, 275), (-476, 105), (-547, -113), (-523, -340), (-408, -538), (-223, -672) };
        for (int i = 0; i < ends.Length; i++)
        {
            data.Vectors[$"p{i + 1}"] = new[] { ends[i].Item1, ends[i].Item2 };
            data.Info[$"p{i + 1}v"] = (speedV > 0 ? speedV : 3 + i % 3).ToString();
        }
        var burst = new WzSkillData { SkillId = WzSkillData.PoisonNovaBurst, MaxLevel = 30, Kind = 2, ElemAttr = "s" };
        foreach (var (key, formula) in new[] { ("damage", "675+27*x"), ("mobCount", "12"), ("attackCount", "12"), ("x", "3") })
            burst.Common[key] = SkillFormula.Levels(formula, burst.MaxLevel);
        burst.Vectors["lt"] = new[] { -90, -90 };
        burst.Vectors["rb"] = new[] { 90, 90 };
        data.Children.Add(burst);
        return data;
    }

    private static Build NovaAt(int level) => (Steady with { CritPct = 0 }).WithPassive(WzSkillData.LevelKey(Nova), level);

    private static void CastNova(MobWorld world, Build build, float y = 100, int attacker = 1) =>
        world.SkillStrike(7, 0, y, true, new Random(1), build, Nova, (int)NovaData().Value("damage", build), attacker);

    private static void CastEruptionAfterNova(MobWorld world, Build build, int attacker = 1) =>
        world.SkillStrike(7, 0, 100, true, new Random(2), build, Eruption, 125, attacker);

    private static MobWorld NovaWorld(TempAssets assets, int bodyH, int speedV, params (int x, int y)[] mobs)
    {
        assets.AddWzSkill(NovaData(speedV));
        assets.AddWzSkill(MistEruptionData());
        return World(assets, bodyH, mobs);
    }

    // The numbers at the level of the node: 250+10*x damage and 300+12*x DoT, 675+27*x for the explosion; the traits say what it is (a zone of flying clouds that Mist Eruption may blow up).
    [TestMethod]
    public void Nova_NumbersAtTheNodeLevel_Traits()
    {
        var data = NovaData();
        var burst = data.Children.Single();
        Assert.AreEqual((260.0, 400.0, 550.0), (data.Value("damage", NovaAt(1)), data.Value("damage", NovaAt(15)), data.Value("damage", NovaAt(30))));
        Assert.AreEqual((312.0, 480.0, 660.0), (data.Value("dot", NovaAt(1)), data.Value("dot", NovaAt(15)), data.Value("dot", NovaAt(30))));
        Assert.AreEqual((702.0, 1080.0, 1485.0), (burst.Value("damage", 1), burst.Value("damage", 15), burst.Value("damage", 30)));
        Assert.AreEqual((500.0, 25.0, 12.0, 10.0, 1.0, 1.0, 3.0), (data.Value("mpCon", 30), data.Value("cooltime", 30), data.Value("attackCount", 30), data.Value("dotTime", 30), data.Value("dotInterval", 30), data.Value("w", 30), data.Value("u", 30)));
        Assert.AreEqual(SkillTraits.Clouds | SkillTraits.Detonable, SkillRegistry.Default.Find(Nova)!.Traits);
        Assert.IsTrue(SkillRegistry.Default.Find(WzSkillData.PoisonMist)!.Traits.HasFlag(SkillTraits.Detonable));
    }

    // The flight is the WZ one: a cloud goes from the chest (0,-170 from the feet) to its end in a straight line at v x 30 px a second, the speed the video shows (550 px: 6111 ms at v 3, 4583 at v 4, 3667 at v 5),
    // stands there NovaFlight.LingerMs (700 ms) and is gone.
    [TestMethod]
    public void NovaFlight_ARingOfFifteen_FromTheChest_AtItsOwnSpeed()
    {
        var wz = NovaData();
        Assert.AreEqual((0f, -70f), NovaFlight.Center(wz, 0, 0, 100, 0)); // cast at feet (0,100): the chest is 170 above
        for (int i = 0; i < NovaFlight.Clouds; i++)
        {
            var (x, y) = NovaFlight.Center(wz, i, 0, 100, 100000);
            Assert.AreEqual((wz.Vectors[$"p{i + 1}"][0], 100 + wz.Vectors[$"p{i + 1}"][1]), (x, y), $"cloud {i} stands on its end");
            Assert.AreEqual(550f, MathF.Sqrt(x * x + (y + 70) * (y + 70)), 1.5f, $"cloud {i} is 550 px from the chest");
        }
        Assert.AreEqual(6111f, NovaFlight.FlyMs(wz, 0, 0, 100), 10f);
        Assert.AreEqual(4583f, NovaFlight.FlyMs(wz, 1, 0, 100), 10f);
        Assert.AreEqual(3667f, NovaFlight.FlyMs(wz, 2, 0, 100), 10f);
        Assert.AreEqual(NovaFlight.FlyMs(wz, 1, 0, 100) + NovaFlight.LingerMs, NovaFlight.LifeMs(wz, 1, 0, 100));
        Assert.AreEqual(6111 + NovaFlight.LingerMs, NovaFlight.ZoneLifeMs(wz), 10f); // the slowest cloud (v 3) is the last
        var (mx, my) = NovaFlight.Center(wz, 2, 0, 100, NovaFlight.FlyMs(wz, 2, 0, 100) / 2); // v 5, half way
        Assert.AreEqual((0 + 408) / 2f, mx, 0.01f);
        Assert.AreEqual((-70 + -438) / 2f, my, 0.01f);
        var (lt, rb) = NovaFlight.Bounds(wz);
        CollectionAssert.AreEqual(new[] { -607, -780 }, lt);
        CollectionAssert.AreEqual(new[] { 607, 428 }, rb);
    }

    // The cast makes one zone event (the clients draw the ring from it), no hit at the cast, nothing before the attack frame (540 ms and a tick): then every mob a cloud's box touches is struck.
    [TestMethod]
    public void Nova_Cast_OneZoneEvent_NoHitBeforeTheAttackFrame()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 0, (0, 100));
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), NovaAt(30), Nova, 550).Count);
        var e = world.TakeZones().Single();
        Assert.AreEqual((Nova, 7, false, 0f, 100f, NovaFlight.ZoneLifeMs(NovaData()), 640), (e.Skill, e.Map, e.Gone, e.OriginX, e.Y, e.LifeMs, e.DelayMs));
        Assert.AreEqual((-607f, 607f), (e.Left, e.Right));
        Assert.AreEqual(0, Ticks(world, 600).Count, "nothing before the attack frame");
        Assert.IsTrue(Ticks(world, 200).Any(h => h.Skill == Nova), "the first tick after it");
        Assert.AreEqual(1, world.ZonesOn(7).Count);
    }

    // A mob is struck once: WZ attackCount 12 hits and the DoT, whatever the number of clouds that reach it. A tall mob at the chest is touched by all 15 clouds in the first tick and by the clouds that pass later: 12 hits, one settled.
    [TestMethod]
    public void Nova_AMobTouchedByManyClouds_IsStruckOnce_12Hits_AndPoisoned()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 0, (0, 100));
        CastNova(world, NovaAt(30));
        var hits = ZoneRun(world, 3000);
        CollectionAssert.AreEqual(new[] { Nova }, world.DotSkills(world.MobsOn(7).Single().Uid).ToArray(), "one DoT of the skill on the mob");
        hits.AddRange(ZoneRun(world, 9000));
        Assert.AreEqual(12, hits.Count(h => h.Skill == Nova && !h.Dot));
        Assert.AreEqual(1, hits.Count(h => h.Skill == Nova && !h.Dot && h.Settle));
        Assert.AreEqual(10, hits.Count(h => h.Skill == Nova && h.Dot), "WZ dotTime 10 s, every 1 s");
    }

    // The damage of a hit and of a DoT tick follows the level of the node (WZ 250+10*x and 300+12*x), in the WZ ratio.
    [TestMethod]
    public void Nova_DamageAndDot_FollowTheNodeLevel()
    {
        var totals = new List<(long hit, long dot)>();
        foreach (int level in new[] { 1, 30 })
        {
            using var assets = new TempAssets();
            var world = NovaWorld(assets, 300, 0, (0, 100));
            CastNova(world, NovaAt(level));
            var hits = ZoneRun(world, 3000);
            long dot = ZoneRun(world, 4000).Where(h => h.Skill == Nova && h.Dot).Take(1).Sum(h => h.Damage);
            totals.Add((hits.Where(h => h.Skill == Nova && !h.Dot).Sum(h => h.Damage), dot));
        }
        Assert.AreEqual(550.0 / 260.0, (double)totals[1].hit / totals[0].hit, 0.05);
        Assert.AreEqual(660.0 / 312.0, (double)totals[1].dot / totals[0].dot, 0.05);
    }

    // Only the mobs the clouds reach are struck: a mob a whole ring away is not, a mob on the way is, each once; the clouds judge by their own boxes (120 x 120), so a mob 476 px out is struck only when a cloud gets there.
    [TestMethod]
    public void Nova_OnlyMobsTheCloudsReach_AreStruck_WhenTheyGetThere()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 50, 0, (476, 100), (1000, 100));
        var uids = world.MobsOn(7).OrderBy(m => m.X).Select(m => m.Uid).ToList();
        CastNova(world, NovaAt(30), -90); // feet at y -90: the lower clouds fly through the mobs' line
        var seen = new Dictionary<int, int>(); // uid -> the tick ms of its first hit
        for (int t = 100; t <= 6000; t += 100)
            foreach (var h in world.Tick(100, new()).Strikes.Select(s => s.hit).Where(h => h.Skill == Nova && !h.Dot))
                seen.TryAdd(h.Uid, t);
        Assert.IsTrue(seen.ContainsKey(uids[0]), "the mob 476 px out is struck");
        Assert.IsFalse(seen.ContainsKey(uids[1]), "the mob 1000 px out is not: the ring is 550 px");
        Assert.IsTrue(seen[uids[0]] > 700, "not at the first tick: a cloud has to fly out to it");
    }

    // Mist Eruption cannot blow the clouds up before they are a second old (WZ w 1; the zone starts at 640 ms): at 1600 ms (age 960) nothing is picked, no blast, the zone stands; later it does.
    [TestMethod]
    public void Eruption_CannotBlowUpTheCloudsBeforeOneSecond()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 0, (0, 100));
        CastNova(world, NovaAt(30));
        world.TakeZones();
        ZoneRun(world, 1600);
        CastEruptionAfterNova(world, NovaAt(30));
        Assert.AreEqual(0, world.TakeZoneBlasts().Count);
        Assert.AreEqual(0, ZoneRun(world, 800).Count(h => h.Skill == Eruption));
        Assert.AreEqual(1, world.ZonesOn(7).Count);
        Assert.AreEqual(0, world.TakeZones().Count);
        CastEruptionAfterNova(world, NovaAt(30)); // the zone is 1.9 s old now
        Assert.AreEqual(NovaFlight.Clouds, world.TakeZoneBlasts().Count);
    }

    // The edge of the WZ w (1 s): a zone 999 ms old cannot be blown up, one 1000 ms old can (the zone starts at 640 ms: one tick of 1639 ms and one of 1640 ms).
    [TestMethod]
    public void Eruption_TheOneSecondEdge_999Not_1000Yes()
    {
        foreach (var (ms, blasts) in new[] { (1639, 0), (1640, NovaFlight.Clouds) })
        {
            using var assets = new TempAssets();
            var world = NovaWorld(assets, 300, 0, (0, 100));
            CastNova(world, NovaAt(30));
            world.TakeZones();
            Ticks(world, ms);
            Assert.AreEqual(ms - 640, world.ZonesOn(7).Single().AgeMs);
            CastEruptionAfterNova(world, NovaAt(30));
            Assert.AreEqual(blasts, world.TakeZoneBlasts().Count, $"zone age {ms - 640} ms");
        }
    }

    // The blow-up: a blast at each of the 15 clouds' places at the cast, the clouds stop (no more strikes), the judge tick explodes them (the child's damage %, 12 hits each mob at most 3 times) and the zone is gone with
    // a Gone event. The mob in the boxes takes the explosions; the hits are Poison Nova's (its hit art).
    [TestMethod]
    public void Eruption_BlowsUpTheClouds_OneBlastEach_TheMobsTakeTheExplosion_ZoneGone()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 1, (0, 100)); // v 1: the clouds are 100 px a second, round the chest, all 15 boxes overlap the tall mob
        CastNova(world, NovaAt(30));
        var start = world.TakeZones().Single();
        var struck = ZoneRun(world, 1700);
        Assert.AreEqual(12, struck.Count(h => h.Skill == Nova && !h.Dot), "struck once by the clouds");
        CastEruptionAfterNova(world, NovaAt(30));
        var blasts = world.TakeZoneBlasts();
        Assert.AreEqual(NovaFlight.Clouds, blasts.Count);
        Assert.IsTrue(blasts.All(b => b.Skill == Nova && b.Map == 7), "the blast of a cloud plays Poison Nova's own art (c3); a plain mist's blast keeps Mist Eruption's");
        var wz = NovaData(1);
        var expected = Enumerable.Range(0, NovaFlight.Clouds).Select(i => NovaFlight.Center(wz, i, 0, 100, 1060)).ToList(); // the zone is 1060 ms old at the cast (it started at 640, the run is 1700, the tick that ended at 1700 started it with 60 ms)
        for (int i = 0; i < blasts.Count; i++) Assert.AreEqual((i, start.Uid, expected[i]), (blasts[i].Index, blasts[i].Zone, (blasts[i].X, blasts[i].Y)), $"blast {i}: the number of the cloud, the zone, the place of that cloud");
        Assert.AreEqual(0, Ticks(world, 420).Count(h => h.Skill == Nova && !h.Dot), "the clouds are frozen: no more strikes");
        var hits = Ticks(world, 200).Where(h => h.Skill == Nova && !h.Dot).ToList();
        Assert.AreEqual(3 * 12, hits.Count, "one mob in the boxes of all 15 clouds takes at most WZ u (3) explosions of 12 hits");
        var gone = world.TakeZones().Single();
        Assert.AreEqual((start.Uid, true), (gone.Uid, gone.Gone));
        Assert.AreEqual(0, world.ZonesOn(7).Count);
    }

    // The explosion's damage % is the child's at the node's level (675+27*x): level 30 hits harder than level 1 in the WZ ratio (1485 over 702).
    [TestMethod]
    public void Eruption_Explosion_FollowsTheNodeLevel()
    {
        var totals = new List<long>();
        foreach (int level in new[] { 1, 30 })
        {
            using var assets = new TempAssets();
            var world = NovaWorld(assets, 300, 1, (0, 100));
            CastNova(world, NovaAt(level));
            ZoneRun(world, 1700);
            CastEruptionAfterNova(world, NovaAt(level));
            totals.Add(ZoneRun(world, 700).Where(h => h.Skill == Nova && !h.Dot).Sum(h => h.Damage));
        }
        Assert.AreEqual(1485.0 / 702.0, (double)totals[1] / totals[0], 0.05);
    }

    // The child's mobCount (12) is the most mobs one cloud's explosion takes (an explosion is one attack of the child; the user, 2026-12-03: each cloud explodes on its own). The u count is over all the clouds.
    // 20 mobs stand in every cloud's box. u 1: the first cloud takes 12 of them (12 x 12 hits first), the next takes the 8 that are left, and every mob has 12 hits (a cap of 12 for the whole blow-up would leave 8 mobs
    // without a hit). u 3: every mob takes its 3 explosions (36 hits) although no cloud takes more than 12 of them. u 20 (the u cap hides nothing): each of the 15 clouds takes exactly 12 mobs, 15 x 12 x 12 hits in all
    // (without a cap of 12 for each cloud every cloud would take all 20: 15 x 20 x 12).
    [TestMethod]
    public void Eruption_EachCloudTakesAtMost12Mobs_EveryMobIsHitWhenUAllows()
    {
        foreach (int u in new[] { 1, 3, 20 })
        {
            using var assets = new TempAssets();
            var data = NovaData(1);
            data.Common["u"] = SkillFormula.Levels(u.ToString(), 30);
            assets.AddWzSkill(data);
            assets.AddWzSkill(MistEruptionData());
            var world = World(assets, 300, Enumerable.Range(0, 20).Select(i => (i - 10, 100)).ToArray());
            CastNova(world, NovaAt(30));
            ZoneRun(world, 1700);
            CastEruptionAfterNova(world, NovaAt(30));
            var hits = ZoneRun(world, 700).Where(h => h.Skill == Nova && !h.Dot).ToList();
            if (u == 20)
            {
                Assert.AreEqual(15 * 12 * 12, hits.Count, "15 clouds, 12 mobs each, 12 hits each");
                continue;
            }
            var perMob = hits.GroupBy(h => h.Uid).ToList();
            Assert.AreEqual(20, perMob.Count, $"u {u}: every mob is hit");
            Assert.IsTrue(perMob.All(g => g.Count() == u * 12), $"u {u}: every mob takes its {u} explosions of 12 hits");
            if (u == 1) Assert.AreEqual(12, hits.Take(12 * 12).Select(h => h.Uid).Distinct().Count(), "the first cloud takes 12 mobs, not 20");
        }
    }

    // A mob takes at most WZ u (3) explosions however many clouds' boxes it is in: the 15 clouds all round it, 3 x 12 hits (a variant with u 1 would give 12: the number is read from WZ).
    [TestMethod]
    public void Eruption_AMobTakesAtMostThreeExplosions_TheNumberIsWZs()
    {
        foreach (int u in new[] { 3, 1 })
        {
            using var assets = new TempAssets();
            var data = NovaData(1);
            data.Common["u"] = SkillFormula.Levels(u.ToString(), 30);
            assets.AddWzSkill(data);
            assets.AddWzSkill(MistEruptionData());
            var world = World(assets, 300, (0, 100));
            CastNova(world, NovaAt(30));
            ZoneRun(world, 1700);
            CastEruptionAfterNova(world, NovaAt(30));
            Assert.AreEqual(u * 12, ZoneRun(world, 700).Count(h => h.Skill == Nova && !h.Dot), $"u {u}");
        }
    }

    // Every cloud explodes on its own: N clouds over one mob make N separate explosions of 12 segments, each one rolled by itself (the crit and the damage are drawn for every segment of every explosion, none is a
    // copy of another). 15 clouds all over the tall mob with WZ u raised to 20 (so that the cap does not hide any): 15 x 12 hits, and the 15 sets of 12 are not one set repeated. With u 3 the mob takes 3 of them.
    [TestMethod]
    public void Eruption_EachCloudExplodesOnItsOwn_NExplosionsEachRolledByItself()
    {
        foreach (var (u, explosions) in new[] { (20, 15), (3, 3) })
        {
            using var assets = new TempAssets();
            var data = NovaData(1);
            data.Common["u"] = SkillFormula.Levels(u.ToString(), 30);
            assets.AddWzSkill(data);
            assets.AddWzSkill(MistEruptionData());
            var world = World(assets, 300, (0, 100));
            var build = (Steady with { CritPct = 50 }).WithPassive(WzSkillData.LevelKey(Nova), 30); // a crit is rolled for every segment
            world.SkillStrike(7, 0, 100, true, new Random(1), build, Nova, 550, 1);
            ZoneRun(world, 1700);
            world.SkillStrike(7, 0, 100, true, new Random(2), build, Eruption, 125, 1);
            var hits = ZoneRun(world, 700).Where(h => h.Skill == Nova && !h.Dot).ToList();
            Assert.AreEqual(explosions * 12, hits.Count, $"u {u}: one explosion of 12 segments for each cloud over the mob, up to u");
            var sets = Enumerable.Range(0, explosions).Select(k => string.Join(",", hits.Skip(k * 12).Take(12).Select(h => $"{h.Damage}{(h.Crit ? "c" : "")}"))).ToList();
            Assert.IsTrue(sets.Distinct().Count() >= Math.Min(explosions, 3), $"u {u}: the explosions are not copies of one roll ({sets.Distinct().Count()} different of {explosions})");
        }
    }

    // The explosion counts only Poison Nova's own damage (the user, 2026-12-03): Mist Eruption's final damage by the target's DoT layers does not apply to it (a plain mist's blow-up takes it: +20/45/80/125% for 2 to 5
    // layers). The same mob and the same Eruption seed: with 1, 2 and 5 DoT layers on the mob the explosion's total is the same.
    [TestMethod]
    public void Eruption_ExplosionDoesNotDependOnTheTargetsDotLayers()
    {
        long Damage(int extraLayers)
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(NovaData(1));
            assets.AddWzSkill(MistEruptionData());
            for (int i = 0; i < extraLayers; i++) assets.AddWzSkill(DotSkillData(2100001 + i));
            var world = World(assets, 300, (0, 100));
            CastNova(world, NovaAt(30));
            ZoneRun(world, 1700); // the cloud struck the mob: Poison Nova's DoT is its first layer
            for (int i = 0; i < extraLayers; i++)
                world.SkillStrike(7, 0, 100, true, new Random(100 + i), Steady, 2100001 + i, 130, 1); // another skill (of the same caster): another layer
            CastEruptionAfterNova(world, NovaAt(30));
            Assert.AreEqual(1 + extraLayers, world.DotSkills(world.MobsOn(7).Single().Uid).Count(), "the layers are on the mob when it explodes");
            return ZoneRun(world, 700).Where(h => h.Skill == Nova && !h.Dot).Sum(h => h.Damage);
        }
        long oneLayer = Damage(0);
        Assert.IsTrue(oneLayer > 0);
        Assert.AreEqual(oneLayer, Damage(1), "2 DoT layers");
        Assert.AreEqual(oneLayer, Damage(4), "5 DoT layers");
    }

    // A cloud that is gone hits nothing: a mob that comes to the end of the fastest cloud (v 5, 3667 + 700 ms) after it is gone is not hit; before it is gone the same mob is (the clouds are put so that only this
    // cloud's box holds that place: the caster stands 538 px below the floor, the end of that cloud is on the floor 408 px to the side).
    [TestMethod]
    public void Nova_AGoneCloudHitsNothing_AMobThatComesToItsEndLate()
    {
        foreach (var (lateMs, hits) in new[] { (3000, 12), (4600, 0) })
        {
            using var assets = new TempAssets();
            var world = NovaWorld(assets, 50, 0, (2000, 100)); // far from every cloud
            CastNova(world, NovaAt(30), 638);
            Ticks(world, 640 + lateMs);
            world.ShiftMobs(7, 408 - 2000);
            var struck = ZoneRun(world, 2000).Count(h => h.Skill == Nova && !h.Dot);
            Assert.AreEqual(hits, struck, $"the mob came at the zone age {lateMs} ms");
        }
    }

    // Another player's clouds cannot be blown up, as no other player's mist can: no blast, the zone stays.
    [TestMethod]
    public void Eruption_CannotBlowUpAnotherPlayersClouds()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 0, (0, 100));
        CastNova(world, NovaAt(30), attacker: 4);
        world.TakeZones();
        ZoneRun(world, 2600);
        CastEruptionAfterNova(world, NovaAt(30), attacker: 1);
        Assert.AreEqual(0, world.TakeZoneBlasts().Count);
        Assert.AreEqual(0, ZoneRun(world, 800).Count(h => h.Skill == Eruption));
        Assert.AreEqual(1, world.ZonesOn(7).Count);
    }

    // How the others see it: the zone event is sent to the map at the cast (the same event Poison Mist uses), a client that enters later gets the time left and the age (the clouds are drawn from the age), and the
    // caster leaving takes the zone away with a Gone event.
    [TestMethod]
    public void Nova_Sync_ZoneEventAtTheCast_AgeForALateClient_GoneWhenTheCasterLeaves()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 0, (900, 100));
        CastNova(world, NovaAt(30), attacker: 4);
        var start = world.TakeZones().Single();
        ZoneRun(world, 2000);
        var late = world.ZonesOn(7).Single();
        Assert.AreEqual((start.Uid, Nova, 0f, 100f), (late.Uid, late.Skill, late.OriginX, late.Y));
        Assert.IsTrue(late.AgeMs is > 1300 and <= 1400, $"age {late.AgeMs}");
        Assert.AreEqual(NovaFlight.ZoneLifeMs(NovaData()) - late.AgeMs, late.LifeMs);
        world.CancelZones(4);
        var gone = world.TakeZones().Single();
        Assert.AreEqual((start.Uid, true), (gone.Uid, gone.Gone));
        Assert.AreEqual(0, world.ZonesOn(7).Count);
    }

    // A cloud lives its flight and 700 ms more, then it is gone: the five fast clouds (v 5: 3667 + 700 ms) go first, then the v 4 ones (5283 ms), the zone ends when the last (v 3, 6811 ms) is gone. A zone that ends
    // by its time sends nothing (the clients end their copy by the time they were given). A blow-up takes only the clouds that are still there: at the age 4500 ms ten are left.
    [TestMethod]
    public void Nova_ACloudIsGoneAfterItsFlightAndTheLinger_TheZoneEndsWithTheLast_ABlowUpTakesTheOnesLeft()
    {
        using var assets = new TempAssets();
        var world = NovaWorld(assets, 300, 0, (0, 100));
        CastNova(world, NovaAt(30));
        world.TakeZones();
        Ticks(world, 640 + 4500); // the zone is 4500 ms old
        CastEruptionAfterNova(world, NovaAt(30));
        var blasts = world.TakeZoneBlasts();
        var wz = NovaData();
        var left = Enumerable.Range(0, NovaFlight.Clouds).Where(i => 4500 < NovaFlight.LifeMs(wz, i, 0, 100)).ToList(); // the clouds that are still there (not every third one: v 5 is gone)
        Assert.AreEqual(10, blasts.Count);
        CollectionAssert.AreEqual(left, blasts.Select(b => b.Index).ToList(), "the number of a blast is the number of its cloud, not its place in the list");
        CollectionAssert.AreNotEqual(Enumerable.Range(0, 10).ToList(), blasts.Select(b => b.Index).ToList(), "not numbered again from 0");
        foreach (var b in blasts) Assert.AreEqual(NovaFlight.Center(wz, b.Index, 0, 100, 4500), (b.X, b.Y), $"the place of cloud {b.Index}");
        using var assets2 = new TempAssets();
        var world2 = NovaWorld(assets2, 300, 0, (0, 100));
        CastNova(world2, NovaAt(30));
        world2.TakeZones();
        int life = NovaFlight.ZoneLifeMs(NovaData());
        Ticks(world2, 640 + life - 1);
        Assert.AreEqual(1, world2.ZonesOn(7).Count);
        Ticks(world2, 2);
        Assert.AreEqual(0, world2.ZonesOn(7).Count);
        Assert.AreEqual(0, world2.TakeZones().Count);
    }
}
