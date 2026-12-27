using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class MedalTagTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void MedalAssets_ExportedWithMedalTag_Ied_AndThreeSlicePlates()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        foreach (var (itemId, expectedTag, expectedIed) in new[]
        {
            (1140002, 54, 0),
            (1142100, 34, 0),
            (1142500, 367, 0),
            (1142922, 727, 10),
        })
        {
            string itemJson = Path.Combine(assets, "item", $"{itemId}.json");
            Assert.IsTrue(File.Exists(itemJson), $"missing {itemJson} (run: medaltags)");
            var item = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(itemJson))!;
            Assert.AreEqual("Me", item.Slot);
            Assert.AreEqual(expectedTag, item.MedalTag, $"medal {itemId} tag mismatch");
            Assert.AreEqual(expectedIed, item.IedPct, $"medal {itemId} imdR mismatch");

            string tagJson = Path.Combine(assets, "ui", "tag", $"medal{expectedTag}.json");
            Assert.IsTrue(File.Exists(tagJson), $"missing {tagJson}");
            foreach (string s in new[] { "w", "c", "e" })
                Assert.IsTrue(File.Exists(Path.Combine(assets, "ui", "tag", $"medal{expectedTag}_{s}.png")),
                    $"missing medal{expectedTag}_{s}.png");
        }
    }

    [TestMethod]
    public void EquipModifiers_IedPct_CombinesMultiplicatively_AndFlowsToDamage()
    {
        var defs = new Dictionary<int, ItemData>
        {
            [1142922] = new() { ItemId = 1142922, Slot = "Me", IedPct = 10 },
            [9999991] = new() { ItemId = 9999991, Slot = "Ri", IedPct = 20 },
        };

        var solo = ItemData.EquipModifiers(new List<int> { 1142922 }, defs).Where(m => m.Key == StatKey.IED_PCT).ToList();
        Assert.AreEqual(1, solo.Count);
        Assert.AreEqual(StatValueType.MULTIPLIER, solo[0].Type);
        Assert.AreEqual(0.90, solo[0].Value, 1e-9);

        // Multiplicative: 1 - (1 - 0.10) * (1 - 0.20) = 28%, NOT additive 30%!
        var dual = ItemData.EquipModifiers(new List<int> { 1142922, 9999991 }, defs).Where(m => m.Key == StatKey.IED_PCT).ToList();
        Assert.AreEqual(2, dual.Count);
        double remaining = dual.Aggregate(1.0, (acc, m) => acc * m.Value);
        Assert.AreEqual(0.28, 1.0 - remaining, 1e-9, "multiple imdR items must multiply, never add");
    }

    [TestMethod]
    public void MedalFor_ResolvesLocalAndRemoteEquips_AndHandlesNoMedal()
    {
        using var game = TestGame.Loaded("medal-check.png", new CharaSlot());
        Assert.IsNull(game.MedalFor(null));
        Assert.IsNull(game.MedalFor(new[] { 1003798, 1042255 }));

        var res = game.MedalFor(new[] { 1003798, 1142922 });
        Assert.IsNotNull(res);
        Assert.AreEqual(1142922, res!.Value.ItemId);
        Assert.AreEqual(727, res.Value.Tag);
        Assert.AreEqual("Seven Day Monster Parker", res.Value.Name);

        // AppearanceEvent.Equips carries Me slot IDs with zero new protocol fields.
        var chara = new CharaSlot { Gear = new List<EquipPiece> { new() { ItemId = 1142100 } } };
        var worn = chara.WornIds();
        CollectionAssert.Contains(worn, 1142100);
        Assert.AreEqual(34, game.MedalFor(worn)!.Value.Tag);
    }
}
