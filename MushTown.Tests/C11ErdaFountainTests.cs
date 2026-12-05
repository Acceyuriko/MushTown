using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// C11 (T-20261201163915): Erda Fountain's WZ numbers, its fixed summon, the 2.9 s attacks and the shared Erda Shower cooldown.
// The numbers are copied from Skill/40000.img 400001064 common and summon/attack1/info.
public partial class FirePoisonCombatTests
{
    private static WzSkillData FountainData()
    {
        var data = new WzSkillData { SkillId = WzSkillData.ErdaFountain, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true };
        data.Common["hpCon"] = SkillFormula.Levels("100", 30);
        data.Common["damage"] = SkillFormula.Levels("507+16*x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("4", 30);
        data.Common["attackDelay"] = SkillFormula.Levels("2900", 30);
        data.Common["cooltime"] = SkillFormula.Levels("60", 30);
        data.Common["time"] = SkillFormula.Levels("60", 30);
        data.Info["mobCount"] = "10";
        data.Info["attackCount"] = "4";
        data.Info["attackAfter"] = "630";
        data.Vectors["lt"] = new[] { -290, -350 };
        data.Vectors["rb"] = new[] { 290, 120 };
        data.Art["summoned"] = new WzArt { Delays = Enumerable.Repeat(90, 16).ToArray() };
        data.Art["stand"] = new WzArt { Delays = Enumerable.Repeat(90, 16).ToArray() };
        data.Art["attack1"] = new WzArt { Delays = Enumerable.Repeat(90, 16).ToArray() };
        data.Art["die"] = new WzArt { Delays = Enumerable.Repeat(90, 11).ToArray() };
        return data;
    }

    private static Build ShowerBuild(int level = 30) => Mage.WithPassive(WzSkillData.LevelKey(WzSkillData.ErdaShower), level);

    private static MobWorld FountainWorld(TempAssets assets, params (int x, int y)[] mobs)
    {
        assets.AddWzSkill(FountainData());
        assets.AddMap(7, "[" + string.Join(",", mobs.Select(m => $$"""{"MobId":100000,"X":{{m.x}},"Cy":{{m.y}}}""")) + "]", Floor);
        assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 1, level: 200, bodyH: 0); // a tenth of a pixel a tick: the box stays full
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        return world;
    }

    private static void CastFountain(MobWorld world, int level = 30, int attacker = 1) =>
        world.SkillStrike(7, 0, 100, true, new Random(1), ShowerBuild(level), WzSkillData.ErdaFountain, (int)FountainData().Value("damage", level), attacker);

    private static (List<MobWorld.Hit> hits, List<SummonActEvent> acts) FountainRun(MobWorld world, int ms)
    {
        var hits = new List<MobWorld.Hit>();
        var acts = new List<SummonActEvent>();
        for (int t = 0; t < ms; t += 100)
        {
            hits.AddRange(world.Tick(100, PlayerAt(0)).Strikes.Select(s => s.hit));
            acts.AddRange(world.TakeSummonActs());
        }
        return (hits, acts);
    }

    // WZ numbers: 987% at 30, 4 segments, 10 mobs, 2.9 s, 60 s, cooldown 60, HP cost 100, the box.
    [TestMethod]
    public void ErdaFountain_NumbersFromTheFormulas()
    {
        var data = FountainData();
        foreach (var (level, damage) in new[] { (1, 523), (15, 747), (30, 987) })
            Assert.AreEqual(damage, (int)data.Value("damage", level), $"level {level}");
        Assert.AreEqual(4, (int)data.Value("attackCount", 30));
        Assert.AreEqual(2900, (int)data.Value("attackDelay", 30));
        Assert.AreEqual(60, (int)data.Value("time", 30));
        Assert.AreEqual(60, (int)data.Value("cooltime", 30));
        Assert.AreEqual(100, (int)data.Value("hpCon", 30));
        Assert.AreEqual("10", data.Info["mobCount"]);
        CollectionAssert.AreEqual(new[] { -290, -350 }, data.Vectors["lt"]);
        CollectionAssert.AreEqual(new[] { 290, 120 }, data.Vectors["rb"]);
    }

