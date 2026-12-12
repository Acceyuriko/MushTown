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
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void UnimplementedActions_DoNotCorruptIndividualCells()
    {
        var chara = Chara();
        Inventory.Add(chara, "cash", Coupon, 2);
        Inventory.Add(chara, "cash", Pet, 2);
        Inventory.Add(chara, "cash", 5300000, 1);
        var ids = chara.CashPieces!.Select(p => (p.Uid, p.Cell)).ToArray();
        Assert.IsFalse(Inventory.Move(chara, "cash", 1, 2));
        Assert.IsFalse(Inventory.Move(chara, "cash", 0, 1));
        Inventory.Sort(chara, "cash", new Dictionary<int, ItemData>());
        CollectionAssert.AreEqual(ids, chara.CashPieces!.Select(p => (p.Uid, p.Cell)).ToArray());
        Assert.AreEqual(5300000, Inventory.SlotId(chara, "cash", 0));
        Assert.AreEqual(Coupon, Inventory.SlotId(chara, "cash", 3));
        Assert.AreEqual(HandAct.None, new CarryHand().Click(chara, "cash", Pet, new Dictionary<int, ItemData>(), 1, 1, 0, 1));
        Assert.IsFalse(Inventory.TakeIn(chara, "cash", Pet, 1, null));
        Assert.IsFalse(Shop.Sell(chara, Pet, 100, "cash"));
    }
}
