using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class DropTableTests
{
    private sealed class FixedRoll(double value) : Random
    {
        public override double NextDouble() => value;
    }

    private static DropTable Table(int mesoMin, int mesoMax, params (int item, double chance, int count)[] items)
    {
        var table = new DropData { MobId = 100000, MesoMin = mesoMin, MesoMax = mesoMax };
        foreach (var (item, chance, count) in items)
            table.Items.Add(new DropItem { Item = item, Chance = chance, Count = count });
        return new DropTable(table);
    }

    // T-20261210111044, Times 5, TimesMax 15, chance 1: one kill pays 5 to 15 separate drops of count 1, every number from 5 to 15 comes up (each about 1/11 of the kills) and none outside, with a fixed seed.
    [TestMethod]
    public void Roll_TimesRange_PaysFiveToFifteenSeparateDrops()
    {
        var data = new DropData { MobId = 100000, MesoMin = 1, MesoMax = 1 };
        data.Items.Add(new DropItem { Item = 2433103, Chance = 1.0, Count = 1, Times = 5, TimesMax = 15 });
        var table = new DropTable(data);
        var rng = new Random(20261210);
        var seen = new SortedDictionary<int, int>();
        const int n = 11_000;
        for (int i = 0; i < n; i++)
        {
            var medals = table.Roll(rng).Where(p => p.kind == DropKind.Item).ToList();
            Assert.IsTrue(medals.All(p => p.id == 2433103 && p.count == 1));
            seen[medals.Count] = seen.GetValueOrDefault(medals.Count) + 1;
        }
        CollectionAssert.AreEqual(Enumerable.Range(5, 11).ToList(), seen.Keys.ToList());
        // every number of drops is 1/11 of the kills, within four standard errors
        double p0 = 1.0 / 11, tolerance = 4 * Math.Sqrt(p0 * (1 - p0) / n);
        foreach (var (count, times) in seen)
            Assert.AreEqual(p0, (double)times / n, tolerance, $"{count} drops");
    }

    // No TimesMax (or TimesMax not above Times): exactly Times drops, 1 by default; a chance below 1 still gates the whole group.
    [TestMethod]
    public void Roll_TimesWithoutMax_PaysExactlyTimes_AndTheChanceGatesTheGroup()
    {
        var data = new DropData { MobId = 1, MesoMin = 1, MesoMax = 1 };
        data.Items.Add(new DropItem { Item = 2431174, Chance = 1.0, Count = 1 });
        data.Items.Add(new DropItem { Item = 2433103, Chance = 1.0, Count = 1, Times = 3 });
        data.Items.Add(new DropItem { Item = 2000002, Chance = 0.0, Count = 1, Times = 5, TimesMax = 9 });
        var payouts = new DropTable(data).Roll(new Random(1)).Where(p => p.kind == DropKind.Item).ToList();
        Assert.AreEqual(1, payouts.Count(p => p.id == 2431174));
        Assert.AreEqual(3, payouts.Count(p => p.id == 2433103));
        Assert.AreEqual(0, payouts.Count(p => p.id == 2000002));
    }

    // T-20261220213451: the repo's Chaos Zakum table, row by row as the user chose it (the third party table).
    [TestMethod]
    public void ChaosZakumTable_IsTheChosenRows()
    {
        var data = ChaosZakum();
        Assert.AreEqual((3600L, 7200L), (data.MesoMin, data.MesoMax));
        CollectionAssert.AreEqual(new (int, double, int, int, bool, long)[]
        {
            (1372073, 1, 1, 210, false, 0), (1372204, 0.15, 1, 210, false, 0), (1382242, 0.15, 1, 210, false, 0),
            (ItemData.UnimplementedWeapon, 0.15, 1, 0, true, 0),
            (1003112, 1, 1, 0, false, 0), (1003112, 0.8, 1, 0, false, 0), (1003112, 0.6, 1, 0, false, 0),
            (1022231, 0.5, 1, 0, false, 0), (1012478, 0.5, 1, 0, false, 0),
            (1004637, 0.05, 1, 0, false, 0), (1102871, 0.05, 1, 0, false, 0), (1132296, 0.05, 1, 0, false, 0),
            (2433103, 1, 1, 0, false, 0), (2433103, 1, 1, 0, false, 0), (2433103, 1, 1, 0, false, 0), (2433103, 1, 1, 0, false, 0), (2433103, 0.01, 1, 0, false, 0),
            (ItemData.PowerElixir, 1, 35, 0, false, 0),
            (ItemData.WeeklyPowerCrystal, 1, 1, 0, false, 81000000),
        }, data.Items.Select(d => (d.Item, d.Chance, d.Count, d.Job, d.OtherJobs, d.SplitPrice)).ToList());
    }

    // Only a mage can be made today: the dummy never drops for him; a room without a mage drops no mage weapon. Crystals: each player rolls, the price splits.
    [TestMethod]
    public void ChaosZakumTable_DropsByTheRoomsJobs()
    {
        var table = new DropTable(ChaosZakum());
        List<(int kind, int id, int count, long amount)> Roll(params int[] jobs) => table.Roll(new Random(4), 1m, 10, jobs);

        var solo = Roll(StatTables.FirePoisonMage);
        Assert.AreEqual(10, solo.Count(p => p.id == 1372073), "100% at the 10x drop rate");
        Assert.IsFalse(solo.Any(p => p.id == ItemData.UnimplementedWeapon));
        Assert.AreEqual(10, solo.Count(p => p.id == ItemData.WeeklyPowerCrystal), "SplitPrice > 0 crystal scales with 10x drop rate (10 per player)");
        Assert.IsTrue(solo.Where(p => p.id == ItemData.WeeklyPowerCrystal).All(p => p.amount == 81000000));
        Assert.IsTrue(solo.Where(p => p.kind == DropKind.Item && p.id != ItemData.WeeklyPowerCrystal).All(p => p.amount == 0));

        var two = Roll(StatTables.FirePoisonMage, StatTables.FirePoisonMage);
        Assert.AreEqual(10, two.Count(p => p.id == 1372073), "equipment is one share for the room");
        Assert.AreEqual(20, two.Count(p => p.id == ItemData.WeeklyPowerCrystal), "SplitPrice > 0 crystal scales with 10x drop rate (10 per player)");
        Assert.IsTrue(two.Where(p => p.id == ItemData.WeeklyPowerCrystal).All(p => p.amount == 40500000));

        var warrior = Roll(100);
        Assert.IsFalse(warrior.Any(p => p.id is 1372073 or 1372204 or 1382242));
        Assert.IsTrue(warrior.Count(p => p.id == ItemData.UnimplementedWeapon) is 1 or 2, "15% at the 10x drop rate: one sure and a half one");
    }

    private static DropData ChaosZakum() => ServerAssets.LoadJson<DropData>(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "drops", "8800102.json"))!;

    // Meso always pays exactly once, in range, with count 1.
    [TestMethod]
    public void Roll_MesoAlwaysPaysInRange()
    {
        var table = Table(10, 30);
        for (int seed = 0; seed < 200; seed++)
        {
            var first = table.Roll(new Random(seed))[0];
            Assert.AreEqual(DropKind.Mesos, first.kind);
            Assert.IsTrue(first.amount >= 10 && first.amount <= 30);
            Assert.AreEqual(0, first.id);
            Assert.AreEqual(1, first.count);
        }
        Assert.AreEqual(150, Table(150, 150).Roll(new Random(0))[0].amount);
    }

    // No items: meso alone (a boss purse with no potion rows).
    [TestMethod]
    public void Roll_EmptyItems_PaysMesoOnly()
    {
        var payouts = Table(10, 30).Roll(new Random(0));
        Assert.AreEqual(1, payouts.Count);
        Assert.AreEqual(DropKind.Mesos, payouts[0].kind);
    }

    // Chance 1 always pays, in file order.
    [TestMethod]
    public void Roll_ChanceOne_PaysAllInOrder()
    {
        var payouts = Table(10, 30, (2000000, 1, 2), (2000003, 1, 1)).Roll(new Random(0));
        Assert.AreEqual(3, payouts.Count);
        Assert.AreEqual((DropKind.Item, 2000000, 2, 0L), payouts[1]);
        Assert.AreEqual((DropKind.Item, 2000003, 1, 0L), payouts[2]);
    }

    // Chance 0 never pays (NextDouble starts at 0); the paying entry behind
    // it still follows the meso.
    [TestMethod]
    public void Roll_ChanceZero_Skips()
    {
        var payouts = Table(10, 30, (2000000, 0, 1), (1442004, 1, 1)).Roll(new Random(0));
        Assert.AreEqual(2, payouts.Count);
        Assert.AreEqual((DropKind.Item, 1442004, 1, 0L), payouts[1]);
    }

    // T-20261220005101 drop rule: chance x multiplier; each whole 100% is a sure drop and the remainder rolls one more at
    // its own chance. The user's examples (50%, 150%, 1000%) and the edges around 0, 99, 100, 199 and 200%.
    [TestMethod]
    public void Roll_DropMultiplier_WholeHundredsAreSure_ThenTheRemainderRolls()
    {
        int Count(double chance, double factor, double roll)
        {
            var payouts = Table(10, 10, (2000000, chance, 1)).Roll(new FixedRoll(roll), 1m, factor);
            return payouts.Count(p => p.kind == DropKind.Item);
        }

        Assert.AreEqual(0, Count(0, 10, 0.0));      // 0%
        Assert.AreEqual(0, Count(0.5, 1, 0.5));     // 50%: the roll misses
        Assert.AreEqual(1, Count(0.5, 1, 0.49));    // 50%: the roll hits
        Assert.AreEqual(0, Count(0.99, 1, 0.99));   // 99%: the roll misses
        Assert.AreEqual(1, Count(0.99, 1, 0.98));   // 99%: the roll hits
        Assert.AreEqual(1, Count(1, 1, 0.99));      // 100%: sure, no roll
        Assert.AreEqual(1, Count(0.5, 3, 0.5));     // 150%: one sure, the 50% roll misses
        Assert.AreEqual(2, Count(0.5, 3, 0.49));    // 150%: one sure, the 50% roll hits
        Assert.AreEqual(1, Count(0.5, 3.98, 0.99)); // 199%: one sure, the 99% roll misses
        Assert.AreEqual(2, Count(0.5, 3.98, 0.98)); // 199%: one sure, the 99% roll hits
        Assert.AreEqual(2, Count(0.5, 4, 0.99));    // 200%: two sure
        Assert.AreEqual(10, Count(1, 10, 0.99));    // 1000%: ten sure
    }

    // The drop multiplier changes the item copies only: the meso pile of the same seed is the same at 0x and 100x drops.
    [TestMethod]
    public void Roll_DropMultiplier_DoesNotChangeTheMesos()
    {
        var table = Table(10, 30, (2000000, 0.5, 1));
        long none = table.Roll(new Random(7), 1m, 0).Single(p => p.kind == DropKind.Mesos).amount;
        long many = table.Roll(new Random(7), 1m, 100).Single(p => p.kind == DropKind.Mesos).amount;
        Assert.AreEqual(none, many);
    }

    // T-20261220005101: every paid share pays its own Times (Chance 0.5 x 4 pays 2 shares, Times 2 each: 4 drops).
    [TestMethod]
    public void Roll_EachPaidShare_PaysItsOwnTimes()
    {
        var data = new DropData { MobId = 1, MesoMin = 1, MesoMax = 1 };
        data.Items.Add(new DropItem { Item = 2000002, Chance = 0.5, Count = 1, Times = 2 });
        var payouts = new DropTable(data).Roll(new FixedRoll(0.99), 1m, 4).Where(p => p.kind == DropKind.Item).ToList();
        Assert.AreEqual(4, payouts.Count);
    }
}
