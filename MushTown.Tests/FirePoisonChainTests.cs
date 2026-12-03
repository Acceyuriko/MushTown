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
    private static WzSkillData ChainData(int perMob = 9)
    {
        var data = new WzSkillData { SkillId = Chain, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true, ElemAttr = "s", AttackDelayMs = 360, Name = "Poison Chain" };
        foreach (var (key, formula) in new[] { ("mpCon", "1000"), ("cooltime", "25"), ("damage", "250+10*x"), ("mobCount", "2"), ("attackCount", "4"), ("u", "17"), ("x", "3"), ("y", "20"), ("z", "5"), ("v", "5"), ("q", "150+6*x"), ("s", "30+x"), ("w", perMob.ToString()) })
            data.Common[key] = SkillFormula.Levels(formula, data.MaxLevel);
        data.Vectors["lt"] = new[] { -500, -300 };
        data.Vectors["rb"] = new[] { 10, 200 };
        var mark = new WzSkillData { SkillId = WzSkillData.PoisonChainMark, MaxLevel = 30, Kind = 2, ElemAttr = "s" };
        foreach (var (key, formula) in new[] { ("x", "3"), ("time", "20"), ("y", "1800"), ("range", "330"), ("u", "9") })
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
        public int Now;

        public void Run(MobWorld world, int ms)
        {
            for (int t = 0; t < ms; t += 100)
            {
                Now += 100;
                foreach (var s in world.Tick(100, new()).Strikes) Hits.Add((Now, s.hit));
                foreach (var e in world.Events.Take<ChainPoisonEvent>()) Events.Add((Now, e));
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
        Assert.IsTrue(WzSkillData.ActionScripts.Contains(Chain), "the body plays the WZ action");
    }

    // One explosion's damage %: the base and one bonus for each layer after the first; a mob has 1 layer at first, one more after each explosion, at most z.
    [TestMethod]
    public void Chain_Pct_OneBonusForEachLayerAfterTheFirst_CappedAtZ()
    {
        CollectionAssert.AreEqual(new[] { 156, 187, 218, 249, 280, 280, 280, 280, 280 }, Enumerable.Range(0, 9).Select(done => ChainPoison.Pct(156, 31, 5, done)).ToArray());
        CollectionAssert.AreEqual(new[] { 330, 390, 450, 450 }, Enumerable.Range(0, 4).Select(done => ChainPoison.Pct(330, 60, 3, done)).ToArray(), "z 3: the third layer is the last");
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
        CollectionAssert.AreEquivalent(new[] { new ChainPoisonEvent(uids[50], 1, 0), new ChainPoisonEvent(uids[100], 1, 0) }, log.Events.Select(e => e.Event).ToList());
    }

    // Each mob explodes on its own beat: the first 1800 ms after the cast began (the poison landed at 500 ms, so 1300 ms after the landing; the video), then every 1800 ms: 5 hits of the child's id, on that mob only. The third mob (never poisoned) takes none.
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
        var world = ChainWorld(assets, 99, 100);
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

    // The poison event on the wire: message 54, the mob's uid, the layers and the kind of explosion (one byte each); it comes back the same.
    [TestMethod]
    public void ChainPoisonEvent_Wire_RoundTrips()
    {
        var e = new ChainPoisonEvent(4004, 3, 1);
        string hex = Convert.ToHexString(Net.Frame(e)[4..]);
        Assert.AreEqual("36A40F00000301", hex);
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
            CastChain(world, ChainAt(30));
            var log = new ChainLog();
            log.Run(world, 3000);
            Assert.AreEqual(4, log.Hits.Count(h => h.Hit.Skill == Chain));
            Assert.AreEqual(0, log.Events.Count, "no poison on a dead mob");
        }
        // hp above the cast and below the cast plus the first explosion: the explosion kills it, the poison goes at once
        using (var assets = new TempAssets())
        {
            assets.AddWzSkill(ChainData());
            assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
            assets.AddMob(100000, castSum + explosionSum / 2, 0.1, 0, speed: 1, level: 200, bodyH: 100);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            CastChain(world, ChainAt(30));
            var log = new ChainLog();
            log.Run(world, 6000);
            Assert.AreEqual(5, log.Hits.Count(h => h.Hit.Skill == ChainBlastId), "the first explosion is the only one");
            Assert.AreEqual(0, world.MobsOn(7).Count(m => m.Hp > 0));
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
