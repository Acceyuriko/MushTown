using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison 4th job active Meteor Shower (212.img 2121007, tickets T-20261119195819 and T-20261129152021): a fire cast on the whole screen (the WZ box lt(-400,-350) rb(400,250) only places the
// art), 12 segments x the 15 nearest mobs of the map, judged at the body action's attack frame (780 ms), a cooldown of 45 s. No ball; the nine meteors are art only (MeteorLayout). Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int Meteor = WzSkillData.MeteorShower;

    // Meteor Shower as 212.img writes it at level 30: fire, 12 segments, 15 mobs, the box lt(-400,-350) rb(400,250) on the caster, no ball, the body action meteorNew with its
    // attack frame at 780 ms, MP 360-2x, damage 225+3x, cooldown 45 s.
    private static WzSkillData MeteorData(int attackDelayMs = 780, int mobCount = 15)
    {
        var data = new WzSkillData { SkillId = Meteor, MaxLevel = 30, Kind = WzSkillData.KindActive, ElemAttr = "f", AttackDelayMs = attackDelayMs };
        data.Common["mpCon"] = SkillFormula.Levels("360-x*2", 30);
        data.Common["damage"] = SkillFormula.Levels("225+3*x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("12", 30);
        data.Common["mobCount"] = SkillFormula.Levels(mobCount.ToString(), 30);
        data.Common["cooltime"] = SkillFormula.Levels("45", 30);
        data.Common["x"] = SkillFormula.Levels("100+4*x", 30); // the passive 2120013's numbers: not read here
        data.Common["prop"] = SkillFormula.Levels("2*x", 30);
        data.Common["y"] = SkillFormula.Levels("600", 30);
        data.Vectors["lt"] = new[] { -400, -350 };
        data.Vectors["rb"] = new[] { 400, 250 };
        return data;
    }

    // The WZ numbers at max level: MP 300, 315% a segment, 12 segments, 15 mobs, a cooldown of 45 s.
    [TestMethod]
    public void MeteorShower_NumbersFromTheFormulas()
    {
        var data = MeteorData();
        Assert.AreEqual((300.0, 315.0, 12.0, 15.0, 45.0), (data.Value("mpCon", 30), data.Value("damage", 30), data.Value("attackCount", 30),
            data.Value("mobCount", 30), data.Value("cooltime", 30)));
        Assert.IsFalse(data.IsSingleTarget); // it has a box
    }

    // The box is on the caster (no ball): the cast returns nothing and the 12 segments of the mob judge at the attack frame (780 ms) on the first tick after it. Only the first
    // segment of the mob settles.
    [TestMethod]
    public void MeteorShower_TwelveSegmentsAtTheAttackFrame()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData());
        var world = World(assets, (100, 100));
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Meteor, 315).Count);
        Assert.AreEqual(0, world.TakeLaunches().Count); // no ball
        Assert.AreEqual(0, Ticks(world, 780).Count); // the attack frame is 780 ms: the first tick after it is not up
        var hits = Ticks(world, 100);
        Assert.AreEqual(12, hits.Count); // one mob, twelve segments
        Assert.IsTrue(hits.All(h => h.Skill == Meteor && !h.Dot));
        Assert.AreEqual(1, hits.Count(h => h.Settle));
    }

    // At most mobCount (15) mobs are hit, the nearest to the caster first: of sixteen mobs in the box the farthest is left out.
    [TestMethod]
    public void MeteorShower_HitsAtMostFifteenMobs_TheNearestFirst()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData());
        var world = World(assets, Enumerable.Range(0, 16).Select(i => (-380 + i * 50, 100)).ToArray()); // x -380..370, the farthest is -380
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Meteor, 315);
        var hits = Ticks(world, 880);
        Assert.AreEqual(15 * 12, hits.Count);
        var hit = UidsHit(world, hits);
        Assert.AreEqual(15, hit.Length);
        CollectionAssert.DoesNotContain(hit, -380);
    }

    // Meteor Shower is a full-screen skill (the user's call, T-20261129152021): the WZ box lt(-400,-350) rb(400,250) does not pick its mobs. A mob 402 px out, one 900 px away behind
    // and one 900 px ahead are all hit, as well as the ones inside the old box.
    [TestMethod]
    public void MeteorShower_IsFullScreen_HitsMobsFarOutsideTheWzBox()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData());
        var world = World(assets, (-900, 100), (-402, 100), (-399, 100), (399, 100), (402, 100), (900, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Meteor, 315);
        CollectionAssert.AreEqual(new[] { -900, -402, -399, 399, 402, 900 }, UidsHit(world, Ticks(world, 880)));
    }

    // A mob far from the caster is hit with all 12 segments, and the nearest 15 are picked when there are more: of sixteen mobs spread over the map (-950..-200 steps of 50) the one
    // farthest from the caster at x 0 (-950) is left out, though none of them is in the old box.
    [TestMethod]
    public void MeteorShower_FullScreen_StillTakesTheNearest15()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData());
        var world = World(assets, Enumerable.Range(0, 16).Select(i => (-950 + i * 50, 100)).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Meteor, 315);
        var hits = Ticks(world, 880);
        Assert.AreEqual(15 * 12, hits.Count);
        var hit = UidsHit(world, hits);
        Assert.AreEqual(15, hit.Length);
        CollectionAssert.DoesNotContain(hit, -950);
    }

    // The cast pays MP 300 and starts a cooldown of 45 s; a second cast is refused while it runs and pays nothing.
    [TestMethod]
    public void MeteorShower_CostsMp_AndHasA45SecondCooldown()
    {
        var wz = MeteorData();
        var cost = new SkillCost();
        var chara = new CharaSlot { Mp = 1000 };
        var cooldowns = new Dictionary<int, float>();
        Assert.IsTrue(cost.Pay(chara, wz, wz.MaxLevel, cooldowns));
        Assert.AreEqual(700, chara.Mp);
        Assert.AreEqual(45_000f, cooldowns[Meteor]);
        Assert.IsFalse(cost.Pay(chara, wz, wz.MaxLevel, cooldowns)); // the cooldown runs
        Assert.AreEqual(700, chara.Mp);
        cooldowns[Meteor] = 0; // the 45 s are over
        Assert.IsTrue(cost.Pay(chara, wz, wz.MaxLevel, cooldowns));
        Assert.AreEqual(400, chara.Mp);
    }

    // A fire hit of Meteor Shower goes through MobWorld.ResolveWz: with Ignite's chance 100% the wall starts at its first target.
    [TestMethod]
    public void MeteorShower_FireHit_StartsIgniteWall_WhenChanceIs100()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData());
        assets.AddWzSkill(IgniteData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage.WithPassive(MushTown.Skills.Ignite.Prop, 100), Meteor, 315);
        Assert.AreEqual(0, world.TakeZones().Count); // the hit judges at the attack frame
        Ticks(world, 880);
        Assert.AreEqual(Ignite, world.TakeZones().Single().Skill);
    }

    // Over the wire: the server judges the 12 segments; both clients see the same numbers.
    [TestMethod]
    public void Loopback_MeteorShower_ServerJudges_BothSeeTheSegments()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData(attackDelayMs: 300));
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 97);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 97);
        b.Connect("127.0.0.1", Net.Port + 97);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        WaitSpawn(b);
        a.SendBuild(Mage);
        a.SendSkillCast(Meteor, 315);
        var hits = Enumerable.Range(0, 12).Select(_ => WaitHit(a)).ToList();
        Assert.IsTrue(hits.All(h => !h.Dot && h.Skill == Meteor && h.Damage > 0));
        var seen = Enumerable.Range(0, 12).Select(_ => WaitHit(b)).ToList();
        CollectionAssert.AreEqual(hits.Select(h => h.Damage).ToList(), seen.Select(h => h.Damage).ToList());
    }
}
