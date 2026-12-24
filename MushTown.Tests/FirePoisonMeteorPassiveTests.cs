using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison 4th job passive Meteor Shower (212.img 2120013, ticket T-20261129152021): when another skill hits a mob, each mob hit rolls prop % (WZ 2*x) and the one that wins takes one
// meteor: it starts to fall at once (a MeteorDrop event for everyone) and hits that one mob once, for damage % (WZ 100+4*x), when the fall has run the delayShowDamage of its variant.
// Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int MeteorDrop = WzSkillData.MeteorPassive;

    // The ms from the start of a fall to its damage, WZ delayShowDamage of hit/0..5.
    private static readonly int[] DropDelays = { 960, 1020, 840, 960, 1020, 900 };

    // 2120013 as 212.img writes it: a passive with damage 100+4*x, prop 2*x and the six delays (the art is not read by the server).
    private static WzSkillData MeteorPassiveData()
    {
        var data = new WzSkillData { SkillId = MeteorDrop, MaxLevel = 30, Kind = WzSkillData.KindPassive };
        data.Common["damage"] = SkillFormula.Levels("100+4*x", 30);
        data.Common["prop"] = SkillFormula.Levels("2*x", 30);
        for (int i = 0; i < DropDelays.Length; i++) data.Info[$"delayShowDamage{i}"] = DropDelays[i].ToString();
        return data;
    }

    private static readonly Build WithMeteor = Mage.WithPassive(MeteorPassive.Prop, 100);

    // Runs the world in ticks of 100 ms until `ms` have passed and returns the hits of Meteor Shower's passive among what happened.
    private static List<MobWorld.Hit> DropHits(MobWorld world, int ms)
    {
        var hits = new List<MobWorld.Hit>();
        for (int t = 0; t < ms; t += 100) hits.AddRange(world.Tick(100, new()).Strikes.Select(s => s.hit).Where(h => h.Skill == MeteorDrop));
        return hits;
    }

    // The WZ numbers at max level: a chance of 60% and a hit of 220%.
    [TestMethod]
    public void MeteorPassive_NumbersFromTheFormulas()
    {
        var data = MeteorPassiveData();
        Assert.AreEqual((60.0, 220.0), (data.Value("prop", 30), data.Value("damage", 30)));
        Assert.AreEqual(60, SkillPassives.For(StatTables.FirePoisonMage, new Dictionary<int, WzSkillData> { [MeteorDrop] = data }).Get(MeteorPassive.Prop)); // what the client puts in the Build
    }

    // A fire hit of another skill rolls the passive (chance 100 here): the meteor starts to fall on the mob's feet at once (told to everyone), and its one hit comes when the fall has
    // run its delay, not before. The hit is the passive's (Skill 2120013), one segment, damage > 0.
    [TestMethod]
    public void MeteorPassive_AHitStartsAFall_AndTheMeteorHitsOnceWhenItLands()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (50, 100));
        var cast = world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Bolt, 78);
        Assert.IsTrue(cast.Count > 0 && cast.All(h => h.Skill == Bolt)); // the cast's own hits come at once
        var fall = world.TakeMeteorDrops().Single();
        Assert.AreEqual((7, 50f, 100f), (fall.Map, fall.X, fall.Y)); // on the mob's feet
        Assert.IsTrue(fall.Variant >= 0 && fall.Variant < WzSkillData.MeteorDrops);
        int delay = DropDelays[fall.Variant];
        Assert.AreEqual(0, DropHits(world, delay - 100).Count); // still falling
        var hits = DropHits(world, 200); // the first tick at or after the delay
        Assert.AreEqual(1, hits.Count); // one hit, one segment
        Assert.IsTrue(hits[0].Damage > 0 && !hits[0].Dot && hits[0].Settle);
        Assert.AreEqual(0, DropHits(world, 2000).Count); // and no second one
        Assert.AreEqual(0, world.TakeMeteorDrops().Count); // the meteor does not roll another meteor
    }

    // A mob with a hitbox: the meteor starts to fall under the middle of the box, at its bottom. A locked meteor whose mob has no box when it lands hits nothing.
    [TestMethod]
    public void MeteorPassive_FallsOnTheBox_AndMissesAMobWithNoBoxWhenItLands()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (50, 100));
        var mob = world.Lives.Single();
        mob.Pose = MobPoseTests.WithBox(new MobTouchBox(-100, -200, -20, -40));
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Bolt, 78);
        var fall = world.TakeMeteorDrops().Single();
        Assert.AreEqual((-10f, 60f), (fall.X, fall.Y)); // the feet are at (50, 100)
        mob.Pose = MobPoseTests.NoBox();
        Assert.AreEqual(0, DropHits(world, 2000).Count);
    }

    // Not learned (MeteorPassive.Prop 0): no meteor.
    [TestMethod]
    public void MeteorPassive_NotLearned_NoMeteor()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        var world = World(assets, (50, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Bolt, 78);
        Assert.AreEqual(0, world.TakeMeteorDrops().Count);
    }

    // Every mob that was hit rolls on its own: three mobs hit (chance 100) take three meteors, one each, and each lands once.
    [TestMethod]
    public void MeteorPassive_EachMobHitRollsItsOwn_OneMeteorEach()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (-50, 100), (20, 100), (80, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Bolt, 78);
        var falls = world.TakeMeteorDrops();
        Assert.AreEqual(3, falls.Count);
        Assert.AreEqual(3, falls.Select(f => f.X).Distinct().Count()); // one on each mob's feet
        var hits = DropHits(world, 1200);
        Assert.AreEqual(3, hits.Count);
        Assert.AreEqual(3, hits.Select(h => h.Uid).Distinct().Count());
    }

    // The chance is the WZ prop: 60% of 200 mobs hit by one cast take a meteor, give or take the dice (the sd of this is about 7).
    [TestMethod]
    public void MeteorPassive_Chance_IsTheWzProp()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(BoltData(false, "f", mobCount: 300, attackDelayMs: 0, lt: new[] { -500, -75 }, rb: new[] { 500, 75 }));
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, Enumerable.Range(0, 200).Select(i => (-400 + i * 4, 100)).ToArray());
        var hit = world.SkillStrike(7, 0, 100, true, new Random(5), Mage.WithPassive(MeteorPassive.Prop, 60), Bolt, 78);
        Assert.AreEqual(200, hit.Select(h => h.Uid).Distinct().Count());
        int falls = world.TakeMeteorDrops().Count;
        Assert.IsTrue(falls is >= 90 and <= 150, $"{falls} of 200 took a meteor");
    }

    // A mob the cast killed gets no meteor (it has nothing left to fall on): a mob with 1 HP dies of the hit, so the fall is for the one that lives.
    [TestMethod]
    public void MeteorPassive_AKilledMob_TakesNoMeteor()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(MeteorPassiveData());
        assets.AddMap(7, """[{"MobId":100001,"X":30,"Cy":100},{"MobId":100000,"X":60,"Cy":100}]""", Floor);
        assets.AddMob(100001, 1, 0.1, 0, speed: 1, level: 200); // dies of the first hit
        assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var live = world.MobsOn(7).Single(m => m.Mob == 100000);
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Bolt, 78);
        Assert.AreEqual(live.X, world.TakeMeteorDrops().Single().X); // the one on the mob that lives
    }

    // The mob dies while the meteor is still falling (another cast kills it): the fall was told, but when the meteor lands there is no mob, so it makes no hit.
    [TestMethod]
    public void MeteorPassive_MobDiesBeforeTheMeteorLands_NoHit()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (50, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Bolt, 78);
        Assert.AreEqual(1, world.TakeMeteorDrops().Count); // the meteor is falling
        var kill = world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Bolt, 100_000_000); // a cast with no meteor chance and a huge percent: the 1e9 HP are gone
        Assert.IsTrue(kill.Any(h => h.HpLeft == 0));
        Assert.AreEqual(0, DropHits(world, 1200).Count); // the longest delay is 1020 ms
    }

    // R2: a meteor still falling goes with its caster (CancelBalls): it makes no hit when its time is up. The meteor of another caster stays and lands.
    [TestMethod]
    public void MeteorPassive_CancelBalls_TakesTheFallingMeteorOfThatCasterOnly()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (50, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Bolt, 78, attacker: 5);
        world.SkillStrike(7, 0, 100, true, new Random(2), WithMeteor, Bolt, 78, attacker: 6);
        Assert.AreEqual(2, world.TakeMeteorDrops().Count); // both are falling
        world.CancelBalls(5);
        var landed = new List<(MobWorld.Hit hit, int attacker)>();
        for (int t = 0; t < 1200; t += 100) landed.AddRange(world.Tick(100, new()).Strikes.Where(s => s.hit.Skill == MeteorDrop));
        Assert.AreEqual(1, landed.Count); // one meteor, one segment
        Assert.AreEqual(6, landed[0].attacker);
    }

    // Mist Eruption's blast is a skill's hits too: the mob it hit rolls the passive (chance 100 here) and takes one meteor, which lands once.
    [TestMethod]
    public void MeteorPassive_MistEruptionBlast_RollsTheMobItHit()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270); // the mist, with no meteor chance
        ZoneRun(world, 800);
        Assert.AreEqual(0, world.TakeMeteorDrops().Count);
        world.SkillStrike(7, 0, 100, true, new Random(2), WithMeteor, Eruption, 125);
        Ticks(world, 520); // the blast judges
        var fall = world.TakeMeteorDrops().Single();
        Assert.AreEqual(7, fall.Map);
        Assert.AreEqual(100f, fall.X, 3f); // on the mob the blast hit (it walked about a pixel)
        Assert.AreEqual(1, DropHits(world, 1200).Count);
    }

    // No chain: Meteor Shower's own hits do not roll the passive, and neither do the ticks of a DoT; a skill with a DoT rolls once, for its cast hit.
    [TestMethod]
    public void MeteorPassive_NotRolledByMeteorShower_NorByDotTicks()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MeteorData(attackDelayMs: 0));
        assets.AddWzSkill(BreathData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor, Meteor, 315);
        Assert.AreEqual(0, world.TakeMeteorDrops().Count); // Meteor Shower itself
        world.SkillStrike(7, 0, 100, true, new Random(2), WithMeteor, Breath, 180);
        Assert.AreEqual(1, world.TakeMeteorDrops().Count); // the Breath hit rolled once
        Ticks(world, 5000); // five DoT ticks of Breath, and the meteor lands
        Assert.AreEqual(0, world.TakeMeteorDrops().Count); // none of them rolled
    }

    // The meteor is a fire hit through ResolveWz: with Ignite's chance 100% its hit starts the wall (the skill that rolled it is poison, so the wall is the meteor's).
    [TestMethod]
    public void MeteorPassive_FireHit_StartsIgniteWall_WhenChanceIs100()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(BreathData());
        assets.AddWzSkill(IgniteData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), WithMeteor.WithPassive(MushTown.Skills.Ignite.Prop, 100), Breath, 180);
        Assert.AreEqual(0, world.TakeZones().Count); // a poison hit starts no wall
        var fall = world.TakeMeteorDrops().Single();
        DropHits(world, DropDelays[fall.Variant] + 100);
        Assert.AreEqual(Ignite, world.TakeZones().Single().Skill);
    }

    // Over the wire: the server rolls, everyone on the map is told where the meteor falls, and both see its one hit (the passive's) when it lands.
    [TestMethod]
    public void Loopback_MeteorPassive_ServerRolls_BothSeeTheFallAndTheHit()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(BreathData());
        assets.AddWzSkill(MeteorPassiveData());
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
        a.SendBuild(WithMeteor);
        a.SendSkillCast(Breath, 180);
        var seenByA = WaitDrop(a);
        var seenByB = WaitDrop(b);
        Assert.AreEqual(seenByA, seenByB);
        Assert.AreEqual((9, 100f, 100f), (seenByA.Map, seenByA.X, seenByA.Y));
        Assert.AreEqual(a.PlayerId, seenByB.Attacker);
        Assert.IsTrue(WaitSkillHit(a, MeteorDrop).Damage > 0);
        Assert.IsTrue(WaitSkillHit(b, MeteorDrop).Damage > 0);
    }

    private static MeteorDropEvent WaitDrop(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake<MeteorDropEvent>(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a meteor");
        throw new InvalidOperationException("unreachable");
    }

    // The next mob event of that skill (earlier hits of other skills, and DoT ticks, are skipped).
    private static MobEvent WaitSkillHit(NetClient client, int skill)
    {
        for (int i = 0; i < 500; i++)
        {
            var e = WaitHit(client);
            if (e.Skill == skill) return e;
        }
        Assert.Fail("timed out waiting for the meteor's hit");
        throw new InvalidOperationException("unreachable");
    }
}
