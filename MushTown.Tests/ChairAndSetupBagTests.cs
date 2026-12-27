using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class ChairAndSetupBagTests
{
    private static string? FindAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(candidate)) return candidate;
            if (d.Parent == null) return null;
        }
    }

    [TestMethod]
    public void OldSaveWithoutSetupBag_DeserializesAndInitializesCleanly()
    {
        const string oldJson = """{"Name":"hero","Job":212,"Level":200}""";
        var chara = JsonSerializer.Deserialize<CharaSlot>(oldJson)!;
        Assert.IsNull(chara.SetupBag);
        Assert.IsNull(chara.SetupOrder);

        Inventory.Ensure(chara);
        Assert.IsNotNull(chara.SetupBag);
        Assert.IsNotNull(chara.SetupOrder);
        Assert.AreEqual(Inventory.Capacity, chara.SetupOrder.Count);
        Assert.AreEqual(0, Inventory.Used(chara, "setup"));

        // SaveStore.Load also preserves SetupBag/SetupOrder across restart.
        string dir = Path.Combine(Path.GetTempPath(), "MushTown.SetupBagTest." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "saves.json");
            var store = new SaveStore();
            Inventory.Add(chara, "setup", 3010515, 1);
            Inventory.Add(chara, "setup", 3010000, 1);
            store.Saves[0] = new SaveData();
            store.Saves[0]!.Slots[0] = chara;
            store.Save(path);

            var reloaded = SaveStore.Load(path);
            var loadedChara = reloaded.Saves[0]!.Slots[0]!;
            Assert.AreEqual(2, Inventory.Used(loadedChara, "setup"));
            Assert.AreEqual(3010515, Inventory.SlotId(loadedChara, "setup", 0));
            Assert.AreEqual(3010000, Inventory.SlotId(loadedChara, "setup", 1));
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void SetupBag_AddMoveSortDropAndPickup_WorkCorrectly()
    {
        var chara = new CharaSlot();
        Inventory.Ensure(chara);

        Assert.IsTrue(Inventory.Add(chara, "setup", 3010515, 1));
        Assert.IsTrue(Inventory.Add(chara, "setup", 3010000, 1));
        Assert.AreEqual(2, Inventory.Used(chara, "setup"));
        Assert.AreEqual(1, Inventory.Count(chara, "setup", 3010515));

        // Drag reorder to empty cell 5 and swap back.
        Assert.IsTrue(Inventory.Move(chara, "setup", 0, 5));
        Assert.AreEqual(0, Inventory.SlotId(chara, "setup", 0));
        Assert.AreEqual(3010515, Inventory.SlotId(chara, "setup", 5));

        // Sort puts smallest chair ID first.
        Inventory.Sort(chara, "setup", new Dictionary<int, ItemData>());
        Assert.AreEqual(3010000, Inventory.SlotId(chara, "setup", 0));
        Assert.AreEqual(3010515, Inventory.SlotId(chara, "setup", 1));

        // Drop removes; pickup via DropBagRule + TakeIn restores into Set-up tab.
        Assert.IsTrue(Inventory.Remove(chara, "setup", 3010515, 1));
        Assert.AreEqual(0, Inventory.Count(chara, "setup", 3010515));
        string tab = DropBagRule.FromSource("", new ItemData { ItemId = 3010515, Chair = true });
        Assert.AreEqual("setup", tab);
        Assert.IsTrue(Inventory.TakeIn(chara, tab, 3010515, 1, null));
        Assert.AreEqual(1, Inventory.Count(chara, "setup", 3010515));
    }

    [TestMethod]
    public void ExportedSitActionAndChairs_ExistWithCompleteMetadataAndZeroMissingPngs()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !Directory.Exists(Path.Combine(assets, "chair")))
            Assert.Inconclusive("exported assets/chair missing; run: dotnet run --project MushTown.Exporter -- chairs");

        // All 43 skins have sit action JSONs.
        for (int skin = 0; skin < CharaSlot.SkinCount; skin++)
        {
            string file = skin == 0 ? "sit.json" : $"sit_s{skin}.json";
            string sitPath = Path.Combine(assets, "chara", "body", file);
            Assert.IsTrue(File.Exists(sitPath), $"missing {sitPath}");
        }

        // First-batch whitelist chairs exist with zero missing frame PNGs.
        int[] expected = { 3010000, 3010512, 3010513, 3010514, 3010515 };
        foreach (int id in expected)
        {
            var item = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(Path.Combine(assets, "item", $"{id}.json")))!;
            Assert.IsTrue(item.Chair, $"item {id} missing Chair=true");
            Assert.IsTrue(File.Exists(Path.Combine(assets, item.Image)), $"item {id} missing icon {item.Image}");

            var chair = JsonSerializer.Deserialize<ChairData>(File.ReadAllText(Path.Combine(assets, "chair", $"{id}.json")))!;
            Assert.IsTrue(chair.Layers.Count > 0, $"chair {id} has no layers");
            Assert.AreEqual(50, chair.RecoveryHp, $"chair {id} recoveryHP");
            foreach (var layer in chair.Layers)
            {
                Assert.IsTrue(layer.Frames.Count > 0, $"chair {id} layer {layer.Name} empty");
                foreach (var frame in layer.Frames)
                {
                    Assert.IsTrue(frame.Delay > 0, $"chair {id} {layer.Name} bad delay");
                    Assert.IsTrue(File.Exists(Path.Combine(assets, frame.Image)), $"chair {id} missing frame {frame.Image}");
                }
            }
        }

        // Vellum Rock Chair (3010515) must keep both back (z=-1) and front (z=3) layers and bodyRelMove (0,-6).
        var vellum = JsonSerializer.Deserialize<ChairData>(File.ReadAllText(Path.Combine(assets, "chair", "3010515.json")))!;
        Assert.AreEqual(0, vellum.BodyRelMoveX);
        Assert.AreEqual(-6, vellum.BodyRelMoveY);
        Assert.AreEqual(2, vellum.Layers.Count);
        Assert.AreEqual("effect", vellum.Layers[0].Name);
        Assert.AreEqual(-1, vellum.Layers[0].Z);
        Assert.AreEqual("effect2", vellum.Layers[1].Name);
        Assert.AreEqual(3, vellum.Layers[1].Z);
    }
}
