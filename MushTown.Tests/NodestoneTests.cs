using System.Text.Json;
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
    public void CreateHero_StartsWithAThousandNodestones_AndNoVPoints()
    {
        var hero = new SaveStore().CreateHero(0, 0, "hero", 210);
        Assert.AreEqual(1000, Inventory.Count(hero, "use", ItemData.Nodestone));
        Assert.AreEqual(1000, SaveStore.NewHeroNodestones);
        Assert.AreEqual(0, hero.VPoints);
        Assert.AreEqual(9, Inventory.Used(hero, "use")); // two potions, the Nodestone and the six gemstones: one cell each
    }

    // The source of the gemstones (C3): a new hero starts with one of each of the six non-plain gemstones.
    [TestMethod]
    public void CreateHero_StartsWithOneOfEachOfTheSixGemstones()
    {
        var hero = new SaveStore().CreateHero(0, 0, "hero", 210);
        CollectionAssert.AreEquivalent(new[] { 2438411, 2632972, 2436037, 2439279, 2435770, 2830630 }, SaveStore.NewHeroGemstones);
        foreach (int gem in SaveStore.NewHeroGemstones)
            Assert.AreEqual(1, Inventory.Count(hero, "use", gem), $"gemstone {gem}");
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
            var hero = store.CreateHero(0, 0, "hero", 210);
            int cell = Enumerable.Range(0, Inventory.Capacity).First(i => Inventory.SlotId(hero, "use", i) == ItemData.Nodestone);
            var hand = new CarryHand();
            hand.Click(hero, "use", ItemData.Nodestone, Defs(), 100, 100, 1000, cell);
            Assert.AreEqual(HandAct.VStoneOpen, hand.Click(hero, "use", ItemData.Nodestone, Defs(), 100, 100, 1200, cell));
            Assert.AreEqual((0, 1000), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
            Assert.IsTrue(hand.Empty);
            Assert.IsTrue(Progression.UseVPointItem(hero, Defs()[ItemData.Nodestone], 37));
            Assert.AreEqual((37, 963), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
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
        var hero = new CharaSlot { Use = new Dictionary<int, int> { [ItemData.Nodestone] = 1 } };
        Inventory.Ensure(hero);
        var stone = Defs()[ItemData.Nodestone];
        Assert.IsTrue(Progression.UseVPointItem(hero, stone));
        Assert.IsFalse(Progression.UseVPointItem(hero, stone));
        Assert.AreEqual((1, 0), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
    }

    // The rate is the Chance in drops/8641000.json: a million rolls with a fixed seed land near it, and the drop is one stone.
    [TestMethod]
    public void HappyErda_DropsNodestoneByTheDataFileRate()
    {
        var table = ErdaTable();
        var entry = table.Items.Single(i => i.Item == ItemData.Nodestone);
        Assert.AreEqual(1, entry.Count);
        Assert.IsTrue(entry.Chance > 0 && entry.Chance <= 1);
        var roll = new DropTable(table);
        var rng = new Random(42);
        const int kills = 1_000_000;
        int dropped = 0;
        for (int i = 0; i < kills; i++)
            dropped += roll.Roll(rng).Count(d => d.kind == DropKind.Item && d.id == ItemData.Nodestone);
        double expected = kills * entry.Chance;
        double sigma = Math.Sqrt(kills * entry.Chance * (1 - entry.Chance));
        Assert.IsTrue(Math.Abs(dropped - expected) <= 5 * sigma, $"{dropped} drops, expected about {expected}");
    }

    // The rate is worked out, not guessed (drops/README.md has the WZ numbers and the steps): one kill pays BaseRate x (1 + (level - 200) / 50) Nodestones, the level counted from 200 to 250
    // (a mob of level 251 to 259 pays the 250 value: the curve goes up 1x to 2x and stops). Grandis (level 260 and up) drops none. 0.1% tolerance (the files keep 5 digits).
    // Every mob of the game from level 200 up is checked: today that is Happy Erda alone.
    [TestMethod]
    public void EveryMobFromLevel200_DropsTheNodestonesOfTheCurve_AndGrandisNone()
    {
        const double baseRate = 0.00054631; // the rate at level 200: 5380 Nodestones over the kills of 200 -> 250
        Assert.IsTrue(Directory.Exists(Path.Combine(Root, "assets", "mob")), "needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        var mobs = Directory.GetFiles(Path.Combine(Root, "assets", "mob"), "*.json")
            .Select(f => JsonSerializer.Deserialize<MobData>(File.ReadAllText(f))!)
            .Where(m => m.Level >= 200).ToList();
        CollectionAssert.Contains(mobs.Select(m => m.MobId).ToList(), HappyErda);
        foreach (var mob in mobs)
        {
            var table = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{mob.MobId}.json")))!;
            double perKill = table.Items.Where(i => i.Item == ItemData.Nodestone).Sum(i => i.Chance * i.Count);
            double curve = mob.Level >= 260 ? 0 : baseRate * (1 + (Math.Min(mob.Level, 250) - 200) / 50.0);
            Assert.AreEqual(curve, perKill, curve * 0.001, $"mob {mob.MobId}");
        }
    }

    // 9999 V points is the top: at the top a double-click does nothing (the stone stays, the points stay); one below the top it works.
    [TestMethod]
    public void UseVPointItem_AtTheTop_DoesNothing()
    {
        var stone = Defs()[ItemData.Nodestone];
        var hero = new CharaSlot { VPoints = 9999, Use = new Dictionary<int, int> { [ItemData.Nodestone] = 5 } };
        Inventory.Ensure(hero);
        Assert.IsFalse(Progression.UseVPointItem(hero, stone));
        Assert.AreEqual((9999, 5), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
        hero.VPoints = 9998;
        Assert.IsTrue(Progression.UseVPointItem(hero, stone));
        Assert.AreEqual((9999, 4), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
        Assert.IsFalse(Progression.UseVPointItem(hero, stone));
        Assert.AreEqual((9999, 4), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
    }

    // The box's quantity cap: what the bag has, or what the 9999 cap leaves room for (in whole items of the gemstone's points), whichever is less.
    [TestMethod]
    public void MaxVPointUse_IsTheLessOfTheBagAndTheRoomUnder9999()
    {
        var stone = Defs()[ItemData.Nodestone];
        var ultimate = new ItemData { ItemId = 2830630, VPoints = 54 };
        var hero = new CharaSlot { VPoints = 0, Use = new Dictionary<int, int> { [ItemData.Nodestone] = 1000, [ultimate.ItemId] = 500 } };
        Inventory.Ensure(hero);
        Assert.AreEqual(1000, Progression.MaxVPointUse(hero, stone)); // the bag has fewer than the room
        Assert.AreEqual(185, Progression.MaxVPointUse(hero, ultimate)); // 9999 / 54 = 185, the bag has 500
        hero.VPoints = 9900;
        Assert.AreEqual(99, Progression.MaxVPointUse(hero, stone)); // 9999 - 9900
        Assert.AreEqual(1, Progression.MaxVPointUse(hero, ultimate)); // 99 / 54
        hero.VPoints = 9999;
        Assert.AreEqual(0, Progression.MaxVPointUse(hero, stone));
        Assert.AreEqual(0, Progression.MaxVPointUse(new CharaSlot { Use = new Dictionary<int, int>() }, stone)); // an empty bag
    }

    // Using the whole cap: the quantity MaxVPointUse says always works and lands on or under 9999; one more is refused and changes nothing.
    [TestMethod]
    public void UseVPointItem_TheMaxQuantityWorks_OneMoreIsRefused()
    {
        var ultimate = new ItemData { ItemId = 2830630, VPoints = 54 };
        var hero = new CharaSlot { VPoints = 100, Use = new Dictionary<int, int> { [ultimate.ItemId] = 500 } };
        Inventory.Ensure(hero);
        int max = Progression.MaxVPointUse(hero, ultimate); // (9999 - 100) / 54 = 183
        Assert.AreEqual(183, max);
        Assert.IsFalse(Progression.UseVPointItem(hero, ultimate, max + 1));
        Assert.AreEqual((100, 500), (hero.VPoints, Inventory.Count(hero, "use", ultimate.ItemId)));
        Assert.IsTrue(Progression.UseVPointItem(hero, ultimate, max));
        Assert.AreEqual((100 + 183 * 54, 500 - 183), (hero.VPoints, Inventory.Count(hero, "use", ultimate.ItemId)));
        Assert.IsFalse(Progression.UseVPointItem(hero, ultimate, 500)); // more than the bag has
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
