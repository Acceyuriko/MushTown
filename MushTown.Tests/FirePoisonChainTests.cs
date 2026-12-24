using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Poison Chain (40002.img 400021101, a V skill; T-20261201161936): the cast poisons 2 mobs, the poison stacks and explodes on each mob's own beat, with a cap for each mob and one for the cast. Shares the helpers of
// FirePoisonCombatTests. The numbers are the WZ ones; the cast is at x 0, y 100, facing right; a mob stands at (x, 100).
public partial class FirePoisonCombatTests
{
    private const int Chain = WzSkillData.PoisonChain;
    private const int ChainBlastId = WzSkillData.PoisonChainBlast;

    // Poison Chain as 40002.img writes it: damage 250+10*x on 2 mobs, 4 hits, the box lt(-500,-300) rb(10,200), y 20 s of poison, z 5 layers, w 9 explosions for a mob, u 17 for the cast, MP 1000, cooldown 25, poison.
    // Child 400021102 (the poison): y 1800 ms between two explosions. Child 400021103 (one explosion): 1 mob, 5 hits, damage 150+6*x, u 30+x for each layer after the first. perMob replaces w.
    private static WzSkillData ChainData(int perMob = 9, int total = 17, int spread = 3, int range = 330, int crystalSecs = 5, int bullets = 1)
    {
        var data = new WzSkillData { SkillId = Chain, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true, ElemAttr = "s", AttackDelayMs = 360, Name = "Poison Chain" };
        foreach (var (key, formula) in new[] { ("mpCon", "1000"), ("cooltime", "25"), ("damage", "250+10*x"), ("mobCount", "2"), ("attackCount", "4"), ("u", total.ToString()), ("x", "3"), ("s2", crystalSecs.ToString()), ("y", "20"), ("z", "5"), ("v", "5"), ("q", "150+6*x"), ("s", "30+x"), ("w", perMob.ToString()) })
            data.Common[key] = SkillFormula.Levels(formula, data.MaxLevel);
        data.Vectors["lt"] = new[] { -500, -300 };
        data.Vectors["rb"] = new[] { 10, 200 };
        var mark = new WzSkillData { SkillId = WzSkillData.PoisonChainMark, MaxLevel = 30, Kind = 2, ElemAttr = "s" };
        foreach (var (key, formula) in new[] { ("x", spread.ToString()), ("time", "20"), ("y", "1800"), ("range", range.ToString()), ("bulletCount", bullets.ToString()), ("u", "9") })
            mark.Common[key] = SkillFormula.Levels(formula, mark.MaxLevel);
        var blast = new WzSkillData { SkillId = ChainBlastId, MaxLevel = 30, Kind = 0, ElemAttr = "s" };
        foreach (var (key, formula) in new[] { ("mobCount", "1"), ("attackCount", "5"), ("u", "30+x"), ("damage", "150+6*x") })
            blast.Common[key] = SkillFormula.Levels(formula, blast.MaxLevel);
        data.Children.Add(mark);
        data.Children.Add(blast);
        return data;
    }

    private static Build ChainAt(int level) => (Steady with { CritPct = 0 }).WithPassive(WzSkillData.LevelKey(Chain), level);

    private static MobWorld ChainWorld(TempAssets assets, int perMob = 9, params int[] mobXs)
    {
        assets.AddWzSkill(ChainData(perMob));
        return World(assets, 100, mobXs.Select(x => (x, 100)).ToArray());
    }

