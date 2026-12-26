using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxSetTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MushTown.sln")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "repo root not found");
        return dir.FullName;
    }

    private static T LoadJson<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path))!;

    private static Dictionary<int, SetData> LoadGolluxSets()
    {
        string setDir = Path.Combine(RepoRoot(), "assets", "set");
        return new[] { 315, 316, 317, 318 }.ToDictionary(id => id, id => LoadJson<SetData>(Path.Combine(setDir, $"{id}.json")));
    }

    [TestMethod]
    public void ExportedGolluxSets_315To318_MatchWzStructureAndItemSetIds()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        var sets = LoadGolluxSets();

        Assert.AreEqual("Cracked Gollux Set", sets[315].Name);
        Assert.AreEqual("Solid Gollux Set", sets[316].Name);
        Assert.AreEqual("Reinforced Gollux Set", sets[317].Name);
        Assert.AreEqual("Superior Gollux Set", sets[318].Name);

        var expected = new Dictionary<int, int[]>
        {
            [315] = new[] { 1032220, 1113072, 1122264, 1132243 },
            [316] = new[] { 1032221, 1113073, 1122265, 1132244 },
            [317] = new[] { 1032222, 1113074, 1122266, 1132245 },
            [318] = new[] { 1032223, 1113075, 1122267, 1132246 },
        };

        foreach (var (setId, ids) in expected)
        {
            var set = sets[setId];
            Assert.AreEqual(4, set.Parts.Count, $"set {setId} should have 4 parts");
            CollectionAssert.AreEquivalent(new[] { 2, 3, 4 }, set.Tiers.Select(t => t.Count).ToList());
            CollectionAssert.AreEquivalent(ids, set.Parts.SelectMany(p => p.Ids).ToList());
            foreach (int itemId in ids)
            {
                var item = LoadJson<ItemData>(Path.Combine(assets, "item", $"{itemId}.json"));
                Assert.AreEqual(setId, item.SetId, $"item {itemId} must reference set {setId}");
            }
        }
    }

    [TestMethod]
    public void SetModifiers_ApplyFlatHpMpBossDamageAndMultiplicativeIed()
    {
        var sets = LoadGolluxSets();

        // Cracked 2/3/4
        var cracked2 = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032220, 1113072 }));
        Assert.AreEqual(500, cracked2.Value(StatKey.MAX_HP));
        Assert.AreEqual(500, cracked2.Value(StatKey.MAX_MP));
        Assert.AreEqual(10, cracked2.Value(StatKey.STR));
        Assert.AreEqual(10, cracked2.Value(StatKey.INT));
        Assert.AreEqual(0, cracked2.Value(StatKey.ATT));

        var cracked4 = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032220, 1113072, 1122264, 1132243 }));
        Assert.AreEqual(500, cracked4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(525, cracked4.Value(StatKey.MAX_HP)); // 500 * 1.05
        Assert.AreEqual(5, cracked4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT).Sum(m => m.Value));
        Assert.AreEqual(12, cracked4.Value(StatKey.ATT));
        Assert.AreEqual(12, cracked4.Value(StatKey.MATT));
        Assert.AreEqual(0, cracked4.Value(StatKey.BOSS_PCT));
        Assert.AreEqual(0.85, cracked4.Multiplier(StatKey.IED_PCT), 1e-9);

        // Cracked & Solid 4-set Freeze option 10241 is display-only text, zero combat modifier.
        foreach (int id in new[] { 315, 316 })
        {
            var freezeLine = sets[id].Tiers.Single(t => t.Count == 4).Effects.Single(e => e.Key == "text");
            StringAssert.Contains(SetRules.Line(freezeLine), "5% chance to apply Lv. 2 Freeze when attacking.");
            StringAssert.Contains(SetRules.Line(freezeLine), "(not active)");
        }

        // Solid 4
        var solid4 = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032221, 1113073, 1122265, 1132244 }));
        Assert.AreEqual(800, solid4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(864, solid4.Value(StatKey.MAX_HP)); // 800 * 1.08
        Assert.AreEqual(864, solid4.Value(StatKey.MAX_MP));
        Assert.AreEqual(12, solid4.Value(StatKey.INT));
        Assert.AreEqual(20, solid4.Value(StatKey.MATT));
        Assert.AreEqual(0.85, solid4.Multiplier(StatKey.IED_PCT), 1e-9);

        // Reinforced 4
        var reinf4 = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032222, 1113074, 1122266, 1132245 }));
        Assert.AreEqual(1200, reinf4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(1320, reinf4.Value(StatKey.MAX_HP)); // 1200 * 1.10
        Assert.AreEqual(1320, reinf4.Value(StatKey.MAX_MP));
        Assert.AreEqual(10, reinf4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT).Sum(m => m.Value));
        Assert.AreEqual(15, reinf4.Value(StatKey.STR));
        Assert.AreEqual(30, reinf4.Value(StatKey.ATT));
        Assert.AreEqual(30, reinf4.Value(StatKey.MATT));
        Assert.AreEqual(30, reinf4.Value(StatKey.BOSS_PCT));
        Assert.AreEqual(0.85, reinf4.Multiplier(StatKey.IED_PCT), 1e-9);

        // Superior 4
        var sup4 = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032223, 1113075, 1122267, 1132246 }));
        Assert.AreEqual(1500, sup4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(1695, sup4.Value(StatKey.MAX_HP)); // 1500 * 1.13
        Assert.AreEqual(1695, sup4.Value(StatKey.MAX_MP));
        Assert.AreEqual(13, sup4.Modifiers.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT).Sum(m => m.Value));
        Assert.AreEqual(20, sup4.Value(StatKey.INT));
        Assert.AreEqual(35, sup4.Value(StatKey.ATT));
        Assert.AreEqual(35, sup4.Value(StatKey.MATT));
        Assert.AreEqual(30, sup4.Value(StatKey.BOSS_PCT));
        Assert.AreEqual(0.70, sup4.Multiplier(StatKey.IED_PCT), 1e-9);

        // Two 15% IED sets stack multiplicatively (1 - 0.85 * 0.85 = 27.75%, i.e. 0.7225 remaining).
        var stacked = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[]
        {
            1032221, 1113073, 1122265, 1132244, // Solid 4 (15% IED)
            1032222, 1113074, 1122266, 1132245, // Reinforced 4 (15% IED)
        }));
        Assert.AreEqual(0.85 * 0.85, stacked.Multiplier(StatKey.IED_PCT), 1e-9);
    }

    [TestMethod]
    public void DoublePendant_DoesNotDoubleCountSetPieces()
    {
        var sets = LoadGolluxSets();
        var reinf = sets[317];

        // Wearing the same pendant twice counts as 1 part only -> 0 active tiers.
        Assert.AreEqual(1, SetRules.WornCount(reinf, new[] { 1122266, 1122266 }));
        Assert.AreEqual(0, SetRules.Modifiers(sets, new[] { 1122266, 1122266 }).Count());

        // Earring + double pendant counts as 2 parts (not 3): 2-set active, 3-set inactive.
        Assert.AreEqual(2, SetRules.WornCount(reinf, new[] { 1032222, 1122266, 1122266 }));
        Assert.AreEqual(0, StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032222, 1122266, 1122266 })).Value(StatKey.ATT));
        Assert.AreEqual(1200, StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1032222, 1122266, 1122266 })).Value(StatKey.MAX_HP));
    }
}
