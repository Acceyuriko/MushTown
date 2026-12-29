using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The server's pet pickup (T-20261215142552): its own wider box, the owner check and the unchanged 60 s expiry.
[TestClass]
public sealed class PetPickupServerTests
{
    private const string Flat = """[{"X1":0,"Y1":100,"X2":200,"Y2":100,"Layer":0}]""";

    private static (MobWorld World, MobWorld.Drop Item) WorldWithItem(TempAssets assets, int itemId = 2000002)
    {
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        assets.AddDrops(100000, "[]", 1, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.BonusDrops = (_, _) => new List<(int kind, int id, int count, long amount)> { (DropKind.Item, itemId, 1, 0) };
        world.Strike(7, 60, 100, true, new Random(0), Progression.Beginner, attacker: 7);
        return (world, world.DropsOn(7).Single(d => d.Kind == DropKind.Item));
    }

    [TestMethod]
    public void PickupPet_RejectsAllTimeBalls_OnlyOneManualTakePerUid()
    {
        foreach (int id in PapulatusData.ConsumeItemIds)
        {
            using var assets = new TempAssets();
            assets.AddItem(id, 50);
            var (world, item) = WorldWithItem(assets, id);
            Assert.AreEqual(7, item.Owner);
            Assert.IsNull(world.PickupPet(item.Uid, 7, item.X, item.Y, 7));
            Assert.AreEqual(id, world.Pickup(item.Uid, 7, item.X, item.Y)!.Id);
            Assert.IsNull(world.Pickup(item.Uid, 7, item.X, item.Y));
        }
    }

    [TestMethod]
    public void PickupPet_OnlyTheOwner_AndOnlyAMonsterDrop()
    {
        using var assets = new TempAssets();
        var (world, item) = WorldWithItem(assets);
        Assert.AreEqual(7, item.Owner);
        Assert.IsNull(world.PickupPet(item.Uid, 8, item.X, item.Y, 7), "another map");
        Assert.IsNull(world.PickupPet(item.Uid, 7, item.X, item.Y, 8), "another player's pet");
        Assert.AreEqual(2, world.DropsOn(7).Count, "a miss leaves the drop");
        Assert.IsNotNull(world.PickupPet(item.Uid, 7, item.X, item.Y, 7));
        Assert.IsNull(world.PickupPet(item.Uid, 7, item.X, item.Y, 7), "already taken");

        var own = world.DropItem(7, item.X, item.Y, "use", DropKind.Item, 2000002, 1);
        Assert.AreEqual(-1, own.Owner);
        Assert.IsNull(world.PickupPet(own.Uid, 7, own.X, own.Y, 7), "a player's own drop is nobody's");
        Assert.IsNull(world.PickupPet(own.Uid, 7, own.X, own.Y, 0), "not even the local player's pet");
    }

    [DataTestMethod]
    [DataRow(301f, 0f, 300f, 0f)]
    [DataRow(0f, 236f, 0f, 235f)]
    [DataRow(0f, -271f, 0f, -270f)]
    public void PickupPet_UsesTheWidestLegalBox(float outDx, float outDy, float inDx, float inDy)
    {
        using var assets = new TempAssets();
        var (world, item) = WorldWithItem(assets);
        Assert.IsNull(world.PickupPet(item.Uid, 7, item.X + outDx, item.Y + outDy, 7));
        Assert.AreEqual(2, world.DropsOn(7).Count, "one pixel out keeps the drop");
        Assert.IsNotNull(world.PickupPet(item.Uid, 7, item.X + inDx, item.Y + inDy, 7));
    }

    // 59 s: the owner's pet can still take it, another pet cannot. 60 s: every drop left fades (the server's take is taker 0).
    [TestMethod]
    public void PetPickup_OwnerDoesNotExpire_AndTheDropFadesAt60s()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100000,"X":150,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        assets.AddDrops(100000, "[]", 1, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.Strike(7, 100, 100, true, new Random(0), Progression.Beginner, attacker: 7);
        world.Strike(7, 150, 100, true, new Random(0), Progression.Beginner, attacker: 7);
        var drops = world.DropsOn(7);
        Assert.AreEqual(2, drops.Count);
        Assert.IsTrue(drops.All(d => d.Owner == 7));

        Assert.AreEqual(0, world.Tick(59000, new()).Takes.Count);
        Assert.IsTrue(world.DropsOn(7).All(d => d.Owner == 7), "the owner is still 7 at 59 s");
        var first = drops[0];
        Assert.IsNull(world.PickupPet(first.Uid, 7, first.X, first.Y, 8), "not public at 59 s");
        Assert.IsNotNull(world.PickupPet(first.Uid, 7, first.X, first.Y, 7), "the owner can still take at 59 s");
        Assert.AreEqual(1, world.Tick(1000, new()).Takes.Count);
        Assert.AreEqual(0, world.DropsOn(7).Count, "the second drop fades at 60 s");
    }
}
