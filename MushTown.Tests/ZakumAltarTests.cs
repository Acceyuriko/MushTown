using System.Reflection;
using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261220213445: the Chaos Zakum altar on 280030000. A drop of one Eye of Fire (ETC)
// with the sender's feet inside the reactor's event box is consumed and fires the altar
// (MobWorld.TryAltarSacrifice); every other drop stays an ordinary ground drop.
[TestClass]
public sealed class ZakumAltarTests
{
    private const int Battle = 280030000;
    private const string Flat = """[{"X1":-1000,"Y1":86,"X2":1000,"Y2":86,"Layer":0}]""";

    // Reactor 2111101 as the exporter writes it (WZ: x=10, y=60, lt -183,-30, rb 201,88).
    private const string Altar = """[{"Id":2111101,"Name":"boss","X":10,"Y":60,"Flip":false,"ItemId":4001017,"Count":1,"LtX":-183,"LtY":-30,"RbX":201,"RbY":88,"Frames":[{"Image":"reactor/2111101/x.png","Dx":-226,"Dy":-29,"Delay":100}]}]""";

    private static void AddAltarMap(TempAssets assets)
    {
        // bossMobId: the real 280030000 carries it (8800102), and since T-20261220213446
        // r1 P-1 a map with no BossMobId never fires its altar at all. The fight
        // set's mob data is here too: the judge trial-reads the body, the eight
        // arms, their petrified revive targets and the five statues before a hit
        // (T-20261220213447's review), and a fired sacrifice summons the fight.
        assets.AddMap(Battle, "[]", Flat, reactorsJson: Altar, bossMobId: 8800102);
        assets.AddMob(8800102, 56700000000L, boss: true);
        for (int i = 0; i < 8; i++)
            assets.AddMob(8800103 + i, 10500000000L, boss: true, revive: 8800130 + i);
        for (int i = 0; i < 8; i++)
            assets.AddMob(8800130 + i, 5000000, boss: true);
        for (int i = 0; i < 5; i++)
            assets.AddMob(8800111 + i, 1000000000L, boss: true);
        assets.AddMob(8800117, 1000000000L, revive: 8800120); // the flame and its revive stage + the wall (T-20261220213448): the judge trial-reads them too
        assets.AddMob(8800120, 5000000, boss: true);
        assets.AddMob(8800118, 5000000, boss: true);
        assets.AddItem(ItemData.EyeOfFire);
        assets.AddItem(2000002);
    }

    private static MobWorld WorldWithAltar(TempAssets assets)
    {
        AddAltarMap(assets);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        return world;
    }

