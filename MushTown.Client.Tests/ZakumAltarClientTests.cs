using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261220213445: the Chaos battle map loads its altar reactor: the exported data, the
// live comp that ticks and draws it, and the preload list the first frame loads from.
[TestClass]
public sealed class ZakumAltarClientTests
{
    private const int Battle = 280030000;

    private static MushTownGame GameInBattleMap()
    {
        var game = TestGame.Loaded("zakum-altar.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", Battle);
        return game;
    }

    [TestMethod]
    public void BattleMap_LoadsTheAltarReactor()
    {
        using var game = GameInBattleMap();
        var session = TestGame.Get<MapSession>(game, "_mapSession");

        var altar = session.Map.Reactors.Single();
        Assert.AreEqual(2111101, altar.Id);
        Assert.AreEqual(10, altar.X);
        Assert.AreEqual(60, altar.Y);
        Assert.AreEqual(ItemData.EyeOfFire, altar.ItemId);
        Assert.AreEqual(1, altar.Count);
        Assert.IsTrue(altar.Contains(10, 86), "the ground at the altar is inside the event box");
        Assert.IsFalse(altar.Contains(-400, 86));

        var comp = session.Reactors.Single();
        Assert.AreSame(altar, comp.Reactor);
        CollectionAssert.AreEqual(new[] { 100 }, comp.Delays);
        Assert.AreEqual(0, comp.Frame);

        var frame = altar.Frames.Single();
        Assert.AreEqual("reactor/2111101/x.png", frame.Image);
        string assets = TestGame.Get<string>(game, "_assetsDir");
        Assert.IsTrue(File.Exists(Path.Combine(assets, frame.Image)), "the altar art is exported");

        // The first-frame preload enumeration carries the altar art, so live play loads it
        // with the rest of the map instead of falling back to the 1x1 placeholder.
        var entry = (List<string>)TestGame.Call(game, "EntryTextures")!;
        Assert.IsTrue(entry.Contains(frame.Image), "the preload enumeration carries the altar art");
    }

    // A map without reactors loads with an empty list and no comps (every other map).
    [TestMethod]
    public void TownMap_HasNoReactors()
    {
        using var game = TestGame.Loaded("zakum-altar-town.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 10000);
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        Assert.AreEqual(0, session.Map.Reactors.Count);
        Assert.AreEqual(0, session.Reactors.Count);
    }
}
