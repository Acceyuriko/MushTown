using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// DoT Punisher (40002.img 400021001, a V skill; T-20261201161932): flame orbs that chase mobs. Shares the helpers of FirePoisonCombatTests. The numbers are the WZ ones (max level 30).
public partial class FirePoisonCombatTests
{
    private const int Punisher = WzSkillData.DotPunisher;
    private const int OtherBoss = 100003; // a boss with more HP than Boss
    private const int Frail = 100002; // a mob that one orb kills

    // DoT Punisher as 40002.img writes it: damage 400+15*x and dot 200+3*x grow with the level, the rest is fixed (15 orbs, one more for each y DoT stacks, up to 25, 45% less final damage after the first orb on a mob,
    // 5 hits, a DoT of 1 s x 8 s, 500 MP, 25 s cooldown). The action 5thDotPunisher: alert 360 ms, swingT1 150 ms. Fire/Poison has no element for it (no elemAttr).
    private static WzSkillData PunisherData(string time = "20", int y = 1)
    {
        var data = new WzSkillData { SkillId = Punisher, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true };
        foreach (var (key, formula) in new[] { ("mpCon", "500"), ("damage", "400+15*x"), ("attackCount", "5"), ("cooltime", "25"), ("time", time), ("x", "15"), ("y", y.ToString()), ("z", "25"), ("w", "45"),
            ("dot", "200+3*x"), ("dotInterval", "1"), ("dotTime", "8") })
            data.Common[key] = SkillFormula.Levels(formula, data.MaxLevel);
        data.Vectors["lt"] = new[] { -700, -600 };
        data.Vectors["rb"] = new[] { 700, 600 };
        data.Vectors["lt2"] = new[] { -500, -450 };
        data.Vectors["rb2"] = new[] { 500, -75 };
        data.Script.Add(new ActionStep { Action = "alert", Frame = 0, DelayMs = 360 });
        data.Script.Add(new ActionStep { Action = "swingT1", Frame = 1, DelayMs = 150 });
        foreach (var (key, value) in new[] { ("firstImpactMin", 40), ("firstImpactMax", 45), ("secondImpactMin", 3), ("secondImpactMax", 5), ("angleMin", 0), ("angleMax", 360), ("startDelayMin", 720), ("startDelayMax", 720) })
            data.Info[key] = value.ToString(); // ForceAtomInfo 28: the orbs fly 720 ms after they come up
        data.BallFrames.Add("skill/wz/400021001/ball/0.png");
        return data;
    }

    private static Build PunisherAt(int level) => (Steady with { CritPct = 0 }).WithPassive(WzSkillData.LevelKey(Punisher), level);

    // A world with the mobs of the given ids at (x, y); the caster stands at (0, 100). 1 000 000 000 HP each, a boss 2 000 000 000, the other boss 3 000 000 000, the frail mob 1 HP.
    private static MobWorld PunisherWorld(TempAssets assets, WzSkillData data, params (int x, int y, int mob)[] mobs)
    {
        assets.AddWzSkill(data);
        assets.AddMap(7, "[" + string.Join(",", mobs.Select(m => $$"""{"MobId":{{m.mob}},"X":{{m.x}},"Cy":{{m.y}}}""")) + "]", Floor);
        assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 1, level: 200);
        assets.AddMob(Boss, 2_000_000_000, 0.1, 0, speed: 1, level: 200, boss: true);
        assets.AddMob(OtherBoss, 3_000_000_000, 0.1, 0, speed: 1, level: 200, boss: true);
        assets.AddMob(Frail, 1, 0.1, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        return world;
    }

    // The orbs the casts since the last call sent off, all events together.
    private static List<OrbEvent.Orb> Orbs(MobWorld world) => world.TakeOrbs().SelectMany(e => e.Orbs).ToList();

