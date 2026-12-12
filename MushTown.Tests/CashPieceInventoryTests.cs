using System.Text.Json.Nodes;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CashPieceInventoryTests
{
    private const int Pet = 5002197, PetGear = 1802771, Coupon = 5400000;

    private static CharaSlot Chara()
    {
        var chara = new CharaSlot();
        Inventory.Ensure(chara);
        return chara;
    }

    [TestMethod]
    public void MixedCash_AddRemoveAndReuseEmptyCell_KeepEachIdentity()
    {
        var chara = Chara();
        Assert.AreEqual("cash", Shop.BagFor(new ItemData { ItemId = Pet, Cash = true }));
        Assert.AreEqual("cash", Shop.BagFor(new ItemData { ItemId = PetGear, Cash = true, Slot = "Pe" }));
        Assert.IsTrue(Inventory.Add(chara, "cash", Coupon, 2));
        Assert.IsTrue(Inventory.Add(chara, "cash", Pet, 3));
        Assert.IsTrue(Inventory.Add(chara, "cash", PetGear, 3));
        Assert.IsTrue(Inventory.Add(chara, "cash", Coupon, 5));
        Assert.AreEqual(7, Inventory.Used(chara, "cash"));
        Assert.AreEqual(7, Inventory.Count(chara, "cash", Coupon));
        Assert.AreEqual(3, Inventory.Count(chara, "cash", Pet));
        Assert.AreEqual(3, Inventory.Count(chara, "cash", PetGear));
        var pieces = chara.CashPieces!.ToArray();
        Assert.AreEqual(6, pieces.Select(p => p.Uid).Distinct().Count());
        CollectionAssert.AreEqual(new[] { Coupon, Pet, Pet, Pet, PetGear, PetGear, PetGear },
            Enumerable.Range(0, 7).Select(i => Inventory.SlotId(chara, "cash", i)).ToArray());

        var removed = Inventory.CashPieceAt(chara, 2)!;
        Assert.IsTrue(Inventory.RemoveCashPiece(chara, removed.Uid));
        Assert.AreEqual(0, Inventory.SlotId(chara, "cash", 2));
        Assert.AreEqual(2, Inventory.Count(chara, "cash", Pet));
        Assert.IsFalse(Inventory.RemoveCashPiece(chara, removed.Uid));
        Assert.IsTrue(Inventory.Add(chara, "cash", PetGear, 1));
        var replacement = Inventory.CashPieceAt(chara, 2)!;
        Assert.AreEqual(PetGear, replacement.ItemId);
        Assert.IsTrue(replacement.Uid > pieces.Max(p => p.Uid));
        Assert.IsTrue(Inventory.Remove(chara, "cash", Pet, 2));
        Assert.AreEqual(0, Inventory.Count(chara, "cash", Pet));
        Assert.AreEqual(4, Inventory.Count(chara, "cash", PetGear));
        Assert.IsTrue(Inventory.Remove(chara, "cash", Coupon, 6));
        Assert.AreEqual(1, Inventory.Count(chara, "cash", Coupon));
        Assert.AreEqual(Coupon, Inventory.SlotId(chara, "cash", 0));
    }

    [TestMethod]
    public void FullGrid_RejectsPiecesAtomically_ButExistingStackCanGrow()
    {
        var chara = Chara();
        Assert.IsTrue(Inventory.Add(chara, "cash", Coupon, 2));
        Assert.IsTrue(Inventory.Add(chara, "cash", Pet, 126));
        Assert.IsFalse(Inventory.CanAdd(chara, "cash", PetGear, 2));
        Assert.IsFalse(Inventory.Add(chara, "cash", PetGear, 2));
        Assert.AreEqual(127, Inventory.Used(chara, "cash"));
        Assert.IsTrue(Inventory.CanAddAll(chara, "cash", new[] { (PetGear, 1), (Coupon, 100) }));
        Assert.IsFalse(Inventory.CanAddAll(chara, "cash", new[] { (PetGear, 1), (PetGear, 1) }));
        Assert.IsTrue(Inventory.Add(chara, "cash", PetGear, 1));
        Assert.AreEqual(128, Inventory.Used(chara, "cash"));
        Assert.IsFalse(Inventory.Add(chara, "cash", Pet, 1));
        Assert.IsTrue(Inventory.Add(chara, "cash", Coupon, 3));
        Assert.AreEqual(5, Inventory.Count(chara, "cash", Coupon));
        Assert.IsFalse(Inventory.Remove(chara, "cash", PetGear, 2));
        Assert.AreEqual(1, Inventory.Count(chara, "cash", PetGear));
    }

    [TestMethod]
    public void OldSaveAndReload_PreserveStacksLocationsAndPieceIds()
    {
        string path = Path.Combine(Path.GetTempPath(), $"cash-pieces-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            Assert.IsTrue(Inventory.Add(chara, "cash", Coupon, 4));
            store.Save(path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            var slot = json["Saves"]![0]!["Slots"]![0]!.AsObject();
            slot.Remove("CashPieces");
            slot.Remove("NextCashUid");
            File.WriteAllText(path, json.ToJsonString());
            store = SaveStore.Load(path);
            chara = store.Saves[0]!.Slots[0]!;
            Inventory.Ensure(chara);
            Assert.AreEqual(4, Inventory.Count(chara, "cash", Coupon));
            Assert.AreEqual(Coupon, Inventory.SlotId(chara, "cash", 0));
            Assert.IsTrue(Inventory.Add(chara, "cash", Pet, 3));
            Assert.IsTrue(Inventory.Add(chara, "cash", PetGear, 3));
            int removedUid = Inventory.CashPieceAt(chara, 2)!.Uid;
            Assert.IsTrue(Inventory.RemoveCashPiece(chara, removedUid));
            var expected = chara.CashPieces!.Select(p => (p.Uid, p.ItemId, p.Cell)).ToArray();
            store.Save(path);
            store = SaveStore.Load(path);
            chara = store.Saves[0]!.Slots[0]!;
            Inventory.Ensure(chara);
            CollectionAssert.AreEqual(expected, chara.CashPieces!.Select(p => (p.Uid, p.ItemId, p.Cell)).ToArray());
            Assert.AreEqual(0, Inventory.SlotId(chara, "cash", 2));
            Assert.AreEqual(4, Inventory.Count(chara, "cash", Coupon));
            Assert.IsTrue(Inventory.Add(chara, "cash", Pet, 1));
            Assert.AreEqual(2, chara.CashPieces!.Last().Cell);
            Assert.IsTrue(chara.CashPieces!.Last().Uid > expected.Max(p => p.Uid));
            Assert.IsTrue(Inventory.Move(chara, "cash", 2, 7));
            Inventory.Sort(chara, "cash", new Dictionary<int, ItemData>());
            var afterSort = chara.CashPieces!.Select(p => (p.Uid, p.ItemId, p.Cell)).OrderBy(p => p.Uid).ToArray();
            store.Save(path);
            chara = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            CollectionAssert.AreEqual(afterSort, chara.CashPieces!.Select(p => (p.Uid, p.ItemId, p.Cell)).OrderBy(p => p.Uid).ToArray());
            Assert.AreEqual(4, Inventory.Count(chara, "cash", Coupon));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void HandMovesTheSelectedCopy_AndSortKeepsCopiesSeparate()
    {
        var chara = Chara();
        Inventory.Add(chara, "cash", Coupon, 2);
        Inventory.Add(chara, "cash", Pet, 3);
        int first = Inventory.CashPieceAt(chara, 1)!.Uid;
        int second = Inventory.CashPieceAt(chara, 2)!.Uid;
        int third = Inventory.CashPieceAt(chara, 3)!.Uid;
        var hand = new CarryHand();
        var defs = new Dictionary<int, ItemData>();
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "cash", Pet, defs, 1, 1, 0, 2));
        Assert.AreEqual(second, hand.Uid);
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "cash", 0, defs, 1, 1, 1000, 7));
        Assert.AreEqual(second, Inventory.CashPieceAt(chara, 7)!.Uid);
        Assert.AreEqual(first, Inventory.CashPieceAt(chara, 1)!.Uid);
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "cash", Pet, defs, 1, 1, 2000, 7));
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "cash", Pet, defs, 1, 1, 3000, 1));
        Assert.AreEqual(second, Inventory.CashPieceAt(chara, 1)!.Uid);
        Assert.AreEqual(first, Inventory.CashPieceAt(chara, 7)!.Uid);
        Assert.IsTrue(Inventory.Move(chara, "cash", 0, 3)); // stack swaps with third piece
        Assert.AreEqual(third, Inventory.CashPieceAt(chara, 0)!.Uid);
        Assert.AreEqual(Coupon, Inventory.SlotId(chara, "cash", 3));
        Inventory.Sort(chara, "cash", defs);
        Assert.AreEqual(3, Inventory.Count(chara, "cash", Pet));
        CollectionAssert.AreEquivalent(new[] { first, second, third }, chara.CashPieces!.Select(p => p.Uid).ToArray());
        Assert.AreEqual(4, Inventory.Used(chara, "cash"));
        Assert.AreEqual(2, Inventory.Count(chara, "cash", Coupon));
    }

    [TestMethod]
    public void HandRejectsAReplacedCopyEvenWhenItemIdMatches()
    {
        var chara = Chara();
        Inventory.Add(chara, "cash", Pet, 2);
        var hand = new CarryHand();
        var defs = new Dictionary<int, ItemData>();
        hand.Click(chara, "cash", Pet, defs, 1, 1, 0, 0);
        int held = hand.Uid;
        Assert.IsTrue(Inventory.RemoveCashPiece(chara, held));
        Assert.IsTrue(Inventory.Move(chara, "cash", 1, 0));
        Assert.IsFalse(hand.StillThere(chara));
        Assert.AreNotEqual(held, Inventory.CashPieceAt(chara, 0)!.Uid);
    }
}
