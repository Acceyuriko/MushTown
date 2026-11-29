using MushTown.Server;
using MushTown.Shared;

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
        var data = new WzSkillData { SkillId = Haze, MaxLevel = 30, Kind = SkillData.KindActive, ElemAttr = "f", AttackDelayMs = attackDelayMs };
        data.BallFrames.Add("skill/wz/2121011/ball/0.png"); // the flying fireball: the damage judges when it arrives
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
        var world = World(assets, 0, (200, 100)); // one mob at x 200 (the caster at x 0, facing right)
        int uid = world.MobsOn(7).Single().Uid;
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202).Count);
        Assert.AreEqual(new BallEvent(Haze, 7, 40, 60, 200, 100, 540), world.TakeLaunches().Single()); // the attack-frame delay rides the ball
        Assert.AreEqual(275, Projectile.FlightMs(40, 60, 200, 100));
        Assert.AreEqual(0, Ticks(world, 914).Count); // the attack frame and the flight are over, the tick is not up: no damage yet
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
        var world = World(assets, 0, (-100, 100), (300, 100)); // behind and ahead
        var far = Feet.Single(f => f.Value == 300).Key;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Assert.AreEqual(new BallEvent(Haze, 7, 40, 60, 300, 100, 0), world.TakeLaunches().Single());
        Assert.AreEqual(0, Ticks(world, 538).Count); // the flight and one server tick: not yet
        var hits = Ticks(world, 1);
        Assert.AreEqual(15, hits.Count);
        Assert.IsTrue(hits.All(h => h.Uid == far)); // the mob behind is not hit

        using var assets2 = new TempAssets();
        assets2.AddWzSkill(FlameHazeData(attackDelayMs: 0));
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
        var world = World(assets, 0, (200, 100));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Ticks(world, 914);
        Ticks(world, 1); // the segments land
        Assert.AreEqual(Haze, world.StatusValue(uid, MobStatusKind.Stun));
        Assert.AreEqual(50.0, world.StatusValue(uid, MobStatusKind.Slow));
        CollectionAssert.AreEqual(new[] { Haze }, world.DotSkills(uid).ToArray());
        var tick = Ticks(world, 1000); // the burn ticks once a second
        Assert.AreEqual(1, tick.Count);
        Assert.IsTrue(tick[0].Dot && tick[0].Settle && !tick[0].Crit && tick[0].Skill == Haze);
    }

    // The same skill again only refreshes its burn (still one layer); Poison Breath's poison is another skill, so the mob has two layers.
    [TestMethod]
    public void FlameHaze_SameSkillRefreshes_PoisonBreathIsASecondLayer()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData());
        assets.AddWzSkill(BreathData());
        var world = World(assets, 0, (200, 100));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
        Ticks(world, 915);
        CollectionAssert.AreEqual(new[] { Haze }, world.DotSkills(uid).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Haze, 202);
        Ticks(world, 915);
        CollectionAssert.AreEqual(new[] { Haze }, world.DotSkills(uid).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Breath, 130);
        Ticks(world, 640);
        CollectionAssert.AreEquivalent(new[] { Haze, Breath }, world.DotSkills(uid).ToArray());
    }

    // A fire hit of Flame Haze goes through MobWorld.ResolveWz when the ball lands: with Ignite's chance 100% the wall starts at its one target.
    [TestMethod]
    public void FlameHaze_FireHit_StartsIgniteWall_WhenChanceIs100()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameHazeData(attackDelayMs: 0));
        assets.AddWzSkill(IgniteData());
        var world = World(assets, 0, (200, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage with { IgniteProp = 100 }, Haze, 202);
        Ticks(world, 375); // the ball reaches the mob: the fire hit lands and starts the wall
        var zone = world.TakeZones().Single();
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
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 96);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 96);
        b.Connect("127.0.0.1", Net.Port + 96);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        WaitSpawn(b);
        a.SendBuild(Mage);
        a.SendSkillCast(Haze, 202);
        var ballA = WaitBall(a); // the caster sees its own ball
        var ballB = WaitBall(b); // and the other player sees the same ball fly
        Assert.AreEqual(ballA, ballB);
        Assert.AreEqual(new BallEvent(Haze, 9, 40, 60, 100, 100, 300), ballA);
        var hits = Enumerable.Range(0, 15 + 2).Select(_ => WaitHit(a)).ToList();
        Assert.IsTrue(hits.Take(15).All(h => !h.Dot && h.Skill == Haze && h.Damage > 0));
        Assert.IsTrue(hits.Skip(15).All(h => h.Dot && h.Settle && !h.Crit && h.Skill == Haze && h.Damage > 0)); // two burn ticks
        var seen = Enumerable.Range(0, 15 + 2).Select(_ => WaitHit(b)).ToList();
        CollectionAssert.AreEqual(hits.Select(h => (h.Damage, h.Dot)).ToList(), seen.Select(h => (h.Damage, h.Dot)).ToList());
    }

    // The vertical reach is +-75 px around the cast's feet (未核实: the leader's call, 2026-11-29): a mob 75 px above or below is picked, 76 px is not. A
    // picked mob gets the ball on it (ToX, ToY = its body); an out-of-reach one leaves the ball to fly the whole 450 range at the launch height (40, 60 -> 450, 60).
    [TestMethod]
    public void FlameHaze_PicksTheTarget_WithinSeventyFiveTall_ButNotBeyond()
    {
        static BallEvent Shot(int dy)
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(FlameHazeData(attackDelayMs: 0));
            var world = World(assets, 0, (200, 100 + dy)); // one mob at x 200, dy px from the caster's feet (y 100)
            world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Haze, 202);
            return world.TakeLaunches().Single();
        }
        var up75 = Shot(-75); // 75 px above: picked
        Assert.AreEqual((200f, 25f), (up75.ToX, up75.ToY));
        var down75 = Shot(75); // 75 px below: picked
        Assert.AreEqual((200f, 175f), (down75.ToX, down75.ToY));
        var up76 = Shot(-76); // 76 px above: not picked, the whole range at the launch height
        Assert.AreEqual((450f, 60f), (up76.ToX, up76.ToY));
        var down76 = Shot(76); // 76 px below: not picked
        Assert.AreEqual((450f, 60f), (down76.ToX, down76.ToY));
    }
}
