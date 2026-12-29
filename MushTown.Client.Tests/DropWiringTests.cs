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
            // Chaos Zakum (8800102), CRA bosses (8900003/8910000/8920006/8930000), Gollux reward hearts (9601461/9601462),
            // Princess No (9450022), Chaos Pink Bean (8820212), and Chaos Papulatus (8500022) drop Power Elixirs per official/user rules.
            Assert.IsFalse(drop.Items.Any(item => item.Item is 2000000 or 2000001 or 2000002 or 2000003 or 2000006 || (item.Item == ItemData.PowerElixir && drop.MobId is not (8800102 or 8900003 or 8910000 or 8920006 or 8930000 or 9601461 or 9601462 or 9450022 or 8820212 or 8500022))), file);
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
    private static MushTownGame NewGame(CharaSlot chara, int mapId = MapId)
    {
        var game = new MushTownGame(new ShotOptions { Path = "drop-wiring.png" }, false, null);
        try
        {
            TestGame.EmptyInput(game);
            var save = new SaveData();
            save.Slots[0] = chara;
            TestGame.Get<CharaSession>(game, "_session").Save = save;
            TestGame.Get<CharaSession>(game, "_session").Slot = 0;
            TestGame.Get<MapSession>(game, "_mapSession").StandUp(mapId);
            Field<Dictionary<int, ItemData>>(game, "_items")[Glove] = new ItemData { ItemId = Glove, Name = "Glove", Slot = "Gv" };
            return game;
        }
        catch { game.Dispose(); throw; }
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

        public long ReadDropPrice(int itemId)
        {
            var head = ReadExactly(4);
            var p = ReadExactly(BitConverter.ToInt32(head));
            Assert.AreEqual(Net.DropItem, p[0]);
            Assert.AreEqual(itemId, BitConverter.ToInt32(p, 1));
            return BitConverter.ToInt64(p, 12 + p[10]);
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
            Assert.AreEqual((byte)1, p[11], "an active bag drop carries the sacrifice flag");
        }

        public void TakeCash(int uid, int itemId) =>
            Stream.Write(Net.Encode(Net.DropTake, w =>
            {
                w.Write(uid); w.Write(MapId); w.Write(7); w.Write(DropKind.Item); w.Write(itemId); w.Write(1); w.Write(0L);
            }));

        public void ReadCashDrop(int itemId, bool sacrifice)
        {
            var head = ReadExactly(4);
            var p = ReadExactly(BitConverter.ToInt32(head));
            Assert.AreEqual(Net.DropItem, p[0]);
            Assert.AreEqual(itemId, BitConverter.ToInt32(p, 1));
            Assert.AreEqual(1, BitConverter.ToInt32(p, 5));
            Assert.AreEqual(DropBagRule.Code("cash"), p[9]);
            Assert.AreEqual(0, p[10]);
            Assert.AreEqual((byte)(sacrifice ? 1 : 0), p[11], "the sacrifice flag must say whether this was a deliberate bag drop");
        }

        // The state bytes of the DropItem frame the client sent (null = none); the frame's
        // last byte is the sacrifice flag, which the caller says it expects.
        public byte[]? ReadDropItemState(bool sacrifice)
        {
            var head = ReadExactly(4);
            var p = ReadExactly(BitConverter.ToInt32(head));
            Assert.AreEqual(Net.DropItem, p[0]);
            Assert.AreEqual(Glove, BitConverter.ToInt32(p, 1));
            Assert.AreEqual((byte)(sacrifice ? 1 : 0), p[11 + p[10]]);
            return p[10] == 0 ? null : p[11..(11 + p[10])];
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
        for (int i = 0; i < Inventory.Capacity; i++) Assert.IsTrue(Inventory.AddPiece(chara, chara.NewPlainPiece(1040015)));
        using var game = NewGame(chara);
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        host.Spawn(5, StrongGlove().Encode());
        Pump(game, 1);
        host.Take(5, 7);
        PumpTake(game, 5);
        Assert.AreEqual(0, Inventory.Count(chara, "equip", Glove), "the full bag took nothing");
        CollectionAssert.AreEqual(StrongGlove().Encode(), host.ReadDropItemState(sacrifice: false));
    }

    // Dropping an enhanced piece from the bag sends its state; the piece leaves the bag.
    [TestMethod]
    public void DropFromBag_Online_SendsTheEnhancement()
    {
        var chara = new CharaSlot { Name = "hero" };
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = StrongGlove();
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        using var game = NewGame(chara);
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        game.DropFromBag(chara, "equip", Glove, 1, piece.Uid);
        CollectionAssert.AreEqual(StrongGlove().Encode(), host.ReadDropItemState(sacrifice: true));
        Assert.AreEqual(0, Inventory.Count(chara, "equip", Glove));
    }

    // Single player: a piece dropped on the ground, then a map change and back (the local world replays its drops) is still the 17-star piece.
    [TestMethod]
    public void LocalDrop_KeepsTheEnhancement_AcrossAMapChange()
    {
        var chara = new CharaSlot { Name = "hero" };
        var piece = chara.NewPlainPiece(Glove);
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
        host.ReadCashDrop(pet, sacrifice: true);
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
        host.ReadCashDrop(pet, sacrifice: false);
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

    // T-20261220213451: a priced drop goes into its own ETC stack; the bag drop sends that price back on the wire, and the shop pays the stack's price in full.
    [TestMethod]
    public void PricedCrystal_Online_KeepsItsPriceThroughPickupDropAndSale()
    {
        const int crystal = ItemData.WeeklyPowerCrystal;
        var chara = new CharaSlot { Name = "hero", Mesos = 0 };
        Assert.IsTrue(Inventory.AddPriced(chara, crystal, 81000000, 1));
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[crystal] = new ItemData { ItemId = crystal, Name = "Intense Power Crystal", Price = 1 };
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;

        host.Stream.Write(Net.Encode(Net.DropSpawn, w => new MobWorld.Drop(5, MapId, 10, 20, DropKind.Item, crystal, 1, 40500000, 10, 20, true, "etc").Encode(w)));
        Pump(game, 1);
        host.Stream.Write(Net.Encode(Net.DropTake, w => { w.Write(5); w.Write(MapId); w.Write(7); w.Write(DropKind.Item); w.Write(crystal); w.Write(1); w.Write(40500000L); }));
        PumpTake(game, 5);
        CollectionAssert.AreEqual(new[] { (81000000L, 1), (40500000L, 1) }, chara.PricedStacks!.Select(s => (s.Price, s.Count)).ToList());

        game.DropFromBag(chara, "etc", crystal, 1, price: 40500000);
        Assert.AreEqual(40500000L, host.ReadDropPrice(crystal));
        CollectionAssert.AreEqual(new[] { (81000000L, 1) }, chara.PricedStacks!.Select(s => (s.Price, s.Count)).ToList());

        TestGame.Set(game, "_shopStock", new List<int>()); // no keeper's shelf: only the bag side
        var rows = (System.Collections.ICollection)TestGame.Call(game, "ShopBagRows", 2)!; // the ETC tab
        Assert.AreEqual(1, rows.Count);
        TestGame.Call(game, "OpenQuantityPopup", true, crystal, "etc", false, 81000000L);
        TestGame.Call(game, "ConfirmSell");
        Assert.AreEqual(81000000L, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "etc", crystal));
        Assert.AreEqual(0, TestGame.Call(game, "ShopBuyback") is ShopBuybackList list ? list.Count : -1, "a crystal can not be bought back");
    }

    // Offline, a priced stack keeps its price on the ground: the amount of the ground drop is the stack's price.
    [TestMethod]
    public void PricedCrystal_Offline_DroppedStackKeepsItsPrice()
    {
        const int crystal = ItemData.WeeklyPowerCrystal;
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.AddPriced(chara, crystal, 81000000, 3));
        using var game = NewGame(chara);
        Field<Dictionary<int, ItemData>>(game, "_items")[crystal] = new ItemData { ItemId = crystal, Name = "Intense Power Crystal", Price = 1 };
        TestGame.Call(game, "StartLocalWorld");

        game.DropFromBag(chara, "etc", crystal, 3, price: 81000000);

        var drop = TestGame.Get<MapSession>(game, "_mapSession").Local!.DropsOn(MapId).Single();
        Assert.AreEqual((crystal, 3, 81000000L), (drop.Id, drop.Count, drop.Amount));
        Assert.AreEqual(0, Inventory.Count(chara, "etc", crystal));
    }

    // Offline, a priced stack picked up with a full ETC bag goes back on the ground with the same price.
    [TestMethod]
    public void PricedCrystal_Offline_PutBackWithAFullBag_KeepsItsPrice()
    {
        const int crystal = ItemData.WeeklyPowerCrystal;
        const int battle = 280030000;
        var chara = new CharaSlot { Name = "hero" };
        for (int i = 0; i < Inventory.Capacity; i++) Assert.IsTrue(Inventory.Add(chara, "etc", 4000100 + i, 1));
        using var game = NewGame(chara, battle);
        Field<Dictionary<int, ItemData>>(game, "_items")[crystal] = new ItemData { ItemId = crystal, Name = "Intense Power Crystal", Price = 1 };
        TestGame.Call(game, "StartLocalWorld");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 10;
        mover.Y = 86;
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        var placed = world.DropItem(battle, 10, 86, "etc", DropKind.Item, crystal, 3, 81000000);
        TestGame.Call(game, "RefreshLocalMobs"); // the ground view replays the placed drop

        Assert.IsNotNull(world.Pickup(placed.Uid, battle, 10, 86));
        TestGame.Call(game, "ApplyDropTake", placed.Uid, -1, true, DropKind.Item, crystal, 3, 81000000L);

        var back = world.DropsOn(battle).Single();
        Assert.AreNotEqual(placed.Uid, back.Uid);
        Assert.AreEqual((crystal, 3, 81000000L), (back.Id, back.Count, back.Amount));
        Assert.AreEqual(0, Inventory.Count(chara, "etc", crystal), "the full bag took nothing");
    }

    // Offline on the Chaos battle map: dropping one Eye with the feet inside the altar's
    // event box pays one Eye from the bag at once, but the altar flow waits for the
    // throw to land (T-20261222100913): the Eye pops and spins down first, and only the
    // landing is judged — eaten (shadow fading, altar marked) or, once the altar has
    // fired, landed as an ordinary drop where it fell.
    [TestMethod]
    public void AltarDrop_OfflineInTheBox_EatsOneEyeAndMarksTheAltar()
    {
        const int battle = 280030000;
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 2));
        using var game = TestGame.Loaded("altar-drop.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", battle); // the real map: footholds, VR and the altar comp the throw gate reads
        TestGame.Call(game, "StartLocalWorld");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 10;
        mover.Y = 86; // on the altar ground, inside the event box (x -173..211, y 30..148)

        game.DropFromBag(chara, "etc", ItemData.EyeOfFire, 1);

        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "the sacrifice took one Eye");
        Assert.AreEqual(0, Field<Dictionary<int, DropArt>>(game, "_drops").Count, "no ground pile");
        var throws = Field<List<EyeThrow>>(game, "_eyeThrows");
        Assert.AreEqual(1, throws.Count, "the Eye is on its way down first (the normal throw)");
        Assert.IsFalse(throws[0].Landed, "still in the air: nothing judged yet");
        Assert.IsFalse(TestGame.Get<MapSession>(game, "_mapSession").Local!.AltarSummoned(battle), "the altar has not fired before landing");

        throws[0].Update(0.5f); // 500 ms: past the 400 ms throw
        TestGame.Call(game, "ResolveLandedEyes");
        Assert.IsTrue(TestGame.Get<MapSession>(game, "_mapSession").Local!.AltarSummoned(battle), "the landing fired the altar");
        Assert.AreEqual(0, throws.Count, "the throw is spent");
        Assert.AreEqual(1, Field<List<SacrificeShadow>>(game, "_sacrificeShadows").Count, "the eaten Eye fades on the ground");

        // The altar has fired: a second Eye lands as an ordinary drop where it fell.
        game.DropFromBag(chara, "etc", ItemData.EyeOfFire, 1);
        Assert.AreEqual(1, throws.Count, "the second Eye throws too");
        throws[0].Update(0.5f);
        TestGame.Call(game, "ResolveLandedEyes");
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        Assert.AreEqual(1, drops.Count, "the refused Eye is a ground drop");
        Assert.AreEqual(DropState.Resting, drops.Values.Single().State, "at rest where it landed (no second throw)");
    }

    // A thrown Eye that lands with no world to judge it (the local world stopped
    // mid-flight, no link either) goes back to the bag instead of vanishing
    // (T-20261222100913 rework P2-1). SaveChara is a no-op in this shot-path env, so
    // only the bag count is asserted here.
    [TestMethod]
    public void AltarDrop_LandedWithNoWorld_EyeBackToBag()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 2));
        using var game = TestGame.Loaded("altar-refund-noworld.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        TestGame.Call(game, "StartLocalWorld");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 10;
        mover.Y = 86;
        game.DropFromBag(chara, "etc", ItemData.EyeOfFire, 1);
        var throws = Field<List<EyeThrow>>(game, "_eyeThrows");
        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "the throw paid one Eye out of the bag");
        Assert.AreEqual(1, throws.Count, "the Eye is on its way down");

        TestGame.Get<MapSession>(game, "_mapSession").StopLocal(); // the world stops mid-flight
        throws[0].Update(0.5f);
        TestGame.Call(game, "ResolveLandedEyes");

        Assert.AreEqual(2, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "no world to judge: the Eye is back in the bag");
        Assert.AreEqual(0, throws.Count, "the throw is spent");
        Assert.AreEqual(0, Field<Dictionary<int, DropArt>>(game, "_drops").Count, "nothing landed on the ground");
    }

    // Drops cleared while an Eye is still in flight (map change, disconnect): the
    // in-flight Eye has nowhere to land, so clearing refunds it to the bag
    // (T-20261222100913 rework P2-1).
    [TestMethod]
    public void AltarDrop_ClearedMidFlight_EyeBackToBag()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 2));
        using var game = TestGame.Loaded("altar-refund-clear.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        TestGame.Call(game, "StartLocalWorld");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 10;
        mover.Y = 86;
        game.DropFromBag(chara, "etc", ItemData.EyeOfFire, 1);
        var throws = Field<List<EyeThrow>>(game, "_eyeThrows");
        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "the throw paid one Eye out of the bag");
        Assert.AreEqual(1, throws.Count, "the Eye is on its way down");

        TestGame.Call(game, "ClearDrops"); // still in the air: never landed

        Assert.AreEqual(2, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "cleared mid-flight: the Eye is back in the bag");
        Assert.AreEqual(0, throws.Count, "no throw survives the clear");
    }

    // Online, the Eye lands but the send dies (the socket broke between the
    // Connected check and the write): SendDropItem returns false and the Eye goes
    // back to the bag instead of vanishing (T-20261222100913 rework P2-1). The
    // socket is swapped for a closed one under the client, so the write fails
    // deterministically while Connected (the read-loop flag) still reads true.
    [TestMethod]
    public void AltarDrop_SendFailsOnLanding_EyeBackToBag()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 2));
        using var game = TestGame.Loaded("altar-refund-sendfail.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        TestGame.Call(game, "StartLocalWorld");
        using var host = new FakeHost();
        Field<NetworkSession>(game, "_network").Client = host.Client;
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 10;
        mover.Y = 86;
        game.DropFromBag(chara, "etc", ItemData.EyeOfFire, 1); // online altar drop: the throw starts, nothing on the wire yet
        var throws = Field<List<EyeThrow>>(game, "_eyeThrows");
        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "the throw paid one Eye out of the bag");
        Assert.AreEqual(1, throws.Count, "the Eye is on its way down");

        var dead = new TcpClient();
        dead.Close();
        typeof(NetClient).GetField("_tcp", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(host.Client, dead);
        throws[0].Update(0.5f);
        TestGame.Call(game, "ResolveLandedEyes");

        Assert.AreEqual(2, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "send failed on landing: the Eye is back in the bag");
        Assert.AreEqual(0, throws.Count, "the throw is spent");
        Assert.AreEqual(0, Field<List<SacrificeShadow>>(game, "_sacrificeShadows").Count, "no optimistic shadow for a send that never went out");
    }

    // T-20261222214403: single player on the real battle map. A drop rests on a side platform while the flame stands; when
    // the flame goes the view falls to the floor, to the same spot the local judge has, and Z finds it there. A floor drop
    // does not move.
    [TestMethod]
    public void ZakumPlatformsGo_TheDropsOnThemFallToTheFloor()
    {
        const int battle = 280030000;
        using var game = TestGame.Loaded("zakum-drop-fall.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", battle);
        TestGame.Call(game, "StartLocalWorld");
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        Assert.IsTrue(world.TryAltarSacrifice(battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(battle);
        void TickUntilPlatforms(bool shown)
        {
            for (int i = 0; i < 800; i++)
            {
                world.Tick(100, new());
                foreach (BossPlatformsEvent e in world.TakeEvents(new[] { typeof(BossPlatformsEvent) }))
                {
                    Assert.AreEqual(shown, e.Shown);
                    TestGame.Call(game, "ApplyBossPlatforms", e);
                    return;
                }
            }
            Assert.Fail("the platforms did not change");
        }
        TickUntilPlatforms(true);

        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        mover.X = -400;
        mover.Y = -19;
        TestGame.Call(game, "DropToGround", "use", 2000001, 1, null, 0L);
        mover.X = 100;
        mover.Y = 86;
        TestGame.Call(game, "DropToGround", "use", 2000001, 1, null, 0L);
        var (high, low) = (drops.Single(d => d.Value.X == -400), drops.Single(d => d.Value.X == 100).Value);
        Assert.AreEqual(-19f, high.Value.Y, "on the standing platform");
        foreach (var d in drops.Values) d.Update(0.5f); // both landed

        TickUntilPlatforms(false);
        Assert.AreEqual((86f, -19f, DropState.Falling), (high.Value.Y, high.Value.FromY, high.Value.State), "it falls from the platform to the floor");
        Assert.AreEqual(world.DropsOn(battle).Single(d => d.Uid == high.Key).Y, high.Value.Y, "the judge has it at the same spot");
        Assert.AreEqual((86f, DropState.Resting), (low.Y, low.State), "the floor drop does not move");

        high.Value.Update(0.5f);
        mover.X = -400;
        mover.Y = 86;
        Assert.AreEqual(high.Key, (int)TestGame.Call(game, "ZPickupTarget")!, "Z finds it on the floor");
        Assert.IsNotNull(world.Pickup(high.Key, battle, -400, 86));
    }

    // A put-back is not a sacrifice: with the ETC bag full, picking up one Eye while
    // standing inside the altar's box fails, the Eye goes back on the ground at our
    // feet, and the altar stays unfired (the offline judge only runs for a deliberate
    // bag drop).
    [TestMethod]
    public void AltarDrop_OfflinePutBackInTheBox_LandsAgainUnjudged()
    {
        const int battle = 280030000;
        var chara = new CharaSlot { Name = "hero" };
        for (int i = 0; i < Inventory.Capacity; i++) Assert.IsTrue(Inventory.Add(chara, "etc", 4000100 + i, 1));
        using var game = NewGame(chara, battle);
        Field<Dictionary<int, ItemData>>(game, "_items")[ItemData.EyeOfFire] = new ItemData { ItemId = ItemData.EyeOfFire, Name = "Eye of Fire" };
        TestGame.Call(game, "StartLocalWorld");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 10;
        mover.Y = 86; // inside the altar's event box
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        var placed = world.DropItem(battle, 10, 86, "etc", DropKind.Item, ItemData.EyeOfFire, 1);
        TestGame.Call(game, "RefreshLocalMobs"); // the ground view replays the placed drop
        var drops = Field<Dictionary<int, DropArt>>(game, "_drops");
        Assert.IsTrue(drops.ContainsKey(placed.Uid));

        Assert.IsNotNull(world.Pickup(placed.Uid, battle, 10, 86));
        TestGame.Call(game, "ApplyDropTake", placed.Uid, -1, true, DropKind.Item, ItemData.EyeOfFire, 1, 0L);

        Assert.AreEqual(0, Inventory.Count(chara, "etc", ItemData.EyeOfFire), "the full bag took nothing");
        Assert.IsTrue(drops.Values.Any(d => d.Id == ItemData.EyeOfFire && d.State != DropState.Taken), "the Eye is back on the ground");
        Assert.IsFalse(world.AltarSummoned(battle), "a put-back never judges the altar");
    }

}
