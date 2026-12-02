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

    private static CharaSlot Chara(int vPoints, params ItemData[] gems)
    {
        var chara = new CharaSlot { VPoints = vPoints, Use = gems.ToDictionary(g => g.ItemId, _ => 10) };
        Inventory.Ensure(chara);
        return chara;
    }

    // The box counts and uses the way the window does: Unlocks first, then the quantity.
    private static bool Use(VMatrixData data, CharaSlot chara, ItemData gem, int count) =>
        Progression.UseVPointItem(chara, gem, count, data.Unlocks(chara, gem));

    [TestMethod]
    public void Amazing_RopeLiftIsOpenFromTheStart_SoItAlwaysGivesItsTwoPoints()
    {
        var data = Data();
        var chara = Chara(0, Amazing);
        Assert.IsFalse(data.Unlocks(chara, Amazing));
        Assert.IsTrue(Use(data, chara, Amazing, 1));
        Assert.IsTrue(Use(data, chara, Amazing, 3));
        Assert.AreEqual((8, 6), (chara.VPoints, Inventory.Count(chara, "use", Amazing.ItemId)));
        Assert.AreEqual(0, chara.OpenedNodes.Count);
    }

    [TestMethod]
    public void MirrorWorld_FirstUseUnlocksTheNodeAndKeepsThePoints_ThenItGivesFive()
    {
        var data = Data();
        var chara = Chara(100, MirrorWorld);
        var node = data.Node(ArachnidReflection);
        Assert.IsTrue(VMatrixData.IsLocked(chara, node));
        Assert.IsTrue(data.Unlocks(chara, MirrorWorld));
        Assert.IsTrue(Use(data, chara, MirrorWorld, 1));
        Assert.AreEqual((100, 9), (chara.VPoints, Inventory.Count(chara, "use", MirrorWorld.ItemId)));
        Assert.IsFalse(VMatrixData.IsLocked(chara, node));
        Assert.IsFalse(data.Unlocks(chara, MirrorWorld));
        Assert.IsTrue(VMatrixData.IsLocked(chara, data.Node(SolarCrest))); // the other gem node stays locked
        Assert.IsTrue(Use(data, chara, MirrorWorld, 1));
        Assert.AreEqual((105, 8), (chara.VPoints, Inventory.Count(chara, "use", MirrorWorld.ItemId)));
    }

    [TestMethod]
    public void UsingSeveralAtOnce_TheFirstUnlocks_TheRestGivePoints()
    {
        var data = Data();
        var chara = Chara(0, MirrorWorld, Mitra);
        Assert.AreEqual(10, Progression.VPointsOf(MirrorWorld, 3, data.Unlocks(chara, MirrorWorld))); // the preview of the box: 2 x 5
        Assert.IsTrue(Use(data, chara, MirrorWorld, 3));
        Assert.AreEqual((10, 7), (chara.VPoints, Inventory.Count(chara, "use", MirrorWorld.ItemId)));
        Assert.IsTrue(chara.OpenedNodes.Contains(ArachnidReflection));
        Assert.IsTrue(Use(data, chara, Mitra, 2)); // Mitra's: 1 unlocks Solar Crest, 1 gives 15
        Assert.AreEqual((25, 8), (chara.VPoints, Inventory.Count(chara, "use", Mitra.ItemId)));
        Assert.IsTrue(chara.OpenedNodes.Contains(SolarCrest));
        Assert.AreEqual(0, Progression.VPointsOf(Mitra, 1, true)); // one gem that only unlocks: no points
    }

    // The unlocking use takes no room under 9999: the box's cap counts it, and 9999 V points do not stop the unlock itself.
    [TestMethod]
    public void The9999Cap_CountsOnlyTheUsesThatGivePoints()
    {
        var data = Data();
        var chara = Chara(9990, MirrorWorld);
        Assert.AreEqual(2, Progression.MaxVPointUse(chara, MirrorWorld, data.Unlocks(chara, MirrorWorld))); // 1 unlock + 1 x 5 (9 points of room)
        Assert.IsFalse(Use(data, chara, MirrorWorld, 3)); // 1 unlock + 2 x 5 = 10 points: over the top
        Assert.AreEqual((9990, 10, 0), (chara.VPoints, Inventory.Count(chara, "use", MirrorWorld.ItemId), chara.OpenedNodes.Count));
        Assert.IsTrue(Use(data, chara, MirrorWorld, 2));
        Assert.AreEqual((9995, 8), (chara.VPoints, Inventory.Count(chara, "use", MirrorWorld.ItemId)));
        var full = Chara(9999, Mitra);
        Assert.AreEqual(1, Progression.MaxVPointUse(full, Mitra, data.Unlocks(full, Mitra)));
        Assert.IsTrue(Use(data, full, Mitra, 1)); // only the unlock
        Assert.AreEqual((9999, 9), (full.VPoints, Inventory.Count(full, "use", Mitra.ItemId)));
        Assert.AreEqual(0, Progression.MaxVPointUse(full, Mitra, data.Unlocks(full, Mitra))); // now it gives 15 and there is no room
    }

    [TestMethod]
    public void ALockedNode_CannotBeRaised_UntilItsGemOpensIt()
    {
        var data = Data();
        var chara = Chara(500, MirrorWorld);
        var node = data.Node(ArachnidReflection);
        Assert.IsFalse(data.TryUpgrade(chara, node, 1));
        Assert.IsFalse(data.CanRaise(chara, node, 0));
        Assert.AreEqual((500, 0), (chara.VPoints, VMatrixData.Level(chara, node)));
        Assert.IsTrue(data.TryUpgrade(chara, data.Node(RopeLift), 1)); // an open node is raised as before
        Use(data, chara, MirrorWorld, 1);
        Assert.IsTrue(data.TryUpgrade(chara, node, 1));
        Assert.AreEqual(1, VMatrixData.Level(chara, node));
        chara.Mesos = 10_000_000;
        data.ResetMeso = 10_000_000;
        Assert.IsTrue(data.TryReset(chara));
        Assert.IsFalse(VMatrixData.IsLocked(chara, node)); // a reset does not lock it again
    }

    [TestMethod]
    public void TheUnlockedNodes_SurviveTheSave()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            Assert.AreEqual(0, chara.OpenedNodes.Count);
            chara.OpenedNodes.Add(ArachnidReflection);
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            CollectionAssert.AreEquivalent(new[] { ArachnidReflection }, loaded.OpenedNodes.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A new character has Amazing, Experience, Skill and Ultimate (one each); Mirror World and Mitra's come from Bosses and are not given.
    [TestMethod]
    public void CreateChara_HasFourGemstones_NotMirrorWorldOrMitras()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        CollectionAssert.AreEquivalent(new[] { 2436037, 2439279, 2435770, 2830630 }, SaveStore.NewCharaGemstones);
        foreach (int gem in SaveStore.NewCharaGemstones)
            Assert.AreEqual(1, Inventory.Count(chara, "use", gem), $"gemstone {gem}");
        Assert.AreEqual(0, Inventory.Count(chara, "use", MirrorWorld.ItemId));
        Assert.AreEqual(0, Inventory.Count(chara, "use", Mitra.ItemId));
        Assert.AreEqual(0, Inventory.Count(chara, "use", 2438412)); // the other Mirror World item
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
