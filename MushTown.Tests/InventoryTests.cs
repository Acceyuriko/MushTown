using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class InventoryTests
{
    private const int Red = ItemData.RedPotion;
    private const int Blue = ItemData.BluePotion;
    private const int Sword = 1302000;
    private const int Axe = 1312001;
    private const int Coat = 1040015;

    private static CharaSlot Chara()
    {
        var c = new CharaSlot
        {
            Level = 10,
            Hp = 10,
            Mp = 5,
            Use = new Dictionary<int, int> { [Red] = 3, [Blue] = 1 },
        };
        Inventory.Add(c, "equip", Sword, 1);
        return c;
    }

    [TestMethod]
    public void Ensure_FillsOrders()
    {
        var c = Chara();
        Inventory.Ensure(c);

        Assert.AreEqual(Inventory.Capacity, c.UseOrder!.Count);
        Assert.AreEqual(Red, c.UseOrder[0]);
        Assert.AreEqual(Blue, c.UseOrder[1]);
        Assert.AreEqual(0, c.UseOrder[2]);
        Assert.AreEqual(Sword, Inventory.SlotId(c, "equip", 0));
        Assert.AreEqual(0, Inventory.SlotId(c, "equip", 1));
    }

    [TestMethod]
    public void GiveCashDefaults_UsesDefaultPair()
    {
        var c = new CharaSlot();
        Inventory.GiveCashDefaults(c);

        Assert.AreEqual(0, c.Skin);
        Assert.AreEqual(ItemData.DefaultHair, c.Hair);
        Assert.AreEqual(ItemData.DefaultFace, c.Face);
        CollectionAssert.AreEquivalent(
            new[] { ItemData.HairCoupon, ItemData.FaceCoupon, ItemData.DefaultSkinItem }, c.CashWorn);
        Assert.AreEqual(1, c.DecBag![ItemData.HairCouponAlt]);
        Assert.AreEqual(1, c.DecBag[ItemData.FaceCouponAlt]);
    }

    [TestMethod]
    public void Ensure_DoesNotGiveCoupons()
    {
        var c = new CharaSlot();
        Inventory.Ensure(c);

        Assert.IsNull(c.CashWorn);
        Assert.AreEqual(0, c.DecBag!.Count);
    }

    [TestMethod]
    public void Add_StackMerge_UsesNoNewCell()
    {
        var c = new CharaSlot();

        Assert.IsTrue(Inventory.Add(c, "use", Red, 3));
        Assert.IsTrue(Inventory.Add(c, "use", Red, 2));
        Assert.AreEqual(5, c.Use![Red]);
        Assert.AreEqual(1, Inventory.Used(c, "use"));
    }

    [TestMethod]
    public void Add_FullTab_RefusesNewItemButMergesAnExistingStack()
    {
        var c = new CharaSlot { Use = new Dictionary<int, int>() };
        for (int id = 1; id <= Inventory.Capacity; id++) c.Use[id] = 1;
        Inventory.Ensure(c);

        Assert.IsFalse(Inventory.CanAdd(c, "use", 999999, 1));
        Assert.IsFalse(Inventory.Add(c, "use", 999999, 1));
        Assert.IsTrue(Inventory.Add(c, "use", 1, 5)); // an existing stack needs no cell
        Assert.AreEqual(6, c.Use[1]);
    }

    [TestMethod]
    public void Used_CountsOccupiedCells()
    {
        var c = Chara();
        Inventory.Ensure(c);

        Assert.AreEqual(2, Inventory.Used(c, "use"));
        Assert.AreEqual(1, Inventory.Used(c, "equip"));
        Assert.AreEqual(0, Inventory.Used(c, "cash"));
    }

    [TestMethod]
    public void Add_EquipCopies_UseOneCellEachWithOwnUid()
    {
        var c = new CharaSlot();
        Inventory.Add(c, "equip", Sword, 4);

        Assert.AreEqual(4, Inventory.Used(c, "equip"));
        CollectionAssert.AreEqual(new[] { Sword, Sword, Sword, Sword }, c.GearBag!.Take(4).Select(p => p!.ItemId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, c.GearBag!.Take(4).Select(p => p!.Uid).ToArray());
    }

    [TestMethod]
    public void Ensure_CashBag_GetsCashOrder()
    {
        var c = new CharaSlot { CashBag = new Dictionary<int, int> { [Red] = 2 } };
        Inventory.Ensure(c);

        Assert.AreEqual(Red, c.CashOrder![0]);
        Assert.AreEqual(1, Inventory.Used(c, "cash"));
    }

    [TestMethod]
    public void Ensure_IsIdempotent()
    {
        var c = Chara();
        Inventory.Ensure(c);
        Inventory.Ensure(c);

        Assert.AreEqual(2, Inventory.Used(c, "use"));
        Assert.AreEqual(1, Inventory.Used(c, "equip"));
    }

    [TestMethod]
    public void Ensure_InvalidOrder_ClearsGhostsAndTrimsToCapacity()
    {
        var order = new List<int>(new int[130]);
        order[0] = Blue;
        order[1] = Red;
        var c = new CharaSlot
        {
            Use = new Dictionary<int, int> { [Red] = 1 },
            UseOrder = order,
        };

        Inventory.Ensure(c);

        Assert.AreEqual(Inventory.Capacity, c.UseOrder!.Count);
        Assert.AreEqual(0, c.UseOrder[0]);
        Assert.AreEqual(Red, c.UseOrder[1]);
        Assert.AreEqual(1, Inventory.Used(c, "use"));
    }

    [TestMethod]
    public void Move_Empty_MovesTheCell()
    {
        var c = Chara();
        Inventory.Ensure(c);

        Assert.IsTrue(Inventory.Move(c, "use", 0, 5));
        Assert.AreEqual(0, c.UseOrder![0]);
        Assert.AreEqual(Red, c.UseOrder[5]);
        Assert.AreEqual(3, c.Use![Red]); // moving a cell does not change the count
    }

    [TestMethod]
    public void Move_SameId_MergesTheCells()
    {
        var c = Chara();
        c.Use = new Dictionary<int, int> { [Red] = 3 };
        Inventory.Ensure(c);
        c.UseOrder![0] = Red;
        c.UseOrder[2] = Red;

        Assert.AreEqual(Inventory.Capacity, c.UseOrder.Count); // Ensure keeps the 128-cell contract
        Assert.AreEqual(Red, c.UseOrder[2]);
        Assert.IsTrue(Inventory.Move(c, "use", 2, 0));
        Assert.AreEqual(Red, c.UseOrder[0]);
        Assert.AreEqual(0, c.UseOrder[2]);
        Assert.AreEqual(3, c.Use![Red]);
    }

    [TestMethod]
    public void Move_Different_SwapsTheCells()
    {
        var c = Chara();
        Inventory.Ensure(c);

        Assert.IsTrue(Inventory.Move(c, "use", 0, 1));
        Assert.AreEqual(Blue, c.UseOrder![0]);
        Assert.AreEqual(Red, c.UseOrder[1]);
        Assert.AreEqual(3, c.Use![Red]);
        Assert.AreEqual(1, c.Use[Blue]);
    }

    [TestMethod]
    public void Move_EquipSameId_SwapsThePieces()
    {
        var c = new CharaSlot();
        Inventory.Add(c, "equip", Sword, 2);

        Assert.IsTrue(Inventory.Move(c, "equip", 0, 1)); // two pieces of one item are two things: they swap, they never merge
        Assert.AreEqual(2, Inventory.PieceAt(c, 0)!.Uid);
        Assert.AreEqual(1, Inventory.PieceAt(c, 1)!.Uid);
        Assert.AreEqual(2, Inventory.Used(c, "equip"));
    }

    [TestMethod]
    public void Sort_CurrentTab_ByTypeThenId()
    {
        var c = new CharaSlot();
        Inventory.Add(c, "equip", Axe, 1);
        Inventory.Add(c, "equip", Coat, 1);
        Inventory.Add(c, "equip", Sword, 1);
        var defs = new Dictionary<int, ItemData>
        {
            [Sword] = new ItemData { ItemId = Sword, Slot = "Wp" },
            [Axe] = new ItemData { ItemId = Axe, Slot = "Wp" },
            [Coat] = new ItemData { ItemId = Coat, Slot = "Ma" },
        };

        Inventory.Sort(c, "equip", defs);

        Assert.AreEqual(Sword, Inventory.SlotId(c, "equip", 0));
        Assert.AreEqual(Axe, Inventory.SlotId(c, "equip", 1));
        Assert.AreEqual(Coat, Inventory.SlotId(c, "equip", 2));
        Assert.AreEqual(0, Inventory.SlotId(c, "equip", 3));
    }

    [TestMethod]
    public void Sort_WithoutEnsure_CreatesTheCells()
    {
        var c = new CharaSlot();
        Inventory.Add(c, "equip", Sword, 1);
        var defs = new Dictionary<int, ItemData>
        {
            [Sword] = new ItemData { ItemId = Sword, Slot = "Wp" },
        };

        Inventory.Sort(c, "equip", defs);

        Assert.AreEqual(Inventory.Capacity, c.GearBag!.Count);
        Assert.AreEqual(Sword, Inventory.SlotId(c, "equip", 0));
    }

    [TestMethod]
    public void Sort_OnlyTouchesTheCurrentTab()
    {
        var c = new CharaSlot
        {
            Use = new Dictionary<int, int> { [Red] = 1 },
        };
        Inventory.Add(c, "equip", Sword, 1);
        Inventory.Ensure(c);
        c.UseOrder![5] = Red;
        c.UseOrder[0] = 0;
        var defs = new Dictionary<int, ItemData>
        {
            [Red] = new ItemData { ItemId = Red },
            [Sword] = new ItemData { ItemId = Sword, Slot = "Wp" },
        };

        Inventory.Sort(c, "use", defs);

        Assert.AreEqual(Red, c.UseOrder[0]);
        Assert.AreEqual(Sword, Inventory.SlotId(c, "equip", 0));
    }

    [TestMethod]
    public void RemovePiece_ClearsOnlyThatCell()
    {
        var c = new CharaSlot();
        Inventory.Add(c, "equip", Sword, 3);

        Assert.IsTrue(Inventory.RemovePiece(c, 2));

        Assert.AreEqual(2, Inventory.Count(c, "equip", Sword));
        Assert.IsNull(Inventory.PieceAt(c, 1));
        Assert.AreEqual(1, Inventory.PieceAt(c, 0)!.Uid);
        Assert.AreEqual(3, Inventory.PieceAt(c, 2)!.Uid);
    }

    [TestMethod]
    public void Remove_EquipTab_Throws_TheCallerNamesAPieceByUid()
    {
        var c = new CharaSlot();
        Inventory.Add(c, "equip", Sword, 1);

        Assert.ThrowsException<ArgumentException>(() => Inventory.Remove(c, "equip", Sword, 1));
        Assert.AreEqual(1, Inventory.Used(c, "equip"));
    }

    [TestMethod]
    public void Remove_LastOne_ClearsTheCell()
    {
        var c = Chara();
        Inventory.Ensure(c);

        Assert.IsTrue(Inventory.Remove(c, "use", Red, 3));
        Assert.IsFalse(c.Use!.ContainsKey(Red));
        Assert.AreEqual(0, c.UseOrder![0]);
        Assert.IsFalse(Inventory.Remove(c, "use", Red, 1));
    }

    [TestMethod]
    public void ShopBuy_AddsToOrder()
    {
        var c = new CharaSlot { Mesos = 100 };

        Assert.IsTrue(Shop.Buy(c, Red, 10, "use", 2));
        Assert.AreEqual(Red, c.UseOrder![0]);
        Assert.AreEqual(2, c.Use![Red]);
    }

    [TestMethod]
    public void ShopSell_LastOne_ClearsOrder()
    {
        var c = new CharaSlot { Use = new Dictionary<int, int> { [Red] = 1 } };
        Inventory.Ensure(c);

        Assert.IsTrue(Shop.Sell(c, Red, 10, "use"));
        Assert.AreEqual(0, c.UseOrder![0]);
    }

    [TestMethod]
    public void UsePotion_LastOne_ClearsOrder()
    {
        var c = new CharaSlot { Use = new Dictionary<int, int> { [Red] = 1 }, Hp = 1 };
        Inventory.Ensure(c);

        Assert.IsTrue(Progression.UsePotion(c, Red, 50, 0, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level)));
        Assert.AreEqual(0, c.UseOrder![0]);
    }
}