    // A valid sacrifice fires once; the next identical drop is ordinary again.
    [TestMethod]
    public void Sacrifice_FiresOnce()
    {
        using var assets = new TempAssets();
        var world = WorldWithAltar(assets);
        Assert.IsFalse(world.AltarSummoned(Battle));
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        Assert.IsTrue(world.AltarSummoned(Battle));
        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1),
            "a fired altar never fires twice");
    }

    // Wrong item, wrong bag, wrong count and outside the box eat nothing and mark nothing:
    // after all of them a valid drop still fires.
    [TestMethod]
    public void Sacrifice_OnlyTheExactDropFires()
    {
        using var assets = new TempAssets();
        var world = WorldWithAltar(assets);
        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", 2000002, 1), "another item");
        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "use", ItemData.EyeOfFire, 1), "the USE bag");
        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "", ItemData.EyeOfFire, 1), "mesos");
        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 2), "two at once");
        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 0), "zero");
        Assert.IsFalse(world.TryAltarSacrifice(Battle, -400, 86, "etc", ItemData.EyeOfFire, 1), "outside the box");
        Assert.IsFalse(world.AltarSummoned(Battle), "no failed drop marked the altar");
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        Assert.IsTrue(world.AltarSummoned(Battle));
    }

    // The event box edges are inclusive (x: 10-183..10+201, y: 60-30..60+88).
    [TestMethod]
    public void Sacrifice_BoxEdgesAreInclusive()
    {
        foreach (var (x, y, inside) in new[] { (-173f, 60f, true), (-174f, 60f, false), (211f, 60f, true), (212f, 60f, false), (10f, 30f, true), (10f, 29f, false), (10f, 148f, true), (10f, 149f, false) })
        {
            using var assets = new TempAssets();
            var world = WorldWithAltar(assets);
            Assert.AreEqual(inside, world.TryAltarSacrifice(Battle, x, y, "etc", ItemData.EyeOfFire, 1), $"({x},{y})");
        }
    }

    // A map with no reactor never fires, whatever is dropped where.
    [TestMethod]
    public void Sacrifice_MapWithoutReactorNeverFires()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, "[]", Flat);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        Assert.IsFalse(world.TryAltarSacrifice(7, 10, 86, "etc", ItemData.EyeOfFire, 1));
        Assert.IsFalse(world.AltarSummoned(7));
    }

    // The exported battle map carries the altar exactly as WZ stores it.
    [TestMethod]
    public void ExportedBattleMap_HasTheAltarReactor()
    {
        string? root = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "assets", "maps", "280030000.json"))) { root = d.FullName; break; }
        if (root == null) Assert.Fail("no exported assets above the test output: run `zakum` first");

        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(root!, "assets", "maps", "280030000.json")))!;
        var altar = map.Reactors.Single();
        Assert.AreEqual(2111101, altar.Id);
        Assert.AreEqual("boss", altar.Name);
        Assert.AreEqual(10, altar.X);
        Assert.AreEqual(60, altar.Y);
        Assert.IsFalse(altar.Flip);
        Assert.AreEqual(ItemData.EyeOfFire, altar.ItemId);
        Assert.AreEqual(1, altar.Count);
        Assert.AreEqual(-183, altar.LtX);
        Assert.AreEqual(-30, altar.LtY);
        Assert.AreEqual(201, altar.RbX);
        Assert.AreEqual(88, altar.RbY);
        Assert.IsTrue(altar.Contains(10, 86));
        Assert.IsFalse(altar.Contains(-400, 86));
        var frame = altar.Frames.Single();
        Assert.AreEqual("reactor/2111101/x.png", frame.Image);
        Assert.AreEqual(-226, frame.Dx);
        Assert.AreEqual(-29, frame.Dy);
        Assert.IsTrue(frame.Delay > 0);
        Assert.IsTrue(File.Exists(Path.Combine(root!, "assets", frame.Image)), "the altar art is exported");
    }

    // End to end over the wire: wrong drops land on the ground as usual, the exact
    // sacrifice reaches nobody (it is eaten), and from then on drops are ordinary again.
    [TestMethod]
    public void Loopback_OnDropItem_AltarEatsOnlyTheSacrifice()
    {
        using var assets = new TempAssets();
        AddAltarMap(assets);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);
        b.SendState(Battle, 12, 86, Net.ActStand, 0, false);
        WaitTake(a);

        // Another item at the altar: an ordinary drop.
        Assert.IsTrue(a.SendDropItem(2000002, 1, "etc", sacrifice: true));
        var potion = WaitDrop(b);
        Assert.IsTrue(potion.Spawn && potion.Id == 2000002, "another item stays a ground drop");
        Assert.AreEqual(2000002, WaitDrop(a).Id); // the sender sees his own drop too; drain both queues

        // Two Eyes at once: an ordinary pile, nothing eaten.
        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 2, "etc", sacrifice: true));
        var pile = WaitDrop(b);
        Assert.IsTrue(pile.Spawn && pile.Id == ItemData.EyeOfFire && pile.Count == 2, "two at once stay a ground drop");
        Assert.AreEqual(ItemData.EyeOfFire, WaitDrop(a).Id);

        // The exact sacrifice: no drop for anybody, and the altar is marked fired.
        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        AssertNoDrop(b);
        AssertNoDrop(a);
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        Assert.IsTrue(mobs.AltarSummoned(Battle));

        // Once fired, the same drop is ordinary again.
        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        var again = WaitDrop(b);
        Assert.IsTrue(again.Spawn && again.Id == ItemData.EyeOfFire && again.Count == 1);
    }

    // The same Eye dropped outside the box is an ordinary drop and fires nothing.
    [TestMethod]
    public void Loopback_EyeOutsideTheBox_StaysAGroundDrop()
    {
        using var assets = new TempAssets();
        AddAltarMap(assets);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(Battle, -400, 86, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);

        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        var drop = WaitDrop(b);
        Assert.IsTrue(drop.Spawn);
        Assert.AreEqual(ItemData.EyeOfFire, drop.Id);
        Assert.AreEqual(-400f, drop.X);
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        Assert.IsFalse(mobs.AltarSummoned(Battle));
    }

    // An unflagged drop (a put-back: the sacrificed flag byte is 0) never feeds the judge,
    // even with the sender inside the box and the exact item and count.
    [TestMethod]
    public void Loopback_UnflaggedEyeInTheBox_StaysAGroundDrop()
    {
        using var assets = new TempAssets();
        AddAltarMap(assets);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);

        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc")); // sacrifice flag 0: a put-back
        var drop = WaitDrop(b);
        Assert.IsTrue(drop.Spawn);
        Assert.AreEqual(ItemData.EyeOfFire, drop.Id);
        Assert.AreEqual(1, drop.Count);
        Assert.AreEqual(10f, drop.X);
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        Assert.IsFalse(mobs.AltarSummoned(Battle), "an unflagged drop never fires the altar");
    }

    private static RemoteEvent WaitTake(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a net event");
        throw new InvalidOperationException("unreachable");
    }

    private static DropEvent WaitDrop(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeDrop(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a drop event");
        throw new InvalidOperationException("unreachable");
    }

    private static void AssertNoDrop(NetClient client)
    {
        Thread.Sleep(300);
        Assert.IsFalse(client.TryTakeDrop(out var stray), $"a drop event arrived that should not have: {stray}");
    }
}
