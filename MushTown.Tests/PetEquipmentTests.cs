using System.Text.Json;
using System.Text.Json.Nodes;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class PetEquipmentTests
{
    [TestMethod]
    public void SameIdPetsKeepTheirIdentityAndSlotsAcrossSortingAndSave()
    {
        const int id = 5002197;
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", id, 4));
        int[] uids = chara.CashPieces!.Select(p => p.Uid).ToArray();
        foreach (int uid in uids.Take(3)) Assert.IsTrue(PetEquipment.Wear(chara, uid));
        Assert.IsTrue(PetEquipment.Full(chara));
        Assert.IsFalse(PetEquipment.Wear(chara, uids[3]));
        Assert.AreEqual(1, Inventory.Count(chara, "cash", id));
        CollectionAssert.AreEqual(uids.Take(3).ToArray(), chara.PetSlots!.Select(p => p!.Uid).ToArray());
        Assert.IsFalse(Shop.SellCashPiece(chara, uids[0], 100));
        Assert.IsFalse(Inventory.RemoveCashPiece(chara, uids[0]));
        Inventory.Sort(chara, "cash", new Dictionary<int, ItemData> { [id] = new() { ItemId = id } });
        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        CollectionAssert.AreEqual(uids.Take(3).ToArray(), loaded.PetSlots!.Select(p => p!.Uid).ToArray());
        Assert.AreEqual(uids[3], loaded.CashPieces!.Single().Uid);
        Assert.IsTrue(PetEquipment.TakeOff(loaded, 1));
        Assert.IsNull(PetEquipment.At(loaded, 1));
        Assert.AreEqual(uids[1], loaded.CashPieces!.Last().Uid);
        Assert.IsTrue(PetEquipment.Wear(loaded, uids[3]));
        Assert.AreEqual(uids[3], PetEquipment.At(loaded, 1)!.Uid);
        int[] equipped = loaded.PetSlots!.Select(p => p!.Uid).ToArray();
        for (int slot = 0; slot < PetEquipment.Capacity; slot++)
        {
            Assert.IsTrue(PetEquipment.TakeOff(loaded, slot));
            Assert.IsNull(PetEquipment.At(loaded, slot));
            Assert.IsNotNull(Inventory.FindCashPiece(loaded, equipped[slot]));
        }
        Assert.AreEqual(4, Inventory.Count(loaded, "cash", id));
        Assert.AreEqual(4, loaded.CashPieces!.Select(p => p.Uid).Distinct().Count());
    }

    [TestMethod]
    public void FullCashBagKeepsThePetEquippedAndOldSaveHasEmptySlots()
    {
        var chara = JsonSerializer.Deserialize<CharaSlot>("{}")!;
        Assert.IsNull(PetEquipment.At(chara, 0));
        Assert.IsTrue(Inventory.Add(chara, "cash", 5002197, 1));
        int uid = chara.CashPieces!.Single().Uid;
        Assert.IsTrue(PetEquipment.Wear(chara, uid));
        Assert.IsTrue(Inventory.Add(chara, "cash", 1802771, Inventory.Capacity));
        Assert.IsFalse(PetEquipment.TakeOff(chara, 0));
        Assert.AreEqual(uid, PetEquipment.At(chara, 0)!.Uid);
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "cash"));
        Assert.IsTrue(Inventory.RemoveCashPiece(chara, chara.CashPieces!.First().Uid));
        Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
        Assert.IsNull(PetEquipment.At(chara, 0));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, uid));
    }

    [TestMethod]
    public void PetEquipmentCannotBeWornAsAPet()
    {
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", 1802771, 1));
        Assert.IsFalse(PetEquipment.Wear(chara, chara.CashPieces!.Single().Uid));
        Assert.IsNull(chara.PetSlots);
    }

    [TestMethod]
    public void ExistingSaveWithoutPetSlotsLoadsAndCanEquip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mushtown-pet-save-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            Assert.IsTrue(Inventory.Add(chara, "cash", 5002197, 1));
            store.Save(path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["Saves"]![0]!["Slots"]![0]!.AsObject().Remove("PetSlots");
            File.WriteAllText(path, json.ToJsonString());
            chara = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.IsNull(chara.PetSlots);
            Assert.IsNull(chara.CashPieces!.Single().Gear, "an old save has no pet equipment on its pets");
            int uid = chara.CashPieces!.Single().Uid;
            Assert.IsTrue(PetEquipment.Wear(chara, uid));
            Assert.AreEqual(uid, PetEquipment.At(chara, 0)!.Uid);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void SameIdPetEquipmentStaysApartAndGoesToItsOwnCellOnTakeOff()
    {
        const int pet = 5002197, other = 5002199, only = 1802771, every = 1802653;
        var items = new Dictionary<int, ItemData>
        {
            [pet] = new() { ItemId = pet, Cash = true },
            [other] = new() { ItemId = other, Cash = true },
            [only] = new() { ItemId = only, Cash = true, CompatiblePets = [pet] },
            [every] = new() { ItemId = every, Cash = true, CompatiblePets = [pet, other] },
        };
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
        Assert.IsTrue(Inventory.Add(chara, "cash", other, 1));
        Assert.IsTrue(Inventory.Add(chara, "cash", only, 2)); // two copies of one piece: two pieces
        Assert.IsTrue(Inventory.Add(chara, "cash", every, 1));
        int petUid = chara.CashPieces!.First(p => p.ItemId == pet).Uid;
        int otherUid = chara.CashPieces!.First(p => p.ItemId == other).Uid;
        int everyUid = chara.CashPieces!.First(p => p.ItemId == every).Uid;
        int[] onlyUids = chara.CashPieces!.Where(p => p.ItemId == only).Select(p => p.Uid).ToArray();
        Assert.IsTrue(PetEquipment.Wear(chara, petUid));
        Assert.IsTrue(PetEquipment.Wear(chara, otherUid));

        Assert.IsTrue(PetEquipment.WearGear(chara, 0, onlyUids[0], items));
        Assert.IsNull(Inventory.FindCashPiece(chara, onlyUids[0]), "worn equipment leaves the CASH grid");
        Assert.AreEqual(onlyUids[0], PetEquipment.GearAt(chara, 0)!.Uid);
        Assert.IsFalse(PetEquipment.WearGear(chara, 1, onlyUids[1], items), "this piece fits the first pet only");
        Assert.IsTrue(PetEquipment.WearGear(chara, 1, everyUid, items));

        // Another piece replaces the one on show; the old one returns to the bag.
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, onlyUids[1], items));
        Assert.AreEqual(onlyUids[1], PetEquipment.GearAt(chara, 0)!.Uid);
        Assert.IsNotNull(Inventory.FindCashPiece(chara, onlyUids[0]));
        Assert.IsNull(Inventory.FindCashPiece(chara, onlyUids[1]), "the replaced piece is the one worn now");
        Assert.AreEqual(1, chara.CashPieces!.Count(p => p.ItemId == only));

        // Taken off the pet slot: the pair gets a cell each, and summoning the pet again leaves the equipment in the bag.
        Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
        Assert.IsNull(Inventory.FindCashPiece(chara, petUid)!.Gear, "a bagged pet carries no equipment");
        Assert.IsNotNull(Inventory.FindCashPiece(chara, onlyUids[1]), "the equipment has a cell of its own");
        Assert.IsTrue(PetEquipment.Wear(chara, petUid));
        Assert.IsNull(PetEquipment.GearAt(chara, 0), "the equipment stays in the bag");

        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        Assert.IsNull(loaded.PetSlots![0]!.Gear);
        Assert.AreEqual(everyUid, loaded.PetSlots[1]!.Gear!.Uid);
        Assert.AreEqual(2, loaded.CashPieces!.Count(p => p.ItemId == only), "one copy is worn, the other sits in the bag");
    }

    [TestMethod]
    public void SoldPetLeavesItsEquipmentBehindAndAFullBagRefuses()
    {
        const int pet = 5002197, gear = 1802771, filler = 1802653;
        var items = new Dictionary<int, ItemData>
        {
            [pet] = new() { ItemId = pet, Cash = true },
            [gear] = new() { ItemId = gear, Cash = true, CompatiblePets = [pet] },
            [filler] = new() { ItemId = filler, Cash = true, CompatiblePets = [pet] },
        };
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
        int petUid = chara.CashPieces!.Single().Uid;
        Assert.IsTrue(PetEquipment.Wear(chara, petUid));
        Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
        int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
        Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, gearUid), "a take-off gives the pair a cell each");
        // An old save still carries the equipment on a pet in the bag: the drop and the sale take it off first.
        Assert.IsTrue(Inventory.RemoveCashPiece(chara, gearUid));
        var bagPet = Inventory.FindCashPiece(chara, petUid)!;
        bagPet.Gear = new CashPiece { Uid = gearUid, ItemId = gear, Cell = -1 };

        Assert.IsTrue(Inventory.Add(chara, "cash", filler, Inventory.Capacity - Inventory.Used(chara, "cash")));
        Assert.IsFalse(PetEquipment.TakeOffGear(chara, bagPet), "no room: the equipment stays on the pet");
        Assert.IsFalse(Shop.SellCashPiece(chara, petUid, 100), "no room: the pet stays in the bag");
        Assert.AreEqual(gearUid, Inventory.FindCashPiece(chara, petUid)!.Gear!.Uid);

        Assert.IsTrue(Inventory.RemoveCashPiece(chara, chara.CashPieces!.First(p => p.ItemId == filler).Uid));
        Assert.IsTrue(Shop.SellCashPiece(chara, petUid, 100));
        Assert.IsNull(Inventory.FindCashPiece(chara, petUid));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, gearUid), "the equipment stayed with the character");
        Assert.AreEqual(Shop.SellPrice(100), chara.Mesos);
    }

    [TestMethod]
    public void WearAtFillsTheChosenBoxAndATakenBoxRefuses()
    {
        const int pet = 5002197;
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 2));
        int[] uids = chara.CashPieces!.Select(p => p.Uid).ToArray();
        Assert.IsTrue(PetEquipment.WearAt(chara, uids[0], 2));
        Assert.AreEqual(uids[0], PetEquipment.At(chara, 2)!.Uid);
        Assert.IsNull(PetEquipment.At(chara, 0), "the other boxes stay empty");
        Assert.IsFalse(PetEquipment.WearAt(chara, uids[1], 2), "a taken box refuses");
        Assert.IsNotNull(Inventory.FindCashPiece(chara, uids[1]), "the refused pet stays in the bag");
        Assert.IsTrue(PetEquipment.WearAt(chara, uids[1], 0));
        Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid);
        Assert.AreEqual(0, Inventory.Used(chara, "cash"), "both pets left the grid");
        Assert.IsFalse(PetEquipment.WearAt(chara, uids[0], 1), "a pet in a box is not in the bag");
    }

    [TestMethod]
    public void TakeOffToPutsThePetInThatCellAndItsEquipmentInAnother()
    {
        const int pet = 5002197, gear = 1802771;
        var items = new Dictionary<int, ItemData>
        {
            [pet] = new() { ItemId = pet, Cash = true },
            [gear] = new() { ItemId = gear, Cash = true, CompatiblePets = [pet] },
        };
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
        int petUid = chara.CashPieces!.Single().Uid;
        Assert.IsTrue(PetEquipment.Wear(chara, petUid));
        Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
        int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
        Assert.IsTrue(PetEquipment.TakeOffTo(chara, 0, 5));
        Assert.AreEqual(petUid, Inventory.CashPieceAt(chara, 5)!.Uid, "the pet takes the cell it was dropped on");
        Assert.AreNotEqual(5, Inventory.FindCashPiece(chara, gearUid)!.Cell, "the equipment takes a cell of its own");
        Assert.IsNull(PetEquipment.At(chara, 0));
        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        Assert.AreEqual(petUid, Inventory.CashPieceAt(loaded, 5)!.Uid, "the cell and the Uid survive a save");

        // A taken cell and a bag with no room for the pair both refuse: the pet stays on the page.
        Assert.IsTrue(PetEquipment.Wear(chara, petUid));
        Assert.IsFalse(PetEquipment.TakeOffTo(chara, 0, Inventory.FindCashPiece(chara, gearUid)!.Cell), "that cell holds the equipment");
        Assert.AreEqual(petUid, PetEquipment.At(chara, 0)!.Uid);
        Assert.IsTrue(Inventory.Add(chara, "cash", 1802653, Inventory.FreeCells(chara)));
        Assert.IsFalse(PetEquipment.TakeOffTo(chara, 0, 0), "no room for the equipment");
        Assert.AreEqual(petUid, PetEquipment.At(chara, 0)!.Uid);
    }

    [TestMethod]
    public void TakeOffToTheSmallestFreeCellPutsThePetThereAndItsEquipmentAfterIt()
    {
        const int pet = 5002197, gear = 1802771;
        var items = new Dictionary<int, ItemData>
        {
            [pet] = new() { ItemId = pet, Cash = true },
            [gear] = new() { ItemId = gear, Cash = true, CompatiblePets = [pet] },
        };
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
        int petUid = chara.CashPieces!.Single().Uid;
        Assert.IsTrue(PetEquipment.WearAt(chara, petUid, 0));
        Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
        int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
        Assert.AreEqual(0, Inventory.Used(chara, "cash"), "the bag is empty before the take-off");

        // The smallest free cell is 0. The equipment must not take it first, or the pet has nowhere to land and is lost.
        Assert.IsTrue(PetEquipment.TakeOffTo(chara, 0, 0));
        Assert.AreEqual(petUid, Inventory.CashPieceAt(chara, 0)!.Uid, "the pet takes the cell that was clicked");
        Assert.AreEqual(gearUid, Inventory.CashPieceAt(chara, 1)!.Uid, "the equipment takes the next free cell");
        Assert.AreEqual(2, Inventory.Used(chara, "cash"), "the pair takes two cells");
        Assert.IsNull(PetEquipment.At(chara, 0));
    }

    [TestMethod]
    public void TakeOffGearToPutsThePieceInThatCell()
    {
        const int pet = 5002197, gear = 1802771, filler = 1802653;
        var items = new Dictionary<int, ItemData>
        {
            [pet] = new() { ItemId = pet, Cash = true },
            [gear] = new() { ItemId = gear, Cash = true, CompatiblePets = [pet] },
        };
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
        Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Single().Uid));
        Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
        int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));

        Assert.IsTrue(PetEquipment.TakeOffGearTo(chara, 0, 7));
        Assert.AreEqual(gearUid, Inventory.CashPieceAt(chara, 7)!.Uid, "the equipment takes the clicked cell");
        Assert.IsNull(PetEquipment.GearAt(chara, 0), "the pet no longer wears it");
        Assert.AreEqual(7, Inventory.FindCashPiece(chara, gearUid)!.Cell);
        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        Assert.AreEqual(gearUid, Inventory.CashPieceAt(loaded, 7)!.Uid, "the cell and the Uid survive a save");
        Assert.IsNull(PetEquipment.GearAt(loaded, 0));

        // Put it back on and occupy cell 7: the take-off refuses and the pet keeps its equipment.
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
        Assert.IsTrue(Inventory.Add(chara, "cash", filler, 8));
        Assert.AreNotEqual(0, Inventory.SlotId(chara, "cash", 7));
        Assert.IsFalse(PetEquipment.TakeOffGearTo(chara, 0, 7));
        Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid);
        Assert.IsNull(Inventory.FindCashPiece(chara, gearUid), "a refused take-off leaves the equipment on the pet");
    }

    [TestMethod]
    public void WearGearFirstPicksTheFirstPetThatFits()
    {
        const int pet = 5002197, other = 5002199, fitsOther = 1802771, every = 1802653, fitsNone = 1802969;
        var items = new Dictionary<int, ItemData>
        {
            [pet] = new() { ItemId = pet, Cash = true },
            [other] = new() { ItemId = other, Cash = true },
            [fitsOther] = new() { ItemId = fitsOther, Cash = true, CompatiblePets = [other] },
            [every] = new() { ItemId = every, Cash = true, CompatiblePets = [pet, other] },
            [fitsNone] = new() { ItemId = fitsNone, Cash = true, CompatiblePets = [5002561] },
        };
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "cash", fitsNone, 1));
        Assert.IsFalse(PetEquipment.WearGearFirst(chara, chara.CashPieces!.Single().Uid, items), "no pet on the page at all");
        Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
        Assert.IsTrue(Inventory.Add(chara, "cash", other, 1));
        Assert.IsTrue(PetEquipment.WearAt(chara, chara.CashPieces!.First(p => p.ItemId == pet).Uid, 0));
        Assert.IsTrue(PetEquipment.WearAt(chara, chara.CashPieces!.First(p => p.ItemId == other).Uid, 1));
        Assert.IsTrue(Inventory.Add(chara, "cash", fitsOther, 1));
        Assert.IsTrue(Inventory.Add(chara, "cash", every, 1));

        // Only the second pet fits it: the page order skips the first.
        Assert.IsTrue(PetEquipment.WearGearFirst(chara, chara.CashPieces!.First(p => p.ItemId == fitsOther).Uid, items));
        Assert.IsNull(PetEquipment.GearAt(chara, 0));
        Assert.AreEqual(fitsOther, PetEquipment.GearAt(chara, 1)!.ItemId);

        // Both fit it: the first pet of the page takes it.
        Assert.IsTrue(PetEquipment.WearGearFirst(chara, chara.CashPieces!.First(p => p.ItemId == every).Uid, items));
        Assert.AreEqual(every, PetEquipment.GearAt(chara, 0)!.ItemId);

        // No pet of the page fits it: nothing moves and the piece stays in the bag.
        int noneUid = chara.CashPieces!.First(p => p.ItemId == fitsNone).Uid;
        Assert.IsFalse(PetEquipment.WearGearFirst(chara, noneUid, items));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, noneUid));
    }

    // T-20261213205906: the cash shop previews a piece on the pet in preview, by the export's compatibility list.
    [TestMethod]
    public void PreviewOn_NeedsAPet_AndAPetTheGearFits()
    {
        var generic = new ItemData { ItemId = 1802653, CompatiblePets = [5002197, 5002198, 5002561] };
        var specific = new ItemData { ItemId = 1802969, CompatiblePets = [5002561] };

        Assert.AreEqual(GearPreview.NoPet, PetEquipment.PreviewOn(generic, 0));
        Assert.AreEqual(GearPreview.NoPet, PetEquipment.PreviewOn(specific, 0));
        Assert.AreEqual(GearPreview.Ok, PetEquipment.PreviewOn(generic, 5002197));
        Assert.AreEqual(GearPreview.Ok, PetEquipment.PreviewOn(generic, 5002561));
        Assert.AreEqual(GearPreview.Ok, PetEquipment.PreviewOn(specific, 5002561));
        Assert.AreEqual(GearPreview.WrongPet, PetEquipment.PreviewOn(specific, 5002197));
        Assert.AreEqual(GearPreview.WrongPet, PetEquipment.PreviewOn(new ItemData { ItemId = 1802772 }, 5002197)); // no list: fits nothing
    }
}
