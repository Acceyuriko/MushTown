using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class MapSpineSwitchTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    private static Texture2D FirstPage(MapSpineSet set) =>
        ((Dictionary<string, Texture2D>)typeof(MapSpineSet).GetField("_pages", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(set)!).Values.First();

    // Real map switches (TravelTo -> EnterMap -> LoadMapData/LoadMapTextures) dispose the previous map's pages.
    [TestMethod]
    public void TravelTo_DisposesThePreviousMapSpines()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        MapSpineSet? previous = null;
        Texture2D? previousPage = null;
        foreach (int map in new[] { 410013608, 410013709, 993277350 })
        {
            TestGame.Call(game, "TravelTo", map);
            var current = TestGame.Get<MapSpineSet>(game, "_mapSpines");
            Assert.AreEqual(map, TestGame.Get<MapSession>(game, "_mapSession").Id);
            Assert.IsTrue(current.PageCount > 0, $"map {map} has no pages");
            if (previous != null)
            {
                Assert.AreEqual(0, previous.PageCount, $"map {map}: old pages were not disposed");
                Assert.IsTrue(previousPage!.IsDisposed, $"map {map}: old page texture was not disposed");
            }
            previous = current;
            previousPage = FirstPage(current);
        }
    }
}
