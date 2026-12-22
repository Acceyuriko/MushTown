using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class MapSpineClientTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    // The map JSON keeps both doors, and the loader drops only the hidden
    // default object (WestOpen), keeping the closed door (WestClose).
    [TestMethod]
    public void Map410013709_LoaderSkipsTheHiddenDoor()
    {
        string assets = AssetsDir();
        var raw = JsonSerializer.Deserialize<MapData>(
            File.ReadAllText(Path.Combine(assets, "maps", "410013709.json")))!;
        Assert.IsTrue(raw.Objs.Any(o => o.Tags == "WestOpen" && o.Hide));
        Assert.IsTrue(raw.Objs.Any(o => o.Tags == "WestClose" && !o.Hide));

        var loaded = MapLoader.Load(assets, 410013709).Map;
        Assert.IsFalse(loaded.Objs.Any(o => o.Hide), "no hidden object is drawn");
        Assert.IsFalse(loaded.Objs.Any(o => o.Tags == "WestOpen"));
        Assert.IsTrue(loaded.Objs.Any(o => o.Tags == "WestClose"));
        Assert.AreEqual(raw.Objs.Count(o => !o.Hide), loaded.Objs.Count);
    }

    // Only the two marked 410013608 rigs get a random starting time; all
    // other rigs stay at 0, and the two marked rigs do not get the same time.
    [TestMethod]
    public void Map410013608_RandomStartAppliesOnlyToMarkedRigs()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "TravelTo", 410013608);

        var session = TestGame.Get<MapSession>(game, "_mapSession");
        var set = TestGame.Get<MapSpineSet>(game, "_mapSpines");
        var marked = session.Map.Backs.Where(b => b.RandomStart).Select(b => b.Spine!)
            .Concat(session.Map.Objs.Where(o => o.RandomStart).Select(o => o.Spine!)).ToList();
        Assert.AreEqual(2, marked.Count);
        var all = session.Map.Backs.Select(b => b.Spine).Concat(session.Map.Objs.Select(o => o.Spine))
            .OfType<string>().Distinct().ToList();
        foreach (string rel in all)
        {
            double start = set.StartMs(rel);
            if (marked.Contains(rel))
            {
                var data = session.Spines[rel];
                double duration = data.Slots[0].Frames.Count * 1000.0 / data.Fps;
                Assert.IsTrue(start >= 0 && start < duration, $"{rel}: start {start} outside 0..{duration}");
            }
            else Assert.AreEqual(0, start, $"{rel} is not marked and must keep time 0");
        }
        Assert.AreNotEqual(set.StartMs(marked[0]), set.StartMs(marked[1]));
    }
}
