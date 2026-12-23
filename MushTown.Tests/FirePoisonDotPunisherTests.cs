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

    // DoT Punisher as 40002.img writes it (the WZ range is 650 px round the orb: the tests that are not about the range make it 2000, so that every orb reaches the mobs they stand; the range tests say 650 or less): damage 400+15*x and dot 200+3*x grow with the level, the rest is fixed (15 orbs, one more for each y DoT stacks, up to 25, 45% less final damage after the first orb on a mob,
    // 5 hits, a DoT of 1 s x 8 s, 500 MP, 25 s cooldown). The action 5thDotPunisher: alert 360 ms, swingT1 150 ms. Fire/Poison has no element for it (no elemAttr).
    private static WzSkillData PunisherData(string time = "20", int y = 1, string range = "2000")
    {
        var data = new WzSkillData { SkillId = Punisher, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true };
        foreach (var (key, formula) in new[] { ("mpCon", "500"), ("damage", "400+15*x"), ("attackCount", "5"), ("cooltime", "25"), ("time", time), ("x", "15"), ("y", y.ToString()), ("z", "25"), ("w", "45"),
            ("dot", "200+3*x"), ("dotInterval", "1"), ("dotTime", "8"), ("range", range) })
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

    // The orbs that came up at the cast (one event for all) and, up to toMs of 100 ms ticks, the orbs that went: the tick each went in, and the hits (not the DoT) of the ticks.
    private static List<OrbSpawnEvent.Spawn> Spawned(MobWorld world) => world.TakeOrbSpawns().SelectMany(e => e.Orbs).ToList();

    private static List<(int Ms, OrbEvent.Orb Orb)> OrbsWent(MobWorld world, int toMs, List<MobWorld.Hit>? hits = null)
    {
        var went = new List<(int, OrbEvent.Orb)>();
        for (int ms = 100; ms <= toMs; ms += 100)
        {
            var step = Ticks(world, 100);
            hits?.AddRange(step.Where(h => !h.Dot));
            went.AddRange(Orbs(world).Select(o => (ms, o)));
        }
        return went;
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
            Assert.AreEqual(orbs, Spawned(world).Count, $"{stacks} stacks");
        }
        using var assets2 = new TempAssets();
        var world2 = PunisherWorld(assets2, PunisherData(y: 2), (100, 100, 100000), (1000, 100, 100000)); // the second mob is out of the box (700)
        foreach (var m in world2.Lives)
            for (int i = 0; i < 5; i++) m.Statuses.AddDot(DotOf(2000000 + i, 600_000));
        world2.Lives.First().Statuses.AddDot(DotOf(2000099, 600_000, attacker: 9)); // the DoT of another player
        world2.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        Assert.AreEqual(17, Spawned(world2).Count, "y 2: 5 stacks make 2 more orbs, and only the near mob's stacks count");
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
        var balls = OrbsWent(world, 1200).Select(w => w.Orb).ToList(); // they go at 1100 ms
        Assert.AreEqual(15, balls.Count);
        Assert.IsTrue(balls.All(b => Math.Abs(b.ToX - 500) < 2), "the boss with 3 000 000 000 HP gets them all (it walks 0.1 px a tick: not exactly 500)");
    }

    // With no boss the orbs spread: each goes to the mob with the fewest orbs given, 15 orbs on 3 mobs make 5 each.
    [TestMethod]
    public void DotPunisher_NoBoss_OrbsSpreadOverTheMobs()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (-200, 100, 100000), (100, 100, 100000), (300, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var perMob = OrbsWent(world, 1200).GroupBy(w => w.Orb.TargetUid).Select(g => g.Count()).ToArray();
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

    // The orbs start above the caster in the WZ box lt2..rb2 (500 px to each side, 75 to 450 px up) and all come up in the same frame (one OrbSpawnEvent for the cast), at the end of the wind-up of the body action (360 ms);
    // each may go WZ startDelay (720 ms) later (ReadyMs 1080 for every orb; the client plays the ring of the orb coming up in the last 720 ms of it) and goes at the first tick after that (1100 ms), from the place it came up,
    // to the place its mob stands at that tick. The starts are not all one place.
    [TestMethod]
    public void DotPunisher_OrbsComeUpInTheSameFrame_InTheBox_AndGoAfterTheStartDelay()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var events = world.TakeOrbSpawns();
        Assert.AreEqual(1, events.Count, "one event for all the orbs of a cast");
        Assert.IsTrue(events[0].Skill == Punisher && events[0].Map == 7);
        var made = events[0].Orbs;
        Assert.AreEqual(15, made.Length);
        Assert.IsTrue(made.All(b => b.X is >= -500 and <= 500 && b.Y is >= -350 and <= 25), "every orb comes up inside the box above the caster");
        Assert.IsTrue(made.All(b => b.ReadyMs == 360 + 720), "the same frame: the same wait for every orb");
        Assert.IsTrue(made.All(b => b.LifeMs == 20000), "they live WZ time (20 s)");
        Assert.IsTrue(made.Select(b => (b.X, b.Y)).Distinct().Count() > 1, "at random places");
        Assert.AreEqual(0, Orbs(world).Count, "none went yet");
        var mob = world.Lives.Single();
        Assert.AreEqual(0, PunisherRun(world, 1000).Count(h => !h.Dot), "nothing is hit before the orbs have gone");
        (float x, float y) = (mob.X, mob.Y - mob.BodyH / 2f); // where the mob stands when the tick of 1100 ms looks for it (the mobs of a tick move after the casts)
        var went = OrbsWent(world, 100).ToList();
        Assert.AreEqual(15, went.Count, "all go in the first tick after the wait");
        Assert.IsTrue(went.All(w => w.Orb.ToX == x && w.Orb.ToY == y), "the end of every orb is exactly the place of its target");
        Assert.IsTrue(went.All(w => w.Orb.DelayMs == 0 && w.Orb.TargetUid == mob.Uid));
        CollectionAssert.AreEquivalent(made.Select(b => (b.Id, b.X, b.Y)).ToList(), went.Select(w => (w.Orb.Id, w.Orb.FromX, w.Orb.FromY)).ToList(), "each orb goes from where it came up");
    }

    // The search range: an orb looks for mobs round the place it came up, WZ range px (the distance to the body centre of the mob). With a range of 400 only the orbs that came up within 400 px of the mob go, to it; the others wait
    // where they are, and none hits a mob out of its range.
    [TestMethod]
    public void DotPunisher_OrbGoesOnlyToAMobInItsOwnRange()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(range: "400"), (0, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var made = Spawned(world);
        var went = OrbsWent(world, 1200);
        var mob = world.Lives.Single();
        float cy = mob.Y - mob.BodyH / 2f;
        Assert.IsTrue(went.Count > 0 && went.Count < 15, $"{went.Count} orbs went of 15");
        Assert.IsTrue(went.All(w => Math.Sqrt((w.Orb.FromX - mob.X) * (w.Orb.FromX - mob.X) + (w.Orb.FromY - cy) * (w.Orb.FromY - cy)) <= 401), "each orb that went had the mob within 400 px");
        var stayed = made.Where(m => went.All(w => w.Orb.Id != m.Id)).ToList();
        Assert.AreEqual(15 - went.Count, stayed.Count);
        Assert.IsTrue(stayed.All(m => Math.Sqrt((m.X - mob.X) * (m.X - mob.X) + (m.Y - cy) * (m.Y - cy)) > 399), "each orb that stayed had the mob out of its range");
    }

    // An orb with no mob in range stands where it came up (nothing goes, nothing is hit); a mob that comes into its range sets it going, and the orb is gone when its life (WZ time) ends. Real WZ range 650.
    [TestMethod]
    public void DotPunisher_OrbWaitsForAMob_GoesWhenOneComes_AndIsGoneAtTheEndOfItsLife()
    {
        foreach (var (arrivesAt, goes) in new[] { (4000, true), (6000, false) })
        {
            using var assets = new TempAssets();
            var world = PunisherWorld(assets, PunisherData(time: "5", range: "650"), (3000, 100, 100000)); // far out of every orb's range
            world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
            var made = Spawned(world);
            Assert.AreEqual(15, made.Count, "the orbs come up with no mob in range");
            var hits = new List<MobWorld.Hit>();
            var went = OrbsWent(world, arrivesAt, hits);
            Assert.AreEqual(0, went.Count, "none goes, nothing is hit");
            Assert.AreEqual(0, hits.Count);
            var mob = world.Lives.Single();
            mob.X = 0; // a mob comes to the caster
            float cy = mob.Y - mob.BodyH / 2f;
            int inRange = made.Count(m => Math.Sqrt((m.X - mob.X) * (m.X - mob.X) + (m.Y - cy) * (m.Y - cy)) <= 650);
            went = OrbsWent(world, 2000, hits);
            Assert.AreEqual(goes ? inRange : 0, went.Count, goes ? "the orbs that waited go: exactly those within 650 px of the mob" : "the life (5 s) has run out: nothing is left to go");
            Assert.AreEqual(goes, hits.Count > 0, "and they hit it");
        }
    }

    // Over the wire: the caster and another player on the map get the same OrbSpawnEvent (the 15 orbs that came up: place, wait and life) and then the same OrbEvents (each orb that goes: start, target, seed and the id it came up
    // with): the ring, the flash, the path and the burst are played from them on each client with the same exported art and motion, so the two screens show the same coming up, setting off and landing.
    [TestMethod]
    public void Loopback_DotPunisher_BothEndsGetTheSameOrbs()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(PunisherData());
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 1_000_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        a.SendBuild(PunisherAt(15));
        a.SendSkillCast(Punisher, 625);
        var spawnsA = new List<OrbSpawnEvent>();
        var spawnsB = new List<OrbSpawnEvent>();
        var goneA = new List<OrbEvent>();
        var goneB = new List<OrbEvent>();
        for (int i = 0; i < 800 && (goneA.Sum(e => e.Orbs.Length) < 15 || goneB.Sum(e => e.Orbs.Length) < 15); i++)
        {
            while (a.TryTake<OrbSpawnEvent>(out var e)) spawnsA.Add(e);
            while (b.TryTake<OrbSpawnEvent>(out var e)) spawnsB.Add(e);
            while (a.TryTake<OrbEvent>(out var e)) goneA.Add(e);
            while (b.TryTake<OrbEvent>(out var e)) goneB.Add(e);
            Thread.Sleep(10);
        }
        Assert.AreEqual(1, spawnsA.Count, "one packet for all the orbs that came up");
        Assert.AreEqual(1, spawnsB.Count);
        Assert.AreEqual(15, spawnsB[0].Orbs.Length);
        CollectionAssert.AreEqual(spawnsA[0].Orbs, spawnsB[0].Orbs);
        Assert.AreEqual(a.PlayerId, spawnsB[0].Attacker, "the other side knows whose orbs they are");
        Assert.IsTrue(goneB.All(e => e.Attacker == a.PlayerId));
        Assert.IsTrue(spawnsB[0].Skill == Punisher && spawnsB[0].Map == 9 && spawnsB[0].Orbs.All(o => o.ReadyMs == 1080 && o.LifeMs > 19000));
        var orbsB = goneB.SelectMany(e => e.Orbs).ToList();
        Assert.AreEqual(15, orbsB.Count);
        CollectionAssert.AreEqual(goneA.SelectMany(e => e.Orbs).ToList(), orbsB, "the same orbs, seeds included, to both");
        Assert.IsTrue(goneB.All(e => e.Skill == Punisher && e.Map == 9) && orbsB.All(o => o.DelayMs == 0 && Math.Abs(o.ToX - 100) < 2)); // the mob walks 0.1 px a world tick: the end is its place at the tick the orb went in, not 100
        CollectionAssert.AreEquivalent(spawnsB[0].Orbs.Select(o => o.Id).ToList(), orbsB.Select(o => o.Id).ToList(), "each orb that came up is the one that goes");
        Assert.IsFalse(b.TryTake<BallEvent>(out _), "no ball event for an orb");
    }

    // The server counts the landing from the orbs' own paths: a hit never comes before the earliest orb lands (the tick it went in, 1100 ms, and AtomFlight.LandMs of its seed), and comes within one world tick of it (the
    // world ticks every 100 ms), and the damage of an orb is dealt then, not when it is sent.
    [TestMethod]
    public void DotPunisher_DamageLandsAtTheTimeTheFlightFunctionGives()
    {
        using var assets = new TempAssets();
        var data = PunisherData();
        var world = PunisherWorld(assets, data, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var went = new List<(int Ms, OrbEvent.Orb Orb)>();
        int firstHit = -1;
        for (int ms = 100; ms <= 3000 && firstHit < 0; ms += 100)
        {
            if (Ticks(world, 100).Any(h => !h.Dot)) firstHit = ms;
            went.AddRange(Orbs(world).Select(o => (ms, o)));
        }
        int first = went.Min(w => w.Ms + AtomFlight.LandMs(data.Motion, w.Orb.FromX, w.Orb.FromY, w.Orb.ToX, w.Orb.ToY, w.Orb.Seed));
        Assert.IsTrue(went.Select(w => AtomFlight.LandMs(data.Motion, w.Orb.FromX, w.Orb.FromY, w.Orb.ToX, w.Orb.ToY, w.Orb.Seed)).Distinct().Count() > 1, "the paths are not all alike");
        Assert.IsTrue(firstHit >= first && firstHit <= first + 200, $"first hit at {firstHit} ms, the earliest orb lands at {first} ms");
    }

    // The orbs live WZ time seconds: an orb that would land after its life does not go. With a steady start (500, 25), one mob at (100, 100) and a steady roll every orb has the same seed and so lands at the same time, the tick
    // it goes in (1100 ms) and AtomFlight.LandMs of its path: a life 1 ms longer than that has all 15, a life 1 ms shorter has none go.
    [TestMethod]
    public void DotPunisher_OrbsLiveWzTime()
    {
        int landsAt;
        using (var assets = new TempAssets())
        {
            var data = PunisherData();
            var world = PunisherWorld(assets, data, (100, 100, 100000));
            world.SkillStrike(7, 0, 100, true, new TopRoll(), PunisherAt(15), Punisher, 625);
            var (ms, orb) = OrbsWent(world, 1200)[0];
            landsAt = ms + AtomFlight.LandMs(data.Motion, orb.FromX, orb.FromY, orb.ToX, orb.ToY, orb.Seed);
        }
        foreach (var (time, orbs) in new[] { ((landsAt + 1) / 1000.0, 15), ((landsAt - 1) / 1000.0, 0), (20.0, 15) })
        {
            using var assets = new TempAssets();
            var world = PunisherWorld(assets, PunisherData(time.ToString(System.Globalization.CultureInfo.InvariantCulture)), (100, 100, 100000));
            world.SkillStrike(7, 0, 100, true, new TopRoll(), PunisherAt(15), Punisher, 625);
            Assert.AreEqual(orbs, OrbsWent(world, 1200).Count, $"time {time}");
        }
    }

    // An orb whose mob is dead when it lands flies on to another mob in range while its life lasts: the frail mob (1 HP) takes one orb, the 14 others land on the other mob, none is wasted.
    [TestMethod]
    public void DotPunisher_OrbOfADeadMob_FliesOnToAnotherMob()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(), (100, 100, Frail), (300, 100, 100000));
        var frailMob = world.Lives.First(m => m.MobId == Frail);
        frailMob.HomeX = 100000; // its 2 s respawn stays out of the orbs' range
        int frail = frailMob.Uid;
        int sturdy = world.Lives.First(m => m.MobId == 100000).Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var hits = new List<MobWorld.Hit>();
        var went = OrbsWent(world, 10000, hits);
        var later = went.Where(w => w.Orb.Id == 0).ToList(); // the orbs that flew on were never parked
        Assert.AreEqual(5, hits.Count(h => h.Uid == frail), "the one orb that killed it");
        Assert.AreEqual(14 * 5, hits.Count(h => h.Uid == sturdy), "the other 14 orbs, the ones sent to the frail mob flew on");
        Assert.IsTrue(went.Count > 15, "the orbs that flew on were told to the clients again");
        Assert.IsTrue(later.Count > 0 && later.All(w => w.Orb.DelayMs == 0 && w.Orb.TargetUid == sturdy && Math.Abs(w.Orb.ToX - 300) < 50), "an orb that flies on is its own event of one orb with no wait, to the other mob (it walks a little: not exactly 300)");
    }

    // An orb whose mob is dead when it lands and that has no other mob in range stands where the mob died: a new OrbSpawnEvent (new ids, no wait) tells the clients, and a mob that comes into range later sets it going
    // with that new id. One orb kills the frail mob (1 HP); the others (those in range of it) stand again; a sturdy mob far away then comes under them.
    [TestMethod]
    public void DotPunisher_OrbOfADeadMob_WithNoOtherMobInRange_StandsAgain_AndGoesWhenAMobComes()
    {
        using var assets = new TempAssets();
        var world = PunisherWorld(assets, PunisherData(range: "650"), (100, 100, Frail), (5000, 100, 100000));
        var frail = world.Lives.First(m => m.MobId == Frail);
        frail.HomeX = 100000; // its 2 s respawn stays out of range
        var sturdy = world.Lives.First(m => m.MobId == 100000);
        world.SkillStrike(7, 0, 100, true, new Random(1), PunisherAt(15), Punisher, 625);
        var first = Spawned(world);
        var hits = new List<MobWorld.Hit>();
        var went = OrbsWent(world, 3000, hits);
        Assert.AreEqual(5, hits.Count(h => h.Uid == frail.Uid), "one orb killed it (5 hits)");
        Assert.IsTrue(went.Count >= 10 && went.All(w => w.Orb.TargetUid == frail.Uid), $"{went.Count} orbs in range went to the frail mob");
        var again = Spawned(world);
        Assert.AreEqual(went.Count - 1, again.Count, "each orb whose mob had died stands again (the one that landed is gone)");
        Assert.IsTrue(again.All(s => s.ReadyMs == 0 && s.LifeMs > 0 && first.All(f => f.Id != s.Id)), "new ids, may go at once, a life left");
        Assert.IsTrue(again.All(s => Math.Abs(s.X - 100) < 5), "they stand where the mob died");
        sturdy.X = 100; // a mob comes to them
        var after = OrbsWent(world, 1000, hits);
        CollectionAssert.AreEquivalent(again.Select(s => s.Id).ToList(), after.Select(w => w.Orb.Id).ToList(), "each standing orb goes, with the id it stood with");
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
