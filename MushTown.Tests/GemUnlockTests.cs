using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

// The gems that open a node (T-20261202162013, C3b): the first use of a gem with an openCore unlocks that node when it is still locked (a GemOnly node a gem has not opened), and gives no V points;
// every other use gives the gem's V points. Amazing's node (Rope Lift) is open from the start, so Amazing always gives its 2 points.
[TestClass]
public class GemUnlockTests
{
    private const int RopeLift = 10000000, ArachnidReflection = 10000024, SolarCrest = 10000031;
    private static readonly ItemData Amazing = new() { ItemId = 2436037, VPoints = 2, OpenCore = RopeLift };
    private static readonly ItemData MirrorWorld = new() { ItemId = 2438411, VPoints = 5, OpenCore = ArachnidReflection };
    private static readonly ItemData Mitra = new() { ItemId = 2632972, VPoints = 15, OpenCore = SolarCrest };

    private static VMatrixData Data()
    {
        var data = new VMatrixData
        {
            Group = 212,
            SkillCost = new() { new() { Upto = 1, Cost = 7 }, new() { Upto = 10, Cost = 4 }, new() { Upto = 20, Cost = 6 }, new() { Upto = 30, Cost = 9 } },
            BoostCost = new() { new() { Upto = 40, Cost = 1 } },
        };
        data.Nodes.Add(new VNode { Id = RopeLift, Kind = NodeKind.Common, MaxLevel = 30 });
        data.Nodes.Add(new VNode { Id = ArachnidReflection, Kind = NodeKind.Common, MaxLevel = 30, GemOnly = true });
        data.Nodes.Add(new VNode { Id = SolarCrest, Kind = NodeKind.Common, MaxLevel = 30, GemOnly = true });
        return data;
    }

    private static CharaSlot Hero(int vPoints, params ItemData[] gems)
    {
        var hero = new CharaSlot { VPoints = vPoints, Use = gems.ToDictionary(g => g.ItemId, _ => 10) };
        Inventory.Ensure(hero);
        return hero;
    }

    // The box counts and uses the way the window does: Unlocks first, then the quantity.
    private static bool Use(VMatrixData data, CharaSlot hero, ItemData gem, int count) =>
        Progression.UseVPointItem(hero, gem, count, data.Unlocks(hero, gem));

    [TestMethod]
    public void Amazing_RopeLiftIsOpenFromTheStart_SoItAlwaysGivesItsTwoPoints()
    {
        var data = Data();
        var hero = Hero(0, Amazing);
        Assert.IsFalse(data.Unlocks(hero, Amazing));
        Assert.IsTrue(Use(data, hero, Amazing, 1));
        Assert.IsTrue(Use(data, hero, Amazing, 3));
        Assert.AreEqual((8, 6), (hero.VPoints, Inventory.Count(hero, "use", Amazing.ItemId)));
        Assert.AreEqual(0, hero.OpenedNodes.Count);
    }

    [TestMethod]
    public void MirrorWorld_FirstUseUnlocksTheNodeAndKeepsThePoints_ThenItGivesFive()
    {
        var data = Data();
        var hero = Hero(100, MirrorWorld);
        var node = data.Node(ArachnidReflection);
        Assert.IsTrue(VMatrixData.IsLocked(hero, node));
        Assert.IsTrue(data.Unlocks(hero, MirrorWorld));
        Assert.IsTrue(Use(data, hero, MirrorWorld, 1));
        Assert.AreEqual((100, 9), (hero.VPoints, Inventory.Count(hero, "use", MirrorWorld.ItemId)));
        Assert.IsFalse(VMatrixData.IsLocked(hero, node));
        Assert.IsFalse(data.Unlocks(hero, MirrorWorld));
        Assert.IsTrue(VMatrixData.IsLocked(hero, data.Node(SolarCrest))); // the other gem node stays locked
        Assert.IsTrue(Use(data, hero, MirrorWorld, 1));
        Assert.AreEqual((105, 8), (hero.VPoints, Inventory.Count(hero, "use", MirrorWorld.ItemId)));
    }

    [TestMethod]
    public void UsingSeveralAtOnce_TheFirstUnlocks_TheRestGivePoints()
    {
        var data = Data();
        var hero = Hero(0, MirrorWorld, Mitra);
        Assert.AreEqual(10, Progression.VPointsOf(MirrorWorld, 3, data.Unlocks(hero, MirrorWorld))); // the preview of the box: 2 x 5
        Assert.IsTrue(Use(data, hero, MirrorWorld, 3));
        Assert.AreEqual((10, 7), (hero.VPoints, Inventory.Count(hero, "use", MirrorWorld.ItemId)));
        Assert.IsTrue(hero.OpenedNodes.Contains(ArachnidReflection));
        Assert.IsTrue(Use(data, hero, Mitra, 2)); // Mitra's: 1 unlocks Solar Crest, 1 gives 15
        Assert.AreEqual((25, 8), (hero.VPoints, Inventory.Count(hero, "use", Mitra.ItemId)));
        Assert.IsTrue(hero.OpenedNodes.Contains(SolarCrest));
        Assert.AreEqual(0, Progression.VPointsOf(Mitra, 1, true)); // one gem that only unlocks: no points
    }