    private static void CastChain(MobWorld world, Build build, int attacker = 1) =>
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Chain, (int)ChainData().Value("damage", build), attacker);

    // What a run of the world gave: each hit and each poison event with the ms since the cast it came in (a tick is 100 ms).
    private sealed class ChainLog
    {
        public readonly List<(int T, MobWorld.Hit Hit)> Hits = new();
        public readonly List<(int T, ChainPoisonEvent Event)> Events = new();
        public readonly List<(int T, ChainCrystalEvent Event)> Crystals = new();
        public int Now;

        public void Run(MobWorld world, int ms)
        {
            for (int t = 0; t < ms; t += 100)
            {
                Now += 100;
                foreach (var s in world.Tick(100, new()).Strikes) Hits.Add((Now, s.hit));
                foreach (var e in world.Events.Take<ChainPoisonEvent>()) Events.Add((Now, e));
                foreach (var e in world.Events.Take<ChainCrystalEvent>()) Crystals.Add((Now, e));
            }
        }

        public List<MobWorld.Hit> Blasts(int uid) => Hits.Where(h => h.Hit.Skill == ChainBlastId && h.Hit.Uid == uid).Select(h => h.Hit).ToList();

        public List<int> BlastTimes(int uid) => Events.Where(e => e.Event.Uid == uid && e.Event.Blast == 1).Select(e => e.T).ToList();
    }

    // The numbers at the level of the node, the children at the parent's level (they are not in the Build); the traits say it is a plain active skill.
    [TestMethod]
    public void Chain_NumbersAtTheNodeLevel_Traits()
    {
        var data = ChainData();
        Assert.AreEqual((260.0, 400.0, 550.0), (data.Value("damage", ChainAt(1)), data.Value("damage", ChainAt(15)), data.Value("damage", ChainAt(30))));
        var blast = data.Children.Single(k => k.SkillId == ChainBlastId);
        Assert.AreEqual((156.0, 240.0, 330.0), (blast.Value("damage", 1), blast.Value("damage", 15), blast.Value("damage", 30)));
        Assert.AreEqual((31.0, 45.0, 60.0), (blast.Value("u", 1), blast.Value("u", 15), blast.Value("u", 30)));
        Assert.AreEqual((1000.0, 25.0, 2.0, 4.0, 20.0, 5.0, 9.0, 17.0), (data.Value("mpCon", 30), data.Value("cooltime", 30), data.Value("mobCount", 30), data.Value("attackCount", 30), data.Value("y", 30), data.Value("z", 30), data.Value("w", 30), data.Value("u", 30)));
        Assert.AreEqual(SkillTraits.None, SkillRegistry.Default.Find(Chain)!.Traits);
        Assert.IsTrue(SkillRegistry.Default.Find(Chain)!.Export.HasActionScript, "the body plays the WZ action");
    }

    // One explosion's damage %: the base and one bonus for each layer after the first; a mob has 1 layer at first, one more after each explosion, at most z.
    [TestMethod]
    public void Chain_Pct_OneBonusForEachLayerAfterTheFirst_CappedAtZ()
    {
        CollectionAssert.AreEqual(new[] { 156, 187, 218, 249, 280, 280, 280, 280, 280 }, Enumerable.Range(0, 9).Select(done => ChainPoison.Pct(156, 31, 5, done)).ToArray());
        CollectionAssert.AreEqual(new[] { 330, 390, 450, 450 }, Enumerable.Range(0, 4).Select(done => ChainPoison.Pct(330, 60, 3, done)).ToArray(), "z 3: the third layer is the last");
    }

    // Only the cast's own hit (and the meteor it sets off) is a hit of the player: a Zakum arm lets go of its held one for it. The timed explosions, the additional one, and the meteors
    // they set off are not (T-20261222220539, user 2026-12-24).
    [TestMethod]
    public void Chain_OnlyTheCastsOwnHit_IsStruck_NotItsExplosions()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorPassiveData());
        var world = ChainWorld(assets, 17, 50);
        var struck = new List<(int T, int Attacker)>();
        var log = new ChainLog();
        typeof(HitPipeline).GetProperty(nameof(HitPipeline.Struck))!.SetValue(world.Pipeline, (Action<Mob, int>)((_, attacker) => struck.Add((log.Now, attacker))));
        CastChain(world, ChainAt(30).WithPassive(MeteorPassive.Prop, 100));
        log.Run(world, 40_000);
        Assert.IsTrue(log.Events.Count(e => e.Event.Blast == 1) > 1, "it exploded on the beat");
        Assert.AreEqual(1, log.Events.Count(e => e.Event.Blast == 2), "and once more at the end");
        Assert.IsTrue(log.Hits.Count(h => h.Hit.Skill == WzSkillData.MeteorPassive) > 1, "the explosions set off meteors too");
        Assert.AreEqual(2, struck.Count, "the cast and its meteor: " + string.Join(" ", struck));
        Assert.IsTrue(struck.All(s => s.Attacker == 1));
    }

    // The cast: the generic box round the caster judges at the attack frame (360 ms and a tick), the 2 nearest mobs take 4 hits each, the third takes none; each of the 2 is poisoned with 1 layer.
    [TestMethod]
    public void Chain_Cast_TwoNearestMobs_4Hits_Poisoned_NoHitBefore()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 150, 50, 100);
        var uids = world.MobsOn(7).Select(m => (m.X, m.Uid)).ToDictionary(t => (int)t.X, t => t.Uid);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 400);
        Assert.AreEqual(0, log.Hits.Count, "nothing before the attack frame");
        Assert.AreEqual(0, log.Events.Count);
        log.Run(world, 100);
        foreach (int x in new[] { 50, 100 })
        {
            var hits = log.Hits.Where(h => h.Hit.Uid == uids[x]).ToList();
            Assert.AreEqual(4, hits.Count, $"the mob at {x}: attackCount 4");
            Assert.IsTrue(hits.All(h => h.Hit.Skill == Chain && h.T == 500));
        }
        Assert.AreEqual(0, log.Hits.Count(h => h.Hit.Uid == uids[150]), "the third mob is not picked: mobCount 2");
        CollectionAssert.AreEquivalent(new[] { new ChainPoisonEvent(uids[50], 1, 0, 1), new ChainPoisonEvent(uids[100], 1, 0, 1) }, log.Events.Select(e => e.Event).ToList());
    }

    // Each mob explodes on its own beat: the first 1800 ms after the cast began (the poison landed at 500 ms, so 1300 ms after the landing; the video), then every 1800 ms: 5 hits of the child's id, on that mob only. Up to 1800 ms only the 2 mobs the cast poisoned are hit: the third takes no hit (the spread poisons it at 1800 ms; its own first explosion is a beat later).
    [TestMethod]
    public void Chain_Explosion_OnTheBeat_5Hits_OnlyThePoisonedMob()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 150, 50, 100);
        var uids = world.MobsOn(7).Select(m => (m.X, m.Uid)).ToDictionary(t => (int)t.X, t => t.Uid);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1700);
        Assert.AreEqual(0, log.Hits.Count(h => h.Hit.Skill == ChainBlastId), "nothing at 1700 ms: the first beat is 1800 ms after the cast began");
        log.Run(world, 100);
        foreach (int x in new[] { 50, 100 })
        {
            var blasts = log.Hits.Where(h => h.Hit.Skill == ChainBlastId && h.Hit.Uid == uids[x]).ToList();
            Assert.AreEqual(5, blasts.Count, $"the mob at {x}: the child's attackCount 5");
            Assert.IsTrue(blasts.All(h => h.T == 1800));
        }
        Assert.AreEqual(0, log.Hits.Count(h => h.Hit.Uid == uids[150] && h.T > 500));
        Assert.AreEqual(2, log.Events.Count(e => e.Event.Blast == 1 && e.T == 1800 && e.Event.Layers == 2), "each explosion tells the clients: 2 layers now");
    }

    // The layers and the damage: 1 layer at first, one more after each explosion, up to z (5); the explosion's damage is the base plus u (30+x) for each layer after the first, so the sums of the 5 hits follow 156, 187, 218, 249, 280, 280, 280 %
    // at node level 1 (a crit-free build with full mastery rolls one number for a given %).
    [TestMethod]
    public void Chain_Layers_GrowToFive_DamageFollowsThem()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 100);
        CastChain(world, ChainAt(1));
        var log = new ChainLog();
        log.Run(world, 1800 * 7 + 100);
        int uid = world.MobsOn(7).Single().Uid;
        var blasts = log.Blasts(uid);
        Assert.AreEqual(35, blasts.Count, "7 explosions of 5 hits");
        var sums = Enumerable.Range(0, 7).Select(k => blasts.Skip(k * 5).Take(5).Sum(h => h.Damage)).ToList();
        var expected = new[] { 156, 187, 218, 249, 280, 280, 280 };
        for (int k = 0; k < 7; k++)
            Assert.AreEqual(sums[0] * expected[k] / 156.0, sums[k], sums[0] * 0.01, $"explosion {k + 1}: {expected[k]}%");
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 5, 5, 5 }, log.Events.Where(e => e.Event.Uid == uid).Select(e => e.Event.Layers).ToList(), "the layers: 1 at the landing, then after each explosion, at most 5");
    }

    // The numbers follow the node's level, the children's too (the trap: a child read with the Build would read its max level): the explosion at node level 1 is 156% and at 30 it is 330%.
    [TestMethod]
    public void Chain_ExplosionAndCast_FollowTheNodeLevel()
    {
        long First(int level, bool explosion)
        {
            using var assets = new TempAssets();
            var world = ChainWorld(assets, 9, 100);
            CastChain(world, ChainAt(level));
            var log = new ChainLog();
            log.Run(world, 1800 + 100);
            return log.Hits.Where(h => explosion ? h.Hit.Skill == ChainBlastId : h.Hit.Skill == Chain).Sum(h => h.Hit.Damage);
        }
        double castRatio = First(1, false) / (double)First(30, false);
        double blastRatio = First(1, true) / (double)First(30, true);
        Assert.AreEqual(260 / 550.0, castRatio, 0.01);
        Assert.AreEqual(156 / 330.0, blastRatio, 0.01);
    }

    // One mob explodes at most w (9) times: 9 explosions of 5 hits, then no more; its poison stays until the end of its 20 s and goes then (no final explosion: the cast's 17 are not used up with 9).
    [TestMethod]
    public void Chain_OneMob_ExplodesNineTimes_ThePoisonStaysUntil20s()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 100);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 500 + 20000 + 500);
        int uid = world.MobsOn(7).Single().Uid;
        Assert.AreEqual(45, log.Blasts(uid).Count, "9 explosions of 5 hits");
        var times = log.BlastTimes(uid);
        Assert.AreEqual(9, times.Count);
        Assert.AreEqual(1800 * 9, times.Last(), "the ninth at 16.2 s after the cast began");
        Assert.AreEqual(0, log.Events.Count(e => e.Event.Blast == 2), "no additional explosion");
        var gone = log.Events.Single(e => e.Event.Layers == 0);
        Assert.AreEqual(500 + 20000, gone.T, "the poison goes 20 s after it landed");
    }

    // The poison itself lasts WZ y (20) s: with no cap in the way (w 99) the mob explodes while it is poisoned (11 beats of 1800 ms fit in 20 s) and not after.
    [TestMethod]
    public void Chain_ThePoisonEnds_After20s_NoExplosionAfter()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ChainData(99, 17, bullets: 0)); // bulletCount 0: the crystals its explosions leave (nobody else is near) take nobody, so the poison is not given again when it runs out (that is Chain_APoisonThatRanOut_CanBePoisonedAgain)
        var world = World(assets, 100, new[] { (100, 100) });
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 500 + 24000);
        int uid = world.MobsOn(7).Single().Uid;
        Assert.AreEqual(11, log.BlastTimes(uid).Count, "1800 ms * 11 = 19.8 s <= 20 s");
        Assert.AreEqual(1800 * 11, log.BlastTimes(uid).Last());
        Assert.AreEqual(500 + 20000, log.Events.Single(e => e.Event.Layers == 0).T);
    }

    // The cast explodes at most u (17) times over all its mobs: 2 mobs, 9 + 8, the 17th is the first mob's ninth; then every mob that lives takes one additional explosion (the last art, not counted), and all the poison is gone at once.
    [TestMethod]
    public void Chain_TwoMobs_17InAll_ThenOneAdditionalExplosionEach_AllPoisonGoneAtOnce()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 50, 100);
        var near = world.MobsOn(7).Single(m => m.X < 70).Uid;
        var far = world.MobsOn(7).Single(m => m.X > 70).Uid;
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 500 + 20000 + 500);
        Assert.AreEqual(9, log.BlastTimes(near).Count, "the nearer mob explodes first in each round: its ninth is the 17th");
        Assert.AreEqual(8, log.BlastTimes(far).Count);
        Assert.AreEqual(17, log.Events.Count(e => e.Event.Blast == 1));
        int lastT = 1800 * 9;
        var final = log.Events.Where(e => e.Event.Blast == 2).ToList();
        CollectionAssert.AreEquivalent(new[] { near, far }, final.Select(e => e.Event.Uid).ToList(), "one additional explosion each");
        Assert.IsTrue(final.All(e => e.T == lastT));
        Assert.AreEqual(45 + 5, log.Blasts(near).Count, "9 explosions and the additional one, 5 hits each");
        Assert.AreEqual(40 + 5, log.Blasts(far).Count);
        var gone = log.Events.Where(e => e.Event.Layers == 0).ToList();
        Assert.AreEqual(2, gone.Count);
        Assert.IsTrue(gone.All(e => e.T == lastT), "the poison is gone from every mob at once");
        Assert.IsTrue(log.Hits.All(h => h.T <= lastT), "nothing after");
    }

    // The total is kept on one coarse step too (a lag spike): with w 99 each mob has 11 beats due in a step of 19.9 s, and the cast still stops at 17 (11 for the first mob, 6 for the second), then the additional explosions.
    [TestMethod]
    public void Chain_ACoarseStep_StillStopsAtTheCastTotal()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 99, 50, 100);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 500);
        world.Events.Take<ChainPoisonEvent>();
        world.Tick(19900, new());
        var events = world.Events.Take<ChainPoisonEvent>();
        Assert.AreEqual(17, events.Count(e => e.Blast == 1));
        Assert.AreEqual(2, events.Count(e => e.Blast == 2));
        Assert.AreEqual(2, events.Count(e => e.Layers == 0));
    }

    // The poison event on the wire: message 54, the mob's uid, the layers and the kind of explosion (one byte each), the caster; it comes back the same.
    [TestMethod]
    public void ChainPoisonEvent_Wire_RoundTrips()
    {
        var e = new ChainPoisonEvent(4004, 3, 1, 9);
        string hex = Convert.ToHexString(Net.Frame(e)[4..]);
        Assert.AreEqual("36A40F00000301" + "09000000", hex);
        Assert.AreEqual(IWorldEvent.Everyone, ((IWorldEvent)e).Audience);
        Assert.AreEqual(e, ChainPoisonEvent.Decode(new BinaryReader(new MemoryStream(Convert.FromHexString(hex), 1, hex.Length / 2 - 1))));
    }

    // A mob the cast's 4 hits kill is not poisoned; a poisoned mob that dies loses its poison at once (its layers go to 0) and nothing else is hit by it.
    [TestMethod]
    public void Chain_ADeadMob_HasNoPoison()
    {
        long castSum, explosionSum;
        using (var assets = new TempAssets())
        {
            var probe = ChainWorld(assets, 9, 100);
            CastChain(probe, ChainAt(30));
            var log = new ChainLog();
            log.Run(probe, 1800 + 100);
            castSum = log.Hits.Where(h => h.Hit.Skill == Chain).Sum(h => h.Hit.Damage);
            explosionSum = log.Hits.Where(h => h.Hit.Skill == ChainBlastId).Sum(h => h.Hit.Damage);
        }
        // hp below the cast: the 4 hits kill the mob, nothing is poisoned
        using (var assets = new TempAssets())
        {
            assets.AddWzSkill(ChainData());
            assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
            assets.AddMob(100000, castSum / 2, 0.1, 0, speed: 1, level: 200, bodyH: 100);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            world.Lives.Single().HomeX = 100000; // its 2 s respawn stays out of the chain's reach
            CastChain(world, ChainAt(30));
            var log = new ChainLog();
            log.Run(world, 3000);
            Assert.AreEqual(4, log.Hits.Count(h => h.Hit.Skill == Chain));
            Assert.AreEqual(0, log.Events.Count, "no poison on a dead mob");
            Assert.AreEqual(0, log.Crystals.Count, "and no crystal: the cast hit a mob, but none is left to take the poison (a known edge)");
        }
        // hp above the cast and below the cast plus the first explosion: the explosion kills it, the poison goes at once
        using (var assets = new TempAssets())
        {
            assets.AddWzSkill(ChainData());
            assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
            assets.AddMob(100000, castSum + explosionSum / 2, 0.1, 0, speed: 1, level: 200, bodyH: 100);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            world.Lives.Single().HomeX = 100000; // its 2 s respawn stays out of the chain's reach
            CastChain(world, ChainAt(30));
            var log = new ChainLog();
            log.Run(world, 6000);
            Assert.AreEqual(5, log.Hits.Count(h => h.Hit.Skill == ChainBlastId), "the first explosion is the only one");
            Assert.AreEqual(0, world.MobsOn(7).Count(m => m.Hp > 0 && m.X < 1000)); // the respawn is far away
            CollectionAssert.AreEqual(new[] { 1, 0 }, log.Events.Where(e => e.Event.Blast == 0).Select(e => e.Event.Layers).ToList(), "poison on, then off when it died");
        }
    }

    // A caster that leaves the map (CancelBalls) takes the poison away: the layers go to 0 on every mob, no explosion comes.
    [TestMethod]
    public void Chain_TheCasterLeaves_ThePoisonGoes()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 100);
        CastChain(world, ChainAt(30), attacker: 1);
        var log = new ChainLog();
        log.Run(world, 1000);
        world.CancelBalls(1);
        log.Run(world, 4000);
        Assert.AreEqual(0, log.Hits.Count(h => h.Hit.Skill == ChainBlastId));
        CollectionAssert.AreEqual(new[] { 1, 0 }, log.Events.Select(e => e.Event.Layers).ToList());
    }

    // Two casts are two ChainPoison objects with their own budgets: two casters on the same 2 mobs each explode 17 times and each gets its additional explosions (2 mobs), none is taken from the other.
    [TestMethod]
    public void Chain_TwoCasters_EachHasTheOwnBudgetOf17()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 50, 100);
        CastChain(world, ChainAt(30), attacker: 1);
        CastChain(world, ChainAt(30), attacker: 2);
        var log = new ChainLog();
        log.Run(world, 500 + 20000 + 500);
        Assert.AreEqual(34, log.Events.Count(e => e.Event.Blast == 1), "17 for each cast");
        Assert.AreEqual(4, log.Events.Count(e => e.Event.Blast == 2), "2 additional explosions for each cast");
        Assert.AreEqual((34 + 4) * 5, log.Hits.Count(h => h.Hit.Skill == ChainBlastId));
    }

    // ---- The spread and the crystal (A4b, T-20261201161937) ----
    // The cast is at x 0 facing right: its box (WZ lt(-500,-300) rb(10,200), mirrored) holds the mobs between x 0 and 500, the 2 nearest are poisoned. The spread searches round the poisoned mob, 330 px from the middle
    // of a body to the middle of a body (the mobs here are 100 px tall and stand on y 100: the middle is y 50), the nearest first, 3 at most.

    private static Dictionary<int, int> ChainUids(MobWorld world) => world.MobsOn(7).ToDictionary(m => (int)m.X, m => m.Uid);

    private static void Kill(MobWorld world, int uid) => world.Lives.Single(m => m.Uid == uid).Hp = 0;

    private static IEnumerable<int> Landed(ChainLog log, int kind) => log.Events.Where(e => e.Event.Blast == kind && e.Event.Layers == 1).Select(e => e.Event.Uid);

    // After the first explosion of the poisoned mob, the poison goes to the nearest 3 mobs round IT (1 layer each, the spread kind 3), not to the 4th (in range, farther), nor to one that is far from it (out of range), nor
    // to one that is near the caster and far from the mob: the search is not round the caster. The mob at 450 is the only one in the cast's box.
    [TestMethod]
    public void Chain_AnExplosion_SpreadsToTheNearest3_RoundThePoisonedMob()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450, 520, 560, 600, 650, 900, -100);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1700);
        CollectionAssert.AreEqual(new[] { uids[450] }, log.Events.Select(e => e.Event.Uid).ToList(), "only the mob in the box is poisoned by the cast");
        Assert.AreEqual(0, log.Crystals.Count, "the cast hit a mob: no crystal");
        log.Run(world, 100);
        CollectionAssert.AreEqual(new[] { uids[520], uids[560], uids[600] }, Landed(log, 3).ToList(), "the 3 nearest to the mob at 450");
        Assert.AreEqual(0, log.Crystals.Count, "the explosion found mobs: no crystal");
        Assert.IsTrue(log.Events.Where(e => e.Event.Blast == 3).All(e => e.T == 1800));
        foreach (int x in new[] { 650, 900, -100 })
            Assert.IsFalse(log.Events.Any(e => e.Event.Uid == uids[x]), $"the mob at {x} is not poisoned");
    }

    // The spread count and the range are read from the data (child 102 x and range), not written in the code: 2 and 200 give 2 mobs (not 3: the third nearest is in range) and not the mob 250 px away (in the 330 of the default).
    [TestMethod]
    public void Chain_SpreadCountAndRange_AreTheDatas()
    {
        using var count = new TempAssets();
        count.AddWzSkill(ChainData(9, 17, spread: 2, range: 200));
        var world = World(count, 100, new[] { 450, 520, 560, 600 }.Select(x => (x, 100)).ToArray());
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1900);
        CollectionAssert.AreEqual(new[] { uids[520], uids[560] }, Landed(log, 3).ToList(), "x 2");
        using var range = new TempAssets();
        range.AddWzSkill(ChainData(9, 17, spread: 3, range: 200));
        world = World(range, 100, new[] { 450, 520, 700 }.Select(x => (x, 100)).ToArray());
        uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        log = new ChainLog();
        log.Run(world, 1900);
        CollectionAssert.AreEqual(new[] { uids[520] }, Landed(log, 3).ToList(), "range 200: the mob at 700 is 250 away");
    }

    // The crystal's time is the data's s2 (3 s here, not 5).
    [TestMethod]
    public void Chain_CrystalTime_IsTheDatas()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ChainData(9, 17, crystalSecs: 3));
        var world = World(assets, 100, new[] { (450, 100) });
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1000);
        Kill(world, uids[450]);
        log.Run(world, 3200);
        Assert.AreEqual((1100, 1), (log.Crystals[0].T, log.Crystals[0].Event.State));
        Assert.AreEqual((4100, 0), (log.Crystals[1].T, log.Crystals[1].Event.State), "3 s after it came up");
        Assert.IsTrue(log.Crystals.All(c => c.Event.Attacker == 1), "the crystal names its caster, when it comes up and when it goes");
    }

    // A mob the spread poisoned explodes one beat (1800 ms) after it was poisoned; its explosions are the ones of any poisoned mob, and they spread on: the mob at 520 reaches the mob at 800 (280 px) at its own explosion, which the mob at 450 (350 px away) cannot.
    [TestMethod]
    public void Chain_ASpreadMob_ExplodesOneBeatLater_AndSpreadsOn()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450, 520, 800, -100);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 3700);
        CollectionAssert.AreEqual(new[] { 1800, 3600 }, log.BlastTimes(uids[450]).Take(2).ToList());
        Assert.AreEqual(3600, log.BlastTimes(uids[520]).First(), "poisoned at 1800, its first explosion one beat after");
        Assert.AreEqual(0, log.Crystals.Count(c => c.T <= 1800), "the first spread found one mob (fewer than 3): no crystal");
        Assert.AreEqual(5, log.Blasts(uids[520]).Count, "5 hits");
        Assert.IsFalse(log.Events.Any(e => e.Event.Uid == uids[-100]));
        Assert.IsFalse(log.Events.Any(e => e.Event.Uid == uids[800] && e.T < 3600), "the mob at 450 does not reach it");
        Assert.IsTrue(log.Events.Any(e => e.Event.Uid == uids[800] && e.Event.Blast == 3 && e.T == 3600), "the mob at 520 does, when it explodes");
    }

    // An explosion that finds nobody to take the poison leaves a crystal at the middle of the body of the mob that exploded; the mob lives on (the crystal does not poison a mob the cast has poisoned). It goes 5 s after it came up.
    [TestMethod]
    public void Chain_AnExplosion_WithNobodyToTakeIt_LeavesACrystalOnTheMob()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450);
        var x = world.Lives.Single().X;
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1700);
        Assert.AreEqual(0, log.Crystals.Count);
        log.Run(world, 100);
        Assert.AreEqual((1800, 1, 7, 50f), (log.Crystals.Single().T, log.Crystals[0].Event.State, log.Crystals[0].Event.Map, log.Crystals[0].Event.Y));
        Assert.AreEqual(x, log.Crystals[0].Event.X, 2f, "on the mob (it walks about 1 px a second)");
        log.Run(world, 5000);
        var end = log.Crystals.Single(c => c.Event.State == 0 && c.Event.Uid == log.Crystals[0].Event.Uid);
        Assert.AreEqual(1800 + 5000, end.T);
        Assert.AreEqual(0, log.Events.Count(e => e.Event.Blast == 3), "nobody was poisoned by the crystal");
    }

    // A cast that hits no mob leaves a crystal at the middle of the caster's body (the feet 100 minus half of ChainPoison.CasterBodyH, 75: 未核实) and poisons nobody; it goes 5 s after it came up (500 ms: the cast's landing).
    [TestMethod]
    public void Chain_ACastThatHitsNoMob_LeavesACrystalAtTheCaster()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 900); // out of the box (the box reaches 500 px ahead) and out of the 330 round the caster
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 600);
        Assert.AreEqual(0, log.Events.Count, "no mob is poisoned");
        var up = log.Crystals.Single();
        Assert.AreEqual((500, 1, 7, 0f, 62.5f), (up.T, up.Event.State, up.Event.Map, up.Event.X, up.Event.Y));
        log.Run(world, 5000);
        Assert.AreEqual((5500, 0, up.Event.Uid), (log.Crystals[1].T, log.Crystals[1].Event.State, log.Crystals[1].Event.Uid), "5 s after it came up");
        Assert.AreEqual(2, log.Crystals.Count);
    }

    // The crystal of a cast that hit nothing is a crystal like the others: a mob within the range of it (here one behind the caster, outside the box) takes the poison from it and it goes (state 2).
    [TestMethod]
    public void Chain_ACastThatHitsNoMob_TheCrystalPoisonsAMobBehindHim()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, -200);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 700);
        Assert.AreEqual((500, 1), (log.Crystals[0].T, log.Crystals[0].Event.State));
        Assert.AreEqual((500, 2), (log.Crystals[1].T, log.Crystals[1].Event.State), "it comes up and spreads in the tick of the cast");
        CollectionAssert.AreEqual(new[] { uids[-200] }, Landed(log, 3).ToList());
    }

    // A poison that ran out (20 s: Leave) can be given again: the mob has 1 layer again and its explosions are counted anew (w 11: it had made 11 and stood to the end of its poison), and the cast's total still caps (24 here: the
    // 24th explosion wipes everything). The crystals take nobody here (bulletCount 0): the poison comes back by the spread of the other mob's explosion.
    [TestMethod]
    public void Chain_APoisonThatRanOut_CanBePoisonedAgain()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ChainData(11, 24, bullets: 0));
        var world = World(assets, 100, new[] { (450, 100), (520, 100) });
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 27000);
        var a = log.Events.Where(e => e.Event.Uid == uids[450]).ToList();
        Assert.AreEqual(11, a.Count(e => e.Event.Blast == 1 && e.T < 20500), "11 explosions of the first poison (w 11)");
        Assert.AreEqual(20500, a.First(e => e.Event.Layers == 0).T, "its poison ran out");
        Assert.AreEqual((21600, 1, 3), a.Where(e => e.T > 20500).Select(e => (e.T, e.Event.Layers, e.Event.Blast)).First(), "the other mob's 11th explosion gives it back: 1 layer");
        var after = a.Where(e => e.T > 21600 && e.Event.Blast == 1).Select(e => (e.T, e.Event.Layers)).ToList();
        CollectionAssert.AreEqual(new[] { (23400, 2), (25200, 3) }, after, "it explodes again (the count is new), one layer more each time");
        Assert.AreEqual(1, log.Events.Count(e => e.Event.Uid == uids[450] && e.Event.Blast == 2 && e.T == 25200), "the 24th explosion of the cast: the additional one and the end of everything");
        Assert.AreEqual(0, log.Events.Count(e => e.T > 25200), "nothing after");
    }

    // The damage of the cast and of one explosion of a mob with 1 layer (the sums of their hits), to give a mob the HP that the explosion kills.
    private static (long Cast, long Blast) ChainSums()
    {
        using var assets = new TempAssets();
        var probe = ChainWorld(assets, 9, 100);
        CastChain(probe, ChainAt(30));
        var log = new ChainLog();
        log.Run(probe, 1800 + 100);
        return (log.Hits.Where(h => h.Hit.Skill == Chain).Sum(h => h.Hit.Damage), log.Hits.Where(h => h.Hit.Skill == ChainBlastId).Sum(h => h.Hit.Damage));
    }

    // A mob the explosion kills spreads the poison once (for its death, not twice: the explosion's spread and the death's), and with nobody near leaves one crystal, not two. The mob at 450 has the HP that its first explosion kills; the
    // 4 mobs near it are the ones the spread can reach (3 of them).
    [TestMethod]
    public void Chain_AMobTheExplosionKilled_SpreadsOnce_AndLeavesOneCrystal()
    {
        var (cast, blast) = ChainSums();
        foreach (var near in new[] { new[] { 520, 560, 600, 650 }, Array.Empty<int>() })
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(ChainData());
            assets.AddMap(7, "[" + string.Join(",", new[] { """{"MobId":100000,"X":450,"Cy":100}""" }.Concat(near.Select(x => $$"""{"MobId":100001,"X":{{x}},"Cy":100}"""))) + "]", Floor);
            assets.AddMob(100000, cast + blast / 2, 0.1, 0, speed: 1, level: 200, bodyH: 100);
            assets.AddMob(100001, 1_000_000_000, 0.1, 0, speed: 1, level: 200, bodyH: 100);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            world.Lives.Single(m => m.MobId == 100000).HomeX = 100000; // its 2 s respawn stays out of reach
            int dying = ChainUids(world)[450];
            CastChain(world, ChainAt(30));
            var log = new ChainLog();
            log.Run(world, 2200);
            Assert.AreEqual(5, log.Hits.Count(h => h.Hit.Skill == ChainBlastId && h.Hit.Uid == dying), "the explosion killed it");
            Assert.AreEqual(Math.Min(3, near.Length), Landed(log, 3).Count(), near.Length > 0 ? "one spread: 3 of the 4 near" : "nobody near");
            Assert.AreEqual(near.Length > 0 ? 0 : 1, log.Crystals.Count(c => c.Event.State == 1 && c.T <= 2200), near.Length > 0 ? "found mobs: no crystal" : "one crystal, not two");
        }
    }

    // The two ways a mob has no box: it cannot be touched (the Zakum body under ground or in the air), or the frame it is in has none.
    private static void TakeBox(Mob mob, bool frame, bool gone)
    {
        if (frame) mob.Pose = gone ? MobPoseTests.NoBox() : null;
        else mob.Untouchable = gone;
    }

    // A mob with no box is not blown up: the beat that falls then counts nothing, adds no layer and spreads nothing; the next one comes on the beat.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Chain_AMobWithNoBox_IsNotBlownUp_AndTheBeatIsNotCounted(bool frame)
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 50);
        int uid = ChainUids(world)[50];
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1000);
        var mob = world.Lives.Single(m => m.Uid == uid);
        TakeBox(mob, frame, true);
        log.Run(world, 1500); // the beat at 1800 ms
        Assert.AreEqual(0, log.Blasts(uid).Count);
        Assert.AreEqual(0, log.BlastTimes(uid).Count);
        Assert.AreEqual(0, log.Crystals.Count, "no explosion, no spread, no crystal");
        TakeBox(mob, frame, false);
        log.Run(world, 17_500); // to 20 s: the poison is still on
        CollectionAssert.AreEqual(Enumerable.Range(2, 9).Select(n => n * 1800).ToList(), log.BlastTimes(uid), "the 9 of its own are all still to come");
    }

    // The additional explosion at the end of the cast leaves a mob with no box out too.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Chain_TheAdditionalExplosion_LeavesOutAMobWithNoBox(bool frame)
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 50, 100);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 15_000); // 8 beats of both: 16 of the 17
        TakeBox(world.Lives.Single(m => m.Uid == uids[100]), frame, true);
        log.Run(world, 2000); // the 17th is the other mob's
        CollectionAssert.AreEqual(new[] { uids[50] }, log.Events.Where(e => e.Event.Blast == 2).Select(e => e.Event.Uid).ToList());
    }

    // A mob that is already poisoned by the cast takes no spread: the 2 mobs of the cast, near each other, explode with no spread and no third mob to poison; each finds nobody, so each leaves a crystal on itself.
    [TestMethod]
    public void Chain_Spread_SkipsTheMobsThePoisonHas()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 50, 100);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 2000);
        Assert.AreEqual(0, log.Events.Count(e => e.Event.Blast == 3));
        CollectionAssert.AreEqual(new[] { (1800, 1), (1800, 1) }, log.Crystals.Select(c => (c.T, c.Event.State)).ToList(), "each of the 2 explosions finds nobody: a crystal each");
    }

    // A poisoned mob that dies: its poison goes and spreads from where it stood to the nearest 3 (one layer each); nothing comes up as a crystal.
    [TestMethod]
    public void Chain_ADeadMob_SpreadsFromWhereItStood()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450, 520, 560, 600, 650);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1000);
        Kill(world, uids[450]);
        log.Run(world, 100);
        CollectionAssert.AreEqual(new[] { uids[520], uids[560], uids[600] }, Landed(log, 3).ToList());
        Assert.IsTrue(log.Events.Where(e => e.Event.Blast == 3).All(e => e.T == 1100));
        Assert.IsTrue(log.Events.Any(e => e.Event.Uid == uids[450] && e.Event.Layers == 0 && e.T == 1100), "its own poison goes");
        Assert.AreEqual(0, log.Crystals.Count);
    }

    // A poisoned mob that dies with nobody near to take the poison: a crystal comes up at the middle of its body, and goes at the end of its s2 (5) s with no spread (state 0).
    [TestMethod]
    public void Chain_ADeadMob_WithNobodyNear_LeavesACrystalFor5s()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1000);
        float x = world.Lives.Single().X;
        Kill(world, uids[450]);
        log.Run(world, 5200);
        Assert.AreEqual(2, log.Crystals.Count);
        Assert.AreEqual((1100, 1), (log.Crystals[0].T, log.Crystals[0].Event.State));
        Assert.AreEqual((7, x, 50f), (log.Crystals[0].Event.Map, log.Crystals[0].Event.X, log.Crystals[0].Event.Y));
        Assert.AreEqual((6100, 0, log.Crystals[0].Event.Uid), (log.Crystals[1].T, log.Crystals[1].Event.State, log.Crystals[1].Event.Uid), "it goes 5 s after it came up");
    }

    // A crystal spreads to the nearest 1 mob that is near it (bulletCount 1, not the 2 that are near), poisons it (the spread kind, 1 layer) and goes (state 2); it does not wait for its time.
    [TestMethod]
    public void Chain_ACrystal_SpreadsToTheNearestOne_AndGoes()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450, 900, 950); // the floor ends at 1000: a mob past it falls
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1000);
        Kill(world, uids[450]);
        log.Run(world, 1000);
        Assert.AreEqual(1, log.Crystals.Count, "it stands: nobody is near");
        float cx = log.Crystals[0].Event.X;
        world.Lives.Single(m => m.Uid == uids[950]).X = cx + 200; // walks in
        world.Lives.Single(m => m.Uid == uids[900]).X = cx + 250;
        log.Run(world, 100);
        Assert.AreEqual(2, log.Crystals.Count);
        Assert.AreEqual((2, 2100), (log.Crystals[1].Event.State, log.Crystals[1].T));
        CollectionAssert.AreEqual(new[] { uids[950] }, Landed(log, 3).ToList(), "the nearest one");
        log.Run(world, 6000);
        Assert.AreEqual(2, log.Crystals.Count(c => c.Event.Uid == log.Crystals[0].Event.Uid), "one start and one end: no second end when its time comes (the crystals of the explosions after it are other ones)");
    }

    // The explosions of the mobs the spread poisoned count in the cast's total: with 3 in all, the third explosion is the spread mob's (A at 1800, A again and B at 3600), then each mob that lives takes the additional explosion and
    // the poison is wiped.
    [TestMethod]
    public void Chain_SpreadMobs_ExplodeInTheCastTotal()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ChainData(9, 3));
        var world = World(assets, 100, new[] { 450, 520, 560 }.Select(x => (x, 100)).ToArray());
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 3700);
        Assert.AreEqual(2, log.BlastTimes(uids[450]).Count);
        Assert.AreEqual(1, log.BlastTimes(uids[520]).Count + log.BlastTimes(uids[560]).Count, "the third explosion is a spread mob's");
        Assert.AreEqual(3, log.Events.Count(e => e.Event.Blast == 2), "each of the 3 mobs that live takes the additional explosion");
        Assert.AreEqual(3, log.Events.Count(e => e.Event.Layers == 0 && e.T == 3600), "the poison is wiped at once");
    }

    // The explosion that uses the total up spreads nothing: the poison is wiped in the same tick, and the mobs it would reach (3 stand near) take nothing.
    [TestMethod]
    public void Chain_TheLastExplosion_SpreadsNothing()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ChainData(9, 1));
        var world = World(assets, 100, new[] { 450, 520, 560, 600 }.Select(x => (x, 100)).ToArray());
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1900);
        Assert.AreEqual(0, log.Events.Count(e => e.Event.Blast == 3), "nobody is poisoned by the spread");
        Assert.AreEqual(1, log.Events.Count(e => e.Event.Blast == 2), "the one mob the cast poisoned takes the additional explosion, and no other");
    }

    // The explosions used up wipe the crystals too (state 0), before their own time is over.
    [TestMethod]
    public void Chain_TheTotalUsedUp_WipesTheCrystals()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ChainData(9, 3));
        var world = World(assets, 100, new[] { 100, 150 }.Select(x => (x, 100)).ToArray());
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30));
        var log = new ChainLog();
        log.Run(world, 1000);
        Kill(world, uids[100]); // the other mob is poisoned too: nobody can take it: a crystal
        log.Run(world, 5000);
        Assert.AreEqual((1, 1100), (log.Crystals[0].Event.State, log.Crystals[0].T));
        var ends = log.Crystals.Where(c => c.Event.State == 0).ToList();
        Assert.AreEqual(log.Crystals.Count(c => c.Event.State == 1), ends.Count, "every crystal goes");
        Assert.IsTrue(ends.All(c => c.T == 5400), "the third explosion (1800, 3600, 5400) wipes them all; the first one's own end would be 6100");
    }

    // A caster that leaves takes the crystals away with the poison (state 0, no spread).
    [TestMethod]
    public void Chain_TheCasterLeaves_TheCrystalGoes()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 450);
        var uids = ChainUids(world);
        CastChain(world, ChainAt(30), attacker: 1);
        var log = new ChainLog();
        log.Run(world, 1000);
        Kill(world, uids[450]);
        log.Run(world, 300);
        Assert.AreEqual(1, log.Crystals.Count);
        world.CancelBalls(1);
        log.Run(world, 100);
        Assert.AreEqual(2, log.Crystals.Count);
        Assert.AreEqual(0, log.Crystals[1].Event.State);
        log.Run(world, 6000);
        Assert.AreEqual(2, log.Crystals.Count);
    }

    // The crystal event on the wire: message 55, the uid, the map, the place, the state and the caster; and the poison event's new kind (3).
    [TestMethod]
    public void ChainCrystalEvent_Wire_RoundTrips()
    {
        var e = new ChainCrystalEvent(4004, 7, 1.5f, -2f, 1, 9);
        string hex = Convert.ToHexString(Net.Frame(e)[4..]);
        Assert.AreEqual("37A40F00000700000000" + "00C03F" + "000000C0" + "01" + "09000000", hex);
        Assert.AreEqual(IWorldEvent.Everyone, ((IWorldEvent)e).Audience);
        Assert.AreEqual(e, ChainCrystalEvent.Decode(new BinaryReader(new MemoryStream(Convert.FromHexString(hex), 1, hex.Length / 2 - 1))));
        Assert.AreEqual("36A40F00000103" + "00000000", Convert.ToHexString(Net.Frame(new ChainPoisonEvent(4004, 1, 3))[4..]));
    }

    // Another caster's cancel does not touch it.
    [TestMethod]
    public void Chain_AnotherCastersCancel_LeavesThePoison()
    {
        using var assets = new TempAssets();
        var world = ChainWorld(assets, 9, 100);
        CastChain(world, ChainAt(30), attacker: 1);
        var log = new ChainLog();
        log.Run(world, 1000);
        world.CancelBalls(2);
        log.Run(world, 1500);
        Assert.AreEqual(5, log.Hits.Count(h => h.Hit.Skill == ChainBlastId));
    }
}
