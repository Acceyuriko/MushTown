using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PrincessNoP5Tests
{
    private static (string Root, string Assets) RepoPaths()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return (d.FullName, Path.Combine(d.FullName, "assets"));
        Assert.Inconclusive("repo root not found");
        return ("", "");
    }

    private static Dictionary<int, ItemData> LoadItems(string assets)
    {
        var map = new Dictionary<int, ItemData>();
        foreach (string f in Directory.EnumerateFiles(Path.Combine(assets, "item"), "*.json"))
        {
            var it = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(f));
            if (it != null) map[it.ItemId] = it;
        }
        return map;
    }

    [TestMethod]
    public void Drops9450022_MatchesGrandisTable_Crystal81MExempt_OthersScale_AndAllIconsExist()
    {
        var (root, assets) = RepoPaths();
        string path = Path.Combine(root, "drops", "9450022.json");
        var table = JsonSerializer.Deserialize<DropData>(File.ReadAllText(path))!;
        Assert.AreEqual(PrincessNoData.BossMob, table.MobId);
        Assert.IsFalse(table.Items.Any(i => i.Item == 2432758), "effect coupon 2432758 must be skipped");
        Assert.IsFalse(table.Items.Any(i => i.Item == 2590006), "Soul Enchanter 2590006 must be excluded");
        Assert.AreEqual(16, table.Items.Count, "18 Grandis entries minus 2432758 and 2590006");

        var crystal = table.Items.Single(i => i.Item == ItemData.WeeklyPowerCrystal);
        Assert.AreEqual(PrincessNoData.CrystalPrice, crystal.SplitPrice);
        Assert.AreEqual(1.0, crystal.Chance);

        var chair = table.Items.Single(i => i.Item == PrincessNoData.ChairId);
        Assert.AreEqual(0.01, chair.Chance);

        foreach (int id in new[] { PrincessNoData.KannaRingId, PrincessNoData.AyameBeltId, PrincessNoData.HayatoShoulderId })
            Assert.AreEqual(0.05, table.Items.Single(i => i.Item == id).Chance);

        var piece = table.Items.Single(i => i.Item == PrincessNoData.PieceCaptivating);
        Assert.AreEqual(1.0, piece.Chance);
        Assert.AreEqual(5, piece.Times);
        Assert.AreEqual(8, piece.TimesMax);

        // Verify every drop item has exported JSON and PNG.
        foreach (var row in table.Items)
        {
            Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{row.Item}.json")), $"missing item/{row.Item}.json");
            Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{row.Item}.png")), $"missing item/{row.Item}.png");
        }

        // 2-player room at 10x drop rate: crystal scales to 10 per player (20 total) at 40.5M each; chair scales up.
        var drops = new DropTable(table).Roll(new Random(1), dropFactor: 10.0, jobs: new[] { 212, 212 });
        var rolledCrystals = drops.Where(d => d.id == ItemData.WeeklyPowerCrystal).ToList();
        Assert.AreEqual(20, rolledCrystals.Count, "SplitPrice crystal scales with 10x drop rate (10 per player)");
        Assert.IsTrue(rolledCrystals.All(d => d.amount == 40_500_000L));

        // Piece 2630594 (Times 5..8, 100%) scales with 10x drop rate -> >= 50 drops.
        Assert.IsTrue(drops.Count(d => d.id == PrincessNoData.PieceCaptivating) >= 50);
    }

    [TestMethod]
    public void Piece2630594_Exchanges15IntoLv140Secondary_ViaNewPieceDefaults_AndProtectsShortAndFullBag()
    {
        var (_, assets) = RepoPaths();
        var items = LoadItems(assets);
        foreach (int id in PrincessNoData.SecondaryMageRewards)
        {
            Assert.IsTrue(items.ContainsKey(id), $"missing secondary {id}");
            Assert.AreEqual("Si", items[id].Slot);
        }

        var chara = new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage };
        Inventory.Ensure(chara);

        // 14 pieces: fails and keeps all 14.
        Inventory.Add(chara, "use", PrincessNoData.PieceCaptivating, 14);
        Assert.IsFalse(CraData.TryExchangePiece(chara, PrincessNoData.PieceCaptivating, 1352236, items, new Random(1), out _));
        Assert.AreEqual(14, Inventory.Count(chara, "use", PrincessNoData.PieceCaptivating));

        // 15 pieces + full EQUIP bag: fails and keeps all 15.
        Inventory.Add(chara, "use", PrincessNoData.PieceCaptivating, 1);
        for (int i = 0; i < chara.GearBag!.Count; i++)
            chara.GearBag[i] = chara.NewPlainPiece(PrincessNoData.KannaRingId);
        Assert.IsFalse(CraData.TryExchangePiece(chara, PrincessNoData.PieceCaptivating, 1352236, items, new Random(1), out string err));
        StringAssert.Contains(err, "full");
        Assert.AreEqual(15, Inventory.Count(chara, "use", PrincessNoData.PieceCaptivating));

        // Free 1 slot -> exchanges 15 into 1352236 with default potential via CharaSlot.NewPiece.
        chara.GearBag[0] = null;
        Assert.IsTrue(CraData.TryExchangePiece(chara, PrincessNoData.PieceCaptivating, 1352236, items, new Random(42), out err), err);
        Assert.AreEqual(0, Inventory.Count(chara, "use", PrincessNoData.PieceCaptivating));
        var created = chara.GearBag[0]!;
        Assert.AreEqual(1352236, created.ItemId);
        Assert.IsNotNull(created.Enhance, "NewPiece must run EquipDefaults aspect");
        Assert.AreNotEqual(PotentialGrade.None, created.Enhance.Grade);
        Assert.IsTrue(created.Enhance.Potential.Count > 0);
    }

    [TestMethod]
    public void Set473_SengokuTreasure_2And3Pc_AddsDamage9PctIntoDamageBucket_NotFinalOrBoss()
    {
        var (_, assets) = RepoPaths();
        string setPath = Path.Combine(assets, "set", $"{PrincessNoData.SengokuSetId}.json");
        Assert.IsTrue(File.Exists(setPath), "assets/set/473.json must be exported");
        var set = JsonSerializer.Deserialize<SetData>(File.ReadAllText(setPath))!;
        Assert.AreEqual("Sengoku Treasure Set", set.Name);
        Assert.AreEqual(3, set.Parts.Count);
        var sets = new Dictionary<int, SetData> { [set.Id] = set };

        // 2 pieces -> Damage +3%, AllStat +2, ATT/MATT +3, DEF +20.
        var snap2 = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { PrincessNoData.KannaRingId, PrincessNoData.AyameBeltId }));
        Assert.AreEqual(3, snap2.IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(0, snap2.IntValue(StatKey.BOSS_PCT));
        Assert.AreEqual(0, snap2.IntValue(StatKey.FINAL_DAMAGE_PCT));
        Assert.AreEqual(2, snap2.IntValue(StatKey.INT));
        Assert.AreEqual(3, snap2.IntValue(StatKey.MATT));
        Assert.AreEqual(20, snap2.IntValue(StatKey.DEF));

        // 3 pieces -> Damage +9% (3 + 6 additive in DAMAGE_PCT bucket, NOT Final Damage!).
        var snap3 = StatAggregator.Aggregate(SetRules.Modifiers(sets, PrincessNoData.SengokuEquipIds));
        Assert.AreEqual(9, snap3.IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(0, snap3.IntValue(StatKey.BOSS_PCT));
        Assert.AreEqual(0, snap3.IntValue(StatKey.FINAL_DAMAGE_PCT));
        Assert.AreEqual(10, snap3.IntValue(StatKey.INT));
        Assert.AreEqual(15, snap3.IntValue(StatKey.MATT));
        Assert.AreEqual(100, snap3.IntValue(StatKey.DEF));

        var lines = set.Tiers.SelectMany(t => t.Effects.Select(SetRules.Line)).ToList();
        CollectionAssert.Contains(lines, "Damage : +3%");
        CollectionAssert.Contains(lines, "Damage : +6%");
    }

    [TestMethod]
    public void Chair3010864_ExportedWithValidArt()
    {
        var (_, assets) = RepoPaths();
        Assert.IsTrue(File.Exists(Path.Combine(assets, "chair", $"{PrincessNoData.ChairId}.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{PrincessNoData.ChairId}.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{PrincessNoData.ChairId}.png")));
    }
}
