using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class DropTableTests
{
    private static DropTable Table(int mesoMin, int mesoMax, params (int item, double chance, int count)[] items)
    {
        var table = new DropData { MobId = 100000, MesoMin = mesoMin, MesoMax = mesoMax };
        foreach (var (item, chance, count) in items)
            table.Items.Add(new DropItem { Item = item, Chance = chance, Count = count });
        return new DropTable(table);
    }

    // T-20261210111044, Mushmom's Boss Medal of Honor: Times 5, TimesMax 15, chance 1. One kill pays 5 to 15 separate drops of count 1, every number from 5 to 15 comes up (each about 1/11 of the kills) and none outside, with a fixed seed.
    [TestMethod]
    public void Roll_TimesRange_PaysFiveToFifteenSeparateDrops()
    {
        var data = new DropData { MobId = 6130101, MesoMin = 1, MesoMax = 1 };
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
}
