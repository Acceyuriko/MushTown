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
        data.Info["startDelay"] = "720"; // ForceAtomInfo 28: the orbs fly 720 ms after they come up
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
            Assert.AreEqual(orbs, world.TakeLaunches().Count, $"{stacks} stacks");
        }
        using var assets2 = new TempAssets();
        var world2 = PunisherWorld(assets2, PunisherData(y: 2), (100, 100, 100000), (1000, 100, 100000)); // the second mob is out of the box (700)
        foreach (var m in world2.Lives)
            for (int i = 0; i < 5; i++) m.Statuses.AddDot(DotOf(2000000 + i, 600_000));
        world2.Lives.First().Statuses.AddDot(DotOf(2000099, 600_000, attacker: 9)); // the DoT of another player
        world2.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        Assert.AreEqual(17, world2.TakeLaunches().Count, "y 2: 5 stacks make 2 more orbs, and only the near mob's stacks count");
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
        var balls = world.TakeLaunches();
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
        var perMob = world.TakeLaunches().GroupBy(b => b.ToX).Select(g => g.Count()).ToArray();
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
        var balls = world.TakeLaunches();
        Assert.AreEqual(15, balls.Count);
        Assert.IsTrue(balls.All(b => b.Skill == Punisher && b.Map == 7 && b.FromX is >= -500 and <= 500 && b.FromY is >= -350 and <= 25), "every orb starts inside the box above the caster");
        Assert.IsTrue(balls.All(b => b.DelayMs == 360 + 720), "the same frame: the same delay for every orb");
        Assert.IsTrue(balls.Select(b => (b.FromX, b.FromY)).Distinct().Count() > 1, "at random places");
        Assert.AreEqual(0, PunisherRun(world, 360).Count(h => !h.Dot), "nothing is hit before the orbs have gone");
    }

    // Over the wire: the caster and another player on the map get the same 15 ball events (skill, map, start, target and the delay 1080 ms): the ring, the flash and the burst are played from them on each client with the
    // same exported art and Info startDelay, so the two screens show the same coming up, setting off and landing.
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
        var seenByA = new List<BallEvent>();
        var seenByB = new List<BallEvent>();
        for (int i = 0; i < 500 && (seenByA.Count < 15 || seenByB.Count < 15); i++)
        {
            while (a.TryTake<BallEvent>(out var e)) seenByA.Add(e);
            while (b.TryTake<BallEvent>(out var e)) seenByB.Add(e);
            Thread.Sleep(10);
        }
        Assert.AreEqual(15, seenByA.Count);
        CollectionAssert.AreEqual(seenByA, seenByB);
        Assert.IsTrue(seenByB.All(e => e.Skill == Punisher && e.Map == 9 && e.DelayMs == 1080 && e.ToX == 100));
    }

    // The orbs live WZ time seconds: an orb that would land after its life is not made. With a steady start (500, 25) and one mob at (100, 100) every orb flies 679 ms, so every orb lands at 360 + 720 + 679 = 1759 ms:
    // a life of 1.7 s has none, a life of 1.8 s has all 15.
    [TestMethod]
    public void DotPunisher_OrbsLiveWzTime()
    {
        foreach (var (time, orbs) in new[] { ("1.8", 15), ("1.7", 0), ("20", 15) })
        {
            using var assets = new TempAssets();
            var world = PunisherWorld(assets, PunisherData(time), (100, 100, 100000));
            world.SkillStrike(7, 0, 100, true, new TopRoll(), PunisherAt(15), Punisher, 625);
            Assert.AreEqual(orbs, world.TakeLaunches().Count, $"time {time}");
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
        int balls = world.TakeLaunches().Count;
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < 100; i++)
        {
            hits.AddRange(Ticks(world, 100).Where(h => !h.Dot));
            balls += world.TakeLaunches().Count;
        }
        Assert.AreEqual(5, hits.Count(h => h.Uid == frail), "the one orb that killed it");
        Assert.AreEqual(14 * 5, hits.Count(h => h.Uid == sturdy), "the other 14 orbs, the ones sent to the frail mob flew on");
        Assert.IsTrue(balls > 15, "the orbs that flew on were told to the clients again");
    }

    // Level 0 (a Build with no level of this V skill) cannot be cast: the server fails loud for it (a foreign client), like every V skill.
    [TestMethod]
    public void DotPunisher_Level0_FailsLoud()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, 100000));
        Assert.ThrowsException<InvalidDataException>(() => world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Punisher, 415));
        Assert.AreEqual(0, world.TakeLaunches().Count);
    }
}
