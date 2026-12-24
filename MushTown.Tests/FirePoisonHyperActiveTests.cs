using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// The two hyper skills with a mechanic of their own (T-20261201155218): Megiddo Flame (212.img 2121052, flames that split) and Inferno Aura (2121054, a toggle that pulses). Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int Megiddo = WzSkillData.MegiddoFlame;
    private const int Inferno = WzSkillData.InfernoAura;
    private const int Boss = 100001;

    // Megiddo Flame as 212.img writes it (max level 1): fire, 4 hits of 380% on one mob, 3 flames from above the caster that fly after 720 ms, at most 11 flames, 1 more flame a hit, 55% less final damage for
    // the flames after the first on one mob, a DoT of 700% every 1 s for 30 s, the atom search box of 600 x 600.
    private static WzSkillData MegiddoData(int expire = 5000)
    {
        var data = new WzSkillData { SkillId = Megiddo, MaxLevel = 1, Kind = WzSkillData.KindActive, ElemAttr = "f" };
        foreach (var (key, value) in new[] { ("mpCon", 500), ("damage", 380), ("attackCount", 4), ("mobCount", 1), ("bulletCount", 3), ("x", 11), ("v2", 1), ("u", 55), ("dot", 700), ("dotInterval", 1), ("dotTime", 30), ("cooltime", 50) })
            data.Common[key] = SkillFormula.Levels(value.ToString(), 1);
        data.Vectors["lt"] = new[] { -400, -400 };
        data.Vectors["rb"] = new[] { 400, 200 };
        data.Vectors["flame0"] = new[] { -151, -241 };
        data.Vectors["flame1"] = new[] { -6, -296 };
        data.Vectors["flame2"] = new[] { 150, -231 };
        data.Vectors["atomLt"] = new[] { -300, -300 };
        data.Vectors["atomRb"] = new[] { 300, 300 };
        data.Info["enableDelay"] = "720";
        data.Info["createDelay"] = "480";
        data.Info["expire"] = expire.ToString();
        data.Info["splitCreateDelay"] = "180";
        data.Info["splitEnableDelay"] = "480";
        data.BallFrames.Add("skill/wz/2121052/ball/0.png");
        return data;
    }

    // Inferno Aura as 212.img writes it (max level 1): fire, 2 hits of 400% on up to 10 mobs in a 600 x 300 box, 100 MP a second, a pulse every 3000 ms, a DoT of 500% every 1 s for 30 s. No action, no cooldown.
    internal static WzSkillData InfernoData()
    {
        var data = new WzSkillData { SkillId = Inferno, MaxLevel = 1, Kind = WzSkillData.KindActive, ElemAttr = "f" };
        foreach (var (key, value) in new[] { ("mpCon", 100), ("damage", 400), ("attackCount", 2), ("mobCount", 10), ("subTime", 3000), ("dot", 500), ("dotInterval", 1), ("dotTime", 30) })
            data.Common[key] = SkillFormula.Levels(value.ToString(), 1);
        data.Vectors["lt"] = new[] { -300, -150 };
        data.Vectors["rb"] = new[] { 300, 150 };
        return data;
    }

    // A map with mobs of the given ids at (x, y); the caster stands at (0, 100) in the tests below. 1 000 000 000 HP each, the boss has twice that.
    private static MobWorld MegiddoWorld(TempAssets assets, params (int x, int y, int mob)[] mobs)
    {
        assets.AddMap(7, "[" + string.Join(",", mobs.Select(m => $$"""{"MobId":{{m.mob}},"X":{{m.x}},"Cy":{{m.y}}}""")) + "]", Floor);
        assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 1, level: 200);
        assets.AddMob(Boss, 2_000_000_000, 0.1, 0, speed: 1, level: 200, boss: true);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        return world;
    }

    // One flame of a Megiddo Flame cast as the OrbEvents tell it (the world's events, taken once).
    private sealed record Flame(int Skill, int Map, float FromX, float FromY, float ToX, float ToY, int DelayMs, int Seed, int TargetUid, int Id);

    private static List<Flame> Flames(MobWorld world) =>
        world.TakeOrbs().SelectMany(e => e.Orbs.Select(o => new Flame(e.Skill, e.Map, o.FromX, o.FromY, o.ToX, o.ToY, o.DelayMs, o.Seed, o.TargetUid, o.Id))).ToList();

    // How long a flame flies: the pure function the server counts the landing time with (the curve of its seed, the speed of the skill).
    private static int FlightOf(Flame f) => BezierFlight.FlightMs(f.FromX, f.FromY, f.ToX, f.ToY, BezierFlight.ArmsOf(f.Seed, MegiddoFlame.ArmPx), MegiddoFlame.SpeedPxPerSec);

    // The tick a flame that went in the tick at launchMs lands in: the first tick that is a whole flight after it (the server counts the flight from the tick it went in).
    private static int LandTick(int launchMs, Flame f) => launchMs + (int)Math.Ceiling(FlightOf(f) / 100.0) * 100;

    // What the flames of a cast did tick by tick (100 ms ticks of the world, the first tick ends at 100 ms): when each went, the hits (not the DoT) of each tick, and the orbs that came up (the cast's own too: call this
    // right after the cast).
    private sealed record FlameRun(List<(int Ms, Flame Flame)> Went, List<(int Ms, MobWorld.Hit Hit)> Hits, List<OrbSpawnEvent.Spawn> Spawned);

    private static FlameRun RunFlames(MobWorld world, int toMs)
    {
        var run = new FlameRun(new(), new(), world.TakeOrbSpawns().SelectMany(e => e.Orbs).ToList());
        for (int ms = 100; ms <= toMs; ms += 100)
        {
            run.Hits.AddRange(Ticks(world, 100).Where(h => !h.Dot).Select(h => (ms, h)));
            run.Went.AddRange(Flames(world).Select(f => (ms, f)));
            run.Spawned.AddRange(world.TakeOrbSpawns().SelectMany(e => e.Orbs));
        }
        return run;
    }

    // The flames of a cast: an orb for each of the three WZ starts, above the caster (mirrored when he faces right), up from the cast and ready to go after the WZ wait 720 ms; each looks for a mob in the atom box round
    // its own start and goes at the first tick after the wait, to the three mobs (the pick gives each mob one flame first). The cast itself hits nothing. The three mobs stand where all three flames reach them.
    [TestMethod]
    public void Megiddo_CastMakesTheThreeFlames_AtTheWzStarts()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (-100, 100, 100000), (0, 100, 100000), (100, 100, 100000));
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Megiddo, 380).Count);
        var spawns = world.TakeOrbSpawns();
        Assert.AreEqual(1, spawns.Count, "one event for the three flames");
        Assert.IsTrue(spawns[0].Skill == Megiddo && spawns[0].Map == 7);
        var orbs = spawns[0].Orbs;
        Assert.AreEqual(3, orbs.Length);
        CollectionAssert.AreEqual(new[] { (151f, -141f), (6f, -196f), (-150f, -131f) }, orbs.Select(o => (o.X, o.Y)).ToArray()); // flame0..2 mirrored for a caster that faces right, 100 + pos.y
        Assert.IsTrue(orbs.All(o => o.ReadyMs == 720), "they may go after the wait 720 ms");
        Assert.AreEqual(3, orbs.Select(o => o.Id).Distinct().Count());
        var run = RunFlames(world, 900);
        Assert.AreEqual(3, run.Went.Count, "each goes, in the first tick after the wait (800 ms)");
        Assert.IsTrue(run.Went.All(w => w.Ms == 800 && w.Flame.Skill == Megiddo && w.Flame.Map == 7 && w.Flame.DelayMs == 0));
        CollectionAssert.AreEquivalent(orbs.Select(o => o.Id).ToList(), run.Went.Select(w => w.Flame.Id).ToList(), "each orb that came up is the one that goes");
        Assert.AreEqual(3, run.Went.Select(w => w.Flame.ToX).Distinct().Count(), "each mob has one flame");
    }

    // Each flame has a seed of its own (its own curve) and names the mob it follows: the uid of the mob it was aimed at, at the place the mob stood.
    [TestMethod]
    public void Megiddo_EachFlameHasItsOwnSeed_AndNamesItsMob()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (-100, 100, 100000), (0, 100, 100000), (100, 100, 100000));
        var uids = world.Lives.ToDictionary(m => m.Uid, m => m.X);
        world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Megiddo, 380);
        var flames = RunFlames(world, 900).Went.Select(w => w.Flame).ToList();
        Assert.AreEqual(3, flames.Select(f => f.Seed).Distinct().Count(), "three curves");
        CollectionAssert.AreEquivalent(uids.Keys.ToList(), flames.Select(f => f.TargetUid).ToList(), "one flame follows each mob");
        Assert.IsTrue(flames.All(f => Math.Abs(f.ToX - uids[f.TargetUid]) < 2), "aimed at the mob's place when the flame went (it walks about 0.1 px a tick)");
    }

    // A flame follows its mob to the landing and the damage lands on the mob as it stands then; a mob that died on the way takes nothing and no new target is picked for the flame (the old rule: it goes out). One mob of 1 HP:
    // the first flame kills it with its 4 hits, the other two flames of the cast find it gone, and the first one's split finds no mob in its range, so it waits there until the atoms expire: 3 flames went, 4 flames came up, 4 hits.
    [TestMethod]
    public void Megiddo_FlameOfADeadMob_GoesOut()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        assets.AddMap(7, """[{"MobId":100002,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100002, 1, 0.1, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.Lives.Single().HomeX = 100000; // its 2 s respawn stays out of every flame's range
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        var run = RunFlames(world, 8000);
        Assert.AreEqual(3, run.Went.Count);
        Assert.AreEqual(4, run.Spawned.Count, "the three of the cast and the one the first hit made: it waits where the mob died");
        Assert.AreEqual(4, run.Hits.Count, "only the first flame hit it");
    }

    // A flame lands after the wait and its flight (the first server tick after): 4 hits of 380% on its mob, then the flame splits. One mob alone: all the flames go to it. Nothing is hit before the first flame lands. The time of
    // a flight is the one the flight function gives for the flame's seed (it was 1250 ms for every flame before the flames were made as fast as DoT Punisher's orbs).
    [TestMethod]
    public void Megiddo_FlamesLandAfterTheFlight_FourHitsEach()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        var run = RunFlames(world, 3000);
        int first = run.Went.Where(w => w.Ms == 800).Min(w => LandTick(800, w.Flame)); // the wait before it goes (720, the tick after it: 800), the flight, one server tick
        Assert.AreEqual(0, run.Hits.Count(h => h.Ms < first), "no number before the first flame lands");
        var hits = run.Hits.Where(h => h.Ms == first).ToList();
        Assert.IsTrue(hits.Count >= 4 && hits.Count % 4 == 0, $"{hits.Count} hits");
        Assert.IsTrue(run.Hits.All(h => h.Hit.Skill == Megiddo));
    }

    // The final damage cut: the flames after the first on one mob do WZ u (55) percent less final damage. With a steady roll (full mastery) the first flame's hit and the next flame's hit differ by exactly that.
    [TestMethod]
    public void Megiddo_LaterFlamesOnTheSameMob_Do55PercentLessFinalDamage()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new TopRoll(), Steady with { CritPct = 0 }, Megiddo, 380); // the top roll every time: the numbers are exact
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < 40; i++) hits.AddRange(Ticks(world, 100).Where(h => !h.Dot));
        var damages = hits.Select(h => h.Damage).Distinct().OrderByDescending(d => d).ToList();
        Assert.AreEqual(2, damages.Count, "the hits of the first flame, and the cut ones");
        Assert.AreEqual(0.45, damages[1] / (double)damages[0], 0.01);
        Assert.AreEqual(4, hits.Count(h => h.Damage == damages[0])); // the first flame is the only one uncut: its four hits
    }

    // The exact numbers: a hit of the first flame is the WZ 380% through the damage chain (top roll, no crit), a hit of a later flame on the same mob is the same with final damage -55.
    [TestMethod]
    public void Megiddo_HitIsTheWz380Percent_AndTheLaterFlamesTheCutOne()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        var build = Steady with { CritPct = 0 };
        world.SkillStrike(7, 0, 100, false, new TopRoll(), build, Megiddo, 380);
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < 40; i++) hits.AddRange(Ticks(world, 100).Where(h => !h.Dot));
        double top = new TopRoll().NextDouble();
        long full = Damage.SkillCalc(top, top, 0.1, build, 380, 200, "", AttackElement.Fire);
        long cut = Damage.SkillCalc(top, top, 0.1, build, 380, 200, "", AttackElement.Fire, extraFinalPct: -55);
        Assert.AreEqual(4, hits.Count(h => h.Damage == full), "the first flame: four hits of exactly 380%");
        Assert.AreEqual(hits.Count - 4, hits.Count(h => h.Damage == cut), "every other hit is the cut one");
    }

    // The first three flames pick by distance from their own start, not from the map's (0, 0): a caster at x 1000 with mobs 100, 200 and 300 px to his left gives each mob one flame, and the first flame goes to the nearest
    // one in its box (the box of a flame is 300 px to each side of its own start).
    [TestMethod]
    public void Megiddo_OpeningFlames_PickByDistanceFromTheCaster()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        assets.AddMap(7, """[{"MobId":100000,"X":700,"Cy":100},{"MobId":100000,"X":900,"Cy":100},{"MobId":100000,"X":800,"Cy":100}]""", """[{"X1":0,"Y1":100,"X2":2000,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.SkillStrike(7, 1000, 100, true, new Random(1), Steady, Megiddo, 380); // facing right: the flames start at 1151, 1006 and 850
        var balls = RunFlames(world, 900).Went.Select(w => w.Flame).ToList();
        CollectionAssert.AreEqual(new[] { 900f, 800f, 700f }, balls.Select(b => MathF.Round(b.ToX / 10) * 10).ToArray(), "one flame each, the nearest mob first (to the nearest 10 px: the mobs walked about 0.1 px a tick for the 8 ticks of the wait)");
    }

    // At most x (11) flames in a cast, the first three included: each landed flame makes one more until the cap. One mob: 11 flames, 4 hits each; and the balls told to everyone are 11.
    [TestMethod]
    public void Megiddo_SplitsUpToElevenFlames_ThenStops()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData(60000)); // these tests are about the cap x (11), the search box and the boss, not the expire (the faster flames reach the cap with the real expire too, see Megiddo_SplitFlamesWaitThenFlyTheCurve): the atoms are made to live long here
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        int balls = Flames(world).Count;
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < 100; i++)
        {
            hits.AddRange(Ticks(world, 100).Where(h => !h.Dot));
            balls += Flames(world).Count;
        }
        Assert.AreEqual(11, balls);
        Assert.AreEqual(11 * 4, hits.Count);
    }

    // The time of a cast on one mob (WZ createDelay 480 + expire 5000 = 5480 ms of life, the flames wait 720 ms, a split waits 480 ms): the three flames of the cast go at 800 ms (the first tick after the wait) and
    // each lands a flight later (the flight function of its seed), on the tick that is a whole flight after it went; each landing makes one flame that comes up at the mob and may go after 480 ms. The flights are short
    // (about 0.5 s, as DoT Punisher's), so the atoms do not expire before the cap x (11): 3 + 3 + 3 + 2 flames and 44 hits (with the old 1250 ms flights the expire cut them at 9 flames and 36 hits). Nothing is hit while a
    // flame waits or flies. The flames of the cast are told with the wait 720 ms, the split ones with 480 ms.
    [TestMethod]
    public void Megiddo_SplitFlamesWaitThenFlyTheCurve_AndTheyHitWhenTheyAreBack()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        var run = RunFlames(world, 8000);
        var expected = run.Went.GroupBy(w => LandTick(w.Ms, w.Flame)).OrderBy(g => g.Key).Select(g => (g.Key, g.Count() * 4)).ToList();
        var landings = run.Hits.GroupBy(h => h.Ms).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())).ToList();
        CollectionAssert.AreEqual(expected, landings, "every flame hits 4 times, on the tick a flight after it went; nothing else is hit");
        Assert.AreEqual(11, run.Went.Count, "3 + 3 + 3 + 2: the cap x (11) is reached with the real expire");
        Assert.AreEqual(11, run.Spawned.Count);
        Assert.AreEqual(44, run.Hits.Count);
        Assert.AreEqual(3, run.Spawned.Count(o => o.ReadyMs == 720));
        Assert.AreEqual(8, run.Spawned.Count(o => o.ReadyMs == 480));
        Assert.IsTrue(run.Went.Skip(3).All(w => run.Hits.Any(h => h.Ms < w.Ms)), "a split flame goes only after a hit made it");
    }

    // The edge of the expire: a flame goes only if it lands before the atoms have expired (WZ createDelay + expire after the cast), by its own flight. The flames of the cast go at 800 ms; with the life set to the landing
    // time of the slowest of them all three go, one ms less and the slowest stays where it is (the atoms expire before it would hit). The time numbers come from the flames' own flights (they were fixed 1250 ms ones before).
    [TestMethod]
    public void Megiddo_AFlameThatWouldLandAfterTheAtomsExpire_DoesNotGo()
    {
        using var reference = new TempAssets();
        reference.AddWzSkill(MegiddoData(60000));
        var refWorld = MegiddoWorld(reference, (100, 100, 100000));
        refWorld.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        int landing = RunFlames(refWorld, 900).Went.Max(w => w.Ms + FlightOf(w.Flame)); // the ideal time (no server tick in it) the slowest flame hits at
        foreach (var (expire, flames) in new[] { (landing - 480, 3), (landing - 481, 2) })
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(MegiddoData(expire));
            var world = MegiddoWorld(assets, (100, 100, 100000));
            world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
            Assert.AreEqual(flames, RunFlames(world, 900).Went.Count, $"expire {expire}");
        }
    }

    // A split flame is picked from the atom box (600 x 600) round the mob it came from: a mob outside it is never picked.
    [TestMethod]
    public void Megiddo_SplitFlame_SearchesOnlyTheAtomBoxAroundTheHitMob()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData(60000)); // these tests are about the cap x (11), the search box and the boss, not the expire (the faster flames reach the cap with the real expire too, see Megiddo_SplitFlamesWaitThenFlyTheCurve): the atoms are made to live long here
        var world = MegiddoWorld(assets, (100, 100, 100000), (900, 100, 100000)); // the second is out of the caster's box (400) and 800 px from the first
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        var balls = Flames(world).ToList();
        for (int i = 0; i < 100; i++)
        {
            Ticks(world, 100);
            balls.AddRange(Flames(world));
        }
        Assert.AreEqual(11, balls.Count);
        Assert.IsTrue(balls.All(b => b.ToX < 300), "every flame goes to the near mob");
    }

    // A boss is picked first, the one with the most HP first (WZ findBossFirst), whatever stands nearer: every flame of the cast goes to the boss (when it is in range of the flame).
    [TestMethod]
    public void Megiddo_BossFirst()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData(60000)); // these tests are about the cap x (11), the search box and the boss, not the expire (the faster flames reach the cap with the real expire too, see Megiddo_SplitFlamesWaitThenFlyTheCurve): the atoms are made to live long here
        var world = MegiddoWorld(assets, (50, 100, 100000), (100, 100, Boss), (-100, 100, 100000)); // the boss stands where all three flames reach it (their boxes are 300 px to each side of their starts)
        world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Megiddo, 380);
        var balls = Flames(world).ToList();
        for (int i = 0; i < 100; i++)
        {
            Ticks(world, 100);
            balls.AddRange(Flames(world));
        }
        Assert.AreEqual(11, balls.Count);
        Assert.IsTrue(balls.All(b => Math.Abs(b.ToX - 100) < 10), "the boss at x 100 gets them all (the tolerance is 10 px, was 3: the cast is longer now, 7.5 s of ticks for 11 flames, and the walking boss moves about 6 px in it)");
    }

    // The DoT of the cast: 700% every 1 s for 30 s on the mob a flame hit; no mob in the box of the flames: the flames come up, stand where they are, and none goes or hits (they are gone when the atoms expire).
    [TestMethod]
    public void Megiddo_PutsTheDotOnTheHitMob_AndNothingWithNoMobInTheBox()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        int ticks = 0; // the DoT ticks since the last flame landed (a flame again refreshes the DoT: the time restarts)
        for (int i = 0; i < 400; i++)
        {
            var step = Ticks(world, 100);
            ticks = step.Any(h => !h.Dot) ? 0 : ticks + step.Count(h => h.Dot && h.Skill == Megiddo);
            if (i == 99) CollectionAssert.Contains(world.DotSkills(uid).ToList(), Megiddo);
        }
        Assert.AreEqual(30, ticks, "one tick a second for the 30 s after the last flame");
        Assert.AreEqual(0, world.DotSkills(uid).Count);

        using var assets2 = new TempAssets();
        assets2.AddWzSkill(MegiddoData());
        var empty = MegiddoWorld(assets2, (900, 100, 100000)); // outside the box
        empty.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        var none = RunFlames(empty, 8000);
        Assert.AreEqual(3, none.Spawned.Count, "the flames come up with no mob in range");
        Assert.AreEqual(0, none.Went.Count, "and none goes");
        Assert.AreEqual(0, none.Hits.Count);
    }

    // A flame that waits with no mob in its box goes when a mob comes into the box (and hits it); when the atoms have expired (5480 ms from the cast) nothing is left to go.
    [TestMethod]
    public void Megiddo_FlameWaitsForAMob_GoesWhenOneComes_AndIsGoneWhenTheAtomsExpire()
    {
        foreach (var (arrivesAt, goes) in new[] { (3000, true), (6000, false) })
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(MegiddoData());
            var world = MegiddoWorld(assets, (900, 100, 100000)); // out of every flame's box
            world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
            var before = RunFlames(world, arrivesAt);
            Assert.AreEqual(3, before.Spawned.Count);
            Assert.AreEqual(0, before.Went.Count, "none goes while no mob is in a box");
            Assert.AreEqual(0, before.Hits.Count);
            world.Lives.Single().X = 100; // a mob comes to the caster
            var after = RunFlames(world, 2000);
            Assert.AreEqual(goes, after.Went.Count > 0, goes ? "the flames that waited go" : "the atoms have expired: nothing is left to go");
            Assert.AreEqual(goes, after.Hits.Count > 0, "and they hit it");
        }
    }

    // A caster that leaves the map takes his flames away (CancelBalls: the flames are casts of the world): nothing lands.
    [TestMethod]
    public void Megiddo_CasterLeaves_NoFlameLands()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380, attacker: 5);
        world.CancelBalls(5);
        Assert.AreEqual(0, Enumerable.Range(0, 100).Sum(_ => Ticks(world, 100).Count));
        Assert.AreEqual(0, Flames(world).Count, "and none that waited goes");
    }

    // Inferno Aura's pulse is an ordinary cast judged with its WZ box (600 x 300 round the caster, at most 10 mobs): 2 hits each, the DoT on each, a mob outside the box not touched.
    [TestMethod]
    public void Inferno_PulseJudgesTheBox_TwoHitsAndTheDot()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(InfernoData());
        var world = MegiddoWorld(assets, (250, 100, 100000), (-250, 100, 100000), (400, 100, 100000));
        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Inferno, 400);
        Assert.AreEqual(4, hits.Count); // two mobs in, two hits each; the mob at 400 is out
        Assert.IsTrue(hits.All(h => h.Skill == Inferno && !h.Dot));
        Assert.AreEqual(2, hits.Select(h => h.Uid).Distinct().Count());
        foreach (int uid in hits.Select(h => h.Uid).Distinct()) CollectionAssert.Contains(world.DotSkills(uid).ToList(), Inferno);
    }

    // What the skill is (its traits): a toggle whose hits set nothing off (the official text excludes Inferno Aura from Ignite).
    [TestMethod]
    public void Inferno_Traits_ToggleAndNoHitTriggers()
    {
        var traits = SkillRegistry.Default.Find(Inferno)!.Traits;
        Assert.IsTrue(traits.HasFlag(SkillTraits.Toggle));
        Assert.IsTrue(traits.HasFlag(SkillTraits.NoHitTriggers));
    }

    // The key: off turns on and pays the first second (100 MP); on turns off and pays nothing back. Not learned (level 0) or too little MP: refused, nothing paid.
    [TestMethod]
    public void Inferno_Key_TurnsOnPaysTheFirstSecond_AndOffAgain()
    {
        var fighter = new Fighter();
        var wz = InfernoData();
        var chara = new CharaSlot { Mp = 1000 };
        Assert.IsFalse(fighter.Toggle(chara, wz, 0));
        Assert.IsFalse(fighter.Toggle(null, wz, 1));
        Assert.IsFalse(fighter.Toggle(new CharaSlot { Mp = 99 }, wz, 1));
        Assert.AreEqual(0, fighter.Toggles.Count);
        Assert.IsTrue(fighter.Toggle(chara, wz, 1));
        Assert.AreEqual(900, chara.Mp);
        Assert.IsTrue(fighter.Toggles.ContainsKey(Inferno));
        Assert.IsTrue(fighter.Toggle(chara, wz, 1));
        Assert.AreEqual(900, chara.Mp);
        Assert.AreEqual(0, fighter.Toggles.Count);
    }

    // On: 100 MP every second (the key paid the first), and a pulse every 3000 ms (the first one 3 s after the key), counted in 100 ms steps.
    [TestMethod]
    public void Inferno_On_PaysEverySecond_PulsesEvery3Seconds()
    {
        var fighter = new Fighter();
        var wz = InfernoData();
        var skills = new Dictionary<int, WzSkillData> { [Inferno] = wz };
        var chara = new CharaSlot { Mp = 10000 };
        fighter.Toggle(chara, wz, 1);
        var pulses = new List<int>();
        for (int ms = 100; ms <= 9000; ms += 100)
        {
            fighter.TickToggles(100, chara, skills);
            if (fighter.PulsesDue.Count > 0) pulses.Add(ms);
            Assert.AreEqual(10000 - 100 * (1 + ms / 1000), chara.Mp, $"MP at {ms} ms"); // paid at 0, 1000, 2000...
        }
        CollectionAssert.AreEqual(new[] { 3000, 6000, 9000 }, pulses);
        Assert.IsTrue(fighter.Toggles.ContainsKey(Inferno));
    }

    // The MP runs out: at the payment it cannot make the toggle turns itself off (TogglesEnded), with no pulse at that step, and nothing more is paid.
    [TestMethod]
    public void Inferno_MpRunsOut_TurnsItselfOff()
    {
        var fighter = new Fighter();
        var wz = InfernoData();
        var skills = new Dictionary<int, WzSkillData> { [Inferno] = wz };
        var chara = new CharaSlot { Mp = 250 };
        fighter.Toggle(chara, wz, 1); // 150 left
        var ended = new List<int>();
        for (int ms = 100; ms <= 5000; ms += 100)
        {
            fighter.TickToggles(100, chara, skills);
            if (fighter.TogglesEnded.Count > 0) ended.Add(ms);
            Assert.AreEqual(0, fighter.PulsesDue.Count, "the pulse at 3 s never comes: it was off at 2 s");
        }
        CollectionAssert.AreEqual(new[] { 2000 }, ended); // 50 left after 1 s, at 2 s it cannot pay 100
        Assert.AreEqual(50, chara.Mp);
        Assert.AreEqual(0, fighter.Toggles.Count);
    }

    // The state is the fighter's own (a map change touches nothing of it: the server holds none), the ordinary clocks do not end it, and a new session starts with it off.
    [TestMethod]
    public void Inferno_StateIsTheFighters_ResetClearsIt()
    {
        var fighter = new Fighter();
        fighter.Toggle(new CharaSlot { Mp = 500 }, InfernoData(), 1);
        fighter.Tick(5000);
        Assert.IsTrue(fighter.Toggles.ContainsKey(Inferno));
        fighter.Reset();
        Assert.AreEqual(0, fighter.Toggles.Count);
    }

    // A fire hit of Megiddo Flame may start Ignite's wall like every fire skill; the hit of Inferno Aura never does (the official text: Inferno Aura is excluded).
    [TestMethod]
    public void Ignite_Megiddo_Starts_Inferno_DoesNot()
    {
        var fire = Mage.WithPassive(MushTown.Skills.Ignite.Prop, 100);
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        assets.AddWzSkill(IgniteData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), fire, Megiddo, 380);
        world.TakeZones();
        for (int i = 0; i < 40; i++) Ticks(world, 100);
        Assert.IsTrue(world.TakeZones().Any(z => z.Skill == Ignite), "a landed flame started a wall");

        using var assets2 = new TempAssets();
        assets2.AddWzSkill(InfernoData());
        assets2.AddWzSkill(IgniteData());
        var pulse = MegiddoWorld(assets2, (100, 100, 100000));
        pulse.SkillStrike(7, 0, 100, true, new Random(1), fire, Inferno, 400);
        Assert.AreEqual(0, pulse.TakeZones().Count);
    }

    // The cost of Megiddo Flame is WZ's: 500 MP and a cooldown of 50 s (a cast while it cools is refused). Inferno Aura has no cooldown (the toggle pays by the second, not through Pay).
    [TestMethod]
    public void Megiddo_PaysItsMp_AndCools50Seconds()
    {
        var wz = MegiddoData();
        var cost = new SkillCost();
        var cooldowns = new Dictionary<int, float>();
        var chara = new CharaSlot { Mp = 1200 };
        Assert.IsTrue(cost.Pay(chara, wz, 1, cooldowns));
        Assert.AreEqual(700, chara.Mp);
        Assert.AreEqual(50000f, cooldowns[Megiddo]);
        Assert.IsFalse(cost.Pay(chara, wz, 1, cooldowns));
        Assert.AreEqual(700, chara.Mp);
    }

    // Over the wire: another player on the map sees every flame of a Megiddo Flame cast (the 3 of the cast in one OrbSpawnEvent and the 8 the landed flames make in the tick loop: one OrbSpawnEvent each, and an OrbEvent of one flame for each that goes, sent by the tick), and sees
    // each pulse of an Inferno Aura as a cast effect (the SkillFx relay of the cast message). The caster's own client takes the same balls.
    [TestMethod]
    public void Loopback_OthersSeeTheFlames_AndThePulses()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        assets.AddWzSkill(InfernoData());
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
        a.SendSkillCast(Megiddo, 380);
        var seenByB = new List<OrbEvent>();
        var seenByA = new List<OrbEvent>();
        var spawnsB = new List<OrbSpawnEvent>();
        var spawnsA = new List<OrbSpawnEvent>();
        for (int i = 0; i < 1500 && (seenByB.Sum(e => e.Orbs.Length) < 11 || seenByA.Sum(e => e.Orbs.Length) < 11); i++)
        {
            while (b.TryTake<OrbEvent>(out var e)) seenByB.Add(e);
            while (a.TryTake<OrbEvent>(out var e)) seenByA.Add(e);
            while (b.TryTake<OrbSpawnEvent>(out var e)) spawnsB.Add(e);
            while (a.TryTake<OrbSpawnEvent>(out var e)) spawnsA.Add(e);
            Thread.Sleep(10);
        }
        var flamesB = seenByB.SelectMany(e => e.Orbs).ToList();
        var comeUpB = spawnsB.SelectMany(e => e.Orbs).ToList();
        Assert.AreEqual(11, flamesB.Count); // the flights are short: 3 + 3 + 3 + 2 flames, the cap x (11)
        Assert.AreEqual(11, seenByA.Sum(e => e.Orbs.Length));
        Assert.AreEqual(11, comeUpB.Count, "every flame came up first");
        Assert.IsTrue(seenByB.All(e => e.Skill == Megiddo && e.Map == 9) && spawnsB.All(e => e.Skill == Megiddo && e.Map == 9));
        Assert.AreEqual(3, comeUpB.Count(o => o.ReadyMs == 720), "the wait rides every flame to the others");
        Assert.AreEqual(8, comeUpB.Count(o => o.ReadyMs == 480));
        Assert.AreEqual(9, spawnsB.Count, "one event for the cast's three flames, one for each of the eight split flames");
        CollectionAssert.AreEquivalent(comeUpB.Select(o => o.Id).ToList(), flamesB.Select(o => o.Id).ToList(), "each flame that came up is the one that goes");
        Assert.AreEqual(11, flamesB.Select(o => o.Seed).Distinct().Count(), "each flame has a seed of its own: its own curve");
        Assert.IsTrue(flamesB.All(o => o.TargetUid != 0));
        CollectionAssert.AreEqual(seenByA.SelectMany(e => e.Orbs).ToList(), flamesB, "the caster and the other player get the same flames, seeds included");
        CollectionAssert.AreEqual(spawnsA.SelectMany(e => e.Orbs).ToList(), comeUpB, "and the same orbs that came up");
        Assert.IsTrue(seenByB.All(e => e.Attacker == a.PlayerId) && spawnsB.All(e => e.Attacker == a.PlayerId), "the other side knows whose flames they are");

        a.SendSkillCast(Inferno, 400);
        SkillFxEvent pulse = default;
        for (int i = 0; i < 500 && pulse.Skill != Inferno; i++)
        {
            if (!b.TryTakeFx(out pulse)) Thread.Sleep(10);
        }
        Assert.AreEqual(Inferno, pulse.Skill);
    }
}
