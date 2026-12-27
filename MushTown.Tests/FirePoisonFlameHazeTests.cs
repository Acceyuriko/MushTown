using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison 4th job active Flame Haze (212.img 2121011, ticket T-20261129104244): a ball is thrown at the one nearest mob ahead within range 450 (the
// range is horizontal, +-75 tall) and the 15 segments, the stun, the slow (the WZ x percent) and the DoT (110 + 3x every 1 s for 30 s) judge when the ball
// arrives. WZ gives it no lt/rb box and no mobCount. Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int Haze = WzSkillData.FlameHaze;

    // Flame Haze as 212.img writes it at level 30: fire, 15 segments, range 450, a single target (no box, no mobCount), a ball, the body action flameHaze
    // with its attack frame at 540 ms, a stun and a slow for WZ time (30 s; the slow cut is -x, max 50%), a DoT of 200% every 1 s for 30 s.
    private static WzSkillData FlameHazeData(int attackDelayMs = 540, int dotTime = 30)
    {
        var data = new WzSkillData { SkillId = Haze, MaxLevel = 30, Kind = WzSkillData.KindActive, ElemAttr = "f", AttackDelayMs = attackDelayMs };
        data.BallFrames.Add("skill/wz/2121011/ball/0.png"); // the flying fireball: the damage judges when it arrives
        foreach (var (action, frame, ms) in new[] { ("swingO2", 0, 90), ("swingO2", 0, 90), ("swingO2", 0, 90), ("swingO2", 0, 270), ("stabO2", 1, 120) })
            data.Script.Add(new ActionStep { Action = action, Frame = frame, DelayMs = ms });
        data.Common["mpCon"] = SkillFormula.Levels("25+3*u(x/2)", 30);
        data.Common["damage"] = SkillFormula.Levels("112+3*x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("15", 30);
        data.Common["range"] = SkillFormula.Levels("450", 30);
        data.Common["prop"] = SkillFormula.Levels("100", 30);
        data.Common["dot"] = SkillFormula.Levels("110+3*x", 30);
        data.Common["dotInterval"] = SkillFormula.Levels("1", 30);
        data.Common["dotTime"] = SkillFormula.Levels(dotTime.ToString(), 30);
        data.Common["time"] = SkillFormula.Levels("30", 30);
        data.Common["x"] = SkillFormula.Levels("-20-x", 30);
        data.Common["cooltime"] = SkillFormula.Levels("20-d(x/3)", 30);
        return data;
    }

    // The WZ numbers at max level: 202% a segment, 15 segments, reach 450, a DoT of 200% for 30 s, time 30 s, the slow cut -50.
    [TestMethod]
    public void FlameHaze_NumbersFromTheFormulas()
    {
        var data = FlameHazeData();
        Assert.AreEqual((202.0, 15.0, 450.0, 200.0, 30.0, 30.0, -50.0), (data.Value("damage", 30), data.Value("attackCount", 30),
            data.Value("range", 30), data.Value("dot", 30), data.Value("dotTime", 30), data.Value("time", 30), data.Value("x", 30)));
        Assert.IsTrue(data.IsSingleTarget); // no lt/rb box
    }

    // The ball flies to the nearest mob ahead and the 15 segments judge when it arrives, never before: the cast returns no hit, the attack frame (540 ms)
    // plus the flight (275 ms) plus one server tick leave the segments at 915 ms. The other mobs are not hit.
    [TestMethod]
    public void FlameHaze_BallFliesToTheNearestAhead_ThenFifteenSegments()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(MistData()); // its mist forms at the cast
        var world = World(assets, 0, (200, 100)); // one mob at x 200 (the caster at x 0, facing right)
        int uid = world.MobsOn(7).Single().Uid;
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202).Count);
        Assert.AreEqual(new BallEvent(Haze, 7, 40, 60, 200, 100, 540), world.TakeLaunches().Single()); // the attack-frame delay rides the ball
        Assert.AreEqual(275, Projectile.FlightMs(40, 60, 200, 100));
        Assert.AreEqual(0, Ticks(world, 914).Count(h => h.Skill == Haze)); // the attack frame and the flight are over, the tick is not up: no damage yet (the mist's own hit is Mist's)
        var castHits = Ticks(world, 1);
        Assert.AreEqual(15, castHits.Count); // one mob, fifteen segments
        Assert.IsTrue(castHits.All(h => h.Skill == Haze && !h.Dot && h.Uid == uid));
        Assert.AreEqual(1, castHits.Count(h => h.Settle));
    }

    // The nearest ahead is the one hit: a mob behind the caster is not. Nothing in reach: the ball flies the whole range and judges no hit.
    [TestMethod]
    public void FlameHaze_HitsTheNearestAhead_AndNothingWhenNoneIsInReach()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData(attackDelayMs: 0)); // no body action: the ball leaves at the cast
        assets.AddWzSkill(MistData()); // its mist forms at the cast
        var world = World(assets, 0, (-100, 100), (300, 100)); // behind and ahead
        var far = Feet.Single(f => f.Value == 300).Key;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Assert.AreEqual(new BallEvent(Haze, 7, 40, 60, 300, 100, 0), world.TakeLaunches().Single());
        Assert.AreEqual(0, Ticks(world, 538).Count(h => h.Skill == Haze)); // the flight and one server tick: not yet (the mist's own hit is Mist's)
        var hits = Ticks(world, 1);
        Assert.AreEqual(15, hits.Count);
        Assert.IsTrue(hits.All(h => h.Uid == far)); // the mob behind is not hit

        using var assets2 = new TempAssets();
        assets2.AddWzSkill(FlameHazeData(attackDelayMs: 0));
        assets2.AddWzSkill(MistData()); // its mist forms at the cast
        var world2 = World(assets2, 0, (600, 100)); // farther than the 450 reach
        world2.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Assert.AreEqual(new BallEvent(Haze, 7, 40, 60, 450, 60, 0), world2.TakeLaunches().Single()); // the whole range, at the launch height
        Assert.AreEqual(0, Ticks(world2, 783).Count);
        Assert.AreEqual(0, Ticks(world2, 1).Count); // the no-target ball flies the range and vanishes: no damage
    }

    // The one mob it hits is stunned, slowed and burned: the stun carries the skill as its value, the slow the 50% cut, the DoT one tick of 200% a second.
    [TestMethod]
    public void FlameHaze_StunsSlowsAndBurnsTheTarget()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(MistData()); // its mist forms at the cast
        var world = World(assets, 0, (200, 100));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Ticks(world, 914);
        Ticks(world, 1); // the segments land
        Assert.AreEqual(Haze, world.StatusValue(uid, MobStatusKind.Stun));
        Assert.AreEqual(50.0, world.StatusValue(uid, MobStatusKind.Slow));
        CollectionAssert.AreEqual(new[] { Haze }, world.DotSkills(uid).Where(s => s != Mist).ToArray()); // its Poison Mist (with its own poison, started at 540 ms) is a layer of its own
        var tick = Ticks(world, 1000).Where(h => h.Skill == Haze).ToList(); // the burn ticks once a second (the mist's poison ticks too: not counted here)
        Assert.AreEqual(1, tick.Count);
        Assert.IsTrue(tick[0].Dot && tick[0].Settle && !tick[0].Crit && tick[0].Skill == Haze);
    }

    // The same skill again only refreshes its burn (still one layer); Poison Breath's poison is another skill, so the mob has two layers.
    [TestMethod]
    public void FlameHaze_SameSkillRefreshes_PoisonBreathIsASecondLayer()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(MistData()); // its mist forms at the cast
        assets.AddWzSkill(BreathData());
        var world = World(assets, 0, (200, 100));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Ticks(world, 915);
        CollectionAssert.AreEqual(new[] { Haze }, world.DotSkills(uid).Where(s => s != Mist).ToArray()); // the mist's own poison is a layer of its own, not Haze's
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Haze, 202);
        Ticks(world, 915);
        CollectionAssert.AreEqual(new[] { Haze }, world.DotSkills(uid).Where(s => s != Mist).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Breath, 130);
        Ticks(world, 640);
        CollectionAssert.AreEquivalent(new[] { Haze, Breath }, world.DotSkills(uid).Where(s => s != Mist).ToArray());
    }

    // A fire hit of Flame Haze goes through MobWorld.ResolveWz when the ball lands: with Ignite's chance 100% the wall starts at its one target.
    [TestMethod]
    public void FlameHaze_FireHit_StartsIgniteWall_WhenChanceIs100()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData(attackDelayMs: 0));
        assets.AddWzSkill(MistData()); // its mist forms at the cast
        assets.AddWzSkill(IgniteData());
        var world = World(assets, 0, (200, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage.WithPassive(MushTown.Skills.Ignite.Prop, 100), Haze, 202);
        Ticks(world, 375); // the ball reaches the mob: the fire hit lands and starts the wall
        var zone = world.TakeZones().Single(z => z.Skill == Ignite); // the Poison Mist of the same hit is the other zone
        Assert.AreEqual(Ignite, zone.Skill);
    }

    // The Slow status scales the mob's walk by its percent and restores the speed when it runs out (drives Mob.Step on a flat floor, no stun).
    [TestMethod]
    public void SlowStatus_SlowsTheWalk_AndRestoresOnExpiry()
    {
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -1000, VrRight = 1000 },
            Footholds = { new FootholdItem { X1 = -500, Y1 = 100, X2 = 500, Y2 = 100 } },
        };
        var noPlayers = new List<(int id, int map, float x, float y)>();
        var mob = new Mob { X = 0, Y = 100, FacingRight = true, Speed = 140 };
        mob.Step(1000, map, noPlayers);
        Assert.AreEqual(140f, mob.X, 0.01f); // full speed: 140 px a second
        mob.X = 0f;
        mob.Statuses.Add(MobStatusKind.Slow, 50, 5000);
        mob.Step(1000, map, noPlayers);
        Assert.AreEqual(70f, mob.X, 0.01f); // slowed by 50%: half the walk
        mob.Statuses.Step(5000); // the slow runs out
        Assert.IsFalse(mob.Statuses.Has(MobStatusKind.Slow));
        mob.X = 0f;
        mob.Step(1000, map, noPlayers);
        Assert.AreEqual(140f, mob.X, 0.01f); // back to full speed
    }

    // Over the wire: the server judges the 15 segments and then the burn ticks after the ball arrives; both clients see the same numbers. Other clients see
    // the STUN through the MobDot on/off broadcast (this ticket has no mob-head art, so no head icon is drawn) and the SLOW through the server-authoritative
    // Move positions; this loopback asserts both ends get the same 15 segment damages and DoT ticks (the "server judges, both ends agree" requirement).
    // The special (the fire bursts) is NOT broadcast by the server: each end runs SpawnImpacts -> SpawnHaze on its own copy of the same ball when it arrives
    // (ballA == ballB is asserted above), so both ends show the fire (this covers the acceptance note "other clients see the special"). The bursts' spots and
    // styles are random per client and are not compared here.
    [TestMethod]
    public void Loopback_FlameHaze_ServerJudges_BothSeeTheSegmentsAndTheBurn()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData(attackDelayMs: 300));
        assets.AddWzSkill(MistData()); // its mist forms at the cast
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        WaitSpawn(b);
        a.SendBuild(Mage);
        a.SendSkillCast(Haze, 202);
        var ballA = WaitBall(a); // the caster sees its own ball
        var ballB = WaitBall(b); // and the other player sees the same ball fly
        Assert.AreEqual(ballA, ballB);
        Assert.AreEqual(new BallEvent(Haze, 9, 40, 60, 100, 100, 300, a.PlayerId), ballA);
        var hits = HazeHits(a, 15 + 2); // the Poison Mist of the hit has its own hits (skill Mist): not counted here
        Assert.IsTrue(hits.Take(15).All(h => !h.Dot && h.Skill == Haze && h.Damage > 0));
        Assert.IsTrue(hits.Skip(15).All(h => h.Dot && h.Settle && !h.Crit && h.Skill == Haze && h.Damage > 0)); // two burn ticks
        var seen = HazeHits(b, 15 + 2);
        CollectionAssert.AreEqual(hits.Select(h => (h.Damage, h.Dot)).ToList(), seen.Select(h => (h.Damage, h.Dot)).ToList());
    }

    // The next n hits of Flame Haze itself (the hits of the Poison Mist it makes are skipped).
    private static List<MobEvent> HazeHits(NetClient client, int n)
    {
        var hits = new List<MobEvent>();
        while (hits.Count < n)
            if (WaitHit(client) is { } e && e.Skill == Haze) hits.Add(e);
        return hits;
    }

    // The vertical reach is +-100 px around the cast's feet (covers Gollux P2 hit/attack box bottom -344): a mob 100 px above or below is picked, 101 px is not. A
    // picked mob gets the ball on it (ToX, ToY = its body); an out-of-reach one leaves the ball to fly the whole 450 range at the launch height (40, 60 -> 450, 60).
    [TestMethod]
    public void FlameHaze_PicksTheTarget_WithinOneHundredTall_ButNotBeyond()
    {
        static BallEvent Shot(int dy)
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(FlameHazeData(attackDelayMs: 0));
            assets.AddWzSkill(MistData()); // its mist forms at the cast
            var world = World(assets, 0, (200, 100 + dy)); // one mob at x 200, dy px from the caster's feet (y 100)
            world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
            return world.TakeLaunches().Single();
        }
        var up100 = Shot(-100); // 100 px above: picked
        Assert.AreEqual((200f, 0f), (up100.ToX, up100.ToY));
        var down100 = Shot(100); // 100 px below: picked
        Assert.AreEqual((200f, 200f), (down100.ToX, down100.ToY));
        var up101 = Shot(-101); // 101 px above: not picked, the whole range at the launch height
        Assert.AreEqual((450f, 60f), (up101.ToX, up101.ToY));
        var down101 = Shot(101); // 101 px below: not picked
        Assert.AreEqual((450f, 60f), (down101.ToX, down101.ToY));
    }

    // Flame Haze's Poison Mist (T-20261119195819, timing T-20261201181801): the cast forms ONE Poison Mist zone where the ball is thrown to (the mob's feet), not when the ball lands. The zone is
    // Poison Mist's: its box lt/rb round the mob's feet (250 each side here), its own 15 s (not Haze's 30 s), starting at the attack frame (540 ms); the mob in it takes Poison Mist's
    // one hit (a single segment: Haze's 15 are its own) and its poison.
    [TestMethod]
    public void FlameHaze_Hit_FormsOnePoisonMist_WhereTheMobIs_WithPoisonMistsOwnNumbers()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(MistData());
        var world = World(assets, 0, (200, 100));
        var mob = world.MobsOn(7).Single();
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        var zone = world.TakeZones().Single(); // the mist is there at the cast, before the ball lands
        Assert.AreEqual((Mist, 7, 15000, 540, false), (zone.Skill, zone.Map, zone.LifeMs, zone.DelayMs, zone.Gone)); // Poison Mist's time, started at the attack frame
        Assert.AreEqual(mob.X - 250, zone.Left, 1f); // Poison Mist's box round the mob's feet
        Assert.AreEqual(mob.X + 250, zone.Right, 1f);
        Assert.AreEqual(100f, zone.Y);
        Assert.AreEqual(1, world.ZonesOn(7).Count); // one mist for the one hit
        var before = Ticks(world, 539);
        Assert.AreEqual(0, before.Count(h => h.Skill == Mist)); // not started yet
        var next = Ticks(world, 376); // the mist starts at 540 ms (its one hit, then its poison); the ball lands at 915 ms
        Assert.AreEqual(1, next.Count(h => h.Skill == Mist && !h.Dot)); // one segment, Poison Mist's: not Haze's 15
        Assert.AreEqual(15, next.Count(h => h.Skill == Haze && !h.Dot));
        CollectionAssert.AreEquivalent(new[] { Haze, Mist }, world.DotSkills(mob.Uid).ToArray());
    }

    // The poison of Flame Haze's mist is Poison Mist's: its dot percent (240, not Haze's 200) and its interval (2 s here, not Haze's 1 s). Steady with TopRoll makes each tick almost fixed
    // (Poison(...), within 2 of rounding). With the Mist Eruption passive learned (the passive MistEruption.PoisonMistDot) the mist's tick takes that percent, like a Poison Mist cast does.
    [TestMethod]
    [DataRow(0, 240)]
    [DataRow(300, 300)]
    public void FlameHaze_Mist_Dot_IsPoisonMistsOwn_NotHazes(int passivePct, int expectedPct)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        var mist = MistData();
        mist.Common["dotInterval"] = SkillFormula.Levels("2", 20); // Haze's is 1 s
        assets.AddWzSkill(mist);
        var world = World(assets, 0, (200, 100));
        world.SkillStrike(7, 0, 100, true, new TopRoll(), Steady.WithPassive(MistEruption.PoisonMistDot, passivePct), Haze, 202);
        var ticks = new List<(int ms, long damage)>();
        for (int ms = 100; ms <= 7000; ms += 100)
            foreach (var s in world.Tick(100, new()).Strikes)
                if (s.hit.Skill == Mist && s.hit.Dot) ticks.Add((ms, s.hit.Damage));
        Assert.IsTrue(ticks.Count >= 2, "the mist poisons the mob");
        Assert.IsTrue(ticks.All(t => Math.Abs(t.damage - Poison(Steady, expectedPct, 1.0)) <= 2), $"the tick is {expectedPct}% (within rounding)");
        Assert.AreNotEqual(Poison(Steady, 200, 1.0), ticks[0].damage); // not Haze's 200
        Assert.AreEqual(2000, ticks[1].ms - ticks[0].ms); // Poison Mist's interval, not Haze's 1000
    }

    // No mob ahead (the ball flies the whole range): the mist forms at the cast, at the caster's feet, where the cast stood.
    [TestMethod]
    public void FlameHaze_NoMobHit_FormsThePoisonMist_AtTheCastersFeet()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData(attackDelayMs: 0));
        assets.AddWzSkill(MistData());
        var world = World(assets, 0, (600, 100)); // farther than the 450 reach
        world.SkillStrike(7, 40, 100, true, new Random(1), Mage, Haze, 202);
        var zone = world.TakeZones().Single(); // already at the cast, the ball has not flown yet
        Assert.AreEqual((Mist, 7, 15000), (zone.Skill, zone.Map, zone.LifeMs));
        Assert.AreEqual((-210f, 290f, 100f), (zone.Left, zone.Right, zone.Y)); // the caster's x 40 +- 250, the caster's feet y 100
    }

    // The mist is the caster's own PoisonMist zone, so Mist Eruption picks and blows it up (and nobody else's Eruption can): the blast is told at the cast at the mist's middle
    // (the mob's x), the zone goes when the Eruption judges.
    [TestMethod]
    public void FlameHaze_Mist_CanBeBlownUpByMistEruption_OfItsOwner_ButNotOfAnother()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, 0, (200, 100));
        var mob = world.MobsOn(7).Single();
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202, attacker: 5);
        var zone = world.TakeZones().Single(); // the mist, owned by attacker 5
        Ticks(world, 1115); // it has started and the ball has landed
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125, attacker: 4); // another player's Eruption
        Assert.AreEqual(0, world.TakeZoneBlasts().Count);
        Ticks(world, 600);
        Assert.AreEqual(1, world.ZonesOn(7).Count); // the mist is still there
        world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Eruption, 125, attacker: 5);
        var blast = world.TakeZoneBlasts().Single();
        Assert.AreEqual((Eruption, 7, 100f), (blast.Skill, blast.Map, blast.Y));
        Assert.AreEqual(mob.X, blast.X, 1f);
        var hits = Ticks(world, 520).Where(h => h.Skill == Eruption && !h.Dot).ToList();
        Assert.AreEqual(20, hits.Count); // the mob in the mist takes WZ q=2 x attackCount=10 = 20 segments
        var gone = world.TakeZones().Single();
        Assert.AreEqual((zone.Uid, true), (gone.Uid, gone.Gone));
        Assert.AreEqual(0, world.ZonesOn(7).Count);
    }

    // T-20261201181801, the user's rule: Mist Eruption cast at the instant Flame Haze's action ends (WZ flameHaze 90+90+90+270+120 = 660 ms) blows up the mist, although the ball is still flying
    // (it lands at 915 ms). The real server ticks every 100 ms and a cast arrives between two ticks, so this runs in 100 ms steps; firstTick is how long after the cast the first tick comes (10: the cast
    // came just after a tick, 90: just before the next one). The mist (wait 540 ms) has started at the 6th tick, 600 ms at the latest. At 500 ms it has not started: no blast.
    [TestMethod]
    [DataRow(10)]
    [DataRow(50)]
    [DataRow(90)]
    public void FlameHaze_Mist_CanBeBlownUp_WhenTheActionEnds_BeforeTheBallLands(int firstTick)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, 0, (200, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202, attacker: 5);
        var zone = world.TakeZones().Single();
        int t = 0; // ms since the cast, at the last tick
        void RunTo(int ms)
        {
            if (t == 0) { Ticks(world, firstTick); t = firstTick; }
            while (t + 100 <= ms) { Ticks(world, 100); t += 100; }
        }
        RunTo(500);
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125, attacker: 5); // too early: the mist has not started
        Assert.AreEqual(0, world.TakeZoneBlasts().Count);
        RunTo(660); // the action has ended (the ball is still flying)
        world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Eruption, 125, attacker: 5);
        var blast = world.TakeZoneBlasts().Single();
        Assert.AreEqual((Eruption, 7), (blast.Skill, blast.Map));
        var hits = Ticks(world, 520).Where(h => h.Skill == Eruption && !h.Dot).ToList();
        Assert.AreEqual(20, hits.Count);
        var gone = world.TakeZones().Single(z => z.Gone);
        Assert.AreEqual(zone.Uid, gone.Uid);
    }

    // T-20261222221008: the client plays the action shorter at a faster attack speed (660 ms x DelayScale: 495 ms at stage 8, 412 at stage 10). Mist Eruption cast at that instant still finds the mist
    // started; stage 4 (the mage's own) keeps the attack frame.
    [TestMethod]
    [DataRow(4, 540)]
    [DataRow(7, 436)]
    [DataRow(8, 395)]
    [DataRow(9, 353)]
    [DataRow(10, 312)]
    public void FlameHaze_Mist_CanBeBlownUp_WhenTheActionEnds_AtAnyAttackSpeed(int stage, int waitMs)
    {
        foreach (int firstTick in new[] { 1, 50, 99 })
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(FlameHazeData());
            assets.AddWzSkill(MistData());
            assets.AddWzSkill(MistEruptionData());
            var world = World(assets, 0, (200, 100));
            var build = Mage.WithPassive(StatTables.AttackSpeedKey, stage);
            world.SkillStrike(7, 0, 100, true, new Random(1), build, Haze, 202, attacker: 5);
            Assert.AreEqual(waitMs, world.TakeZones().Single().DelayMs);
            int actionEnd = (int)(660 * StatTables.DelayScale(stage));
            Ticks(world, firstTick);
            for (int t = firstTick; t + 100 <= actionEnd; t += 100) Ticks(world, 100);
            world.SkillStrike(7, 0, 100, true, new Random(3), build, Eruption, 125, attacker: 5);
            Assert.AreEqual(Eruption, world.TakeZoneBlasts().Single().Skill, $"first tick {firstTick} ms after the cast");
        }
    }
}
