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

    // A spent altar (dark, not fading) refuses a new fade (T-20261221213322 P2-2a): an
    // offering dropped while the body stands must not relight it. After a relight
    // (ResetFade) the next fade starts normally.
    [TestMethod]
    public void AltarFade_SpentReactorDoesNotStartFade()
    {
        var comp = new ReactorComp { FadeAlpha = 0f };

        Assert.IsFalse(comp.StartFadeOut(), "a spent altar starts no fade");
        Assert.AreEqual(0f, comp.FadeLeftMs);
        Assert.AreEqual(0f, comp.FadeAlpha);

        comp.ResetFade(); // a fight ended: the altar relights
        Assert.AreEqual(1f, comp.FadeAlpha);
        Assert.IsTrue(comp.StartFadeOut(), "a lit altar fades as before");
        Assert.AreEqual(ReactorComp.AltarFadeMs, comp.FadeLeftMs);
    }

    // The online optimistic fade's refusal relight keys on the remembered mark, not on
    // the fade still running (P2-2b): a refusal landing after the fade ran out still
    // relights and spends the mark. And a spent altar starts no fade and leaves no mark.
    [TestMethod]
    public void AltarFade_LateRefusalRelightsAndClearsTheMark()
    {
        using var game = GameInBattleMap();
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        var comp = session.Reactors.Single();

        comp.FadeAlpha = 0f; // the altar is already spent (its body stands)
        TestGame.Call(game, "StartAltarFadeOptimistic");
        Assert.AreEqual(0f, comp.FadeLeftMs, "no fade starts on a spent altar");
        Assert.IsFalse(TestGame.Get<bool>(game, "_altarFadeOptimistic"), "no fade, no mark");

        comp.ResetFade();
        TestGame.Call(game, "StartAltarFadeOptimistic");
        Assert.IsTrue(TestGame.Get<bool>(game, "_altarFadeOptimistic"));
        Assert.AreEqual(ReactorComp.AltarFadeMs, comp.FadeLeftMs);

        comp.FadeLeftMs = 0f; // the fade ran out before the refusal landed
        comp.FadeAlpha = 0f;
        TestGame.Call(game, "ApplyDropSpawn", 910001, 10f, 86f, 10f, 86f, "etc", DropKind.Item,
            ItemData.EyeOfFire, 1, 1L, false, null, -1);
        Assert.AreEqual(1f, comp.FadeAlpha, "the late refusal relights the altar");
        Assert.IsFalse(TestGame.Get<bool>(game, "_altarFadeOptimistic"), "the refusal spends the mark");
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
