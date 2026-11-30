using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// R3 (T-20261129214133): the players are objects of the server's world tree (place, away flag, build), and the world ticks with them (Tick(ms)); the old form Tick(ms, players) stays.
[TestClass]
public class PlayersTests
{
    private const string Flat = """[{"X1":0,"Y1":100,"X2":200,"Y2":100,"Layer":0}]""";

    private static MobWorld NewWorld(TempAssets assets)
    {
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100000,"X":20,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1_000_000, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        return world;
    }

    // The players come out in the order their place was first set (that is the order the mobs see them in); a new place after the cash shop goes to the end.
    [TestMethod]
    public void Players_PlacedKeepsTheOrderOfTheFirstPlace_AndAClearedPlayerGoesToTheEnd()
    {
        using var assets = new TempAssets();
        var players = NewWorld(assets).Players;
        players.SetPos(3, 7, 10, 100, true);
        players.SetPos(1, 7, 20, 100, false);
        players.SetPos(2, 8, 30, 100, true);
        players.SetPos(3, 7, 11, 100, true); // moves: the order stays
        CollectionAssert.AreEqual(new[] { 3, 1, 2 }, players.Placed().Select(p => p.id).ToArray());
        Assert.AreEqual((7, 11f, 100f, true), players.TryGetPos(3, out var pos) ? pos : default);
        Assert.IsTrue(players.ClearPos(3));
        Assert.IsFalse(players.ClearPos(3)); // it had none
        Assert.IsFalse(players.TryGetPos(3, out _));
        players.SetPos(3, 7, 12, 100, true);
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, players.Placed().Select(p => p.id).ToArray());
        CollectionAssert.AreEqual(new[] { (1, 7, 20f, 100f), (2, 8, 30f, 100f), (3, 7, 12f, 100f) }, players.Snapshot());
    }

    // Away is its own flag (the cash shop); the build is kept apart from the place; Remove takes all of it.
    [TestMethod]
    public void Players_AwayAndBuild_AreKeptApartFromThePlace_AndRemoveTakesAll()
    {
        using var assets = new TempAssets();
        var players = NewWorld(assets).Players;
        Assert.IsFalse(players.IsAway(5)); // not a player yet
        Assert.IsFalse(players.TryGetBuild(5, out _));
        players.SetBuild(5, Progression.Beginner); // a build before any State
        Assert.IsFalse(players.TryGetPos(5, out _));
        Assert.IsTrue(players.TryGetBuild(5, out var build));
        Assert.AreEqual(Progression.Beginner, build);
        players.SetPos(5, 7, 1, 2, true);
        players.SetAway(5, true);
        Assert.IsTrue(players.IsAway(5));
        Assert.IsTrue(players.ClearPos(5)); // the cash shop takes it off the map; its build stays
        Assert.IsTrue(players.TryGetBuild(5, out _));
        players.SetAway(5, false);
        Assert.IsFalse(players.IsAway(5));
        players.SetPos(5, 7, 1, 2, true);
        players.Remove(5);
        Assert.IsFalse(players.TryGetPos(5, out _));
        Assert.IsFalse(players.TryGetBuild(5, out _));
        Assert.AreEqual(0, players.Placed().Count());
    }

    // Tick(ms) with the players of the world gives what Tick(ms, list) gives with the same list: the same moves, hurts and everything else, tick after tick (a player stands in reach of a mob, one is far).
    [TestMethod]
    public void Tick_WithTheWorldsPlayers_EqualsTickWithTheSameList()
    {
        using var assetsA = new TempAssets();
        using var assetsB = new TempAssets();
        var byTree = NewWorld(assetsA);
        var byList = NewWorld(assetsB);
        byTree.Players.SetPos(1, 7, 100, 100, true);
        byTree.Players.SetPos(2, 7, 18, 100, true);
        byTree.Players.SetPos(3, 9, 0, 0, true);
        var list = new List<(int id, int map, float x, float y)> { (1, 7, 100, 100), (2, 7, 18, 100), (3, 9, 0, 0) };
        int seen = 0;
        for (int t = 0; t < 30; t++)
        {
            var a = byTree.Tick(100);
            seen += a.Moves.Count + a.Hurts.Count;
            var b = byList.Tick(100, list);
            CollectionAssert.AreEqual(b.Moves, a.Moves, $"moves of tick {t}");
            CollectionAssert.AreEqual(b.Hurts, a.Hurts, $"hurts of tick {t}");
        }
        Assert.IsTrue(seen > 0); // the scene does something
    }

    // The tree is the truth for Tick(ms): a player who left the map is no longer seen by the mobs, and one who comes back is.
    [TestMethod]
    public void Tick_ForgetsAPlayerWhoseNoPlaceIsCleared()
    {
        using var assets = new TempAssets();
        var world = NewWorld(assets);
        world.Players.SetPos(1, 7, 100, 100, true);
        Assert.IsTrue(world.Tick(100).Moves.Count > 0); // a player is on the map: its mobs move
        world.Players.ClearPos(1);
        Assert.AreEqual(0, world.Tick(100).Moves.Count); // an empty map sleeps
    }
}
