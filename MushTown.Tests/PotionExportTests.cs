using System.Buffers.Binary;
using System.Reflection;
using System.Text.Json;
using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class PotionExportTests
{
    [TestMethod]
    public void PotionExportWritesPercentAndFixedRecoveryToFreshFiles()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) Assert.Inconclusive("needs the WZ data");
        var items = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var strings = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var export = typeof(Export).GetMethod("ExportPotions", BindingFlags.Static | BindingFlags.NonPublic)!;
        var output = Directory.CreateTempSubdirectory("mushtown-potions-");
        try
        {
            Directory.CreateDirectory(Path.Combine(output.FullName, "item"));
            Assert.AreEqual(true, export.Invoke(null, new object[] { items, strings, output.FullName }));
            var elixir = Exported(ItemData.PowerElixir);
            Assert.AreEqual((100, 100, 0L, 0L, 2500L), (elixir.HpR, elixir.MpR, elixir.Hp, elixir.Mp, elixir.Price));
            Assert.AreEqual("item/2000005.png", elixir.Image);
            Assert.AreEqual(32, elixir.IconW);
            string wzIcon = Path.Combine(output.FullName, "wz-elixir.png");
            Assert.IsTrue(UiPng.Save(items, "Item", "Consume/0200.img/02000005/info/icon", wzIcon));
            byte[] elixirPng = File.ReadAllBytes(Path.Combine(output.FullName, elixir.Image));
            CollectionAssert.AreEqual(File.ReadAllBytes(wzIcon), elixirPng);
            Assert.AreEqual(32, BinaryPrimitives.ReadInt32BigEndian(elixirPng.AsSpan(20, 4)));

            var red = Exported(ItemData.RedPotion);
            Assert.AreEqual((50L, 0L, 0, 0, 3L), (red.Hp, red.Mp, red.HpR, red.MpR, red.Price));
            Assert.AreEqual("item/2000000.png", red.Image);
            var blue = Exported(ItemData.BluePotion);
            Assert.AreEqual((0L, 100L, 0, 0, 10L), (blue.Hp, blue.Mp, blue.HpR, blue.MpR, blue.Price));
            Assert.AreEqual("item/2000003.png", blue.Image);
            foreach (var potion in new[] { red, blue })
            {
                byte[] png = File.ReadAllBytes(Path.Combine(output.FullName, potion.Image));
                Assert.AreEqual("89504E470D0A1A0A", Convert.ToHexString(png.AsSpan(0, 8)), potion.Image);
                Assert.AreEqual(potion.IconW, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), potion.Image);
            }
        }
        finally
        {
            output.Delete(recursive: true);
        }

        ItemData Exported(int id)
        {
            string path = Path.Combine(output.FullName, "item", $"{id}.json");
            return JsonSerializer.Deserialize<ItemData>(File.ReadAllText(path))!;
        }
    }
}
