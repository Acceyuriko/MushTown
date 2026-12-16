using MushTown.Shared;

namespace MushTown.Tests;

// Positional carry: one click picks a whole cell into the hand; a second
// click places/swaps it. Double-clicking the source drinks or wears it.
[TestClass]
public sealed class CarryTests
{
    private const int Red = ItemData.RedPotion; // +50 HP
    private const int Blue = ItemData.BluePotion; // +100 MP
    private const int Sword = 1302000; // Wp test gear
    private const int Axe = 1312001; // Wp test gear (same slot: swaps)

    private static Dictionary<int, ItemData> Defs() => new()
    {
        [Red] = new ItemData { ItemId = Red, Hp = 50 },
        [Blue] = new ItemData { ItemId = Blue, Mp = 100 },
        [Sword] = new ItemData { ItemId = Sword, Slot = "Wp" },
        [Axe] = new ItemData { ItemId = Axe, Slot = "Wp" },
    };

    private static CharaSlot Chara()
    {
        var chara = new CharaSlot
        {
            Level = 10,
            Hp = 10,
            Mp = 5,
            Use = new Dictionary<int, int> { [Red] = 3 },
            Gear = new List<EquipPiece>(),
        };
        Inventory.Ensure(chara);
        Inventory.Add(chara, "equip", Sword, 1);
        return chara;
    }

