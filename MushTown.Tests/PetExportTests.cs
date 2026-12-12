using System.Reflection;
using System.Text.Json;
using MushTown.Exporter;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Tests;

[TestClass]
public class PetExportTests
{
    [TestMethod]
    public void SelectedPetsAndEquipmentExportFromWz()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) Assert.Inconclusive("needs the WZ data");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var character = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var strings = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var export = typeof(Export).GetMethod("ExportPetShopItem", BindingFlags.Static | BindingFlags.NonPublic)!;
        var output = Directory.CreateTempSubdirectory("mushtown-pets-");
        try
        {
            Directory.CreateDirectory(Path.Combine(output.FullName, "cashitem"));
            int[] pets = [5002197, 5002198, 5002199, 5002561, 5002562, 5002563, 5002665, 5002666, 5002667];
            int[] equips = [1802653, 1802771, 1802772, 1802969, 1802970, 1802971, 1803035];
            foreach (int id in pets.Concat(equips))
            {
                bool pet = pets.Contains(id);
                long price = pet ? 1_000_000_000 : 50_000_000;
                var entry = new CashShopItem { Id = id, Group = "Utility", Tab = pet ? "Pets" : "Pet Equip", Count = 1, Price = price };
                Assert.AreEqual(true, export.Invoke(null, new object[] { entry, item, character, strings, output.FullName }));
                var data = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(Path.Combine(output.FullName, "cashitem", $"{id}.json")))!;
                string namePath = pet ? $@"Pet.img\{id}\name" : $@"Eqp.img\Eqp\PetEquip\{id}\name";
                Assert.AreEqual(strings.Find(namePath)!.GetValueEx<string>(""), data.Name);
                Assert.AreEqual(price, data.Price);
                Assert.IsTrue(data.Cash);
                Assert.IsTrue(data.IconW > 0);
                Assert.IsTrue(File.Exists(Path.Combine(output.FullName, data.Image)));
                if (pet)
                    Assert.AreEqual(id < 5002500 ? 812 : id < 5002600 ? 940 : 985, data.PetSetId);
                else
                {
                    Assert.AreEqual((10, 10, 8), (data.Atk, data.Mad, data.PetUpgradeSlots));
                    var node = character.Find($"PetEquip/{id:D8}.img")!;
                    var expected = node.Nodes.Cast<Wz_Node>().Select(n => int.TryParse(n.Text, out int nId) ? nId : 0)
                        .Where(n => n / 10000 == 500).OrderBy(n => n).ToArray();
                    CollectionAssert.AreEqual(expected, data.CompatiblePets!.ToArray());
                    if (id == 1802653) Assert.IsTrue(pets.All(data.CompatiblePets.Contains));
                }
            }
        }
        finally { output.Delete(recursive: true); }
    }
}
