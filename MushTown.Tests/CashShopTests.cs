using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CashShopTests
{
    private static CharaSlot Chara(long mesos) => new() { Name = "hero", Mesos = mesos, Hair = 30020, Face = 20000 };

    private static ItemData Def(int id, string? slot = null) =>
        new() { ItemId = id, Price = 0, Slot = slot };

    [TestMethod]
    public void PermanentSkin_DefaultOwnedAndDuplicateRowsCannotChargeOrPartiallyDeliver()
    {
        var chara = Chara(100_000_000);
        int id = ItemData.SkinItem(5);
        var skin = (id, Price: 27_000_000L, 1, Def(id), true);
        var hair = (Id: 5157000, 33_000_000L, 1, Def(5157000), true);
        Assert.IsFalse(CashShop.Buy(chara, ItemData.DefaultSkinItem, 0, Def(ItemData.DefaultSkinItem), 1, true));
        Assert.IsFalse(CashShop.Buy(chara, id, skin.Price, Def(id), 2, true));
        Assert.AreEqual(CashShop.BuyResult.SkinOwned, CashShop.BuyAll(chara, new[] { skin, skin }));
        Assert.AreEqual(100_000_000L, chara.Mesos);
        Assert.AreEqual(CashShop.BuyResult.Ok, CashShop.BuyAll(chara, new[] { hair, skin }));
        Assert.AreEqual(40_000_000L, chara.Mesos);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
        Assert.IsFalse(CashShop.Buy(chara, id, skin.Price, Def(id), 1, true));
        Assert.AreEqual(CashShop.BuyResult.SkinOwned, CashShop.BuyAll(chara, new[] { hair, skin }));
        Assert.AreEqual(1, Inventory.Count(chara, "dec", hair.Id));
        Assert.AreEqual(40_000_000L, chara.Mesos);
        Assert.AreEqual(0, chara.Skin);
    }

    [TestMethod]
    public void PermanentSkin_FundsAndFullDecLeaveMoneyAndLookUntouched()
    {
        var chara = Chara(26_999_999);
        chara.Skin = 2;
        int id = ItemData.SkinItem(3);
        bool Buy() => CashShop.Buy(chara, id, 27_000_000, Def(id), 1, true);
        Assert.IsFalse(Buy());
        Assert.AreEqual(26_999_999L, chara.Mesos);
        chara.Mesos++;
        for (int i = 0; i < Inventory.Capacity; i++)
            Assert.IsTrue(Inventory.Add(chara, "dec", 5157000 + i, 1));
        Assert.IsFalse(Buy());
        Assert.AreEqual(27_000_000L, chara.Mesos);
        Assert.AreEqual(2, chara.Skin);
        Assert.AreEqual(0, Inventory.Count(chara, "dec", id));
    }

    [DataTestMethod]
    [DataRow(5002197, 1_000_000_000)]
    [DataRow(1802771, 50_000_000)]
    public void Buy_PetOrEquipment_UsesSeparateCellsAndChecksFundsAndSpace(int id, int price)
    {
        var chara = Chara(3L * price);
        Assert.IsTrue(CashShop.Buy(chara, id, price, Def(id), 1, false));
        Assert.IsTrue(CashShop.Buy(chara, id, price, Def(id), 1, false));
        Assert.AreEqual((long)price, chara.Mesos);
        Assert.AreEqual(2, chara.CashPieces!.Count);
        Assert.AreNotEqual(chara.CashPieces[0].Uid, chara.CashPieces[1].Uid);
        Assert.AreNotEqual(chara.CashPieces[0].Cell, chara.CashPieces[1].Cell);
        chara.Mesos = price - 1L;
        Assert.IsFalse(CashShop.Buy(chara, id, price, Def(id), 1, false));
        Assert.AreEqual(price - 1L, chara.Mesos);
        Assert.AreEqual(2, chara.CashPieces.Count);
        chara.Mesos = price;
        while (Inventory.CanAdd(chara, "cash", id, 1)) Assert.IsTrue(Inventory.Add(chara, "cash", id, 1));
        int count = chara.CashPieces.Count;
        Assert.IsFalse(CashShop.Buy(chara, id, price, Def(id), 1, false));
        Assert.AreEqual((long)price, chara.Mesos);
        Assert.AreEqual(count, chara.CashPieces.Count);
    }

    [TestMethod]
    public void Buy_PetEquipmentFortyEightTimes_FitsWithInitialBalance()
    {
        const int id = 1802771, price = 50_000_000;
        var chara = Chara(10_000_000_000);
        for (int i = 0; i < 48; i++)
            Assert.IsTrue(CashShop.Buy(chara, id, price, Def(id), 1, false));
        Assert.AreEqual(7_600_000_000L, chara.Mesos);
        Assert.AreEqual(48, chara.CashPieces!.Count);
        Assert.AreEqual(48, chara.CashPieces.Select(p => p.Uid).Distinct().Count());
        Assert.AreEqual(48, chara.CashPieces.Select(p => p.Cell).Distinct().Count());
        Assert.IsTrue(Inventory.CanAdd(chara, "cash", id, 1));
    }

    [TestMethod]
    public void Buy_Utility_Ok_ChargesAndUsesCashBag()
    {
        var chara = Chara(15000);
        Assert.IsTrue(CashShop.Buy(chara, 5400000, 15000, Def(5400000), 1, false));
        Assert.AreEqual(0, chara.Mesos);
        Assert.AreEqual(1, chara.CashBag![5400000]);
        Assert.IsNull(chara.DecBag);
        Assert.IsNull(chara.GearBag);
    }

    [TestMethod]
    public void Buy_Fashion_GoesToDecBag()
    {
        var chara = Chara(300);
        Assert.IsTrue(CashShop.Buy(chara, 1302007, 300, Def(1302007, "Wp"), 1, true));
        Assert.AreEqual(0, chara.Mesos);
        Assert.AreEqual(1, chara.DecBag![1302007]);
        Assert.IsNull(chara.CashBag);
        Assert.IsNull(chara.GearBag);
    }

    [TestMethod]
    public void Buy_CountMultipliesThePrice()
    {
        var chara = Chara(600);
        Assert.IsTrue(CashShop.Buy(chara, 1302007, 300, Def(1302007, "Wp"), 2, true));
        Assert.AreEqual(0, chara.Mesos);
        Assert.AreEqual(2, chara.DecBag![1302007]);
    }

    [TestMethod]
    public void Buy_TenBillionMesos_KeepsLongBalance()
    {
        var chara = Chara(10_000_000_000L);
        Assert.IsTrue(CashShop.Buy(chara, 5400000, 10_000, Def(5400000), 1, false));
        Assert.AreEqual(9_999_990_000L, chara.Mesos);
        Assert.AreEqual(1, chara.CashBag![5400000]);
    }

    [TestMethod]
    public void Buy_OneMesoShort_ChangesNothing()
    {
        var chara = Chara(299);
        Assert.IsFalse(CashShop.Buy(chara, 1302007, 300, Def(1302007, "Wp"), 1, true));
        Assert.AreEqual(299, chara.Mesos);
        Assert.IsNull(chara.CashBag);
        Assert.IsNull(chara.DecBag);
        Assert.IsNull(chara.GearBag);
    }

    [TestMethod]
    public void BuyHairAndFace_GoToDecBagWithoutChangingTheLook()
    {
        var chara = Chara(2000);
        chara.CashWorn = new List<int> { 5157257, 5158151 };
        Assert.IsTrue(CashShop.BuyHair(chara, 5157296, 1800));
        Assert.IsTrue(CashShop.BuyFace(chara, 5158001, 200));
        Assert.AreEqual(0, chara.Mesos);
        Assert.AreEqual(1, chara.DecBag![5157296]);
        Assert.AreEqual(1, chara.DecBag[5158001]);
        Assert.AreEqual(30020, chara.Hair);
        Assert.AreEqual(20000, chara.Face);
        CollectionAssert.AreEqual(new[] { 5157257, 5158151 }, chara.CashWorn);
    }

    [TestMethod]
    public void BuyHair_NotEnoughMesos_ChangesNothing()
    {
        var chara = Chara(100);
        Assert.IsFalse(CashShop.BuyHair(chara, 5157296, 1800));
        Assert.AreEqual(100, chara.Mesos);
        Assert.IsNull(chara.DecBag);
        Assert.AreEqual(30020, chara.Hair);
    }

    [TestMethod]
    public void BuyFace_NotEnoughMesos_ChangesNothing()
    {
        var chara = Chara(100);
        chara.CashWorn = new List<int> { 5157257 };
        Assert.IsFalse(CashShop.BuyFace(chara, 5158001, 200));
        Assert.AreEqual(100, chara.Mesos);
        Assert.IsNull(chara.DecBag);
        Assert.AreEqual(20000, chara.Face);
        CollectionAssert.AreEqual(new[] { 5157257 }, chara.CashWorn);
    }

    [TestMethod]
    public void Buy_FullCashBag_DoesNotChargeOrAdd()
    {
        var chara = Chara(1000);
        for (int i = 0; i < Inventory.Capacity; i++)
            Assert.IsTrue(Inventory.Add(chara, "cash", 100000 + i, 1));
        int before = chara.CashBag!.Count;
        Assert.IsFalse(CashShop.Buy(chara, 999999, 100, Def(999999), 1, false));
        Assert.AreEqual(1000, chara.Mesos);
        Assert.AreEqual(before, chara.CashBag.Count);
        Assert.IsFalse(chara.CashBag.ContainsKey(999999));
        Assert.IsNull(chara.DecBag);
        Assert.IsNull(chara.GearBag);
    }

    [TestMethod]
    public void Rename_ChangesOnlyTheChosenChara()
    {
        var store = new SaveStore();
        store.Saves[0]!.Slots[0] = Chara(0);
        store.Saves[0]!.Slots[1] = Chara(0);
        store.Saves[0]!.Slots[1]!.Name = "other";
        Assert.IsTrue(CashShop.Rename(store, 0, 0, "newname"));
        Assert.AreEqual("newname", store.Saves[0]!.Slots[0]!.Name);
        Assert.AreEqual("other", store.Saves[0]!.Slots[1]!.Name);
    }

    [TestMethod]
    public void Rename_DuplicateOrInvalidName_Fails()
    {
        var store = new SaveStore();
        store.Saves[0]!.Slots[0] = Chara(0);
        store.Saves[1]!.Slots[0] = Chara(0);
        store.Saves[1]!.Slots[0]!.Name = "taken";
        Assert.IsFalse(CashShop.Rename(store, 0, 0, "taken"));
        Assert.IsFalse(CashShop.Rename(store, 0, 0, "bad name"));
        Assert.IsFalse(CashShop.Rename(store, 0, 0, ""));
        Assert.AreEqual("hero", store.Saves[0]!.Slots[0]!.Name);
    }

    [TestMethod]
    public void Rename_SameName_Fails()
    {
        var store = new SaveStore();
        store.Saves[0]!.Slots[0] = Chara(0);
        Assert.IsFalse(CashShop.Rename(store, 0, 0, "hero"));
        Assert.AreEqual("hero", store.Saves[0]!.Slots[0]!.Name);
    }

    [TestMethod]
    public void Rename_OverTwelveChars_Fails()
    {
        var store = new SaveStore();
        store.Saves[0]!.Slots[0] = Chara(0);
        Assert.IsFalse(CashShop.Rename(store, 0, 0, new string('a', 13)));
        Assert.AreEqual("hero", store.Saves[0]!.Slots[0]!.Name);
    }

    [TestMethod]
    public void CarryHand_DoubleClickCash_Uses()
    {
        var chara = Chara(0);
        Assert.IsTrue(Inventory.Add(chara, "cash", 5400000, 1));
        var hand = new CarryHand();
        var defs = new Dictionary<int, ItemData> { [5400000] = Def(5400000) };
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "cash", 5400000, defs, Progression.MaxHp(chara.Level), Progression.MaxMp(chara.Level), 1000, 0));
        Assert.AreEqual(HandAct.Used, hand.Click(chara, "cash", 5400000, defs, Progression.MaxHp(chara.Level), Progression.MaxMp(chara.Level), 1100, 0));
    }

    [TestMethod]
    public void Buy_DamageSkinCoupon_GoesToUseNotCash_AndChargesFivethousand()
    {
        var chara = Chara(12000);
        var coupon = new ItemData { ItemId = 2438864, Price = 5000, DamageSkin = 1332 };
        Assert.IsTrue(CashShop.Buy(chara, 2438864, 5000, coupon, 1, false));
        Assert.AreEqual(7000, chara.Mesos);
        Assert.AreEqual(1, chara.Use![2438864]);
        Assert.IsNull(chara.CashBag);
        Assert.IsNull(chara.DecBag);
    }

    [TestMethod]
    public void Buy_DamageSkinCoupon_TooPoorChangesNothing()
    {
        var chara = Chara(4999);
        var coupon = new ItemData { ItemId = 2438864, Price = 5000, DamageSkin = 1332 };
        Assert.IsFalse(CashShop.Buy(chara, 2438864, 5000, coupon, 1, false));
        Assert.AreEqual(4999, chara.Mesos);
        Assert.IsNull(chara.Use);
    }

    // T-20261212200505: a mixed cart, a pet (Utility) and a fashion weapon, bought as one.
    private static List<(int Id, long Price, int Count, ItemData Def, bool Decorative)> PetAndFashion() => new()
    {
        (1302007, 300, 1, Def(1302007, "Wp"), true),
        (5002197, 1_000_000_000, 1, Def(5002197), false),
    };

    [TestMethod]
    public void BuyAll_PetAndFashion_GoToCashAndDec()
    {
        var chara = Chara(1_000_000_500);
        Assert.AreEqual(CashShop.BuyResult.Ok, CashShop.BuyAll(chara, PetAndFashion()));
        Assert.AreEqual(200L, chara.Mesos);
        Assert.AreEqual(1, chara.DecBag![1302007]);
        Assert.AreEqual(5002197, chara.CashPieces!.Single().ItemId);
        Assert.IsFalse(chara.CashBag?.ContainsKey(1302007) ?? false);
    }

    [TestMethod]
    public void BuyAll_OneMesoShort_ChangesNothing()
    {
        var chara = Chara(1_000_000_299);
        Assert.AreEqual(CashShop.BuyResult.NoMesos, CashShop.BuyAll(chara, PetAndFashion()));
        Assert.AreEqual(1_000_000_299L, chara.Mesos);
        Assert.IsNull(chara.DecBag);
        Assert.IsNull(chara.CashPieces);
    }

    [DataTestMethod]
    [DataRow("cash")]
    [DataRow("dec")]
    public void BuyAll_EitherBagFull_ChangesNothing(string full)
    {
        var chara = Chara(2_000_000_000);
        if (full == "cash") Inventory.Add(chara, "cash", 1802771, Inventory.Capacity);
        else for (int id = 0; id < Inventory.Capacity; id++) Inventory.Add(chara, "dec", 1040000 + id, 1);
        int pieces = chara.CashPieces?.Count ?? 0;
        int decCells = Inventory.Used(chara, "dec");
        Assert.AreEqual(CashShop.BuyResult.BagFull, CashShop.BuyAll(chara, PetAndFashion()));
        Assert.AreEqual(2_000_000_000L, chara.Mesos);
        Assert.AreEqual(pieces, chara.CashPieces?.Count ?? 0);
        Assert.AreEqual(decCells, Inventory.Used(chara, "dec"));
        Assert.IsFalse(chara.DecBag?.ContainsKey(1302007) ?? false);
        Assert.IsFalse(chara.CashPieces?.Any(p => p.ItemId == 5002197) ?? false);
    }
}
