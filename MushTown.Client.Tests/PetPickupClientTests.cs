using System.Net;
using System.Net.Sockets;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The client's pet pickup (T-20261215142552): its own scan, one timer per pet, its own box, the owner filter, the set bonus,
// death and UI, and the local world path. The fake host supplies DropSpawn/DropTake and reads the PetPickup frames the client sends.
[TestClass]
public sealed class PetPickupClientTests
{
    private const int Map = 1000002; // no NPC art validation, and its empty life is fine for the fake drop host
    private const int PetMap = 1010100; // real mobs, no NPCs
    private const int PetA = 5002197;
    private const int PetB = 5002198;
    private const int PetC = 5002199;
    private const int PetSetB = 5002561;
    private const int PetSetC = 5002665;

    private sealed class FakeHost : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        public readonly NetClient Client = new(_ => { });

        public FakeHost()
        {
            _listener.Start();
            var accepting = _listener.AcceptTcpClientAsync();
            var connecting = Task.Run(() => Client.Connect("127.0.0.1", ((IPEndPoint)_listener.LocalEndpoint).Port));
            _tcp = accepting.Result;
            _stream = _tcp.GetStream();
            _stream.Write(Net.Encode(Net.Welcome, w => w.Write(7)));
            connecting.Wait();
        }

        public void Spawn(int uid, float x, float y, int owner = 7, bool fresh = false, int kind = DropKind.Item,
            int id = 2000002, int count = 1, long amount = 0, string tab = "use", byte[]? state = null) =>
            _stream.Write(Net.Encode(Net.DropSpawn, w =>
                new MobWorld.Drop(uid, Map, x, y, kind, id, count, amount, x, y, fresh, tab, state, owner).Encode(w)));

        public void Take(int uid, int taker, int kind, int id, int count, long amount) =>
            _stream.Write(Net.Encode(Net.DropTake, w =>
            {
                w.Write(uid);
                w.Write(Map);
                w.Write(taker);
                w.Write(kind);
                w.Write(id);
                w.Write(count);
                w.Write(amount);
            }));

        public byte[]? TryRead(int timeoutMs = 400)
        {
            _stream.ReadTimeout = timeoutMs;
            var head = new byte[4];
            int got = 0;
            try
            {
                while (got < 4)
                {
                    int n = _stream.Read(head, got, 4 - got);
                    if (n == 0) return null;
                    got += n;
                }
            }
            catch (IOException)
            {
                return null;
            }
            var body = new byte[BitConverter.ToInt32(head)];
            got = 0;
            while (got < body.Length) got += _stream.Read(body, got, body.Length - got);
            return body;
        }