    [TestMethod]
    public void Potion_PickAndPlace_RoundTrips()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        Assert.AreEqual(HandAct.Moved, hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0));
        Assert.AreEqual(("use", Red), (hand.Kind, hand.Id));
        Assert.AreEqual(3, c.Use![Red]); // moving a cell keeps the count

        Assert.AreEqual(HandAct.Moved, hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 2000, 2));
        Assert.IsTrue(hand.Empty);
        Assert.AreEqual(0, c.UseOrder![0]);
        Assert.AreEqual(Red, c.UseOrder[2]);
        Assert.AreEqual(3, c.Use[Red]);
    }

    [TestMethod]
    public void Potion_DoubleClick_DrinksOne()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0);
        Assert.AreEqual(HandAct.Drank, hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1200, 0));
        Assert.IsTrue(hand.Empty);
        Assert.AreEqual(2, c.Use![Red]);
        Assert.AreEqual(60, c.Hp);
    }

    [TestMethod]
    public void Potion_SlowSecondClick_DropsBack()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0);
        Assert.AreEqual(HandAct.Moved, hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000 + CarryHand.DoubleMs + 1, 0));
        Assert.IsTrue(hand.Empty);
        Assert.AreEqual(3, c.Use![Red]);
        Assert.AreEqual(10, c.Hp); // nothing drank
    }

    [TestMethod]
    public void Potion_FullHp_NoDoubleDrink()
    {
        var defs = Defs();
        var c = Chara();
        c.Hp = Progression.MaxHp(c.Level);
        var hand = new CarryHand();
        hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0);
        Assert.AreEqual(HandAct.Drank, hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1200, 0));
        Assert.AreEqual(3, c.Use![Red]); // the guard refused: none lost
    }

    [TestMethod]
    public void Potion_OnEquipCell_Rejected()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0);
        Assert.AreEqual(HandAct.None, hand.Click(c, "equip", Sword, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1100, 0));
        Assert.AreEqual(("use", Red), (hand.Kind, hand.Id)); // still held
    }

    [TestMethod]
    public void Equip_BagToWorn_Wears()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        Assert.AreEqual(HandAct.Moved, hand.Click(c, "equip", Sword, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0));
        Assert.AreEqual(1, Inventory.Count(c, "equip", Sword));
        Assert.AreEqual(HandAct.Wore, hand.Click(c, "equip", Sword, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1200, 0));
        Assert.IsTrue(hand.Empty);
        Assert.AreEqual(1, c.WornIds().Count(w => w == Sword));
        Assert.AreEqual(0, Inventory.Count(c, "equip", Sword));
        Assert.AreEqual(0, Inventory.SlotId(c, "equip", 0));
    }

    [TestMethod]
    public void Equip_DifferentId_SwapsCells()
    {
        var defs = Defs();
        var c = Chara();
        Inventory.Add(c, "equip", Axe, 1);
        var hand = new CarryHand();

        Assert.AreEqual(HandAct.Moved, hand.Click(c, "equip", Sword, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0));
        Assert.AreEqual(HandAct.Moved, hand.Click(c, "equip", Axe, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1100, 1));
        Assert.IsTrue(hand.Empty);
        Assert.AreEqual(Axe, Inventory.SlotId(c, "equip", 0));
        Assert.AreEqual(Sword, Inventory.SlotId(c, "equip", 1));
    }

    [TestMethod]
    public void StaleCell_RemovedElsewhere_DropsThePreviewAndPicksFresh()
    {
        var defs = Defs();
        var c = Chara();
        Assert.IsTrue(Inventory.Add(c, "use", Blue, 1));
        var hand = new CarryHand();
        Assert.AreEqual(HandAct.Moved, hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0));
        Assert.IsTrue(Inventory.Remove(c, "use", Red, 3)); // sold or drunk elsewhere

        Assert.AreEqual(HandAct.Moved, hand.Click(c, "use", Blue, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1100, 1));
        Assert.AreEqual(("use", Blue), (hand.Kind, hand.Id));
    }

    [TestMethod]
    public void StaleCell_EmptyClick_ReturnsTheHand()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0);
        Inventory.Remove(c, "use", Red, 3);

        Assert.AreEqual(HandAct.None, hand.Click(c, "use", 0, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1100, 0));
        Assert.IsTrue(hand.Empty);
    }

    [TestMethod]
    public void Esc_ReturnsTheCell()
    {
        var defs = Defs();
        var c = Chara();
        var hand = new CarryHand();
        hand.Click(c, "use", Red, defs, Progression.MaxHp(c.Level), Progression.MaxMp(c.Level), 1000, 0);
        hand.Return();
        Assert.IsTrue(hand.Empty);
        Assert.AreEqual(Red, c.UseOrder![0]);
        Assert.AreEqual(3, c.Use![Red]);
    }

    // T-20261213205909: the worn set rides the same hand (HandOrigin.Worn): a worn piece, a worn cash item and a damage skin are three kinds of it.
    [TestMethod]
    public void Worn_ThreeKindsRideTheSameHand_AndReturnEmptiesIt()
    {
        var hand = new CarryHand();
        Assert.IsFalse(hand.IsWorn);

        hand.CarryWorn("worn", Sword, 7);
        Assert.IsTrue(hand.IsWorn);
        Assert.AreEqual(HandOrigin.Worn, hand.Origin);
        Assert.AreEqual((Sword, 7), (hand.Id, hand.WornUid), "a worn piece carries its Uid");
        Assert.IsFalse(hand.Empty);
        hand.Return();
        Assert.IsTrue(hand.Empty);
        Assert.IsFalse(hand.IsWorn);
        Assert.AreEqual(HandOrigin.Bag, hand.Origin);

        hand.CarryWorn("worndec", 1042000);
        Assert.IsTrue(hand.IsWorn);
        Assert.AreEqual(0, hand.WornUid, "a worn cash item is no piece");
        hand.Return();

        hand.CarryWorn("skin", 2431965);
        Assert.IsTrue(hand.IsWorn);
        Assert.AreEqual(0, hand.WornUid, "a damage skin is no worn piece");
        Assert.AreEqual("skin", hand.Kind);
    }

    [TestMethod]
    public void Worn_StillThereFollowsThePieceAndTheCashItem_ASkinHasNothingToLose()
    {
        var c = Chara();
        c.Gear!.Add(new EquipPiece { Uid = 50, ItemId = Axe });
        c.CashWorn = new List<int> { 1042000 };
        var hand = new CarryHand();

        hand.CarryWorn("worn", Axe, 50);
        Assert.IsTrue(hand.StillThere(c));
        c.Gear.Clear(); // the piece is gone (destroyed, taken off elsewhere)
        Assert.IsFalse(hand.StillThere(c));

        hand.CarryWorn("worndec", 1042000);
        Assert.IsTrue(hand.StillThere(c));
        c.CashWorn.Clear();
        Assert.IsFalse(hand.StillThere(c));

        hand.CarryWorn("skin", 2431965);
        Assert.IsTrue(hand.StillThere(c));
    }

    [TestMethod]
    public void Worn_ABagCellClickDoesNotMoveOrDropIt_TheClientDecidesTheDrop()
    {
        var defs = Defs();
        var c = Chara();
        c.Gear!.Add(new EquipPiece { Uid = 50, ItemId = Axe });
        var hand = new CarryHand();
        hand.CarryWorn("worn", Axe, 50);
        Assert.AreEqual(HandAct.None, hand.Click(c, "equip", Sword, defs, 100, 100, 0, 0), "a worn piece never takes the bag's cell paths");
        Assert.AreEqual(1, Inventory.Used(c, "equip"), "the bag did not change");
        Assert.AreEqual(1, c.Gear.Count);
    }
}
