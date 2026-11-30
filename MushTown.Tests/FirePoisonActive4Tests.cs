using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison 4th job actives (212.img): Flame Sweep (a fire box on the caster, 7 segments x 8 mobs, and a burn of
// 240% every 1 s for 5 s). Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int Sweep = WzSkillData.FlameSweep;

    // Flame Sweep as 212.img writes it at level 30: fire, 7 segments, 8 mobs, the box lt(-485,-180) rb(10,20) on the caster,
    // no ball, the body action paralyze with its attack frame at 330 ms, a burn of 240% every 1 s for 5 s.
    private static WzSkillData FlameSweepData(int attackDelayMs = 330, int mobCount = 8, int segments = 7, int dotTime = 5)
    {
        var data = new WzSkillData { SkillId = Sweep, MaxLevel = 30, Kind = WzSkillData.KindActive, ElemAttr = "f", AttackDelayMs = attackDelayMs };
        data.Common["mpCon"] = SkillFormula.Levels("16+6*d(x/7)", 30);
        data.Common["damage"] = SkillFormula.Levels("140+2*x", 30);
        data.Common["attackCount"] = SkillFormula.Levels(segments.ToString(), 30);
        data.Common["mobCount"] = SkillFormula.Levels(mobCount.ToString(), 30);
        data.Common["dot"] = SkillFormula.Levels("120+4*x", 30);
        data.Common["dotInterval"] = SkillFormula.Levels("1", 30);
        data.Common["dotTime"] = SkillFormula.Levels(dotTime.ToString(), 30);
        data.Common["time"] = SkillFormula.Levels(dotTime.ToString(), 30);
        data.Vectors["lt"] = new[] { -485, -180 };
        data.Vectors["rb"] = new[] { 10, 20 };
        return data;
    }

    // The WZ numbers at max level: 200% a segment, 7 segments, 8 mobs, 240% a burn tick every second for 5 s.
    [TestMethod]
    public void FlameSweep_NumbersFromTheFormulas()
    {
        var data = FlameSweepData();
        Assert.AreEqual((200.0, 7.0, 8.0, 240.0, 5.0), (data.Value("damage", 30), data.Value("attackCount", 30),
            data.Value("mobCount", 30), data.Value("dot", 30), data.Value("dotTime", 30)));
    }

    // The box is on the caster (no ball): the cast returns nothing and the 7 segments judge at the body action's attack frame
    // (330 ms), then its fire burn ticks once a second for 5 s and stops. Only the first segment of the mob settles.
    [TestMethod]
    public void FlameSweep_SevenSegmentsAtTheAttackFrame_BurnsFiveSecondsThenStops()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        var world = World(assets, (100, 100));
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Sweep, 200).Count);
        Assert.AreEqual(0, world.TakeLaunches().Count); // no ball
        Assert.AreEqual(0, Ticks(world, 330).Count); // the attack frame is 330 ms: not yet judged
        var castHits = Ticks(world, 100);
        Assert.AreEqual(7, castHits.Count); // one mob, seven segments
        Assert.IsTrue(castHits.All(h => h.Skill == Sweep && !h.Dot));
        Assert.AreEqual(1, castHits.Count(h => h.Settle));
        for (int sec = 1; sec <= 5; sec++)
        {
            var tick = Ticks(world, 1000);
            Assert.AreEqual(1, tick.Count, $"second {sec}");
            Assert.IsTrue(tick[0].Dot && tick[0].Settle && !tick[0].Crit && tick[0].Skill == Sweep);
        }
        Assert.AreEqual(0, Ticks(world, 10_000).Count); // the burn is over after dotTime
    }

    // The same skill again only refreshes the burn (still one layer); Poison Breath's poison is another skill, so the mob has
    // two layers and Elemental Drain/Fervent Drain count 2.
    [TestMethod]
    public void FlameSweep_SameSkillRefreshes_PoisonBreathIsASecondLayer()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        assets.AddWzSkill(BreathData());
        var world = World(assets, (100, 100));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Sweep, 200);
        Ticks(world, 500); // the burn lands after the attack frame
        CollectionAssert.AreEqual(new[] { Sweep }, world.DotSkills(uid).ToArray());
        Assert.AreEqual(1, world.DrainLayers(7, 0, 100, 10, 0));
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Sweep, 200); // the same skill: refresh, not a second layer
        Ticks(world, 500);
        CollectionAssert.AreEqual(new[] { Sweep }, world.DotSkills(uid).ToArray());
        Assert.AreEqual(1, world.DrainLayers(7, 0, 100, 10, 0));
        world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Breath, 130); // another skill: its own layer
        CollectionAssert.AreEquivalent(new[] { Sweep, Breath }, world.DotSkills(uid).ToArray());
        Assert.AreEqual(2, world.DrainLayers(7, 0, 100, 10, 0));
    }

    // A fire hit of Flame Sweep goes through MobWorld.ResolveWz: with Ignite's chance 100% the wall starts at its first target.
    [TestMethod]
    public void FlameSweep_FireHit_StartsIgniteWall_WhenChanceIs100()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        assets.AddWzSkill(IgniteData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage.WithPassive(MushTown.Skills.Ignite.Prop, 100), Sweep, 200);
        Assert.AreEqual(0, world.TakeZones().Count); // the hit judges at the attack frame
        Ticks(world, 500);
        var zone = world.TakeZones().Single();
        Assert.AreEqual(Ignite, zone.Skill);
    }

    // Over the wire: the server judges the 7 segments and then the burn ticks; both clients see the same numbers.
    [TestMethod]
    public void Loopback_FlameSweep_ServerJudges_BothSeeTheSegmentsAndTheBurn()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData(attackDelayMs: 300));
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 94);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 94);
        b.Connect("127.0.0.1", Net.Port + 94);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        WaitSpawn(b);
        a.SendBuild(Mage);
        a.SendSkillCast(Sweep, 200);
        var hits = Enumerable.Range(0, 7 + 2).Select(_ => WaitHit(a)).ToList();
        Assert.IsTrue(hits.Take(7).All(h => !h.Dot && h.Skill == Sweep && h.Damage > 0));
        Assert.IsTrue(hits.Skip(7).All(h => h.Dot && h.Settle && !h.Crit && h.Skill == Sweep && h.Damage > 0)); // two burn ticks
        var seen = Enumerable.Range(0, 7 + 2).Select(_ => WaitHit(b)).ToList();
        CollectionAssert.AreEqual(hits.Select(h => (h.Damage, h.Dot)).ToList(), seen.Select(h => (h.Damage, h.Dot)).ToList());
    }
}
