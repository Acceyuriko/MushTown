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
        Assert.AreEqual(3, Inventory.Used(hero, "use")); // two potions and the Nodestone: one cell each
    }

    // One double-click: a Nodestone leaves the bag and the hero has one more V point; the save keeps both numbers.
    [TestMethod]
    public void DoubleClick_GivesOneVPoint_TakesOneStone_AndTheSaveKeepsIt()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var hero = store.CreateHero(0, 0, "hero", 210);
            int cell = Enumerable.Range(0, Inventory.Capacity).First(i => Inventory.SlotId(hero, "use", i) == ItemData.Nodestone);
            var hand = new CarryHand();
            hand.Click(hero, "use", ItemData.Nodestone, Defs(), 100, 100, 1000, cell);
            Assert.AreEqual(HandAct.VPointAdded, hand.Click(hero, "use", ItemData.Nodestone, Defs(), 100, 100, 1200, cell));
            Assert.AreEqual((1, 999), (hero.VPoints, Inventory.Count(hero, "use", ItemData.Nodestone)));
            Assert.IsTrue(hand.Empty);
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual((1, 999), (loaded.VPoints, Inventory.Count(loaded, "use", ItemData.Nodestone)));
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
}
