using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261223194333: the side platforms of the Zakum map are hidden at load and put back by the flame. A game (not a --shot, which
// loads a picture on its first draw) must have their pictures loaded while they are still hidden, or they stand invisible.
[TestClass]
public sealed class ZakumPlatformArtTests
{
    private static MushTownGame Game()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); !File.Exists(Path.Combine(d.FullName, "assets", "maps", "280030000.json")); d = d.Parent!)
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        UiWindow.List.Clear();
        var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        try
        {
            TestGame.EmptyInput(game);
            game.RunOneFrame();
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    [TestMethod]
    public void BattleMap_HasTheHiddenPlatformPicturesLoaded()
    {
        using var game = Game();

        TestGame.Call(game, "TravelTo", 280030000);
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        var entry = (List<string>)TestGame.Call(game, "EntryTextures")!; // what the loading screen and a CLI launch load, platforms hidden
        session.SetPlatforms(true); // the flame stands

        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        var images = session.Map.Objs.Select(o => o.Image).Where(i => i != "").Distinct().ToList();
        Assert.IsTrue(images.Any(i => i.EndsWith("foothold/1.png")), "the platform objs are back");
        Assert.AreEqual("", string.Join(", ", images.Where(i => !textures.ContainsKey(i))), "not loaded by the map change");
        Assert.AreEqual("", string.Join(", ", images.Except(entry)), "not in the entry list");
    }

    // Leaving to the character screen while the flame stands keeps the map loaded, and the next entry does not reload it: the side platforms go with the leave.
    [TestMethod]
    public void ToChars_TakesTheSidePlatformsAway()
    {
        using var game = Game();
        TestGame.Get<CharaSession>(game, "_session").Save = new SaveData(); // the character screen reads its slots
        TestGame.Call(game, "TravelTo", 280030000);
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        int Platforms() => session.Map.Footholds.Count(f => f.Layer == ZakumPlatforms.Layer);
        session.SetPlatforms(true); // the flame stands
        Assert.AreEqual(18, Platforms());

        TestGame.Call(game, "ToChars");
        Assert.AreEqual(0, Platforms());
    }
}