        public void Dispose()
        {
            Client.Dispose();
            _tcp.Dispose();
            _listener.Stop();
        }
    }

    private static CashPiece PetPiece(int itemId, int uid) => new() { ItemId = itemId, Uid = uid };

    private static void SetPets(CharaSlot chara, params int[] ids)
    {
        chara.PetSlots = Enumerable.Range(0, PetEquipment.Capacity)
            .Select(i => i < ids.Length ? PetPiece(ids[i], i + 1) : null).ToList();
    }

    private static MushTownGame OnlineGame(CharaSlot chara, FakeHost host, params int[] ids)
    {
        SetPets(chara, ids);
        Inventory.Ensure(chara);
        var game = TestGame.Loaded("pet-pickup-online.png", chara);
        try
        {
            TestGame.Call(game, "LoadMapData", Map);
            TestGame.Call(game, "Spawn");
            TestGame.Get<NetworkSession>(game, "_network").Client = host.Client;
            TestGame.Call(game, "SyncPets");
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static MushTownGame LocalGame(CharaSlot chara, params int[] ids)
    {
        SetPets(chara, ids);
        Inventory.Ensure(chara);
        var game = TestGame.Loaded("pet-pickup-local.png", chara);
        try
        {
            TestGame.Call(game, "LoadMapData", PetMap);
            TestGame.Call(game, "Spawn");
            TestGame.Call(game, "StartLocalWorld");
            TestGame.Call(game, "SyncPets");
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static List<PetView> Pets(MushTownGame game) => TestGame.Get<List<PetView>>(game, "_pets");

    private static void Park(MushTownGame game, float x, float y)
    {
        foreach (var pet in Pets(game)) { pet.X = x; pet.Y = y; pet.OnBack = false; }
    }

    private static void Time(MushTownGame game, double ms) => TestGame.Set(game, "_timeMs", ms);
    private static void Scan(MushTownGame game) => TestGame.Call(game, "PetPickupTick");

    private static void WaitDrop(MushTownGame game, int uid)
    {
        var drops = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops");
        for (int i = 0; i < 500 && !drops.ContainsKey(uid); i++)
        {
            game.ApplyNetDrops();
            Thread.Sleep(10);
        }
        Assert.IsTrue(drops.ContainsKey(uid), "the drop did not reach the game");
    }

    private static void WaitTaken(MushTownGame game, int uid)
    {
        var drops = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops");
        for (int i = 0; i < 500 && drops[uid].State != DropState.Taken; i++)
        {
            game.ApplyNetDrops();
            Thread.Sleep(10);
        }
        Assert.AreEqual(DropState.Taken, drops[uid].State, "the take did not reach the game");
    }

    // Claims and ability changes send a Build after the account changed; the pet's own frame is what these tests look at.
    private static (int Uid, float X, float Y) ReadPetPickup(FakeHost host)
    {
        for (int i = 0; i < 20; i++)
        {
            var p = host.TryRead(2000);
            Assert.IsNotNull(p, "the pet did not send PetPickup");
            if (p![0] == Net.Build) continue;
            Assert.AreEqual(Net.PetPickup, p[0], "an unexpected frame came before PetPickup");
            Assert.AreEqual(13, p.Length);
            return (BitConverter.ToInt32(p, 1), BitConverter.ToSingle(p, 5), BitConverter.ToSingle(p, 9));
        }
        Assert.Fail("too many Build frames before PetPickup");
        throw new InvalidOperationException("unreachable");
    }

    private static void AssertNoPetPickup(FakeHost host, int timeoutMs, string message)
    {
        while (true)
        {
            var p = host.TryRead(timeoutMs);
            if (p == null) return;
            if (p[0] == Net.PetPickup) Assert.Fail($"{message}: a PetPickup was sent");
        }
    }

    [TestMethod]
    public void PetPickup_SkipsAllTimeBalls_ManualTakeUsesNoBagSpace()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        Park(game, mover.X, mover.Y);
        foreach (int id in PapulatusData.ConsumeItemIds)
            host.Spawn(id, mover.X, mover.Y, id: id);
        host.Spawn(1, mover.X + 10, mover.Y);
        WaitDrop(game, 1);
        Time(game, 0);
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid, "pet takes the ordinary drop despite closer time balls");
        foreach (int id in PapulatusData.ConsumeItemIds)
        {
            Assert.AreEqual(id, ZTarget(game));
            host.Take(id, 7, DropKind.Item, id, 1, 0);
            WaitTaken(game, id);
            Assert.AreEqual(0, Inventory.Count(chara, "use", id));
        }
    }

    [TestMethod]
    public void PetPickup_Online_OnlyOwnDrop_AndTheCenterIsThePet()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 8);
        WaitDrop(game, 1);
        Time(game, 0);
        Scan(game);
        AssertNoPetPickup(host, 300, "another player's drop");

        host.Spawn(2, 1000, 200, owner: -1);
        WaitDrop(game, 2);
        Scan(game);
        AssertNoPetPickup(host, 200, "a player's own drop");

        host.Spawn(4, -329, 275, owner: 7);
        WaitDrop(game, 4);
        Scan(game);
        AssertNoPetPickup(host, 200, "the rectangle is around the pet, not the player");

        host.Spawn(3, 1000, 200, owner: 7);
        WaitDrop(game, 3);
        Scan(game);
        var pick = ReadPetPickup(host);
        Assert.AreEqual(3, pick.Uid);
        Assert.AreEqual(1000f, pick.X);
        Assert.AreEqual(200f, pick.Y);
    }

    [TestMethod]
    public void PetPickup_Online_UsesThePetViewCoordinatesOnTheBack()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        var pet = Pets(game).Single();
        pet.X = 1000;
        pet.Y = 200;
        pet.OnBack = true;
        host.Spawn(1, 1000, 200, owner: 7);
        WaitDrop(game, 1);
        Time(game, 0);
        Scan(game);
        var pick = ReadPetPickup(host);
        Assert.AreEqual(1, pick.Uid);
        Assert.AreEqual(1000f, pick.X);
        Assert.AreEqual(200f, pick.Y);
    }

    [TestMethod]
    public void PetPickup_Online_NoDropDoesNotWasteTheWait()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        Time(game, 0);
        Scan(game);
        AssertNoPetPickup(host, 200, "there is no drop");
        Time(game, 39);
        host.Spawn(1, 1000, 200, owner: 7);
        WaitDrop(game, 1);
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid);
    }

    [TestMethod]
    public void PetPickup_Online_FallingWaitsForLanding()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 7, fresh: true);
        WaitDrop(game, 1);
        var drop = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops")[1];
        Time(game, 0);
        Scan(game);
        AssertNoPetPickup(host, 200, "a falling drop is not taken");

        Time(game, 199);
        drop.Update(0.4f);
        Assert.AreEqual(DropState.Resting, drop.State);
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid);
    }

    [TestMethod]
    public void PetPickup_Online_OnePetWaits40ms_ThenTakesTheNextDrop()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 7, kind: DropKind.Mesos, id: 0, count: 0, amount: 100, tab: "");
        host.Spawn(2, 1000, 200, owner: 7, kind: DropKind.Mesos, id: 0, count: 0, amount: 100, tab: "");
        WaitDrop(game, 1);
        WaitDrop(game, 2);
        Time(game, 0);
        Scan(game);
        var first = ReadPetPickup(host);
        host.Take(first.Uid, 7, DropKind.Mesos, 0, 0, 100);
        WaitTaken(game, first.Uid);

        Time(game, 39);
        Scan(game);
        AssertNoPetPickup(host, 200, "the pet is still waiting at 39 ms");
        Time(game, 40);
        Scan(game);
        var second = ReadPetPickup(host);
        Assert.AreNotEqual(first.Uid, second.Uid);
    }

    [TestMethod]
    public void PetPickup_Online_RemovingAndReequippingAPetMakesItReadyAgain()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 7);
        host.Spawn(2, 1000, 200, owner: 7);
        WaitDrop(game, 1);
        WaitDrop(game, 2);
        Time(game, 0);
        Scan(game);
        var first = ReadPetPickup(host);
        host.Take(first.Uid, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, first.Uid);

        Time(game, 20);
        chara.PetSlots![0] = null;
        TestGame.Call(game, "SyncPets");
        chara.PetSlots[0] = PetPiece(PetA, 1);
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 200);
        Scan(game);
        var second = ReadPetPickup(host);
        Assert.AreNotEqual(first.Uid, second.Uid, "the new view is ready at once, before the old 40 ms");
    }

    [TestMethod]
    public void PetPickup_Online_ThreeReadyPetsPickThreeDifferentDropsInOneFrame()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA, PetB, PetC);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 7);
        host.Spawn(2, 1010, 200, owner: 7);
        host.Spawn(3, 1020, 200, owner: 7);
        WaitDrop(game, 1);
        WaitDrop(game, 2);
        WaitDrop(game, 3);
        Time(game, 0);
        Scan(game);
        var uids = new HashSet<int>();
        for (int i = 0; i < 3; i++) uids.Add(ReadPetPickup(host).Uid);
        CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, uids.ToArray());
    }

    [TestMethod]
    public void PetPickup_Online_StopsWhenDead_AndWorksWithAWindowOpen()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 7);
        WaitDrop(game, 1);
        Time(game, 0);
        var death = TestGame.Get<CombatSession>(game, "_combat").Death;
        death.Die(0, 0);
        Scan(game);
        AssertNoPetPickup(host, 200, "a dead character's pet does not pick");
        death.Revive();
        var equip = UiWindow.List.OfType<EquipWindow>().First();
        equip.Show = true;
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid);
    }

    [TestMethod]
    public void PetPickup_Local_PetTakesOwnMesosAndItem()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 0 };
        using var game = LocalGame(chara, PetA);
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        world.BonusDrops = (_, _) => new List<(int kind, int id, int count, long amount)>
        {
            (DropKind.Mesos, 0, 1, 12345),
            (DropKind.Item, 2000002, 5, 0),
        };
        // One isolated spawn: its two spread siblings are 100 px away, outside the 90 px swing,
        // so this strike kills only the mob that pays the test's bonus drops.
        var mob = world.MobsOn(PetMap).First(m => m.X == 565 && m.Y == -1165);
        var build = new Build(100000, 100000, 100000, 100, 100, Level: 200);
        for (int i = 0; i < 50 && mob.Hp > 0; i++)
            world.Strike(PetMap, mob.X, mob.Y, true, new Random(0), build);
        TestGame.Call(game, "DrainDrops", world, false);
        var drops = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops");
        var meso = drops.Values.Single(d => d.Kind == DropKind.Mesos && d.Amount == 12345);
        var item = drops.Values.Single(d => d.Id == 2000002);
        var pet = Pets(game).Single();

        pet.X = meso.X;
        pet.Y = meso.Y;
        Time(game, 0);
        Scan(game);
        Assert.AreEqual(12345, chara.Mesos);
        Assert.AreEqual(DropState.Taken, meso.State);
        Assert.AreSame(pet, meso.PetPicker, "the pet that took it is the one it flies to");
        Assert.AreEqual((pet.X, pet.Y), ((float, float))TestGame.Call(game, "TakerPos", meso)!, "the take ends at the pet, not at the player");

        pet.X = item.X;
        pet.Y = item.Y;
        Time(game, 200);
        Scan(game);
        Assert.AreEqual(5, Inventory.Count(chara, "use", 2000002));
        Assert.AreEqual(DropState.Taken, item.State);

        game.DropFromBag(chara, "use", 2000002, 1);
        var ownDrop = drops.Values.Single(d => d.OwnerId == -1 && d.Id == 2000002);
        pet.X = ownDrop.X;
        pet.Y = ownDrop.Y;
        ownDrop.Update(0.4f);
        Time(game, 400);
        Scan(game);
        Assert.AreEqual(DropState.Resting, ownDrop.State, "a player's own drop is not taken by a pet");
    }

    [TestMethod]
    public void PetPickup_Online_EquipmentKeepsStarsPotentialAndFlame()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, id: 1040012, tab: "equip", state: StrongGlove().Encode(), owner: 7);
        WaitDrop(game, 1);
        Time(game, 0);
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid);
        host.Take(1, 7, DropKind.Item, 1040012, 1, 0);
        WaitTaken(game, 1);

        var piece = chara.GearBag!.Single(p => p != null)!;
        Assert.AreEqual(1040012, piece.ItemId);
        Assert.AreEqual(17, piece.Enhance!.Stars);
        Assert.AreEqual(PotentialGrade.Epic, piece.Enhance.Grade);
        CollectionAssert.AreEqual(StrongGlove().Flame, piece.Enhance.Flame);
        CollectionAssert.AreEqual(StrongGlove().Potential, piece.Enhance.Potential);
    }

    [TestMethod]
    public void PetPickup_Online_FullBagLeavesTheItem_ButStillTakesMesosSymbolAndHonor()
    {
        var chara = new CharaSlot { Name = "hero", Honor = 1000 };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Inventory.Ensure(chara);
        while (Inventory.Used(chara, "equip") < Inventory.Capacity) Inventory.AddPiece(chara, chara.NewPlainPiece(1040012));
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, id: 1040012, tab: "equip", owner: 7);
        host.Spawn(2, 1010, 200, kind: DropKind.Mesos, id: 0, count: 0, amount: 12345, tab: "", owner: 7);
        host.Spawn(3, 1020, 200, id: 1712001, tab: "use", owner: 7);
        host.Spawn(4, 1030, 200, id: 2431174, tab: "use", owner: 7);
        for (int uid = 1; uid <= 4; uid++) WaitDrop(game, uid);

        Time(game, 0);
        Scan(game);
        Assert.AreEqual(2, ReadPetPickup(host).Uid, "the full bag leaves the equipment item, the mesos goes first");
        host.Take(2, 7, DropKind.Mesos, 0, 0, 12345);
        WaitTaken(game, 2);
        Assert.AreEqual(12345, chara.Mesos);

        Time(game, 200);
        Scan(game);
        Assert.AreEqual(3, ReadPetPickup(host).Uid);
        host.Take(3, 7, DropKind.Item, 1712001, 1, 0);
        WaitTaken(game, 3);
        Assert.AreEqual(1712001, ArcaneLoadout.InSlot(chara, ArcaneSymbol.AreaOf(1712001))!.ItemId);

        Time(game, 400);
        Scan(game);
        Assert.AreEqual(4, ReadPetPickup(host).Uid);
        host.Take(4, 7, DropKind.Item, 2431174, 1, 0);
        WaitTaken(game, 4);
        Assert.AreEqual(1000 + items[2431174].HonorExp, chara.Honor);

        Time(game, 600);
        Scan(game);
        AssertNoPetPickup(host, 200, "the equipment item still does not fit");
        Assert.AreEqual(DropState.Resting, TestGame.Get<Dictionary<int, DropArt>>(game, "_drops")[1].State);
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));
    }

    [TestMethod]
    public void PetPickup_Online_ThreePetsThenRaceForTheLastCell_AndTheLosersAreDroppedBack()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA, PetB, PetC);
        Inventory.Ensure(chara);
        while (Inventory.Used(chara, "equip") < Inventory.Capacity - 1) Inventory.AddPiece(chara, chara.NewPlainPiece(1040012));
        var pets = Pets(game);
        pets[0].X = 0; pets[0].Y = 0;
        pets[1].X = 1000; pets[1].Y = 0;
        pets[2].X = 2000; pets[2].Y = 0;
        var ids = new Dictionary<int, int> { [1] = 1040012, [2] = 1040015, [3] = 1302007 };
        host.Spawn(1, 0, 0, id: 1040012, tab: "equip", owner: 7);
        host.Spawn(2, 1000, 0, id: 1040015, tab: "equip", owner: 7);
        host.Spawn(3, 2000, 0, id: 1302007, tab: "equip", owner: 7);
        for (int uid = 1; uid <= 3; uid++) WaitDrop(game, uid);

        Time(game, 0);
        Scan(game);
        var requested = new List<int>();
        for (int i = 0; i < 3; i++) requested.Add(ReadPetPickup(host).Uid);
        CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, requested);

        foreach (int uid in requested) host.Take(uid, 7, DropKind.Item, ids[uid], 1, 0);
        var drops = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops");
        for (int i = 0; i < 500 && requested.Any(uid => drops[uid].State != DropState.Taken); i++)
        {
            game.ApplyNetDrops();
            Thread.Sleep(10);
        }
        Assert.IsTrue(requested.All(uid => drops[uid].State == DropState.Taken));
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));

        var droppedBack = new List<int>();
        for (int i = 0; i < 2; i++)
        {
            var frame = host.TryRead(1000);
            Assert.IsNotNull(frame, "the item that did not fit must go back to the server");
            Assert.AreEqual(Net.DropItem, frame![0]);
            droppedBack.Add(BitConverter.ToInt32(frame, 1));
        }
        CollectionAssert.AreEquivalent(requested.Skip(1).Select(uid => ids[uid]).ToArray(), droppedBack);
        Assert.IsNull(host.TryRead(200), "only the two failed items go back");
    }

    private static EquipEnhance StrongGlove() => new()
    {
        Stars = 17,
        Grade = PotentialGrade.Epic,
        Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 180, 5) },
        Potential = new List<EnhanceLine> { new(StatKey.INT, StatValueType.PERCENT, 6, 2), new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 2) },
    };

    [TestMethod]
    public void PetPickup_Online_OnlyThreeDifferentPetsOfOneSetWidenTheBox()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA, PetB, PetC);
        Park(game, 1000, 1000);
        host.Spawn(1, 1000, 765, owner: 7);
        WaitDrop(game, 1);
        Time(game, 0);
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid);
        host.Take(1, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 1);

        Time(game, 200);
        host.Spawn(2, 1000, 1270, owner: 7);
        WaitDrop(game, 2);
        Scan(game);
        Assert.AreEqual(2, ReadPetPickup(host).Uid);
        host.Take(2, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 2);

        Time(game, 400);
        host.Spawn(3, 1301, 1000, owner: 7);
        WaitDrop(game, 3);
        Scan(game);
        AssertNoPetPickup(host, 200, "X does not grow");
        host.Spawn(4, 1300, 1000, owner: 7);
        WaitDrop(game, 4);
        Scan(game);
        Assert.AreEqual(4, ReadPetPickup(host).Uid);
    }

    [TestMethod]
    public void PetPickup_Online_NotThreeDifferentPetsOfOneSet_NoWiden()
    {
        (string Name, int[] Pets)[] cases =
        {
            ("one", new[] { PetA }),
            ("two", new[] { PetA, PetB }),
            ("duplicate ids", new[] { PetA, PetA, PetA }),
            ("different sets", new[] { PetA, PetSetB, PetSetC }),
            ("two same one other", new[] { PetA, PetB, PetSetB }),
        };
        foreach (var (name, ids) in cases)
        {
            using var host = new FakeHost();
            var chara = new CharaSlot { Name = "hero" };
            using var game = OnlineGame(chara, host, ids);
            Park(game, 1000, 1000);
            host.Spawn(1, 1000, 765, owner: 7);
            WaitDrop(game, 1);
            Time(game, 0);
            Scan(game);
            AssertNoPetPickup(host, 200, name);
        }
    }

    [TestMethod]
    public void PetPickup_Online_UnequipAndSwapApplyAtTheNextScan()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA, PetB, PetC);
        Park(game, 1000, 1000);

        chara.PetSlots![2] = null;
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 1000);
        host.Spawn(1, 1000, 765, owner: 7);
        WaitDrop(game, 1);
        Time(game, 0);
        Scan(game);
        AssertNoPetPickup(host, 200, "with one taken off there is no wide box");
        chara.PetSlots[2] = PetPiece(PetC, 3);
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 1000);
        Scan(game);
        Assert.AreEqual(1, ReadPetPickup(host).Uid);
        host.Take(1, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 1);

        Time(game, 200);
        chara.PetSlots[2] = PetPiece(PetSetC, 4);
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 1000);
        host.Spawn(2, 1000, 765, owner: 7);
        WaitDrop(game, 2);
        Scan(game);
        AssertNoPetPickup(host, 200, "a different set does not widen");
        chara.PetSlots[2] = PetPiece(PetC, 5);
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 1000);
        Scan(game);
        Assert.AreEqual(2, ReadPetPickup(host).Uid);
        host.Take(2, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 2);

        Time(game, 400);
        host.Spawn(3, 1000, 765, owner: 7);
        WaitDrop(game, 3);
        chara.PetSlots[2] = null;
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 1000);
        Scan(game);
        AssertNoPetPickup(host, 200, "taking the third pet off removes the wide box at once");
        chara.PetSlots[2] = PetPiece(PetC, 6);
        TestGame.Call(game, "SyncPets");
        Park(game, 1000, 1000);
        Scan(game);
        Assert.AreEqual(3, ReadPetPickup(host).Uid);
    }

    [TestMethod]
    public void PetPickup_Online_OldPetViewStopsWhenItsSlotIsClearedOrSwappedWithoutSync()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(1, 1000, 200, owner: 7);
        WaitDrop(game, 1);
        Time(game, 0);

        chara.PetSlots![0] = null;
        Scan(game);
        AssertNoPetPickup(host, 200, "the slot was cleared before SyncPets");

        chara.PetSlots[0] = PetPiece(PetB, 2);
        Scan(game);
        AssertNoPetPickup(host, 200, "the slot holds another pet before SyncPets");
    }

    // T-20261216115107: a drop a pet takes flies to that pet; a take by hand (Z) or by another player does not.
    private static (float X, float Y) FlyTo(MushTownGame game, DropArt d) => ((float, float))TestGame.Call(game, "TakerPos", d)!;

    [TestMethod]
    public void PetPickupFly_EachPetTakesItsOwnDrop_AndEachDropFliesToItsOwnPet()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA, PetSetB);
        var pets = Pets(game);
        pets[0].X = 1000; pets[0].Y = 200;
        pets[1].X = 1250; pets[1].Y = 190;
        host.Spawn(1, 1000, 200, owner: 7);
        host.Spawn(2, 1250, 200, owner: 7);
        WaitDrop(game, 1);
        WaitDrop(game, 2);
        Time(game, 0);
        Scan(game);
        var first = ReadPetPickup(host);
        var second = ReadPetPickup(host);
        CollectionAssert.AreEquivalent(new[] { 1, 2 }, new[] { first.Uid, second.Uid }, "both pets took one drop");
        host.Take(1, 7, DropKind.Item, 2000002, 1, 0);
        host.Take(2, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 1);
        WaitTaken(game, 2);
        var drops = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops");
        Assert.AreEqual((pets[0].X, pets[0].Y), FlyTo(game, drops[1]), "drop 1 flies to the first pet");
        Assert.AreEqual((pets[1].X, pets[1].Y), FlyTo(game, drops[2]), "drop 2 flies to the second pet");

        // The pet walks on during the flight: the end is where the pet is now.
        pets[1].X += 40;
        Assert.AreEqual((pets[1].X, pets[1].Y), FlyTo(game, drops[2]));
    }

    [TestMethod]
    public void PetPickupFly_AZPickupStillFliesToThePlayer()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200); // the pet is far from the drop: no pet asks for it
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 3000; mover.Y = 200;
        host.Spawn(5, 3000, 200, owner: 7);
        WaitDrop(game, 5);
        Time(game, 0);
        Scan(game);
        AssertNoPetPickup(host, 200, "the drop is out of the pet's box");
        Assert.AreEqual(5, ZTarget(game), "Z takes the nearest drop in reach");
        TestGame.Get<HashSet<int>>(game, "_pickupSent").Add(5); // what the Update does when it sends the Z request
        host.Take(5, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 5);
        var drop = Drop(game, 5);
        Assert.IsNull(drop.PetPicker);
        Assert.AreEqual((mover.X, mover.Y), FlyTo(game, drop), "a Z pickup flies to the character");
    }

    [TestMethod]
    public void PetPickupFly_WhenAnotherPlayerWinsTheRace_ItFliesToThatPlayerNotToOurPet()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        Park(game, 1000, 200);
        host.Spawn(6, 1000, 200, owner: 7);
        WaitDrop(game, 6);
        Time(game, 0);
        Scan(game);
        ReadPetPickup(host); // our pet asked
        var drop = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops")[6];
        Assert.IsNotNull(drop.PetPicker, "the ask marks the drop with the pet");
        host.Take(6, 9, DropKind.Item, 2000002, 1, 0); // player 9 got there first
        WaitTaken(game, 6);
        Assert.IsNull(drop.PetPicker);
        Assert.AreEqual((drop.X, drop.Y), FlyTo(game, drop), "the other player is not on this map: it ends at the drop point");
    }

    private static DropArt Drop(MushTownGame game, int uid) => TestGame.Get<Dictionary<int, DropArt>>(game, "_drops")[uid];
    private static int ZTarget(MushTownGame game) => (int)TestGame.Call(game, "ZPickupTarget")!;

    [TestMethod]
    public void PetPickupFly_ZAskedFirst_ThePetLeavesTheDropAlone_AndItFliesToThePlayer()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 1000; mover.Y = 200;
        Park(game, 1000, 200); // the drop is inside the pet's box and inside the player's
        host.Spawn(7, 1000, 200, owner: 7);
        WaitDrop(game, 7);
        Assert.AreEqual(7, ZTarget(game), "Z would take it");
        TestGame.Get<HashSet<int>>(game, "_pickupSent").Add(7); // Z asked (the request itself is sent by the Update)
        Time(game, 0);
        Scan(game);
        AssertNoPetPickup(host, 300, "Z asked first: the pet does not ask again");
        Assert.IsNull(Drop(game, 7).PetPicker);
        host.Take(7, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 7);
        Assert.AreEqual((mover.X, mover.Y), FlyTo(game, Drop(game, 7)), "it flies to the player");
    }

    [TestMethod]
    public void PetPickupFly_ThePetAskedFirst_ZLeavesTheDropAlone_AndItFliesToThePet_UntilTheAskGoesUnanswered()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 1000; mover.Y = 200;
        var pet = Pets(game).Single();
        Park(game, 1000, 200);
        host.Spawn(8, 1000, 200, owner: 7);
        WaitDrop(game, 8);
        Time(game, 0);
        Scan(game);
        ReadPetPickup(host);
        Assert.AreSame(pet, Drop(game, 8).PetPicker);
        Assert.AreEqual(0, ZTarget(game), "the pet asked first: Z does not ask for it");
        host.Take(8, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 8);
        Assert.AreEqual((pet.X, pet.Y), FlyTo(game, Drop(game, 8)), "it flies to the pet");

        // A second drop whose ask is never answered (the server said no): the mark holds for the ask window (200 ms), then Z may take it.
        host.Spawn(9, 1000, 200, owner: 7);
        WaitDrop(game, 9);
        Time(game, 200);
        Scan(game);
        ReadPetPickup(host);
        Assert.AreSame(pet, Drop(game, 9).PetPicker);
        Time(game, 399);
        Assert.AreEqual(0, ZTarget(game), "the ask is 199 ms old: still the pet's");
        Time(game, 400);
        Assert.AreEqual(9, ZTarget(game), "the ask is 200 ms old with no answer: Z may take it");
    }

    [TestMethod]
    public void PetPickupFly_ThePetIsTakenBackAfterAsking_ZTakesTheDropAtOnce_AndALateTakeEndsAtThePlayer()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 1000; mover.Y = 200;
        Park(game, 1000, 200);
        host.Spawn(10, 1000, 200, owner: 7);
        WaitDrop(game, 10);
        Time(game, 0);
        Scan(game);
        ReadPetPickup(host); // the ask is out, nothing answers
        Assert.AreEqual(0, ZTarget(game), "the pet's ask is live");
        chara.PetSlots![0] = null; // the pet is taken back
        TestGame.Call(game, "SyncPets");
        Assert.AreEqual(0, Pets(game).Count);
        Assert.AreEqual(10, ZTarget(game), "the pet is gone: its mark no longer holds the drop");
        host.Take(10, 7, DropKind.Item, 2000002, 1, 0); // an answer that still comes
        WaitTaken(game, 10);
        Assert.IsNull(Drop(game, 10).PetPicker);
        Assert.AreEqual((mover.X, mover.Y), FlyTo(game, Drop(game, 10)), "no pet to fly to: it ends at the player");
    }

    [TestMethod]
    public void PetPickupFly_ATakeThatComesAfterTheAskWindowDoesNotFlyToThePet()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var host = new FakeHost();
        using var game = OnlineGame(chara, host, PetA);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 1000; mover.Y = 200;
        Park(game, 1000, 200);
        host.Spawn(11, 1000, 200, owner: 7);
        WaitDrop(game, 11);
        Time(game, 0);
        Scan(game);
        ReadPetPickup(host);
        Time(game, 250); // the answer is late: another source took it (Z), the pet's mark is over
        host.Take(11, 7, DropKind.Item, 2000002, 1, 0);
        WaitTaken(game, 11);
        Assert.AreEqual((mover.X, mover.Y), FlyTo(game, Drop(game, 11)));
    }
}
