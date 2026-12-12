using System.Text.Json.Nodes;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class PetThresholdSaveTests
{
    [TestMethod]
    public void OldSaveDefaultsToZeroAndNewValuesSurviveReload()
    {
        string path = Path.Combine(Path.GetTempPath(), $"pet-threshold-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", 210);
            store.Save(path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            var slot = json["Saves"]![0]!["Slots"]![0]!.AsObject();
            slot.Remove("PetHpThreshold");
            slot.Remove("PetMpThreshold");
            File.WriteAllText(path, json.ToJsonString());
            store = SaveStore.Load(path);
            var chara = store.Saves[0]!.Slots[0]!;
            Assert.AreEqual(0, chara.PetHpThreshold);
            Assert.AreEqual(0, chara.PetMpThreshold);
            chara.PetHpThreshold = 100;
            chara.PetMpThreshold = 37;
            store.Save(path);
            chara = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(100, chara.PetHpThreshold);
            Assert.AreEqual(37, chara.PetMpThreshold);
        }
        finally { File.Delete(path); }
    }
}