    // The unlocking use takes no room under 9999: the box's cap counts it, and 9999 V points do not stop the unlock itself.
    [TestMethod]
    public void The9999Cap_CountsOnlyTheUsesThatGivePoints()
    {
        var data = Data();
        var hero = Hero(9990, MirrorWorld);
        Assert.AreEqual(2, Progression.MaxVPointUse(hero, MirrorWorld, data.Unlocks(hero, MirrorWorld))); // 1 unlock + 1 x 5 (9 points of room)
        Assert.IsFalse(Use(data, hero, MirrorWorld, 3)); // 1 unlock + 2 x 5 = 10 points: over the top
        Assert.AreEqual((9990, 10, 0), (hero.VPoints, Inventory.Count(hero, "use", MirrorWorld.ItemId), hero.OpenedNodes.Count));
        Assert.IsTrue(Use(data, hero, MirrorWorld, 2));
        Assert.AreEqual((9995, 8), (hero.VPoints, Inventory.Count(hero, "use", MirrorWorld.ItemId)));
        var full = Hero(9999, Mitra);
        Assert.AreEqual(1, Progression.MaxVPointUse(full, Mitra, data.Unlocks(full, Mitra)));
        Assert.IsTrue(Use(data, full, Mitra, 1)); // only the unlock
        Assert.AreEqual((9999, 9), (full.VPoints, Inventory.Count(full, "use", Mitra.ItemId)));
        Assert.AreEqual(0, Progression.MaxVPointUse(full, Mitra, data.Unlocks(full, Mitra))); // now it gives 15 and there is no room
    }

    [TestMethod]
    public void ALockedNode_CannotBeRaised_UntilItsGemOpensIt()
    {
        var data = Data();
        var hero = Hero(500, MirrorWorld);
        var node = data.Node(ArachnidReflection);
        Assert.IsFalse(data.TryUpgrade(hero, node, 1));
        Assert.IsFalse(data.CanRaise(hero, node, 0));
        Assert.AreEqual((500, 0), (hero.VPoints, VMatrixData.Level(hero, node)));
        Assert.IsTrue(data.TryUpgrade(hero, data.Node(RopeLift), 1)); // an open node is raised as before
        Use(data, hero, MirrorWorld, 1);
        Assert.IsTrue(data.TryUpgrade(hero, node, 1));
        Assert.AreEqual(1, VMatrixData.Level(hero, node));
        hero.Mesos = 10_000_000;
        data.ResetMeso = 10_000_000;
        Assert.IsTrue(data.TryReset(hero));
        Assert.IsFalse(VMatrixData.IsLocked(hero, node)); // a reset does not lock it again
    }

    [TestMethod]
    public void TheUnlockedNodes_SurviveTheSave()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var hero = store.CreateHero(0, 0, "hero", 210);
            Assert.AreEqual(0, hero.OpenedNodes.Count);
            hero.OpenedNodes.Add(ArachnidReflection);
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            CollectionAssert.AreEquivalent(new[] { ArachnidReflection }, loaded.OpenedNodes.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A new hero has Amazing, Experience, Skill and Ultimate (one each); Mirror World and Mitra's come from Bosses and are not given.
    [TestMethod]
    public void CreateHero_HasFourGemstones_NotMirrorWorldOrMitras()
    {
        var hero = new SaveStore().CreateHero(0, 0, "hero", 210);
        CollectionAssert.AreEquivalent(new[] { 2436037, 2439279, 2435770, 2830630 }, SaveStore.NewHeroGemstones);
        foreach (int gem in SaveStore.NewHeroGemstones)
            Assert.AreEqual(1, Inventory.Count(hero, "use", gem), $"gemstone {gem}");
        Assert.AreEqual(0, Inventory.Count(hero, "use", MirrorWorld.ItemId));
        Assert.AreEqual(0, Inventory.Count(hero, "use", Mitra.ItemId));
        Assert.AreEqual(0, Inventory.Count(hero, "use", 2438412)); // the other Mirror World item
    }

    // The exported data (needs assets): exactly the two Boss nodes are GemOnly, each is the openCore of a gem group, Amazing opens Rope Lift (not GemOnly) and the animations are the WZ animationIDs.
    [TestMethod]
    public void TheExportedData_GemOnlyAreTheTwoBossNodes_AndTheGemsCarryOpenCoreAndAnimation()
    {
        string assets = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");
        Assert.IsTrue(Directory.Exists(assets), "needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        var data = VMatrixData.Load(Path.Combine(assets, "vmatrix.json"));
        CollectionAssert.AreEquivalent(new[] { ArachnidReflection, SolarCrest }, data.Nodes.Where(n => n.GemOnly).Select(n => n.Id).ToArray());
        Assert.IsTrue(data.Nodes.Where(n => n.GemOnly).All(n => n.LockedDesc.Contains("Unlocked through")));
        ItemData Def(int id) => JsonSerializer.Deserialize<ItemData>(File.ReadAllText(Path.Combine(assets, "item", $"{id}.json")))!;
        Assert.AreEqual((RopeLift, 0), (Def(2436037).OpenCore, Def(2436037).GemAnim));
        Assert.AreEqual((ArachnidReflection, 1), (Def(2438411).OpenCore, Def(2438411).GemAnim));
        Assert.AreEqual((ArachnidReflection, 1), (Def(2438412).OpenCore, Def(2438412).GemAnim));
        Assert.AreEqual((SolarCrest, 3), (Def(2632972).OpenCore, Def(2632972).GemAnim));
        Assert.AreEqual((0, 2), (Def(2439279).OpenCore, Def(2439279).GemAnim));
        Assert.AreEqual((0, 0), (Def(ItemData.Nodestone).OpenCore, Def(ItemData.Nodestone).GemAnim));
    }
}
