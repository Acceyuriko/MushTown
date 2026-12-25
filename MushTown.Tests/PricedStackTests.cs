using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261220213451: ETC stacks of an item that carries its own sell price (Intense Power Crystal).
[TestClass]
public sealed class PricedStackTests
{
    private const int Crystal = ItemData.WeeklyPowerCrystal;

    private static List<(int, long, int)> Stacks(CharaSlot chara) => chara.PricedStacks!.OrderBy(s => s.Cell).Select(s => (s.Cell, s.Price, s.Count)).ToList();

    [TestMethod]
    public void SamePriceStacks_OtherPriceTakesItsOwnCell_AndEachSellsAtItsPrice()
    {
        var chara = new CharaSlot { Mesos = 0 };
        Assert.IsTrue(Inventory.TakeIn(chara, "etc", Crystal, 1, null, price: 81000000));
        Assert.IsTrue(Inventory.TakeIn(chara, "etc", Crystal, 1, null, price: 81000000));
        Assert.IsTrue(Inventory.TakeIn(chara, "etc", Crystal, 10, null, price: 40500000));
        CollectionAssert.AreEqual(new[] { (0, 81000000L, 2), (1, 40500000L, 10) }, Stacks(chara));
        Assert.AreEqual(12, Inventory.Count(chara, "etc", Crystal));
        Assert.AreEqual(10, Inventory.CountAt(chara, "etc", 1));
        Assert.AreEqual(2, Inventory.Used(chara, "etc"));

        Assert.IsFalse(Shop.SellPriced(chara, Crystal, 81000000, 3), "only 2 at that price");
        Assert.IsTrue(Shop.SellPriced(chara, Crystal, 40500000, 10));
        Assert.AreEqual(405000000, chara.Mesos, "the full price, not half");
        Assert.IsTrue(Shop.SellPriced(chara, Crystal, 81000000, 2));
        Assert.AreEqual(567000000, chara.Mesos);
        Assert.AreEqual(0, Inventory.Used(chara, "etc"));
    }

    [TestMethod]
    public void MoveAndSort_KeepEachStacksPriceAndCount()
    {
        var chara = new CharaSlot();
        Inventory.AddPriced(chara, Crystal, 81000000, 2);
        Inventory.AddPriced(chara, Crystal, 40500000, 3);
        Inventory.Add(chara, "etc", ItemData.EyeOfFire, 1);

        Assert.IsTrue(Inventory.Move(chara, "etc", 0, 1), "one priced stack on the other swaps them");
        CollectionAssert.AreEqual(new[] { (0, 40500000L, 3), (1, 81000000L, 2) }, Stacks(chara));
        Assert.IsTrue(Inventory.Move(chara, "etc", 0, 2), "onto an ordinary stack");
        Assert.IsTrue(Inventory.Move(chara, "etc", 1, 9), "onto an empty cell");
        CollectionAssert.AreEqual(new[] { (2, 40500000L, 3), (9, 81000000L, 2) }, Stacks(chara));

        Inventory.Sort(chara, "etc", new Dictionary<int, ItemData>());
        CollectionAssert.AreEqual(new[] { (1, 40500000L, 3), (2, 81000000L, 2) }, Stacks(chara));
        Assert.AreEqual(ItemData.EyeOfFire, Inventory.SlotId(chara, "etc", 0));
        Assert.AreEqual(Crystal, Inventory.SlotId(chara, "etc", 1));
    }

    // A full ETC tab still takes more of a price it holds, and nothing of a new price.
    [TestMethod]
    public void FullTab_TakesOnlyAHeldPrice()
    {
        var chara = new CharaSlot();
        Inventory.AddPriced(chara, Crystal, 81000000, 1);
        for (int i = 1; i < Inventory.Capacity; i++) Assert.IsTrue(Inventory.Add(chara, "etc", 4000000 + i, 1));
        Assert.IsTrue(Inventory.AddPriced(chara, Crystal, 81000000, 1));
        Assert.IsFalse(Inventory.CanAdd(chara, "etc", Crystal, 1, 40500000));
        Assert.IsFalse(Inventory.AddPriced(chara, Crystal, 40500000, 1));
        Assert.AreEqual(2, Inventory.Count(chara, "etc", Crystal));
    }

    [TestMethod]
    public void Save_KeepsTheStacks_AndAnOldSaveHasNone()
    {
        var chara = new CharaSlot { Mesos = 10000000000 };
        Inventory.AddPriced(chara, Crystal, 81000000, 10);
        var back = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        Assert.AreEqual(10, Inventory.Count(back, "etc", Crystal));
        Assert.IsTrue(Shop.SellPriced(back, Crystal, 81000000, 10));
        Assert.AreEqual(10810000000, back.Mesos);

        var old = JsonSerializer.Deserialize<CharaSlot>("""{"EtcBag":{"4001017":2},"EtcOrder":[4001017]}""")!;
        Assert.IsNull(old.PricedStacks);
        Assert.AreEqual(2, Inventory.Count(old, "etc", ItemData.EyeOfFire));
        Assert.AreEqual(1, Inventory.Used(old, "etc"));
    }
}