    private static List<MobWorld.Hit> PunisherRun(MobWorld world, int ms)
    {
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < ms / 100; i++) hits.AddRange(Ticks(world, 100));
        return hits;
    }

    // The orb count: WZ x (15) orbs, and one more for every y DoT stacks of the caster on the mobs of the box (a stack is one DoT skill on a mob), up to z (25). The DoTs of another attacker and the mobs outside the
    // box do not count.
    [TestMethod]
    public void DotPunisher_OrbCount_IsTheWzBase_PlusOnePerDotStack_UpToTheCap()
    {
        foreach (var (stacks, orbs) in new[] { (0, 15), (1, 16), (4, 19), (10, 25), (30, 25) })
        {
            using var assets = new TempAssets();
            var world = PunisherWorld(assets, PunisherData(), (100, 100, 100000));
            var mob = world.Lives.Single();
            for (int i = 0; i < stacks; i++) mob.Statuses.AddDot(DotOf(2000000 + i, 600_000));
            world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
            Assert.AreEqual(orbs, Orbs(world).Count, $"{stacks} stacks");
        }
        using var assets2 = new TempAssets();
        var world2 = PunisherWorld(assets2, PunisherData(y: 2), (100, 100, 100000), (1000, 100, 100000)); // the second mob is out of the box (700)
        foreach (var m in world2.Lives)
            for (int i = 0; i < 5; i++) m.Statuses.AddDot(DotOf(2000000 + i, 600_000));
        world2.Lives.First().Statuses.AddDot(DotOf(2000099, 600_000, attacker: 9)); // the DoT of another player
        world2.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        Assert.AreEqual(17, Orbs(world2).Count, "y 2: 5 stacks make 2 more orbs, and only the near mob's stacks count");
    }

    // The numbers at levels 1, 15 and 30: the hit of the first orb is the WZ damage % through the damage chain (415, 625, 850), 5 hits, the DoT tick is the WZ dot % (203, 245, 290), and the cost (500 MP),
    // the cooldown (25 s) and the life (20 s) do not change with the level.
    [TestMethod]
    public void DotPunisher_HitDotCostAndCooldown_AtLevels1_15_30()
    {
        foreach (var (level, damage, dot) in new[] { (1, 415, 203), (15, 625, 245), (30, 850, 290) })
        {
            using var assets = new TempAssets();
            var data = PunisherData();
            var world = PunisherWorld(assets, data, (100, 100, 100000));
            var build = PunisherAt(level);
            Assert.AreEqual(damage, data.Value("damage", build));
            Assert.AreEqual(dot, data.Value("dot", build));
            Assert.AreEqual(20, data.Value("time", build));
            var chara = new CharaSlot { Mp = 1000 };
            var cooldowns = new Dictionary<int, float>();
            Assert.IsTrue(new SkillCost().Pay(chara, data, data.LevelIn(build), cooldowns));
            Assert.AreEqual(500, chara.Mp);
            Assert.AreEqual(25000f, cooldowns[Punisher]);
            world.SkillStrike(7, 0, 100, true, new TopRoll(), build, Punisher, damage);
            var hits = PunisherRun(world, 3000);
            double top = new TopRoll().NextDouble();
            long full = Damage.SkillCalc(top, top, 0.1, build, damage, 200, "", AttackElement.Physical);
            Assert.AreEqual(5, hits.Count(h => !h.Dot && h.Damage == full), $"level {level}: the first orb hits 5 times for exactly {damage}%");
            long tick = Damage.SkillCalc(top, 1.0, 0.1, build, dot, 200, "", AttackElement.Physical);
            Assert.IsTrue(hits.Any(h => h.Dot) && hits.Where(h => h.Dot).All(h => h.Damage == tick), $"level {level}: the DoT ticks are exactly {dot}%");
        }
    }

    // The orbs go to the boss with the most HP first, whatever stands nearer.
    [TestMethod]
    public void DotPunisher_BossWithTheMostHpFirst()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (50, 100, 100000), (350, 100, Boss), (-100, 100, 100000), (500, 100, OtherBoss));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var balls = Orbs(world);
        Assert.AreEqual(15, balls.Count);
        Assert.IsTrue(balls.All(b => b.ToX == 500), "the boss with 3 000 000 000 HP gets them all");
    }

    // With no boss the orbs spread: each goes to the mob with the fewest orbs given, 15 orbs on 3 mobs make 5 each.
    [TestMethod]
    public void DotPunisher_NoBoss_OrbsSpreadOverTheMobs()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (-200, 100, 100000), (100, 100, 100000), (300, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var perMob = Orbs(world).GroupBy(b => b.ToX).Select(g => g.Count()).ToArray();
        CollectionAssert.AreEqual(new[] { 5, 5, 5 }, perMob);
    }

    // From the second orb on one mob an orb does WZ w (45) percent less final damage: with one mob and a steady roll the first orb's 5 hits are exactly the full damage, and the 14 orbs after it (70 hits) exactly the cut one.
    [TestMethod]
    public void DotPunisher_LaterOrbsOnTheSameMob_Do45PercentLessFinalDamage()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, 100000));
        var build = PunisherAt(15);
        world.SkillStrike(7, 0, 100, true, new TopRoll(), build, Punisher, 625);
        var hits = PunisherRun(world, 4000).Where(h => !h.Dot).ToList();
        double top = new TopRoll().NextDouble();
        long full = Damage.SkillCalc(top, top, 0.1, build, 625, 200, "", AttackElement.Physical);
        long cut = Damage.SkillCalc(top, top, 0.1, build, 625, 200, "", AttackElement.Physical, extraFinalPct: -45);
        Assert.AreEqual(75, hits.Count, "15 orbs of 5 hits");
        Assert.AreEqual(5, hits.Count(h => h.Damage == full), "the first orb only");
        Assert.AreEqual(70, hits.Count(h => h.Damage == cut), "every later orb");
    }

    // The orbs start above the caster in the WZ box lt2..rb2 (500 px to each side, 75 to 450 px up) and all come up in the same frame, at the end of the wind-up of the body action (360 ms), and go together
    // WZ startDelay (720 ms) later: every ball event has the same delay, 1080 ms (the client plays the ring of the orb coming up in the last 720 ms of it). The starts are not all one place.
    [TestMethod]
    public void DotPunisher_OrbsComeUpInTheSameFrame_InTheBox_AndGoAfterTheStartDelay()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var events = world.TakeOrbs();
        Assert.AreEqual(1, events.Count, "one event for all the orbs of a cast");
        Assert.IsTrue(events[0].Skill == Punisher && events[0].Map == 7);
        var balls = events[0].Orbs;
        Assert.AreEqual(15, balls.Length);
        var mob = world.Lives.Single();
        Assert.IsTrue(balls.All(b => b.ToX == mob.X && b.ToY == mob.Y - mob.BodyH / 2f), "the end of every orb is exactly the place of its target");
        Assert.IsTrue(balls.All(b => b.FromX is >= -500 and <= 500 && b.FromY is >= -350 and <= 25), "every orb starts inside the box above the caster");
        Assert.IsTrue(balls.All(b => b.DelayMs == 360 + 720), "the same frame: the same delay for every orb");
        Assert.IsTrue(balls.Select(b => (b.FromX, b.FromY)).Distinct().Count() > 1, "at random places");
        Assert.AreEqual(0, PunisherRun(world, 360).Count(h => !h.Dot), "nothing is hit before the orbs have gone");
    }

    // Over the wire: the caster and another player on the map get the same OrbEvent, one packet with the 15 orbs (start, target, seed and the delay 1080 ms): the ring, the flash, the path and the burst are played from it on each
    // client with the same exported art and motion, so the two screens show the same coming up, setting off and landing.
    [TestMethod]
    public void Loopback_DotPunisher_BothEndsGetTheSameOrbs()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(PunisherData());
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 1_000_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 160);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 160);
        b.Connect("127.0.0.1", Net.Port + 160);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        a.SendBuild(PunisherAt(15));
        a.SendSkillCast(Punisher, 625);
        var seenByA = new List<OrbEvent>();
        var seenByB = new List<OrbEvent>();
        for (int i = 0; i < 500 && (seenByA.Count < 1 || seenByB.Count < 1); i++)
        {
            while (a.TryTake<OrbEvent>(out var e)) seenByA.Add(e);
            while (b.TryTake<OrbEvent>(out var e)) seenByB.Add(e);
            Thread.Sleep(10);
        }
        Assert.AreEqual(1, seenByA.Count, "one packet for all the orbs");
        Assert.AreEqual(1, seenByB.Count);
        Assert.AreEqual(15, seenByB[0].Orbs.Length);
        CollectionAssert.AreEqual(seenByA[0].Orbs, seenByB[0].Orbs);
        Assert.IsTrue(seenByB[0].Skill == Punisher && seenByB[0].Map == 9 && seenByB[0].Orbs.All(o => o.DelayMs == 1080 && Math.Abs(o.ToX - 100) < 1)); // the mob walks 0.1 px a world tick: the end is its exact place at the cast (the unit test asserts that), not 100; both ends get the same
        Assert.IsFalse(b.TryTake<BallEvent>(out _), "no ball event for an orb");
    }

    // The server counts the landing from the orbs' own paths: a hit never comes before the earliest orb lands (the wait 360 + 720 ms and AtomFlight.LandMs of its seed), and comes within one world tick of it (the
    // world ticks every 100 ms), and the damage of an orb is dealt then, not when it is thrown.
    [TestMethod]
    public void DotPunisher_DamageLandsAtTheTimeTheFlightFunctionGives()
    {
        using var assets = new TempAssets();
        var data = PunisherData();
        var world = PunisherWorld(assets, data, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var orbs = Orbs(world);
        int first = orbs.Min(o => o.DelayMs + AtomFlight.LandMs(data.Motion, o.FromX, o.FromY, o.ToX, o.ToY, o.Seed));
        Assert.IsTrue(orbs.Select(o => AtomFlight.LandMs(data.Motion, o.FromX, o.FromY, o.ToX, o.ToY, o.Seed)).Distinct().Count() > 1, "the paths are not all alike");
        int firstHit = -1;
        for (int ms = 100; ms <= 3000 && firstHit < 0; ms += 100)
            if (Ticks(world, 100).Any(h => !h.Dot)) firstHit = ms;
        Assert.IsTrue(firstHit >= first && firstHit <= first + 200, $"first hit at {firstHit} ms, the earliest orb lands at {first} ms");
    }

    // The orbs live WZ time seconds: an orb that would land after its life is not made. With a steady start (500, 25), one mob at (100, 100) and a steady roll every orb has the same seed and so lands at the same time,
    // the wait (360 + 720 ms) and AtomFlight.LandMs of its path: a life 1 ms longer than that has all 15, a life 1 ms shorter has none.
    [TestMethod]
    public void DotPunisher_OrbsLiveWzTime()
    {
        int landsAt;
        using (var assets = new TempAssets())
        {
            var data = PunisherData();
            var world = PunisherWorld(assets, data, (100, 100, 100000));
            world.SkillStrike(7, 0, 100, true, new TopRoll(), PunisherAt(15), Punisher, 625);
            var orb = Orbs(world)[0];
            landsAt = orb.DelayMs + AtomFlight.LandMs(data.Motion, orb.FromX, orb.FromY, orb.ToX, orb.ToY, orb.Seed);
        }
        foreach (var (time, orbs) in new[] { ((landsAt + 1) / 1000.0, 15), ((landsAt - 1) / 1000.0, 0), (20.0, 15) })
        {
            using var assets = new TempAssets();
            var world = PunisherWorld(assets, PunisherData(time.ToString(System.Globalization.CultureInfo.InvariantCulture)), (100, 100, 100000));
            world.SkillStrike(7, 0, 100, true, new TopRoll(), PunisherAt(15), Punisher, 625);
            Assert.AreEqual(orbs, Orbs(world).Count, $"time {time}");
        }
    }

    // An orb whose mob is dead when it lands flies on to another mob of the box while its life lasts: the frail mob (1 HP) takes one orb, the 14 others land on the other mob, none is wasted.
    [TestMethod]
    public void DotPunisher_OrbOfADeadMob_FliesOnToAnotherMob()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, Frail), (300, 100, 100000));
        int frail = world.Lives.First(m => m.MobId == Frail).Uid;
        int sturdy = world.Lives.First(m => m.MobId == 100000).Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        int balls = Orbs(world).Count;
        var later = new List<OrbEvent>();
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < 100; i++)
        {
            hits.AddRange(Ticks(world, 100).Where(h => !h.Dot));
            later.AddRange(world.TakeOrbs());
        }
        balls += later.Sum(e => e.Orbs.Length);
        Assert.AreEqual(5, hits.Count(h => h.Uid == frail), "the one orb that killed it");
        Assert.AreEqual(14 * 5, hits.Count(h => h.Uid == sturdy), "the other 14 orbs, the ones sent to the frail mob flew on");
        Assert.IsTrue(balls > 15, "the orbs that flew on were told to the clients again");
        Assert.IsTrue(later.Count > 0 && later.All(e => e.Orbs.Length == 1 && e.Orbs[0].DelayMs == 0 && Math.Abs(e.Orbs[0].ToX - 300) < 50), "an orb that flies on is its own event of one orb with no wait, to the other mob (it walks a little: not exactly 300)");
    }

    // Level 0 (a Build with no level of this V skill) cannot be cast: the server fails loud for it (a foreign client), like every V skill.
    [TestMethod]
    public void DotPunisher_Level0_FailsLoud()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, 100000));
        Assert.ThrowsException<InvalidDataException>(() => world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Punisher, 415));
        Assert.AreEqual(0, Orbs(world).Count);
    }
}
