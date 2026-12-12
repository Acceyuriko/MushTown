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
            int uid = chara.CashPieces!.Single().Uid;
            Assert.IsTrue(PetEquipment.Wear(chara, uid));
            Assert.AreEqual(uid, PetEquipment.At(chara, 0)!.Uid);
        }
        finally { File.Delete(path); }
    }
}
