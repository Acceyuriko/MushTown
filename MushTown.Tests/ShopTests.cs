using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class ShopTests
{
    private static CharaSlot Chara(long mesos) => new() { Name = "hero", Mesos = mesos };

    private static ItemData Def(int id, int price) =>
        new() { ItemId = id, Price = price };

    // A 0-price item (cash gear) sells for nothing: no free-money loop.
    [TestMethod]
    public void SellPrice_ZeroPrice_IsZero()
    {
        Assert.AreEqual(0, Shop.SellPrice(0));
        Assert.AreEqual(1, Shop.SellPrice(1));
        Assert.AreEqual(1, Shop.SellPrice(2));
    }

    [TestMethod]
    public void BagFor_RoutesEachKind()
    {
        var equip = Def(ItemData.Mop, 50);
        equip.Slot = "Wp";
        Assert.AreEqual("equip", Shop.BagFor(equip));

        Assert.AreEqual("use", Shop.BagFor(Def(ItemData.RedPotion, 3)));

        var cash = Def(5400000, 100);
        cash.Cash = true;
        Assert.AreEqual("cash", Shop.BagFor(cash));

        var decSlot = Def(1112200, 0);
        decSlot.Cash = true;
        decSlot.Slot = "Ri";
        Assert.AreEqual("dec", Shop.BagFor(decSlot));

        var decCosmetic = Def(ItemData.HairCoupon, 0);
        decCosmetic.Cash = true;
        decCosmetic.Cosmetic = 30020;
        Assert.AreEqual("dec", Shop.BagFor(decCosmetic));
    }

    [TestMethod]
    public void SellPrice_HalvesMinOne()
    {
        Assert.AreEqual(1, Shop.SellPrice(3)); // red potion
        Assert.AreEqual(5, Shop.SellPrice(10)); // blue potion
        Assert.AreEqual(400, Shop.SellPrice(800)); // sergeant
        Assert.AreEqual(950, Shop.SellPrice(1900)); // mop
        Assert.AreEqual(1, Shop.SellPrice(1));
    }

    [TestMethod]
    public void Buy_Ok_ChargesAndBags()
    {
        var chara = Chara(10);
        Assert.IsTrue(Shop.Buy(chara, ItemData.RedPotion, 3, "use"));
        Assert.AreEqual(7, chara.Mesos);
        Assert.AreEqual(1, chara.Use![ItemData.RedPotion]);
    }

    [TestMethod]
    public void Buy_Count_ChargesOnceForTheWholeStack()
    {
        var chara = Chara(100);
        Assert.IsTrue(Shop.Buy(chara, ItemData.RedPotion, 3, "use", 4));
        Assert.AreEqual(88, chara.Mesos);
        Assert.AreEqual(4, chara.Use![ItemData.RedPotion]);
    }

    [TestMethod]
    public void Buy_Count_NotEnoughMesos_ChangesNothing()
    {
        var chara = Chara(100);
        Assert.IsFalse(Shop.Buy(chara, ItemData.RedPotion, 30, "use", 4));
        Assert.AreEqual(100, chara.Mesos);
        Assert.IsNull(chara.Use);
    }

    [TestMethod]
    public void Buy_Equip_GoesToTheEquipBag()
    {
        var chara = Chara(100);
        var items = new Dictionary<int, ItemData> { [ItemData.Mop] = new() { ItemId = ItemData.Mop, Slot = "Wp", ReqLevel = 140 } };
        Assert.IsTrue(Shop.Buy(chara, ItemData.Mop, 50, "equip", 1, items, new Random(1)));
        Assert.AreEqual(50, chara.Mesos);
        Assert.AreEqual(1, Inventory.Count(chara, "equip", ItemData.Mop));
        Assert.IsNull(chara.Use);
    }

    [TestMethod]
    public void Buy_Equip_Count_EachCopyGetsItsOwnCell()
    {
        var chara = Chara(1000);
        var items = new Dictionary<int, ItemData> { [ItemData.Mop] = new() { ItemId = ItemData.Mop, Slot = "Wp", ReqLevel = 140 } };
        Assert.IsTrue(Shop.Buy(chara, ItemData.Mop, 50, "equip", 4, items, new Random(1)));
        Assert.AreEqual(800, chara.Mesos);
        Assert.AreEqual(4, Inventory.Count(chara, "equip", ItemData.Mop));
        Assert.AreEqual(4, Inventory.Used(chara, "equip"));
        Assert.IsNull(chara.Use);
    }

    [TestMethod]
    public void Buy_FullBag_DoesNotCharge()
    {
        var chara = Chara(100);
        chara.Use = new Dictionary<int, int>();
        for (int id = 1; id <= Inventory.Capacity; id++) chara.Use[id] = 1;
        Inventory.Ensure(chara);
        Assert.IsFalse(Shop.Buy(chara, 999999, 10, "use"));
        Assert.AreEqual(100, chara.Mesos);
        Assert.IsFalse(chara.Use.ContainsKey(999999));
    }

    [TestMethod]
    public void Buy_Broke_ChangesNothing()
    {
        var chara = Chara(2);
        Assert.IsFalse(Shop.Buy(chara, ItemData.RedPotion, 3, "use"));
        Assert.AreEqual(2, chara.Mesos);
        Assert.IsNull(chara.Use);
    }

    [TestMethod]
    public void Sell_Potion_PaysAndDecrements()
    {
        var chara = Chara(0);
        chara.Use = new Dictionary<int, int> { [ItemData.BluePotion] = 2 };
        Assert.IsTrue(Shop.Sell(chara, ItemData.BluePotion, 10, "use"));
        Assert.AreEqual(5, chara.Mesos);
        Assert.AreEqual(1, chara.Use[ItemData.BluePotion]);
    }

    [TestMethod]
    public void Sell_LastBottle_RemovesTheRow()
    {
        var chara = Chara(0);
        chara.Use = new Dictionary<int, int> { [ItemData.RedPotion] = 1 };
        Assert.IsTrue(Shop.Sell(chara, ItemData.RedPotion, 3, "use"));
        Assert.AreEqual(1, chara.Mesos);
        Assert.IsFalse(chara.Use.ContainsKey(ItemData.RedPotion));
    }

    [TestMethod]
    public void Sell_Count_SellsTheWholeStack()
    {
        var chara = Chara(0);
        chara.Use = new Dictionary<int, int> { [ItemData.BluePotion] = 5 };
        Assert.IsTrue(Shop.Sell(chara, ItemData.BluePotion, 10, "use", 5));
        Assert.AreEqual(25, chara.Mesos);
        Assert.IsFalse(chara.Use.ContainsKey(ItemData.BluePotion));
    }

    [TestMethod]
    public void Sell_PartialStack_KeepsRemainder()
    {
        var chara = Chara(0);
        chara.Use = new Dictionary<int, int> { [ItemData.BluePotion] = 5 };
        Assert.IsTrue(Shop.Sell(chara, ItemData.BluePotion, 10, "use", 2));
        Assert.AreEqual(10, chara.Mesos);
        Assert.AreEqual(3, chara.Use[ItemData.BluePotion]);
    }

    [TestMethod]
    public void Sell_TooMany_FailsAndKeepsTheStack()
    {
        var chara = Chara(0);
        chara.Use = new Dictionary<int, int> { [ItemData.BluePotion] = 2 };
        Assert.IsFalse(Shop.Sell(chara, ItemData.BluePotion, 10, "use", 3));
        Assert.AreEqual(2, chara.Use[ItemData.BluePotion]);
        Assert.AreEqual(0, chara.Mesos);
    }

    [TestMethod]
    public void BuyAndSell_WithTenBillionMesos_KeepsLongTotals()
    {
        var chara = Chara(10_000_000_000L);
        var def = Def(ItemData.RedPotion, 1_000_000_000);
        Assert.IsTrue(Shop.Buy(chara, ItemData.RedPotion, def.Price, "use", 2));
        Assert.AreEqual(8_000_000_000L, chara.Mesos);
        Assert.IsTrue(Shop.Sell(chara, ItemData.RedPotion, def.Price, "use", 2));
        Assert.AreEqual(9_000_000_000L, chara.Mesos);
    }

    [TestMethod]
    public void Sell_BeyondInt_KeepsFullPayout()
    {
        var chara = Chara(0);
        chara.Use = new Dictionary<int, int> { [ItemData.BluePotion] = 3 };
        Assert.IsTrue(Shop.Sell(chara, ItemData.BluePotion, int.MaxValue, "use", 3));
        Assert.AreEqual(3_221_225_469L, chara.Mesos);
        Assert.IsFalse(chara.Use.ContainsKey(ItemData.BluePotion));
    }

    [TestMethod]
    public void Sell_Equip_PaysFromTheEquipBag()
    {
        var chara = Chara(0);
        TestGear.AddPlain(chara, ItemData.Mop, 1);
        Assert.IsTrue(Shop.SellPiece(chara, Inventory.PieceAt(chara, 0)!.Uid, 1900));
        Assert.AreEqual(950, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "equip", ItemData.Mop));
    }

    [TestMethod]
    public void Sell_EquipTab_ById_Throws()
    {
        var chara = Chara(0);
        TestGear.AddPlain(chara, ItemData.Mop, 1);
        Assert.ThrowsException<ArgumentException>(() => Shop.Sell(chara, ItemData.Mop, 1900, "equip"));
        Assert.AreEqual(0, chara.Mesos);
        Assert.AreEqual(1, Inventory.Count(chara, "equip", ItemData.Mop));
    }

    [TestMethod]
    public void Sell_EmptyOrNullBag_Fails()
    {
        var chara = Chara(0);
        Assert.IsFalse(Shop.Sell(chara, ItemData.RedPotion, 3, "use")); // null bag
        chara.Use = new Dictionary<int, int>();
        Assert.IsFalse(Shop.Sell(chara, ItemData.RedPotion, 3, "use")); // empty bag
        Assert.AreEqual(0, chara.Mesos);
    }

    [TestMethod]
    public void BuyAndSell_ZeroPrice_KeepsWallet()
    {
        var chara = Chara(100);
        var items = new Dictionary<int, ItemData> { [1112200] = new() { ItemId = 1112200, Slot = "Ri", ReqLevel = 140 } };
        Assert.IsTrue(Shop.Buy(chara, 1112200, 0, "equip", 1, items, new Random(1)));
        Assert.AreEqual(100, chara.Mesos);
        Assert.IsTrue(Shop.SellPiece(chara, Inventory.PieceAt(chara, 0)!.Uid, 0));
        Assert.AreEqual(100, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "equip", 1112200));
    }

    [TestMethod]
    public void Sell_AndBuyBack_CashAndDecReturnToTheirOwnBag()
    {
        var chara = Chara(100);
        chara.CashBag = new Dictionary<int, int> { [5400000] = 1 };
        chara.DecBag = new Dictionary<int, int> { [1302007] = 1 };
        Inventory.Ensure(chara);

        Assert.IsTrue(Shop.Sell(chara, 5400000, 100, "cash"));
        Assert.IsTrue(Shop.Sell(chara, 1302007, 100, "dec"));
        Assert.AreEqual(200, chara.Mesos);
        Assert.IsFalse(chara.CashBag.ContainsKey(5400000));
        Assert.IsFalse(chara.DecBag.ContainsKey(1302007));
        Assert.IsFalse(chara.CashOrder!.Contains(5400000));
        Assert.IsFalse(chara.DecOrder!.Contains(1302007));

        Assert.IsTrue(Shop.Buy(chara, 5400000, 100, "cash"));
        Assert.IsTrue(Shop.Buy(chara, 1302007, 100, "dec"));
        Assert.AreEqual(0, chara.Mesos);
        Assert.AreEqual(1, chara.CashBag[5400000]);
        Assert.AreEqual(1, chara.DecBag[1302007]);
        Assert.IsTrue(chara.CashOrder.Contains(5400000));
        Assert.IsTrue(chara.DecOrder.Contains(1302007));
    }
}
