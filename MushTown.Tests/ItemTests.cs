using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class ItemTests
{
    // The balloon style of the worn rings: the first chat ring wins, a
    // name-tag ring names none, and an id with no def is skipped.
    [TestMethod]
    public void WornBalloonStyle_FirstChatRingWins()
    {
        var defs = new Dictionary<int, ItemData>
        {
            [1112134] = new ItemData { ItemId = 1112134, Slot = "Ri", NameTag = 58 },        // name-tag ring
            [1112200] = new ItemData { ItemId = 1112200, Slot = "Ri", ChatBalloon = 1 },     // Pink Quote Ring
            [1112205] = new ItemData { ItemId = 1112205, Slot = "Ri", ChatBalloon = 7 },     // Blue-Flowered Quote Ring
        };

        Assert.AreEqual(0, ItemData.WornBalloonStyle(null, defs));
        Assert.AreEqual(0, ItemData.WornBalloonStyle(new List<int>(), defs));
        Assert.AreEqual(0, ItemData.WornBalloonStyle(new List<int> { 1112134 }, defs));
        Assert.AreEqual(1, ItemData.WornBalloonStyle(new List<int> { 1112200 }, defs));
        Assert.AreEqual(1, ItemData.WornBalloonStyle(new List<int> { 1112134, 1112200, 1112205 }, defs));
        Assert.AreEqual(7, ItemData.WornBalloonStyle(new List<int> { 9999999, 1112205 }, defs));
    }

    // Worn bonuses: the mop's PAD is the weapon, the sergeant's DEX/PDD
    // sum in; null/unknown/potion ids grant nothing.
    [TestMethod]
    public void EquipBonus_SumsWornGear()
    {
        var defs = new Dictionary<int, ItemData>
        {
            [ItemData.Mop] = new ItemData { ItemId = ItemData.Mop, Slot = "Wp", Atk = 47 },
            [ItemData.Sergeant] = new ItemData { ItemId = ItemData.Sergeant, Slot = "Ma", Def = 25, Dex = 1, MaxHp = 70, MaxMp = 55 },
            [ItemData.RedPotion] = new ItemData { ItemId = ItemData.RedPotion, Hp = 50 },
        };

        var b = ItemData.EquipBonus(new List<int> { ItemData.Mop, ItemData.Sergeant }, defs);
        Assert.AreEqual(47, b.weapon);
        Assert.AreEqual(0, b.str);
        Assert.AreEqual(1, b.dex);
        Assert.AreEqual(25, b.def);
        Assert.AreEqual((70, 55), (b.hp, b.mp)); // WZ incMHP / incMMP
        Assert.AreEqual((0, 0, 0, 0, 0, 0), ItemData.EquipBonus(null, defs));
        Assert.AreEqual((0, 0, 0, 0, 0, 0), ItemData.EquipBonus(new List<int> { 999, ItemData.RedPotion }, defs));
    }

    // T-20261220213451: worn bdR adds to the boss damage points, incMHPr / incMMPr are percent records, and the tooltip shows the three.
    [TestMethod]
    public void EquipModifiers_AddBossDamageAndPercentHpMp()
    {
        var cap = new ItemData { ItemId = 1, Slot = "Cp", MaxHpPct = 10, MaxMpPct = 10 };
        var wand = new ItemData { ItemId = 2, Slot = "Wp", BossPct = 10 };
        var mods = ItemData.EquipModifiers(new List<int> { 1, 2 }, new Dictionary<int, ItemData> { [1] = cap, [2] = wand }).ToList();
        var stats = StatAggregator.Aggregate(mods.Append(new StatModifier(StatKey.MAX_HP, StatValueType.FLAT, 1000, StatSource.Base))
            .Append(new StatModifier(StatKey.MAX_MP, StatValueType.FLAT, 500, StatSource.Base)));
        Assert.AreEqual(1100, stats.IntValue(StatKey.MAX_HP));
        Assert.AreEqual(550, stats.IntValue(StatKey.MAX_MP));
        Assert.AreEqual(10, stats.Value(StatKey.BOSS_PCT));

        CollectionAssert.AreEqual(new[] { new StatRow("Max HP", true, 10, 0, 0), new StatRow("Max MP", true, 10, 0, 0) }, EquipStatRows.Of(cap, null));
        var flame = new EquipEnhance { Flame = new() { new EnhanceLine(StatKey.BOSS_PCT, StatValueType.FLAT, 14, 5) } };
        CollectionAssert.AreEqual(new[] { new StatRow(EnhanceText.Name(StatKey.BOSS_PCT), true, 10, 0, 14) }, EquipStatRows.Of(wand, flame));
    }

    // The exported drops of the Chaos Zakum (needs the exported assets): each has a definition with an icon, the worn stats of WZ, and the dummy says it is not made.
    [TestMethod]
    public void ChaosZakumDrops_AreExported()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "drops", "8800102.json"))) root = root.Parent;
        string dir = Path.Combine(root!.FullName, "assets", "item");
        if (!Directory.Exists(dir)) Assert.Inconclusive("no exported assets/item: run export first");
        ItemData Def(int id) => ServerAssets.LoadJson<ItemData>(Path.Combine(dir, $"{id}.json"))!;
        foreach (var row in ServerAssets.LoadJson<DropData>(Path.Combine(root.FullName, "drops", "8800102.json"))!.Items)
            Assert.IsTrue(Def(row.Item).IconW > 0 && File.Exists(Path.Combine(dir, $"{row.Item}.png")), $"item {row.Item}");
        Assert.AreEqual((10, 10), (Def(1003112).MaxHpPct, Def(1003112).MaxMpPct));
        Assert.AreEqual((0, 10, 10), (Def(1372073).BossPct, Def(1372204).BossPct, Def(1382242).BossPct));
        var dummy = Def(ItemData.UnimplementedWeapon);
        Assert.AreEqual(("未实现", "未实现"), (dummy.Name, dummy.Desc));
    }
}
