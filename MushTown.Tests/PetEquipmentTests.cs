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
    public void SameIdPetEquipmentStaysApartAndFollowsItsPet()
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

        // Taken off the pet slot and worn again: the equipment rides on its own pet.
        Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
        var carried = Inventory.FindCashPiece(chara, petUid)!;
        Assert.AreEqual(onlyUids[1], carried.Gear!.Uid);
        Assert.IsTrue(PetEquipment.Wear(chara, petUid));
        Assert.AreEqual(onlyUids[1], PetEquipment.GearAt(chara, 0)!.Uid, "a take-off and a summon keep the pair together");

        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        Assert.AreEqual(onlyUids[1], loaded.PetSlots![0]!.Gear!.Uid);
        Assert.AreEqual(everyUid, loaded.PetSlots[1]!.Gear!.Uid);
        Assert.AreEqual(1, loaded.CashPieces!.Count(p => p.ItemId == only));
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
        var bagPet = Inventory.FindCashPiece(chara, petUid)!;
        Assert.AreEqual(gearUid, bagPet.Gear!.Uid);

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
}
