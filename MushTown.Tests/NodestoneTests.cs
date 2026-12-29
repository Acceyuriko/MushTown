using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The V point source (T-20261201161939, B6): the Nodestone item, the start bag, the double-click and the Happy Erda drop.
[TestClass]
public class NodestoneTests
{
    private const int HappyErda = 8641000;
    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static Dictionary<int, ItemData> Defs() => new()
    {
        [ItemData.Nodestone] = new ItemData { ItemId = ItemData.Nodestone, VPoints = 1 },
    };

    private static DropData ErdaTable() =>
        JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{HappyErda}.json")))!;

    [TestMethod]
    public void CreateChara_StartsWithAThousandNodestones_AndNoVPoints()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        Assert.AreEqual(1000, Inventory.Count(chara, "use", ItemData.Nodestone));
        Assert.AreEqual(1000, SaveStore.NewCharaNodestones);
        Assert.AreEqual(0, chara.VPoints);
        Assert.AreEqual(7, Inventory.Used(chara, "use")); // two potions, the Nodestone and the four gemstones (SaveStore.NewCharaGemstones): one cell each
    }

    // One double-click (C3: it opens the Use Nodestones box and uses nothing by itself): the hand reports VStoneOpen, the bag and the points stay.
    // Using the quantity of the box is UseVPointItem with a count; the save keeps both numbers.
    [TestMethod]
    public void DoubleClick_OpensTheBox_AndUsingTheQuantityPaysAndTheSaveKeepsIt()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            int cell = Enumerable.Range(0, Inventory.Capacity).First(i => Inventory.SlotId(chara, "use", i) == ItemData.Nodestone);
            var hand = new CarryHand();
            hand.Click(chara, "use", ItemData.Nodestone, Defs(), 100, 100, 1000, cell);
            Assert.AreEqual(HandAct.VStoneOpen, hand.Click(chara, "use", ItemData.Nodestone, Defs(), 100, 100, 1200, cell));
            Assert.AreEqual((0, 1000), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
            Assert.IsTrue(hand.Empty);
            Assert.IsTrue(Progression.UseVPointItem(chara, Defs()[ItemData.Nodestone], 37));
            Assert.AreEqual((37, 963), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual((37, 963), (loaded.VPoints, Inventory.Count(loaded, "use", ItemData.Nodestone)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void UseVPointItem_LastStoneGoesAndAnEmptyBagGivesNothing()
    {
        var chara = new CharaSlot { Use = new Dictionary<int, int> { [ItemData.Nodestone] = 1 } };
        Inventory.Ensure(chara);
        var stone = Defs()[ItemData.Nodestone];
        Assert.IsTrue(Progression.UseVPointItem(chara, stone));
        Assert.IsFalse(Progression.UseVPointItem(chara, stone));
        Assert.AreEqual((1, 0), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
    }

    // The stone no longer lives in Happy Erda's table (T-20261229213208): the table pays only the medal, and a river
    // kill pays the stone by the level curve. A million curve rolls with a fixed seed land near the 200 rate.
    [TestMethod]
    public void HappyErda_TableHasNoStoneRow_TheCurveCarriesThe200Rate()
    {
        var table = ErdaTable();
        Assert.IsFalse(table.Items.Any(i => i.Item == ItemData.Nodestone), "the row is gone; DropKill judges the curve once");
        double chance = DropTable.NodestoneChance(200);
        Assert.AreEqual(0.00054631, chance, 1e-12);
        var rng = new Random(42);
        const int kills = 1_000_000;
        int dropped = 0;
        for (int i = 0; i < kills; i++)
            dropped += DropTable.Copies((decimal)chance, rng);
        double expected = kills * chance;
        double sigma = Math.Sqrt(kills * chance * (1 - chance));
        Assert.IsTrue(Math.Abs(dropped - expected) <= 5 * sigma, $"{dropped} drops, expected about {expected}");
    }

    // The curve (drops/README.md: BaseRate worked out from the 200 -> 250 kill counts): below level 200 it pays
    // nothing; 0.00054631 at level 200, rising linearly to twice that at 250, then flat — Limina's 260-264 mobs pay
    // the 250 value, no cutoff.
    // The curve is judged in DropKill on river maps only, so no mob table carries a stone row any more, and
    // off-river mobs drop no stone: 8500014 (level 250, off-river, empty table by design) is checked below like
    // every other mob from 200 up and is no longer red.
    [TestMethod]
    public void NodestoneCurve_Endpoints_AndNoMobTableCarriesAStoneRow_OffRiverMobsDropNoStone()
    {
        Assert.AreEqual(0, DropTable.NodestoneChance(199), 1e-12, "below 200: the curve does not apply");
        Assert.AreEqual(0.00054631, DropTable.NodestoneChance(200), 1e-12);
        Assert.AreEqual(0.0005572362, DropTable.NodestoneChance(201), 1e-12);
        Assert.AreEqual(0.0005681624, DropTable.NodestoneChance(202), 1e-12);
        Assert.AreEqual(0.0005790886, DropTable.NodestoneChance(203), 1e-12);
        Assert.AreEqual(0.0005900148, DropTable.NodestoneChance(204), 1e-12);
        Assert.AreEqual(0.000600941, DropTable.NodestoneChance(205), 1e-12);
        Assert.AreEqual(0.0006118672, DropTable.NodestoneChance(206), 1e-12);
        Assert.AreEqual(0.000764834, DropTable.NodestoneChance(220), 1e-9);
        Assert.AreEqual(0.00109262, DropTable.NodestoneChance(250), 1e-12);
        foreach (int level in new[] { 251, 259, 260, 262, 264 })
            Assert.AreEqual(DropTable.NodestoneChance(250), DropTable.NodestoneChance(level), 1e-12, $"level {level}");

        Assert.IsTrue(Directory.Exists(Path.Combine(Root, "assets", "mob")), "needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        var mobs = Directory.GetFiles(Path.Combine(Root, "assets", "mob"), "*.json")
            .Select(f => JsonSerializer.Deserialize<MobData>(File.ReadAllText(f))!)
            // Exclude bosses and hidden-HP field summons (e.g. 8800117 Fury's Flame).
            // Only mobs with a drop table are judged here: the Arcane River raw
            // exports (T-20261229222811) have no table until their connecting ticket.
            .Where(m => m.Level >= 200 && !m.Boss && !m.HideHp
                && File.Exists(Path.Combine(Root, "drops", $"{m.MobId}.json"))).ToList();
        var ids = mobs.Select(m => m.MobId).ToList();
        CollectionAssert.Contains(ids, HappyErda);
        CollectionAssert.Contains(ids, 8641001);
        CollectionAssert.Contains(ids, 8500014);
        foreach (var mob in mobs)
        {
            var table = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{mob.MobId}.json")))!;
            double perKill = table.Items.Where(i => i.Item == ItemData.Nodestone).Sum(i => i.Chance * i.Count);
            Assert.AreEqual(0, perKill, $"mob {mob.MobId}: no row - river kills are curved in DropKill, off-river mobs drop no stone");
        }
    }

    // A river kill pays the stone at the mob's level curve, 250 endpoint included: at drop factor 1000 the 250 rate
    // (0.00109262 x 1000 = 1.09262) pays one sure stone and the 0.99 remainder misses. Limina's 260/262/264 pay the
    // same. The mob's table carries no stone row.
    [TestMethod]
    [DataRow(250)]
    [DataRow(260)]
    [DataRow(262)]
    [DataRow(264)]
    public void RiverKill_At250AndLiminaLevels_DropsStoneAtThe250Rate(int level)
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops("""{"Areas":[{"Name":"Limina","Symbol":0,"BaseChance1x":0,"Maps":[450012020]}]}""");
        assets.AddMap(450012020, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1, exp: 100, level: level);
        assets.AddDrops(100000, "[]", 0, 0);
        assets.AddItem(ItemData.Nodestone);
        var world = new MobWorld(assets.Dir, new WorldRates(5, 10, 100));
        world.EnterMap(450012020);
        var build = Progression.Beginner.WithPassive(RewardStats.DropPct, 90000); // +900%: drop factor 100 x 10 = 1000
        var hit = world.Strike(450012020, -50, 100, true, new FixedRoll(0.99), build).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.AreEqual(1, world.DropsOn(450012020).Count(d => d.Id == ItemData.Nodestone), $"level {level}");
    }

    // Off the river, nothing: a Chu Chu mob id (8642000) killed on the off-river map 180000108 pays no stone and no
    // symbol, even at a huge drop factor with a roll that would pay. Judgment is by the actual map, never the mob id.
    [TestMethod]
    public void OffRiverKill_OfARiverMobId_PaysNoStoneAndNoSymbol()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops("""{"Areas":[{"Name":"Chu Chu Island","Symbol":1712002,"BaseChance1x":0.005281,"Maps":[450002010]}]}""");
        assets.AddMap(180000108, """[{"MobId":8642000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        assets.AddMob(8642000, 1, exp: 100, level: 220);
        assets.AddDrops(8642000, "[]", 0, 0);
        assets.AddItem(ItemData.Nodestone);
        assets.AddItem(1712002);
        var world = new MobWorld(assets.Dir, new WorldRates(5, 10, 100));
        world.EnterMap(180000108);
        var build = Progression.Beginner.WithPassive(RewardStats.DropPct, 90000);
        var hit = world.Strike(180000108, -50, 100, true, new FixedRoll(0.0), build).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.IsFalse(world.DropsOn(180000108).Any(d => d.Id == ItemData.Nodestone), "no stone off-river");
        Assert.IsFalse(world.DropsOn(180000108).Any(d => d.Id == 1712002), "no symbol by mob id");
    }

    // On the river but below level 200, nothing either: a level-1 kill on a Vanishing Journey map pays no stone
    // (the curve returns 0) and no symbol (DropKill's level gate), even at a huge drop factor with a roll that pays.
    [TestMethod]
    public void OnRiverMap_LowLevelKill_PaysNoStoneAndNoSymbol()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops("""{"Areas":[{"Name":"Vanishing Journey","Symbol":1712001,"BaseChance1x":0.006828,"Maps":[450001010]}]}""");
        assets.AddMap(450001010, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1, exp: 100, level: 1);
        assets.AddDrops(100000, "[]", 0, 0);
        assets.AddItem(ItemData.Nodestone);
        assets.AddItem(1712001);
        var world = new MobWorld(assets.Dir, new WorldRates(5, 10, 100));
        world.EnterMap(450001010);
        var build = Progression.Beginner.WithPassive(RewardStats.DropPct, 90000);
        var hit = world.Strike(450001010, -50, 100, true, new FixedRoll(0.0), build).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.IsFalse(world.DropsOn(450001010).Any(d => d.Id == ItemData.Nodestone), "no stone below level 200");
        Assert.IsFalse(world.DropsOn(450001010).Any(d => d.Id == 1712001), "no symbol below level 200");
    }

    // One kill, one stone judgment: even if a mob's table still carries an old stone row and BonusDrops appends one,
    // DropKill strips both after every append and the curve pays once, so Happy Erda cannot drop twice. At factor 1000
    // the level-200 curve is 0.54631 and the 0.0 roll pays the remainder: exactly one stone.
    [TestMethod]
    public void HappyErdaKill_PaysTheStoneOnce_NotByTableAndCurveBoth()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops("""{"Areas":[{"Name":"A","Symbol":0,"BaseChance1x":0,"Maps":[450001010]}]}""");
        assets.AddMap(450001010, """[{"MobId":8641000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        assets.AddMob(HappyErda, 1, exp: 100, level: 200);
        assets.AddDrops(HappyErda, """[{"Item":2439869,"Chance":0.00054631,"Count":1}]""", 0, 0);
        assets.AddItem(ItemData.Nodestone);
        var world = new MobWorld(assets.Dir, new WorldRates(5, 10, 100));
        world.BonusDrops = (_, _) => new List<(int kind, int id, int count, long amount)> { (DropKind.Item, ItemData.Nodestone, 1, 0) };
        world.EnterMap(450001010);
        var build = Progression.Beginner.WithPassive(RewardStats.DropPct, 90000);
        var hit = world.Strike(450001010, -50, 100, true, new FixedRoll(0.0), build).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.AreEqual(1, world.DropsOn(450001010).Count(d => d.Id == ItemData.Nodestone), "table row and bonus stone stripped, curve judged once");
    }

    private sealed class FixedRoll(double value) : Random
    {
        public override double NextDouble() => value;
    }

    // 9999 V points is the top: at the top a double-click does nothing (the stone stays, the points stay); one below the top it works.
    [TestMethod]
    public void UseVPointItem_AtTheTop_DoesNothing()
    {
        var stone = Defs()[ItemData.Nodestone];
        var chara = new CharaSlot { VPoints = 9999, Use = new Dictionary<int, int> { [ItemData.Nodestone] = 5 } };
        Inventory.Ensure(chara);
        Assert.IsFalse(Progression.UseVPointItem(chara, stone));
        Assert.AreEqual((9999, 5), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
        chara.VPoints = 9998;
        Assert.IsTrue(Progression.UseVPointItem(chara, stone));
        Assert.AreEqual((9999, 4), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
        Assert.IsFalse(Progression.UseVPointItem(chara, stone));
        Assert.AreEqual((9999, 4), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
    }

    // The box's quantity cap: what the bag has, or what the 9999 cap leaves room for (in whole items of the gemstone's points), whichever is less.
    [TestMethod]
    public void MaxVPointUse_IsTheLessOfTheBagAndTheRoomUnder9999()
    {
        var stone = Defs()[ItemData.Nodestone];
        var ultimate = new ItemData { ItemId = 2830630, VPoints = 54 };
        var chara = new CharaSlot { VPoints = 0, Use = new Dictionary<int, int> { [ItemData.Nodestone] = 1000, [ultimate.ItemId] = 500 } };
        Inventory.Ensure(chara);
        Assert.AreEqual(1000, Progression.MaxVPointUse(chara, stone)); // the bag has fewer than the room
        Assert.AreEqual(185, Progression.MaxVPointUse(chara, ultimate)); // 9999 / 54 = 185, the bag has 500
        chara.VPoints = 9900;
        Assert.AreEqual(99, Progression.MaxVPointUse(chara, stone)); // 9999 - 9900
        Assert.AreEqual(1, Progression.MaxVPointUse(chara, ultimate)); // 99 / 54
        chara.VPoints = 9999;
        Assert.AreEqual(0, Progression.MaxVPointUse(chara, stone));
        Assert.AreEqual(0, Progression.MaxVPointUse(new CharaSlot { Use = new Dictionary<int, int>() }, stone)); // an empty bag
    }

    // Using the whole cap: the quantity MaxVPointUse says always works and lands on or under 9999; one more is refused and changes nothing.
    [TestMethod]
    public void UseVPointItem_TheMaxQuantityWorks_OneMoreIsRefused()
    {
        var ultimate = new ItemData { ItemId = 2830630, VPoints = 54 };
        var chara = new CharaSlot { VPoints = 100, Use = new Dictionary<int, int> { [ultimate.ItemId] = 500 } };
        Inventory.Ensure(chara);
        int max = Progression.MaxVPointUse(chara, ultimate); // (9999 - 100) / 54 = 183
        Assert.AreEqual(183, max);
        Assert.IsFalse(Progression.UseVPointItem(chara, ultimate, max + 1));
        Assert.AreEqual((100, 500), (chara.VPoints, Inventory.Count(chara, "use", ultimate.ItemId)));
        Assert.IsTrue(Progression.UseVPointItem(chara, ultimate, max));
        Assert.AreEqual((100 + 183 * 54, 500 - 183), (chara.VPoints, Inventory.Count(chara, "use", ultimate.ItemId)));
        Assert.IsFalse(Progression.UseVPointItem(chara, ultimate, 500)); // more than the bag has
    }

    // The gemstone list the exporter reads: the 15 item ids of the 7 gemstone groups that give V points, no repeats (Mapae and Roro give none and are not in it).
    [TestMethod]
    public void TheVStoneList_HasTheFifteenGemstoneIds()
    {
        var ids = JsonSerializer.Deserialize<List<int>>(File.ReadAllText(Path.Combine(Root, "MushTown.Exporter", "Export", "lists", "vstones.json")))!;
        Assert.AreEqual(15, ids.Count);
        Assert.AreEqual(15, ids.Distinct().Count());
        CollectionAssert.Contains(ids, ItemData.Nodestone);
        CollectionAssert.DoesNotContain(ids, 2638846); // Mapae Nodestone
        CollectionAssert.DoesNotContain(ids, 2831071); // Roro Nodestone
    }

    // The exported gemstones (needs assets): every listed id has a def with a name, an icon and the V points of its group (1, 2, 3, 5, 15 or 54), and the manifest lists them.
    [TestMethod]
    public void TheExportedGemstones_HaveNameIconAndThePointsOfTheirGroup()
    {
        string item = Path.Combine(Root, "assets", "item");
        Assert.IsTrue(Directory.Exists(item), "needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        var points = new Dictionary<int, int>
        {
            [2435719] = 1,
            [2435902] = 1,
            [2439869] = 1,
            [2436078] = 1,
            [2436324] = 1, // Nodestone
            [2436037] = 2,
            [2435770] = 2, // Amazing, Skill
            [2439279] = 3,
            [2630402] = 3,
            [2631527] = 3,
            [2632290] = 3, // Experience
            [2438411] = 5,
            [2438412] = 5, // Mirror World
            [2632972] = 15, // Mitra's
            [2830630] = 54, // Ultimate
        };
        var manifest = JsonSerializer.Deserialize<ManifestData>(File.ReadAllText(Path.Combine(Root, "assets", "manifest.json")))!;
        foreach (var (id, vpoints) in points)
        {
            var def = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(Path.Combine(item, $"{id}.json")))!;
            Assert.AreEqual(vpoints, def.VPoints, $"item {id}");
            Assert.IsTrue(def.Name != "" && def.Desc != "", $"item {id} name and text");
            Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", def.Image)), $"item {id} icon");
            CollectionAssert.Contains(manifest.VStones, id);
        }
        Assert.AreEqual(points.Count, manifest.VStones.Count);
    }
}
