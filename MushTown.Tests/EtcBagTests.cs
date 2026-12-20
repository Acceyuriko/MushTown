using System.Text.Json.Nodes;
using MushTown.Shared;

namespace MushTown.Tests;

// The fifth bag: same storage shape and rules as USE, with its own save
// fields and drop tab.
[TestClass]
public sealed class EtcBagTests
{
    private const int A = 3000000, B = 3000001;

    [TestMethod]
    public void Ensure_InitializesEmptyEtcBagAndOrder()
    {
        var chara = new CharaSlot();
        Inventory.Ensure(chara);

        Assert.IsNotNull(chara.EtcBag);
        Assert.AreEqual(0, chara.EtcBag.Count);
        Assert.AreEqual(Inventory.Capacity, chara.EtcOrder!.Count);
        Assert.IsTrue(chara.EtcOrder.All(id => id == 0));
    }

    [TestMethod]
    public void Etc_AddMoveSortRemoveAndCount()
    {
        var chara = new CharaSlot();
        Assert.IsTrue(Inventory.Add(chara, "etc", B, 2));
        Assert.IsTrue(Inventory.Add(chara, "etc", A, 1));
        Assert.AreEqual(2, Inventory.Count(chara, "etc", B));
        Assert.AreEqual(B, Inventory.SlotId(chara, "etc", 0));
        Assert.AreEqual(A, Inventory.SlotId(chara, "etc", 1));

        Assert.IsTrue(Inventory.Move(chara, "etc", 0, 5));
        Assert.AreEqual(0, Inventory.SlotId(chara, "etc", 0));
        Assert.AreEqual(B, Inventory.SlotId(chara, "etc", 5));

        Inventory.Sort(chara, "etc", new Dictionary<int, ItemData>());
        Assert.AreEqual(A, Inventory.SlotId(chara, "etc", 0));
        Assert.AreEqual(B, Inventory.SlotId(chara, "etc", 1));
        Assert.AreEqual(2, Inventory.Used(chara, "etc"));

        Assert.IsTrue(Inventory.Remove(chara, "etc", B, 2));
        Assert.AreEqual(0, Inventory.Count(chara, "etc", B));
        Assert.AreEqual(0, Inventory.SlotId(chara, "etc", 1));
        Assert.AreEqual(1, Inventory.Used(chara, "etc"));
    }

    [TestMethod]
    public void FullEtcBag_RefusesNewItemButMergesExistingStack()
    {
        var chara = new CharaSlot();
        for (int id = 1; id <= Inventory.Capacity; id++) Assert.IsTrue(Inventory.Add(chara, "etc", id, 1));

        Assert.IsFalse(Inventory.CanAdd(chara, "etc", 999999, 1));
        Assert.IsFalse(Inventory.Add(chara, "etc", 999999, 1));
        Assert.IsTrue(Inventory.CanAdd(chara, "etc", 1, 1), "an existing stack needs no new cell");
        Assert.IsTrue(Inventory.Add(chara, "etc", 1, 1));
        Assert.AreEqual(2, Inventory.Count(chara, "etc", 1));
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "etc"));
    }

    [TestMethod]
    public void SaveLoad_RoundtripsEtcBag()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-etc-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 1));
            store.Save(path);

            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(1, loaded.EtcBag![ItemData.EyeOfFire]);
            Assert.AreEqual(ItemData.EyeOfFire, loaded.EtcOrder![0]);
            Assert.AreEqual(Inventory.Capacity, loaded.EtcOrder.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_SaveWithoutEtcFields_GetsEmptyEtcBag()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-old-etc-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", 210);
            store.Save(path);
            var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var slot = node["Saves"]![0]!["Slots"]![0]!.AsObject();
            Assert.IsNotNull(slot["EtcOrder"]);
            slot.Remove("EtcBag");
            slot.Remove("EtcOrder");
            File.WriteAllText(path, node.ToJsonString());

            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(0, loaded.EtcBag!.Count);
            Assert.AreEqual(Inventory.Capacity, loaded.EtcOrder!.Count);
            Assert.IsTrue(loaded.EtcOrder.All(id => id == 0));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
