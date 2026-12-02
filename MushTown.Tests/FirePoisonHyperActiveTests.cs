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
    private static WzSkillData InfernoData()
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
    private sealed record Flame(int Skill, int Map, float FromX, float FromY, float ToX, float ToY, int DelayMs, int Seed, int TargetUid);

    private static List<Flame> Flames(MobWorld world) =>
        world.TakeOrbs().SelectMany(e => e.Orbs.Select(o => new Flame(e.Skill, e.Map, o.FromX, o.FromY, o.ToX, o.ToY, o.DelayMs, o.Seed, o.TargetUid))).ToList();

    // The flames of a cast: a ball for each of the three WZ starts, above the caster (mirrored when he faces right), flying after the WZ wait 720 ms, to the three mobs (the pick gives each mob one flame first);
    // the cast itself hits nothing.
    [TestMethod]
    public void Megiddo_CastMakesTheThreeFlames_AtTheWzStarts()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (-200, 100, 100000), (100, 100, 100000), (300, 100, 100000));
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Megiddo, 380).Count);
        var balls = Flames(world);
        Assert.AreEqual(3, balls.Count);
        CollectionAssert.AreEqual(new[] { (151f, -141f), (6f, -196f), (-150f, -131f) }, balls.Select(b => (b.FromX, b.FromY)).ToArray()); // flame0..2 mirrored for a caster that faces right, 100 + pos.y
        Assert.IsTrue(balls.All(b => b.Skill == Megiddo && b.Map == 7 && b.DelayMs == 720));
        Assert.AreEqual(3, balls.Select(b => b.ToX).Distinct().Count(), "each mob has one flame");
    }

    // Each flame has a seed of its own (its own curve) and names the mob it follows: the uid of the mob it was aimed at, at the place the mob stood.
    [TestMethod]
    public void Megiddo_EachFlameHasItsOwnSeed_AndNamesItsMob()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (-200, 100, 100000), (100, 100, 100000), (300, 100, 100000));
        var uids = world.Lives.ToDictionary(m => m.Uid, m => m.X);
        world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Megiddo, 380);
        var flames = Flames(world);
        Assert.AreEqual(3, flames.Select(f => f.Seed).Distinct().Count(), "three curves");
        CollectionAssert.AreEquivalent(uids.Keys.ToList(), flames.Select(f => f.TargetUid).ToList(), "one flame follows each mob");
        Assert.IsTrue(flames.All(f => f.ToX == uids[f.TargetUid]), "aimed at the mob's place when the flame was made");
    }

    // A flame follows its mob to the landing and the damage lands on the mob as it stands then; a mob that died on the way takes nothing and no new target is picked for the flame (the old rule: it goes out). One mob of 1 HP:
    // the first flame kills it with its 4 hits, the other two flames of the cast find it gone, and the first one's split finds no mob: 3 flames in all, 4 hits.
    [TestMethod]
    public void Megiddo_FlameOfADeadMob_GoesOut()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        assets.AddMap(7, """[{"MobId":100002,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100002, 1, 0.1, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        int flames = Flames(world).Count;
        var hits = new List<MobWorld.Hit>();
        for (int i = 0; i < 80; i++)
        {
            hits.AddRange(Ticks(world, 100).Where(h => !h.Dot));
            flames += Flames(world).Count;
        }
        Assert.AreEqual(3, flames);
        Assert.AreEqual(4, hits.Count, "only the first flame hit it");
    }

    // A flame lands after the wait and its flight (the first server tick after): 4 hits of 380% on its mob, then the flame splits. One mob alone: all the flames go to it.
    [TestMethod]
    public void Megiddo_FlamesLandAfterTheFlight_FourHitsEach()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        Flames(world);
        int landsAt = 720 + MegiddoFlame.FlightMs + MobWorld.TickMs; // the wait before it moves, the curve it flies (the same time for every distance), one server tick
        Assert.AreEqual(0, Ticks(world, landsAt - 1).Count(h => !h.Dot), "no number before the first flame lands");
        var hits = Ticks(world, 1).Where(h => !h.Dot).ToList();
        Assert.IsTrue(hits.Count >= 4 && hits.Count % 4 == 0, $"{hits.Count} hits");
        Assert.IsTrue(hits.All(h => h.Skill == Megiddo));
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

    // The first three flames pick by distance from their own start, not from the map's (0, 0): a caster at x 1000 with mobs 100, 200 and 300 px to his left gives each mob one flame, and the first flame goes to the nearest.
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
        var balls = Flames(world);
        CollectionAssert.AreEqual(new[] { 900f, 800f, 700f }, balls.Select(b => b.ToX).ToArray(), "one flame each, the nearest mob first");
    }

    // At most x (11) flames in a cast, the first three included: each landed flame makes one more until the cap. One mob: 11 flames, 4 hits each; and the balls told to everyone are 11.
    [TestMethod]
    public void Megiddo_SplitsUpToElevenFlames_ThenStops()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData(60000)); // these tests are about the cap x (11), the search box and the boss, not the expire: with the real expire (5000) one mob takes only 9 flames, so the atoms are made to live long here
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

    // The time of a cast on one mob (WZ createDelay 480 + expire 5000 = 5480 ms of life, the flames wait 720 ms, a split waits 480 ms, the curve takes 1250 ms): the three flames of the cast land at 2070 ms (1970 and one
    // server tick), the three they split off 1830 ms later (480 + 1250 + one tick), the three after that 1830 ms later again; the 4th round would land after the atoms expired, so it is not made: 9 flames, 36 hits.
    // The flames of the cast are told with the wait 720 ms, the split ones with 480 ms; nothing is hit while a flame waits or flies.
    [TestMethod]
    public void Megiddo_SplitFlamesWaitThenGoRound_AndTheyHitWhenTheyAreBack_UntilTheAtomsExpire()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        var world = MegiddoWorld(assets, (100, 100, 100000));
        world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
        var balls = Flames(world).ToList();
        var landings = new List<(int Ms, int Hits)>();
        for (int ms = 100; ms <= 8000; ms += 100)
        {
            int hits = Ticks(world, 100).Count(h => !h.Dot);
            if (hits > 0) landings.Add((ms, hits));
            balls.AddRange(Flames(world));
        }
        CollectionAssert.AreEqual(new[] { (2100, 12), (3900, 12), (5700, 12) }, landings, "the server ticks every 100 ms: 2070, 3900 and 5730 ms are seen at the tick after");
        Assert.AreEqual(3, landings.Count, "the 3rd round lands (5700 ms seen), no 4th round");
        Assert.AreEqual(9, balls.Count, "3 + 3 + 3: the 4th round's three flames are never made, so the cap x (11) is not reached with the real expire");
        Assert.AreEqual(3, balls.Count(b => b.DelayMs == 720));
        Assert.AreEqual(6, balls.Count(b => b.DelayMs == 480));
    }

    // The edge of the expire: the ball of the 3rd round is back at 720 + 1250 + 2 x (480 + 1250) = 5430 ms of the cast's clock (the picture time, not the damage time, which is one server tick later) and the atoms live to 480 + expire.
    // With the real expire 5000 the life is 5480: 50 ms to spare. A life of 5430 still has the 3rd round (3 + 3 + 3 flames), one ms less loses it (3 + 3). If FlightMs or the wait change, look at this edge again.
    [TestMethod]
    public void Megiddo_ThirdRoundPassesTheExpireByFiftyMs()
    {
        foreach (var (expire, flames) in new[] { (4950, 9), (4949, 6) })
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(MegiddoData(expire));
            var world = MegiddoWorld(assets, (100, 100, 100000));
            world.SkillStrike(7, 0, 100, false, new Random(1), Steady, Megiddo, 380);
            int balls = Flames(world).Count;
            for (int i = 0; i < 80; i++)
            {
                Ticks(world, 100);
                balls += Flames(world).Count;
            }
            Assert.AreEqual(flames, balls, $"expire {expire}");
        }
    }

    // A split flame is picked from the atom box (600 x 600) round the mob it came from: a mob outside it is never picked.
    [TestMethod]
    public void Megiddo_SplitFlame_SearchesOnlyTheAtomBoxAroundTheHitMob()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData(60000)); // these tests are about the cap x (11), the search box and the boss, not the expire: with the real expire (5000) one mob takes only 9 flames, so the atoms are made to live long here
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

    // A boss is picked first, the one with the most HP first (WZ findBossFirst), whatever stands nearer: every flame of the cast goes to the boss.
    [TestMethod]
    public void Megiddo_BossFirst()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData(60000)); // these tests are about the cap x (11), the search box and the boss, not the expire: with the real expire (5000) one mob takes only 9 flames, so the atoms are made to live long here
        var world = MegiddoWorld(assets, (50, 100, 100000), (350, 100, Boss), (-100, 100, 100000));
        world.SkillStrike(7, 0, 100, true, new Random(1), Steady, Megiddo, 380);
        var balls = Flames(world).ToList();
        for (int i = 0; i < 100; i++)
        {
            Ticks(world, 100);
            balls.AddRange(Flames(world));
        }
        Assert.AreEqual(11, balls.Count);
        Assert.IsTrue(balls.All(b => Math.Abs(b.ToX - 350) < 10), "the boss at x 350 gets them all (the tolerance is 10 px, was 3: the cast is longer now, 7.5 s of ticks for 11 flames, and the walking boss moves about 6 px in it)");
    }

    // The DoT of the cast: 700% every 1 s for 30 s on the mob a flame hit; no mob in the box, no flame.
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
        Assert.AreEqual(0, Flames(empty).Count);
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

    // Over the wire: another player on the map sees every flame of a Megiddo Flame cast (the 3 of the cast in one OrbEvent and the 6 the landed flames make in the tick loop, 3 rounds: an OrbEvent of one flame each, sent by the tick too), and sees
    // each pulse of an Inferno Aura as a cast effect (the SkillFx relay of the cast message). The caster's own client takes the same balls.
    [TestMethod]
    public void Loopback_OthersSeeTheFlames_AndThePulses()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MegiddoData());
        assets.AddWzSkill(InfernoData());
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 1_000_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 155);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 155);
        b.Connect("127.0.0.1", Net.Port + 155);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        a.SendSkillCast(Megiddo, 380);
        var seenByB = new List<OrbEvent>();
        var seenByA = new List<OrbEvent>();
        for (int i = 0; i < 1000 && (seenByB.Sum(e => e.Orbs.Length) < 9 || seenByA.Sum(e => e.Orbs.Length) < 9); i++)
        {
            while (b.TryTake<OrbEvent>(out var e)) seenByB.Add(e);
            while (a.TryTake<OrbEvent>(out var e)) seenByA.Add(e);
            Thread.Sleep(10);
        }
        var flamesB = seenByB.SelectMany(e => e.Orbs).ToList();
        Assert.AreEqual(9, flamesB.Count); // the real expire: 3 + 3 + 3 flames (the 4th round is never made)
        Assert.AreEqual(9, seenByA.Sum(e => e.Orbs.Length));
        Assert.IsTrue(seenByB.All(e => e.Skill == Megiddo && e.Map == 9));
        Assert.AreEqual(3, flamesB.Count(o => o.DelayMs == 720), "the path, with its wait, rides every flame to the others");
        Assert.AreEqual(6, flamesB.Count(o => o.DelayMs == 480));
        Assert.AreEqual(7, seenByB.Count, "one event for the cast's three flames, one for each of the six split flames");
        Assert.AreEqual(9, flamesB.Select(o => o.Seed).Distinct().Count(), "each flame has a seed of its own: its own curve");
        Assert.IsTrue(flamesB.All(o => o.TargetUid != 0));
        CollectionAssert.AreEqual(seenByA.SelectMany(e => e.Orbs).ToList(), flamesB, "the caster and the other player get the same flames, seeds included");

        a.SendSkillCast(Inferno, 400);
        SkillFxEvent pulse = default;
        for (int i = 0; i < 500 && pulse.Skill != Inferno; i++)
        {
            if (!b.TryTakeFx(out pulse)) Thread.Sleep(10);
        }
        Assert.AreEqual(Inferno, pulse.Skill);
    }
}
