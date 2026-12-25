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
        try
        {
            TestGame.Call(game, "LoadQuestData");
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", Battle);
            return game;
        }
        catch { game.Dispose(); throw; }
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

    // The eaten Eye's ground shadow (T-20261221230603): it lies at the drop point for
    // 1 s (half-transparent at 0.5 s, gone at 1 s, swept from the world), and a refused
    // ordinary Eye landing in the altar box replaces it (the real drop takes its place).
    [TestMethod]
    public void EyeShadow_FadesAndTheRefusalDropReplacesIt()
    {
        using var game = GameInBattleMap();
        var shadows = TestGame.Get<List<SacrificeShadow>>(game, "_sacrificeShadows");

        TestGame.Call(game, "SpawnSacrificeShadow", ItemData.EyeOfFire, 10f, 86f);
        Assert.AreEqual(1, shadows.Count);
        var shadow = shadows[0];
        shadow.Update(0.5f);
        Assert.AreEqual(0.5f, shadow.Alpha, 0.001f, "half-way through the 1 s ground fade");
        Assert.IsFalse(shadow.Owner.Dead);
        shadow.Update(0.5f);
        Assert.IsTrue(shadow.Owner.Dead, "gone at 1 s");
        TestGame.Call(game, "CollectDeadShadows");
        Assert.AreEqual(0, shadows.Count, "the sweep takes the finished shadow");

        TestGame.Call(game, "SpawnSacrificeShadow", ItemData.EyeOfFire, 10f, 86f);
        Assert.AreEqual(1, shadows.Count);
        TestGame.Call(game, "ApplyDropSpawn", 910001, 10f, 86f, 10f, 86f, "etc", DropKind.Item,
            ItemData.EyeOfFire, 1, 1L, false, null, -1);
        Assert.AreEqual(0, shadows.Count, "the refused real drop replaces the shadow");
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

    // The fly-only statues (8800112..8800115) have no move action (8800113: fly,
    // attack1, hit1, die1 — its idle is fly): a Move onto the view, a bind on it, and a
    // missing action outright fall back to the idle frames instead of throwing
    // (the statue-wander crash, T-20261222100913).
    [TestMethod]
    public void FlyOnlyStatue_MoveBindAndMissingAction_FallBackToIdle()
    {
        using var game = GameInBattleMap();
        TestGame.Call(game, "ApplySpawn", 900060, 8800113, 100f, 86f, 1000L, 1000L);
        var art = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[900060];
        var fly = art.Data.Actions.Single(a => a.Name == "fly").Frames;
        Assert.AreEqual("fly", art.Action, "spawned on its fly idle");

        TestGame.Call(game, "ApplyMove", 900060, 130f, 86f, true); // a moved place asks for move
        Assert.AreEqual("move", art.Action, "the pose name stays move, so ApplyMove does not re-ask every tick");
        Assert.AreSame(fly, art.Frames, "no move action: the idle frames play");

        art.SetBound(true); // this mob has hit1: the bind takes it without throwing
        Assert.IsTrue(art.Bound);
        art.SetBound(false);

        art.SetAction("stand"); // missing outright: the idle frames, no throw
        Assert.AreSame(fly, art.Frames, "a missing action falls back to the idle frames");
    }

    // The Pachu (8800116) has both stand and fly: as spawned it shows stand, a Move that goes somewhere shows its flight, and a short hang keeps it.
    [TestMethod]
    public void Pachu_MovesInItsFlyFrames()
    {
        using var game = GameInBattleMap();
        TestGame.Call(game, "ApplySpawn", 900061, 8800116, 100f, -14f, 1000L, 1000L);
        var art = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[900061];
        Assert.AreEqual("stand", art.Action);

        for (int i = 0; i < 3; i++) TestGame.Call(game, "ApplyMove", 900061, 130f, -14f, true); // one move there, then two still ones
        Assert.AreEqual("move", art.Action);
        Assert.AreSame(art.Data.Actions.Single(a => a.Name == "fly").Frames, art.Frames);
    }
}