    // The cast makes no direct hit: it puts one fixed summon 100 px in front of the caster for 60 s.
    [TestMethod]
    public void ErdaFountain_CastMakesNoHit_AndPutsTheFixedSummonInFront()
    {
        using var assets = new TempAssets();
        var world = FountainWorld(assets, (100, 100));

        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), ShowerBuild(), WzSkillData.ErdaFountain, 987, attacker: 1);

        Assert.AreEqual(0, hits.Count);
        var summon = world.TakeSummons().Single();
        Assert.AreEqual(WzSkillData.ErdaFountain, summon.Skill);
        Assert.AreEqual(60000, summon.LifeMs);
        Assert.AreEqual(100, summon.X);
        Assert.AreEqual(0, summon.DelayMs);
        Assert.AreEqual(1, world.SummonsOn(7).Count);
    }

    // 20 mobs in the box: each of the 20 attacks (2900 x 20 = 58000 ms, the 21st is past 60 s) hits at most 10 mobs with 4 segments = 40 hits.
    // The first attack lands at about 2900 + 630 ms.
    [TestMethod]
    public void ErdaFountain_AttacksEvery2900Ms_AtMostTenMobsWithFourSegments()
    {
        using var assets = new TempAssets();
        var xs = Enumerable.Range(0, 20).Select(i => -190 + i * 30).ToArray(); // 20 mobs in the box: 10 stay after the small walk
        var world = FountainWorld(assets, xs.Select(x => (x, 100)).ToArray());
        CastFountain(world);

        var first = FountainRun(world, 4000);
        Assert.AreEqual(40, first.hits.Count, "first attack: 10 mobs x 4 segments");
        Assert.AreEqual(1, first.acts.Count(a => a.Mode == (byte)SummonMode.Attack));

        var rest = FountainRun(world, 56000);
        Assert.AreEqual(19, rest.acts.Count(a => a.Mode == (byte)SummonMode.Attack), "attacks 2 to 20");
        Assert.AreEqual(760, rest.hits.Count, "19 attacks x 40 hits");
    }

    // A second cast takes the old fountain away and leaves one fountain.
    [TestMethod]
    public void ErdaFountain_RecastTakesTheOldOneAway()
    {
        using var assets = new TempAssets();
        var world = FountainWorld(assets, (100, 100));
        CastFountain(world);
        world.TakeSummons();

        CastFountain(world);

        var events = world.TakeSummons();
        Assert.AreEqual(1, events.Count(e => e.Gone));
        Assert.AreEqual(1, events.Count(e => !e.Gone));
        Assert.AreEqual(1, world.SummonsOn(7).Count);
    }

    // The damage is read at the Erda Shower node level: level 30 hits much harder than level 1.
    [TestMethod]
    public void ErdaFountain_ReadsTheErdaShowerNodeLevel()
    {
        using var assets = new TempAssets();
        var lowWorld = FountainWorld(assets, (100, 100));
        CastFountain(lowWorld, 1);
        var low = FountainRun(lowWorld, 4000).hits.First().Damage;

        using var assets2 = new TempAssets();
        var highWorld = FountainWorld(assets2, (100, 100));
        CastFountain(highWorld, 30);
        var high = FountainRun(highWorld, 4000).hits.First().Damage;

        Assert.IsTrue(high > low * 1.5, $"level 30 {high} vs level 1 {low}");
    }

    // The fountain shares Erda Shower's cooldown: paying it starts Erda Shower's 60 s clock, and a running Erda Shower cooldown refuses it.
    [TestMethod]
    public void ErdaFountain_PaysHpAndSharesTheErdaShowerCooldown()
    {
        var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
        var cooldowns = new Dictionary<int, float>();

        Assert.IsTrue(new SkillCost().Pay(chara, FountainData(), 30, cooldowns, cooldownId: WzSkillData.ErdaShower));
        Assert.AreEqual(900, chara.Hp);
        Assert.AreEqual(1000, chara.Mp);
        Assert.AreEqual(60_000f, cooldowns[WzSkillData.ErdaShower]);
        Assert.IsFalse(cooldowns.ContainsKey(WzSkillData.ErdaFountain));

        var blocked = new Dictionary<int, float> { [WzSkillData.ErdaShower] = 1 };
        Assert.IsFalse(new SkillCost().Pay(new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 }, FountainData(), 30, blocked, cooldownId: WzSkillData.ErdaShower));
    }
}
