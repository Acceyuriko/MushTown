using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Ticket T-20261121184235: the summon duration % (StatKey.SUMMON_DURATION_PCT) lengthens the stay of a summon or a placed object (Creeping Toxin 60 s, Ifrit 600 s) and nothing else. Shares the helpers of
// FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private static Build WithSummonDuration(int pct) => Mage.WithPassive(SummonLife.SummonDurationPct, pct);

    // The life is the WZ time x (100 + %) / 100, in ms.
    [TestMethod]
    public void SummonLife_IsTheWzTimeLongerByThePercent()
    {
        var toxin = ToxinData();
        Assert.AreEqual(60_000, SummonLife.Ms(toxin, Mage));
        Assert.AreEqual(72_000, SummonLife.Ms(toxin, WithSummonDuration(20)));
        Assert.AreEqual(79_200, SummonLife.Ms(toxin, WithSummonDuration(32)));
    }

    // Creeping Toxin: the totem, its pool and the event the clients get all stay for the longer time; a different summon duration gives a different life of the same skill.
    [TestMethod]
    public void CreepingToxin_Life_FollowsTheSummonDuration()
    {
        foreach (var (pct, expected) in new[] { (0, 60_000), (20, 72_000), (32, 79_200) })
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(ToxinData());
            var world = ToxinWorld(assets, Floor, (60, 100));
            world.SkillStrike(7, -60, 20, true, new Random(1), WithSummonDuration(pct), Toxin, 200);
            var summon = world.TakeSummons().Single();
            Assert.AreEqual(expected, summon.LifeMs, $"event at +{pct}%");
            Assert.AreEqual(expected, world.TakeZones().Single().LifeMs, $"pool at +{pct}%");
            Assert.AreEqual(expected, world.SummonsOn(7).Single().LifeMs, $"summon at +{pct}%");
            world.Tick(1000, new());
            Assert.AreEqual(expected - 900, world.SummonsOn(7).Single().LifeMs, $"time goes on at +{pct}%"); // 100 ms of wait, 900 ms of life gone
        }
    }

    // Ifrit uses the same life: 600 s, longer by the percent.
    [TestMethod]
    public void Ifrit_Life_FollowsTheSummonDuration()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets);
        world.SkillStrike(7, 0, 100, true, new Random(1), WithSummonDuration(20), Ifrit, 150, 1);
        Assert.AreEqual(720_000, world.TakeSummons().Single().LifeMs);
    }

    // The three durations are three numbers: the summon duration does not lengthen a DoT (Burning Magic's DotTimePct does not lengthen a summon either).
    [TestMethod]
    public void SummonDuration_DoesNotChangeTheDot_AndTheDotTimeDoesNotChangeTheSummon()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(BreathData());
        var world = OneMob(assets, 1_000_000_000);
        world.SkillStrike(7, 0, 100, true, new Random(4), WithSummonDuration(100), Breath, 180);
        Assert.AreEqual(10, Enumerable.Range(0, 30).Sum(_ => Ticks(world, 1000).Count)); // the DoT lasts its 10 s

        using var assets2 = new TempAssets();
        assets2.AddWzSkill(ToxinData());
        var toxinWorld = ToxinWorld(assets2, Floor, (60, 100));
        toxinWorld.SkillStrike(7, -60, 20, true, new Random(1), Mage with { DotTimePct = 100 }, Toxin, 200);
        Assert.AreEqual(60_000, toxinWorld.TakeSummons().Single().LifeMs); // Burning Magic at +100%: the totem stays 60 s
    }
}

// The panel row and its sources: the Union Artifact and the Corsair block (both wiki values, 未核实) add to the same row, split in the hover, and move no other row.
[TestClass]
public class SummonDurationStatTests
{
    private const int BuffRow = 17;
    private const int SummonRow = 21;
    private static readonly StatSnapshot Snap = StatAggregator.Aggregate(DefaultPassives.All);

    [TestMethod]
    public void DefaultSources_AddUp_OtherDurationsKeepTheirValues()
    {
        Assert.AreEqual(32, Snap.IntValue(StatKey.SUMMON_DURATION_PCT)); // 20 (Union Artifact) + 12 (Corsair block)
        Assert.AreEqual(94, Snap.IntValue(StatKey.BUFF_DURATION_PCT)); // the buff duration has its own sources
        Assert.AreEqual(0, Snap.IntValue(StatKey.DOT_TIME_PCT)); // the DoT time comes from Burning Magic only
        Assert.AreEqual("32%", StatDisplay.Text(Snap, SummonRow));
    }

    [TestMethod]
    public void Hover_SplitsTheSources_AndMarksThemUnverified()
    {
        var lines = StatDisplay.Sources(Snap, SummonRow);
        CollectionAssert.AreEqual(new[] { "Union Artifact (unverified)", "Union Corsair (unverified)" }, lines.Select(l => l.Label).ToArray());
        CollectionAssert.AreEqual(new[] { "20%", "12%" }, lines.Select(l => StatDisplay.LineText(SummonRow, l)).ToArray());
        Assert.IsFalse(StatDisplay.Sources(Snap, BuffRow).Any(l => l.Label.StartsWith("Union Artifact") || l.Label.StartsWith("Union Corsair")));
    }

    // The sources are records of the aggregator like any other: another record adds to the row.
    [TestMethod]
    public void AnotherRecord_Adds()
    {
        var more = DefaultPassives.All.Append(new StatModifier(StatKey.SUMMON_DURATION_PCT, StatValueType.FLAT, 5, StatSource.Skill));
        Assert.AreEqual(37, StatAggregator.Aggregate(more).IntValue(StatKey.SUMMON_DURATION_PCT));
    }
}
