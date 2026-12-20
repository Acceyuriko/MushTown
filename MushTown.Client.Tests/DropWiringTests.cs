using System.Net;
using System.Net.Sockets;
using System.Reflection;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The client's own wiring of an enhanced piece on the ground: the real MushTownGame takes the net's drops (ApplyNetDrops), claims the pickup (ApplyDropTake) and drops a piece
// from the bag (DropFromBag). The host is a bare socket that plays the server's part; the enhancement must survive each step.
[TestClass]
public class DropWiringTests
{
    [TestMethod]
    public void RealDropsDoNotContainAnyOfTheShopPotions()
    {
        string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "drops"));
        var files = Directory.GetFiles(dir, "*.json");
        Assert.IsTrue(files.Length > 0);
        foreach (string file in files)
        {
            var drop = System.Text.Json.JsonSerializer.Deserialize<DropData>(File.ReadAllText(file))!;
            Assert.IsFalse(drop.Items.Any(item => item.Item is 2000000 or 2000001 or 2000002 or 2000003 or 2000006 or ItemData.PowerElixir), file);
        }
    }

    private const int Glove = 1082609;
    private const int MapId = 10000;

    private static EquipEnhance StrongGlove() => new()
    {
        Stars = 17,
        Grade = PotentialGrade.Epic,
        Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 180, 5) },
        Potential = new List<EnhanceLine> { new(StatKey.INT, StatValueType.PERCENT, 6, 2), new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 2) },
    };

    private static T Field<T>(object o, string name) =>
        (T)typeof(MushTownGame).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    private static void SetField(object o, string name, object? value) =>
        typeof(MushTownGame).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    // A game on the map with one character (id 7 is the client's player id) and the glove in its item table. The shot path keeps it silent and off the disk.
    private static MushTownGame NewGame(CharaSlot chara)
    {
        var game = new MushTownGame(new ShotOptions { Path = "drop-wiring.png" }, false, null);
        TestGame.EmptyInput(game);
        var save = new SaveData();
        save.Slots[0] = chara;
        TestGame.Get<CharaSession>(game, "_session").Save = save;
        TestGame.Get<CharaSession>(game, "_session").Slot = 0;
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(MapId);
        Field<Dictionary<int, ItemData>>(game, "_items")[Glove] = new ItemData { ItemId = Glove, Name = "Glove", Slot = "Gv" };
        return game;
    }

    // A listener that welcomes the NetClient as player 7 and then lets the test write frames and read what the client sends.
    private sealed class FakeHost : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly TcpClient _tcp;
        public readonly NetworkStream Stream;
        public readonly NetClient Client = new(_ => { });

        public FakeHost()
        {
            _listener.Start();
            var accepting = _listener.AcceptTcpClientAsync();
            var connecting = Task.Run(() => Client.Connect("127.0.0.1", ((IPEndPoint)_listener.LocalEndpoint).Port));
            _tcp = accepting.Result;
            Stream = _tcp.GetStream();
            Stream.Write(Net.Encode(Net.Welcome, w => w.Write(7)));
            connecting.Wait();
            Stream.ReadTimeout = 5000;
        }

        public void Spawn(int uid, byte[]? state) =>
            Stream.Write(Net.Encode(Net.DropSpawn, w => new MobWorld.Drop(uid, MapId, 10, 20, DropKind.Item, Glove, 1, 0, 10, 20, true, "equip", state).Encode(w)));

        public void Take(int uid, int taker) =>
            Stream.Write(Net.Encode(Net.DropTake, w =>
            {
                w.Write(uid);
                w.Write(MapId);
                w.Write(taker);
                w.Write(DropKind.Item);
                w.Write(Glove);
                w.Write(1);
                w.Write(0L);
            }));

        public void SpawnCash(int uid, int itemId) =>
            Stream.Write(Net.Encode(Net.DropSpawn, w => new MobWorld.Drop(uid, MapId, 10, 20, DropKind.Item, itemId, 1, 0, 10, 20, true, "cash").Encode(w)));

        public void SpawnItem(int uid, int itemId, string tab) =>
            Stream.Write(Net.Encode(Net.DropSpawn, w => new MobWorld.Drop(uid, MapId, 10, 20, DropKind.Item, itemId, 1, 0, 10, 20, true, tab).Encode(w)));

        public void TakeItem(int uid, int itemId)
        {
            Stream.Write(Net.Encode(Net.DropTake, w =>
            {
                w.Write(uid); w.Write(MapId); w.Write(7); w.Write(DropKind.Item); w.Write(itemId); w.Write(1); w.Write(0L);
            }));
        }

        public void ReadDropItem(int itemId, string tab)
        {
            var head = ReadExactly(4);
            var p = ReadExactly(BitConverter.ToInt32(head));
            Assert.AreEqual(Net.DropItem, p[0]);
            Assert.AreEqual(itemId, BitConverter.ToInt32(p, 1));
            Assert.AreEqual(1, BitConverter.ToInt32(p, 5));
            Assert.AreEqual(DropBagRule.Code(tab), p[9]);
            Assert.AreEqual(0, p[10]);
        }

        public void TakeCash(int uid, int itemId) =>
            Stream.Write(Net.Encode(Net.DropTake, w =>
            {
                w.Write(uid); w.Write(MapId); w.Write(7); w.Write(DropKind.Item); w.Write(itemId); w.Write(1); w.Write(0L);
            }));

        public void ReadCashDrop(int itemId)
        {
            var head = ReadExactly(4);
            var p = ReadExactly(BitConverter.ToInt32(head));
            Assert.AreEqual(Net.DropItem, p[0]);
            Assert.AreEqual(itemId, BitConverter.ToInt32(p, 1));
            Assert.AreEqual(1, BitConverter.ToInt32(p, 5));
            Assert.AreEqual(DropBagRule.Code("cash"), p[9]);
            Assert.AreEqual(0, p[10]);
        }

        // The state bytes of the DropItem frame the client sent (null = none).
        public byte[]? ReadDropItemState()
        {
            var head = ReadExactly(4);
            var p = ReadExactly(BitConverter.ToInt32(head));
            Assert.AreEqual(Net.DropItem, p[0]);
            Assert.AreEqual(Glove, BitConverter.ToInt32(p, 1));
            return p[10] == 0 ? null : p[11..];
        }

        private byte[] ReadExactly(int n)
        {
            var b = new byte[n];
            for (int got = 0; got < n;) got += Stream.Read(b, got, n - got);
            return b;
        }

        public void Dispose()
        {
            Client.Dispose();
            _tcp.Dispose();
            _listener.Stop();
        }
    }

    // Applies the net's drops until the game holds `count` drops.
    private static void Pump(MushTownGame game, int count)
    {
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        for (int i = 0; i < 500 && drops.Count < count; i++)
        {
            game.ApplyNetDrops();
            Thread.Sleep(10);
        }
        Assert.AreEqual(count, drops.Count, "the drop did not reach the game");
    }

    // Waits until the take has reached the game: the drop is Taken.
    private static void PumpTake(MushTownGame game, int uid)
    {
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        for (int i = 0; i < 500 && drops[uid].State != DropState.Taken; i++)
        {
            game.ApplyNetDrops();
            Thread.Sleep(10);
        }
        Assert.AreEqual(DropState.Taken, drops[uid].State, "the take did not reach the game");
    }

    // A drop with a 17-star state reaches the game (GamePeers' own loop), we pick it up (ApplyDropTake): the bag holds a 17-star glove with the lines, under our own Uid.
    [TestMethod]
    public void NetDrop_WithState_IsPickedUpAsTheSamePiece_UnderOurOwnUid()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = NewGame(chara);
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        host.Spawn(5, StrongGlove().Encode());
        Pump(game, 1);
        var onGround = Field<Dictionary<int, DropArt>>(game, "_drops")[5];
        Assert.AreEqual(0, onGround.Piece!.Uid, "a piece from the wire has no Uid yet");
        Assert.AreEqual(17, onGround.Piece.Enhance!.Stars);

        host.Take(5, 7);
        PumpTake(game, 5);
        var piece = chara.GearBag!.Single(p => p != null)!;
        Assert.AreNotEqual(0, piece.Uid);
        Assert.AreEqual(Glove, piece.ItemId);
        CollectionAssert.AreEqual(StrongGlove().Encode(), piece.Enhance!.Encode());
    }

    // A drop without a state is a brand-new piece: it gets the default enhancement every source gives a new piece
    // (an Epic potential and four flame lines, T-20261114000515).
    [TestMethod]
    public void NetDrop_WithoutState_IsPickedUpWithTheDefaultEnhancement()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = NewGame(chara);
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        host.Spawn(5, null);
        Pump(game, 1);
        host.Take(5, 7);
        PumpTake(game, 5);
        var piece = chara.GearBag!.Single(p => p != null)!;
        Assert.AreEqual(PotentialGrade.Epic, piece.Enhance?.Grade);
        Assert.AreEqual(EquipEnhance.PotentialLines, piece.Enhance?.Potential.Count ?? 0);
        Assert.AreEqual(Flame.MaxLines, piece.Enhance?.Flame.Count ?? 0);
    }

    // A pickup that finds the bag full goes back to the ground with the state it came with.
    [TestMethod]
    public void NetDrop_PickedUpWithAFullBag_GoesBackWithTheSameState()
    {
        var chara = new CharaSlot { Name = "hero" };
        for (int i = 0; i < Inventory.Capacity; i++) Assert.IsTrue(Inventory.Add(chara, "equip", 1040015, 1));
        using var game = NewGame(chara);
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        host.Spawn(5, StrongGlove().Encode());
        Pump(game, 1);
        host.Take(5, 7);
        PumpTake(game, 5);
        Assert.AreEqual(0, Inventory.Count(chara, "equip", Glove), "the full bag took nothing");
        CollectionAssert.AreEqual(StrongGlove().Encode(), host.ReadDropItemState());
    }

    // Dropping an enhanced piece from the bag sends its state; the piece leaves the bag.
    [TestMethod]
    public void DropFromBag_Online_SendsTheEnhancement()
    {
        var chara = new CharaSlot { Name = "hero" };
        var piece = chara.NewPiece(Glove);
        piece.Enhance = StrongGlove();
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        using var game = NewGame(chara);
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        game.DropFromBag(chara, "equip", Glove, 1, piece.Uid);
        CollectionAssert.AreEqual(StrongGlove().Encode(), host.ReadDropItemState());
        Assert.AreEqual(0, Inventory.Count(chara, "equip", Glove));
    }

    // Single player: a piece dropped on the ground, then a map change and back (the local world replays its drops) is still the 17-star piece.
    [TestMethod]
    public void LocalDrop_KeepsTheEnhancement_AcrossAMapChange()
    {
        var chara = new CharaSlot { Name = "hero" };
        var piece = chara.NewPiece(Glove);
        piece.Enhance = StrongGlove();
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        using var game = NewGame(chara);
        typeof(MushTownGame).GetMethod("StartLocalWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, null);

        game.DropFromBag(chara, "equip", Glove, 1, piece.Uid);
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        Assert.AreEqual(1, drops.Count);
        Assert.AreEqual(piece.Uid, drops.Values.Single().Piece!.Uid, "on the ground it is the same piece");

        typeof(MushTownGame).GetMethod("RefreshLocalMobs", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, null); // what a map change does
        var back = drops.Values.Single().Piece!;
        Assert.AreEqual(17, back.Enhance!.Stars);
        CollectionAssert.AreEqual(StrongGlove().Encode(), back.Enhance.Encode());
    }
    [TestMethod]
    public void CashDropAndPickup_Local_UseTheSelectedCopyAndKeepItsUid()
    {
        const int pet = 5002197;
        var chara = new CharaSlot { Name = "hero" };
        Inventory.Add(chara, "cash", pet, 3);
        int first = Inventory.CashPieceAt(chara, 0)!.Uid;
        int selected = Inventory.CashPieceAt(chara, 1)!.Uid;
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true };
        TestGame.Call(game, "StartLocalWorld");
        game.DropFromBag(chara, "cash", pet, 1, selected);
        Assert.AreEqual(2, Inventory.Count(chara, "cash", pet));
        Assert.IsNull(Inventory.FindCashPiece(chara, selected));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, first));
        var drop = Field<Dictionary<int, DropArt>>(game, "_drops").Single();
        Assert.AreEqual(selected, drop.Value.CashPiece!.Uid);
        TestGame.Call(game, "RefreshLocalMobs"); // returning to the map recreates the ground view
        drop = Field<Dictionary<int, DropArt>>(game, "_drops").Single();
        Assert.AreEqual(selected, drop.Value.CashPiece!.Uid);
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        var taken = world.Pickup(drop.Key, MapId, drop.Value.X, drop.Value.Y);
        Assert.IsNotNull(taken);
        TestGame.Call(game, "ApplyDropTake", drop.Key, -1, true, DropKind.Item, pet, 1, 0L);
        Assert.AreEqual(3, Inventory.Count(chara, "cash", pet));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, selected));
    }

    [TestMethod]
    public void CashPickup_WhenBagFillsAfterRequest_RedropsTheSameCopy()
    {
        const int pet = 5002197;
        var chara = new CharaSlot { Name = "hero" };
        Inventory.Add(chara, "cash", pet, 1);
        int selected = Inventory.CashPieceAt(chara, 0)!.Uid;
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true };
        TestGame.Call(game, "StartLocalWorld");
        game.DropFromBag(chara, "cash", pet, 1, selected);
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        int uid = drops.Single().Key;
        Inventory.Add(chara, "cash", pet, Inventory.Capacity);
        Assert.IsFalse((bool)TestGame.Call(game, "CanTakeDrop", drops[uid], chara)!);
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        Assert.IsNotNull(world.Pickup(uid, MapId, drops[uid].X, drops[uid].Y));
        TestGame.Call(game, "ApplyDropTake", uid, -1, true, DropKind.Item, pet, 1, 0L);
        Assert.AreEqual(Inventory.Capacity, Inventory.Count(chara, "cash", pet));
        Assert.AreEqual(selected, drops.Values.Single(d => d.State != DropState.Taken).CashPiece!.Uid);
    }

    [TestMethod]
    public void CashDropAndPickup_Online_SendsOneCopyAndMakesLocalUid()
    {
        const int pet = 5002197;
        var chara = new CharaSlot { Name = "hero" };
        Inventory.Add(chara, "cash", pet, 3);
        int selected = Inventory.CashPieceAt(chara, 1)!.Uid;
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true };
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;
        game.DropFromBag(chara, "cash", pet, 1, selected);
        host.ReadCashDrop(pet);
        Assert.AreEqual(2, Inventory.Count(chara, "cash", pet));
        Assert.IsNull(Inventory.FindCashPiece(chara, selected));
        host.SpawnCash(5, pet);
        Pump(game, 1);
        host.TakeCash(5, pet);
        PumpTake(game, 5);
        Assert.AreEqual(3, Inventory.Count(chara, "cash", pet));
        Assert.IsNull(Inventory.FindCashPiece(chara, selected)); // the wire carries no per-piece state
        Assert.AreEqual(3, chara.CashPieces!.Select(p => p.Uid).Distinct().Count());
    }

    [TestMethod]
    public void CashPickup_OnlineRaceWithFullBag_ReturnsOneItemToGround()
    {
        const int pet = 5002197;
        var chara = new CharaSlot { Name = "hero" };
        Inventory.Add(chara, "cash", pet, Inventory.Capacity);
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true };
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;
        host.SpawnCash(5, pet);
        Pump(game, 1);
        host.TakeCash(5, pet);
        PumpTake(game, 5);
        host.ReadCashDrop(pet);
        Assert.AreEqual(Inventory.Capacity, Inventory.Count(chara, "cash", pet));
    }

    // An ETC item drops with the ETC code on the wire and comes back from the
    // host into the ETC bag.
    [TestMethod]
    public void EtcDropAndPickup_Online_UsesTheEtcTabAndBag()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 1));
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[ItemData.EyeOfFire] = new ItemData { ItemId = ItemData.EyeOfFire, Name = "Eye of Fire" };
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        game.DropFromBag(chara, "etc", ItemData.EyeOfFire, 1);
        host.ReadDropItem(ItemData.EyeOfFire, "etc");
        Assert.AreEqual(0, Inventory.Count(chara, "etc", ItemData.EyeOfFire));

        host.SpawnItem(5, ItemData.EyeOfFire, "etc");
        Pump(game, 1);
        host.TakeItem(5, ItemData.EyeOfFire);
        PumpTake(game, 5);
        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire));
        Assert.AreEqual(ItemData.EyeOfFire, chara.EtcOrder![0]);
    }

}
