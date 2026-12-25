using System.Net;
using System.Net.Sockets;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261212142743: the pets of the other players on this screen, and our own list going out. A fake host writes the frames a real server relays (a peer's
// State, his PetState) into a real NetClient and reads what the game sends back; the game runs its real PumpNet, ApplyRemote and ApplyPetState, and the
// pets run the same PetView step a pet of ours runs, on the feet of the peer's State.
[TestClass]
public sealed class PeerPetsTests
{
    private const int Town = 1000002; // the town floor at 275 runs from -810 to 630 in one piece, and the map needs no NPC art
    private const int Dusk = 5002197, Mazurka = 5002561, Florian = 5002665;
    private const int DuskPiece = 1802771, MazurkaPiece = 1802969, FlorianPiece = 1803035;
    private const int PeerId = 2;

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
            _stream.Write(Net.Encode(Net.Welcome, w => w.Write(1)));
            connecting.Wait();
        }

        public void Send(byte[] frame) => _stream.Write(frame);

        public void PetState(int owner, int warp, params (int Pet, int Gear)[] pets) =>
            Send(Net.PetStateFrame(new PetStateEvent(owner, warp, pets.Select(p => new PetStateEntry(p.Pet, p.Gear)).ToArray())));

        public byte[]? TryRead(int timeoutMs = 300)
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

        // The frames of one type the game has sent so far (the others are skipped).
        public List<byte[]> ReadAll(byte type)
        {
            var list = new List<byte[]>();
            while (TryRead(200) is { } p)
                if (p[0] == type) list.Add(p);
            return list;
        }

        public void Dispose()
        {
            Client.Dispose();
            _tcp.Dispose();
            _listener.Stop();
        }
    }

    private static MushTownGame Online(FakeHost host)
    {
        var chara = new CharaSlot { Name = "hero" };
        Inventory.Ensure(chara);
        var game = TestGame.Loaded("peer-pets.png", chara);
        try
        {
            TestGame.Call(game, "LoadMapData", Town);
            TestGame.Call(game, "Spawn");
            TestGame.Get<NetworkSession>(game, "_network").Client = host.Client;
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static float GroundY(MushTownGame game, float x) =>
        SceneMath.FootholdY(SceneMath.GroundBelow(game.GameMap.Footholds, (int)x, 274)!, (int)x);

    // The peer's State as the server relays it: his feet (on the town floor at x), the pose and which way he faces.
    private static void PeerAt(MushTownGame game, int id, float x, byte action = Net.ActStand, bool right = true, float? y = null) =>
        TestGame.Call(game, "ApplyRemote", new RemoteEvent(false, id, TestGame.Get<MapSession>(game, "_mapSession").Id, x, y ?? GroundY(game, x), action, 0, right));
    private static void Peer(MushTownGame game, float x, byte action = Net.ActStand, bool right = true, float? y = null) =>
        PeerAt(game, PeerId, x, action, right, y);

    private static PeerArt PeerOf(MushTownGame game, int id) => TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes")[id];
    private static PeerArt PeerOf(MushTownGame game) => PeerOf(game, PeerId);
    private static List<PetView> PetsOf(MushTownGame game, int id) => PeerOf(game, id).Owner.Get<PeerPets>()!.Views;
    private static List<PetView> PetsOf(MushTownGame game) => PetsOf(game, PeerId);

    // The net frame of the game: what a client with this frame count reads is in the queue; PumpNet applies it.
    private static void Pump(MushTownGame game, Func<bool> done)
    {
        for (int i = 0; i < 500; i++)
        {
            TestGame.Call(game, "PumpNet");
            if (done()) return;
            Thread.Sleep(10);
        }
        Assert.Fail("the frames did not reach the game");
    }

    private static void Step(MushTownGame game, PeerArt peer, int frames)
    {
        for (int i = 0; i < frames; i++) TreeUpdate.UpdateObject(peer.Owner, 1f / 60);
    }
    private static void Step(MushTownGame game, int frames) => Step(game, PeerOf(game), frames);

    private static void Time(MushTownGame game, double ms) => TestGame.Set(game, "_timeMs", ms);

    private static MushTownGame WithThreePets(FakeHost host, bool withGear = false)
    {
        var game = Online(host);
        try
        {
            Peer(game, 135);
            host.PetState(PeerId, 0, (Dusk, withGear ? DuskPiece : 0), (Mazurka, withGear ? MazurkaPiece : 0), (Florian, withGear ? FlorianPiece : 0));
            Pump(game, () => PetsOf(game).Count == 3);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    [TestMethod]
    public void TwoPeersWithTheSamePetAtTheSameIndex_StartTheirTurnOnDifferentFrames()
    {
        const int other = 3;
        using var host = new FakeHost();
        var game = Online(host);
        using (game)
        {
            PeerAt(game, PeerId, 100);
            PeerAt(game, other, 400);
            host.PetState(PeerId, 0, (Dusk, 0));
            host.PetState(other, 0, (Dusk, 0));
            Pump(game, () => PetsOf(game, PeerId).Count == 1 && PetsOf(game, other).Count == 1);
            var mine = PetsOf(game, PeerId)[0];
            var theirs = PetsOf(game, other)[0];
            Assert.AreEqual(Dusk, mine.ItemId);
            Assert.AreEqual(mine.ItemId, theirs.ItemId);
            Assert.AreEqual(mine.Index, theirs.Index);
            Assert.AreEqual(PeerId, mine.RandomOwnerId);
            Assert.AreEqual(other, theirs.RandomOwnerId);
            Step(game, PeerOf(game, PeerId), 120); // the floor is cut into 90 px pieces: let both reach their spot first
            Step(game, PeerOf(game, other), 120);
            PeerAt(game, PeerId, 100, right: false);
            PeerAt(game, other, 400, right: false);
            var firstTurn = new int[2];
            for (int frame = 1; frame <= 120; frame++)
            {
                Step(game, PeerOf(game, PeerId), 1);
                Step(game, PeerOf(game, other), 1);
                for (int i = 0; i < 2; i++)
                {
                    var view = i == 0 ? mine : theirs;
                    if (firstTurn[i] == 0 && view.Action == "stand1") firstTurn[i] = frame;
                }
            }
            Assert.IsTrue(firstTurn.All(f => f > 0), "both turned within two seconds");
            Assert.AreNotEqual(firstTurn[0], firstTurn[1], $"the two players' turn waits are separate: {string.Join(",", firstTurn)}");
        }
    }

    [TestMethod]
    public void APeersList_BuildsHisPetsBesideHim_InTheOrderOfTheList_AsChildrenOfHisObject()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        var views = PetsOf(game);
        CollectionAssert.AreEqual(new[] { Dusk, Mazurka, Florian }, views.Select(v => v.ItemId).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, views.Select(v => v.Index).ToArray());
        var peer = PeerOf(game);
        foreach (var view in views)
        {
            Assert.AreSame(peer.Owner, view.Owner.Parent, "a child of the peer's object: it leaves with him");
            Assert.IsFalse(view.Teleport.Playing, "coming up beside him is no teleport");
            Assert.IsNotNull(view.Ground);
            Assert.AreEqual(GroundY(game, view.X), view.Y, 1f, "on the floor");
        }
        Step(game, 120); // the floor is cut in 90 px pieces: a spot past the end of his piece is put on its edge, and the walk goes the rest
        Assert.AreEqual(135f + PetFollow.SpotX(0, 0), views[0].X, 0.01f, "the first on his left");
        Assert.AreEqual(135f + PetFollow.SpotX(0, 1), views[1].X, 0.01f, "the second on his right");
        Assert.AreEqual(135f + PetFollow.SpotX(0, 2), views[2].X, 0.01f, "the third on the left again, one step further out");
        Assert.IsTrue(TestGame.Get<GameObject>(game, "_world").Children.Contains(peer.Owner));
        Assert.IsFalse(TestGame.Get<GameObject>(game, "_world").Children.Contains(views[0].Owner), "not a child of the world: no second owner of its life");
    }

    [TestMethod]
    public void TheirPets_FollowHisState_WalkAfterHim_AndAreStillThereWhenHeStops()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        var first = PetsOf(game)[0];
        float x = 100;
        for (int i = 0; i < 40; i++)
        {
            x += 2.3f;
            Peer(game, x, Net.ActWalk);
            Step(game, 1);
        }
        Assert.AreEqual("move", first.Action, "the pet walks after him");
        Assert.IsTrue(first.FacingRight, "and looks the way it walks");
        Assert.IsTrue(first.X > 100 + PetFollow.SpotX(0, 0) + 10, "and has come along");
        Step(game, 200);
        Assert.AreEqual(x + PetFollow.SpotX(0, 0), first.X, 0.5f, "it stops on its spot beside him");
        Assert.IsTrue(first.Action is "stand0" or "stand1", "standing (now and then it turns on the spot)");
    }

    [TestMethod]
    public void TheirPets_AreRecalledBesideHim_AtFourHundredPx_ButNotJustUnderIt()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        var first = PetsOf(game)[0];
        float spot = first.X; // 60 px left of him at 100
        Peer(game, spot + 380); // a 380 px line: under the rule, it walks
        Step(game, 1);
        Assert.IsFalse(first.Teleport.Playing, "under 400 px it walks");
        Assert.AreEqual("move", first.Action);
        Peer(game, first.X + 420); // now 420 px from where it walked to
        Step(game, 1);
        Assert.IsTrue(first.Teleport.Playing, "400 px or more: it is put beside him with the burst");
        Assert.AreEqual(PeerOf(game).X - PetFollow.SideGap, first.X, 0.01f);
    }

    [TestMethod]
    public void WhenHeIsOnARope_TheirPetsGoOntoHisBack_AndComeOffWhenHeDoes()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        var views = PetsOf(game);
        Peer(game, 100, Net.ActRope, true, GroundY(game, 100) - 60);
        Step(game, 1);
        Assert.IsTrue(views.All(v => v.OnBack), "on his back");
        Assert.IsTrue(views.All(v => v.Teleport.Playing), "going onto it is a teleport");
        Assert.IsTrue(views.All(v => v.X == PeerOf(game).X && v.Y == PeerOf(game).Y), "all on his own spot");
        Peer(game, 100, Net.ActLadder, true, GroundY(game, 100) - 80);
        Step(game, 1);
        Assert.IsTrue(views.All(v => v.OnBack), "a ladder carries them too");
        Peer(game, 100);
        Step(game, 1);
        Assert.IsTrue(views.All(v => !v.OnBack), "off the rope they stand again");
    }

    [TestMethod]
    public void AChangedList_AddsAPet_TakesOneBack_AndKeepsTheOnesThatStay()
    {
        using var host = new FakeHost();
        using var game = Online(host);
        Peer(game, 100);
        host.PetState(PeerId, 0, (Dusk, 0));
        Pump(game, () => PetsOf(game).Count == 1);
        var dusk = PetsOf(game)[0];
        host.PetState(PeerId, 0, (Dusk, 0), (Mazurka, 0), (Florian, 0));
        Pump(game, () => PetsOf(game).Count == 3);
        Assert.AreSame(dusk, PetsOf(game)[0], "the pet that was out stays where it is");
        Assert.AreEqual(3, PeerOf(game).Owner.Children.Count, "three pet objects hang on him");
        var mazurka = PetsOf(game)[1];
        var florian = PetsOf(game)[2];
        host.PetState(PeerId, 0, (Dusk, 0), (Florian, 0)); // the second one was taken back
        Pump(game, () => PetsOf(game).Count == 2);
        Assert.AreSame(dusk, PetsOf(game)[0]);
        Assert.AreSame(florian, PetsOf(game)[1], "the third moves up and is the same pet");
        Assert.AreEqual(1, florian.Index, "and stands where the second stood");
        Assert.AreEqual(2, PeerOf(game).Owner.Children.Count);
        Assert.IsNull(mazurka.Owner.Parent, "the taken back pet is off the tree");
        host.PetState(PeerId, 0); // all taken back
        Pump(game, () => PetsOf(game).Count == 0);
        Assert.AreEqual(0, PeerOf(game).Owner.Children.Count);
    }

    [TestMethod]
    public void TheirEquipment_ShowsAtOnce_ChangesAndComesOff()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host, withGear: true);
        var views = PetsOf(game);
        CollectionAssert.AreEqual(new[] { DuskPiece, MazurkaPiece, FlorianPiece }, views.Select(v => v.GearId).ToArray());
        Assert.IsTrue(views.All(v => v.Gear != null), "each wears the art of its piece");
        Assert.AreEqual(DuskPiece, views[0].Gear!.EquipId);
        Assert.AreEqual(Dusk, views[0].Gear!.PetId);
        host.PetState(PeerId, 0, (Dusk, 0), (Mazurka, 1802653), (Florian, FlorianPiece)); // Dusk's off, Mazurka changes to the generic key
        Pump(game, () => views[0].GearId == 0);
        Assert.IsNull(views[0].Gear, "taken off");
        Assert.AreEqual(1802653, views[1].GearId);
        Assert.AreEqual(1802653, views[1].Gear!.EquipId, "changed");
        Assert.AreEqual(FlorianPiece, views[2].GearId, "the rest stay");
        Assert.AreSame(views[2], PetsOf(game)[2]);
    }

    [TestMethod]
    public void APetOrAPieceThisMachineHasNoArtFor_IsLeftOut_AndTheRestStillShow()
    {
        using var host = new FakeHost();
        var game = Online(host);
        using (game)
        {
            Peer(game, 100);
            host.PetState(PeerId, 0, (5009999, 0), (Dusk, 1809999), (Mazurka, 0));
            Pump(game, () => PetsOf(game).Count == 2);
            var views = PetsOf(game);
            CollectionAssert.AreEqual(new[] { Dusk, Mazurka }, views.Select(v => v.ItemId).ToArray(), "no art, no pet");
            CollectionAssert.AreEqual(new[] { 0, 1 }, views.Select(v => v.Index).ToArray(), "and no gap in the places");
            Assert.AreEqual(1809999, views[0].GearId);
            Assert.IsNull(views[0].Gear, "a piece it has no art for is not drawn; the pet is");
            Step(game, 5); // and nothing throws on the way
        }
    }

    [TestMethod]
    public void AListBeforeHisState_IsDropped_AndTheNextOneAfterItBuildsThePets()
    {
        using var host = new FakeHost();
        using var game = Online(host);
        host.PetState(PeerId, 0, (Dusk, 0));
        Thread.Sleep(100);
        TestGame.Call(game, "PumpNet");
        Assert.AreEqual(0, TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes").Count, "no peer, no pets");
        Peer(game, 100);
        Assert.AreEqual(0, PetsOf(game).Count, "the list was not kept");
        host.PetState(PeerId, 0, (Dusk, 0));
        Pump(game, () => PetsOf(game).Count == 1);
    }

    [TestMethod]
    public void WhenTheOwnersWarpCountChanges_TheirPetsAreRecalledWithTheBurst_ButTheFirstListIsOnlyTheBaseline()
    {
        using var host = new FakeHost();
        var game = Online(host);
        using (game)
        {
            Peer(game, 100);
            host.PetState(PeerId, 7, (Dusk, 0), (Mazurka, 0));
            Pump(game, () => PetsOf(game).Count == 2);
            Assert.IsTrue(PetsOf(game).All(v => !v.Teleport.Playing), "the first list: warp 7 is only remembered");
            Step(game, 40);
            host.PetState(PeerId, 7, (Dusk, 0), (Mazurka, 0));
            Pump(game, () => true);
            Thread.Sleep(50);
            TestGame.Call(game, "PumpNet");
            Assert.IsTrue(PetsOf(game).All(v => !v.Teleport.Playing), "the same count again (the resend) is nothing");
            host.PetState(PeerId, 8, (Dusk, 0), (Mazurka, 0), (Florian, 0));
            Pump(game, () => PetsOf(game).Count == 3);
            var views = PetsOf(game);
            Assert.IsTrue(views[0].Teleport.Playing && views[1].Teleport.Playing, "the pets that were out are put beside him with the burst");
            Assert.IsFalse(views[2].Teleport.Playing, "a pet that comes up with it is not a teleport");
        }
    }

    private static bool InTree(GameObject root, GameObject node) => root == node || root.Children.Any(c => InTree(c, node));

    [TestMethod]
    public void WhenThePeerLeaves_OrWeChangeMap_HisPetsGoWithHim()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        var world = TestGame.Get<GameObject>(game, "_world");
        var pets = PetsOf(game).Select(v => v.Owner).ToList();
        Assert.IsTrue(pets.All(p => InTree(world, p)));
        host.Send(Net.Encode(Net.Leave, w => w.Write(PeerId))); // the server's word: he left or walked to another map
        Pump(game, () => TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes").Count == 0);
        Assert.IsFalse(pets.Any(p => InTree(world, p)), "no pet of his is left in the world: the tree does not step them and the scene does not draw them");

        Peer(game, 100); // he comes back (a new peer: his pets come with the next list)
        Assert.AreEqual(0, PetsOf(game).Count);
        host.PetState(PeerId, 0, (Dusk, 0));
        Pump(game, () => PetsOf(game).Count == 1);
        var one = PetsOf(game)[0].Owner;
        TestGame.Call(game, "ClearPeers"); // our own map change, a link that dropped, back to the characters
        Assert.AreEqual(0, TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes").Count);
        Assert.IsFalse(InTree(world, one));
    }

    // ---- our own list ----

    private static List<(byte Type, byte[] Frame)> Sent(FakeHost host)
    {
        var all = new List<(byte, byte[])>();
        while (host.TryRead(150) is { } p) all.Add((p[0], p));
        return all;
    }

    [TestMethod]
    public void OurPets_GoOutAfterOurState_WhenTheyChange_AndAgainEvery500Ms()
    {
        using var host = new FakeHost();
        var game = Online(host);
        using (game)
        {
            var chara = game.Chara!;
            chara.PetSlots = new List<CashPiece?> { new() { ItemId = Dusk, Uid = 1 }, new() { ItemId = Mazurka, Uid = 2 }, null };
            TestGame.Call(game, "SyncPets");
            Time(game, 1000);
            TestGame.Call(game, "PumpNet");
            var first = Sent(host).Where(f => f.Type == Net.PetState).ToList();
            Assert.AreEqual(1, first.Count);
            using (var ms = new MemoryStream(first[0].Frame, 1, first[0].Frame.Length - 1))
            using (var r = new BinaryReader(ms))
            {
                var body = Net.ReadPetState(r, 0);
                Assert.AreEqual(ms.Length, ms.Position, "exactly the body");
                CollectionAssert.AreEqual(new[] { new PetStateEntry(Dusk, 0), new PetStateEntry(Mazurka, 0) }, body.Pets);
            }
            Time(game, 1100);
            TestGame.Call(game, "PumpNet");
            Assert.AreEqual(0, Sent(host).Count(f => f.Type == Net.PetState), "unchanged and under 500 ms: nothing");
            Time(game, 1500);
            TestGame.Call(game, "PumpNet");
            Assert.AreEqual(1, Sent(host).Count(f => f.Type == Net.PetState), "500 ms: again");

            // equipment goes on through the Pet page's own data: the next frame carries it
            chara.PetSlots[0]!.Gear = new CashPiece { ItemId = DuskPiece, Uid = 9 };
            TestGame.Call(game, "SyncPets");
            Time(game, 1516);
            TestGame.Call(game, "PumpNet");
            var worn = Sent(host).Where(f => f.Type == Net.PetState).ToList();
            Assert.AreEqual(1, worn.Count);
            using (var ms = new MemoryStream(worn[0].Frame, 1, worn[0].Frame.Length - 1))
            using (var r = new BinaryReader(ms))
                Assert.AreEqual(DuskPiece, Net.ReadPetState(r, 0).Pets[0].Gear);

            // every pet taken back: one empty list, then nothing
            chara.PetSlots[0] = null;
            chara.PetSlots[1] = null;
            TestGame.Call(game, "SyncPets");
            Time(game, 1532);
            TestGame.Call(game, "PumpNet");
            Time(game, 2600);
            TestGame.Call(game, "PumpNet");
            var gone = Sent(host).Where(f => f.Type == Net.PetState).ToList();
            Assert.AreEqual(1, gone.Count, "one empty list, and no resend of it");
            Assert.AreEqual(0, gone[0].Frame[2], "count 0");
        }
    }

    [TestMethod]
    public void ANewMapOrARespawn_BumpsTheWarpCountOurListCarries()
    {
        using var host = new FakeHost();
        var game = Online(host);
        using (game)
        {
            game.Chara!.PetSlots = new List<CashPiece?> { new() { ItemId = Dusk, Uid = 1 }, null, null };
            TestGame.Call(game, "SyncPets");
            Time(game, 1000);
            TestGame.Call(game, "PumpNet");
            var firstList = Sent(host).Single(f => f.Type == Net.PetState).Frame;
            TestGame.Call(game, "RecoverPets");
            Time(game, 1016);
            TestGame.Call(game, "PumpNet");
            var after = Sent(host).Where(f => f.Type == Net.PetState).ToList();
            Assert.AreEqual(1, after.Count, "the warp count is a change: it goes out at once");
            Assert.AreEqual((firstList[1] + 1) % 256, after[0].Frame[1], "one more than before");
        }
    }

    // ---- the draw list ----

    [TestMethod]
    public void TheirPets_AreOnTheDrawList_OnTheGroundOrOnHisBack_LikeOurOwn()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        var views = PetsOf(game);
        var draws = new List<(int y, ActorLayer layer, Action draw)>();
        TestGame.Call(game, "AddPetDraws", draws, views, 274);
        Assert.AreEqual(3, draws.Count);
        Assert.IsTrue(draws.All(d => d.layer == ActorLayer.Pet), "beside him: on the ground, on their own line");
        CollectionAssert.AreEqual(views.Select(v => ActorOrder.Line(v.Y)).Reverse().ToArray(), draws.Select(d => d.y).ToArray(), "the last pet first");
        Peer(game, 100, Net.ActRope, true, 214);
        Step(game, 1);
        draws.Clear();
        TestGame.Call(game, "AddPetDraws", draws, views, 214);
        Assert.IsTrue(draws.All(d => d.layer == ActorLayer.PetOnBack && d.y == 214), "on his back: in front of him on his line");
    }

    // ---- two games and a real server ----

    // The double window check, as far as a test can go: two real games, one real GameServer, real clients. The sender's game wears pets through its Pet page data and
    // runs its PumpNet; the receiver's game runs its own PumpNet and shows them. Wear, swap, take back, a player who comes in later and a link that ends.
    [TestMethod]
    public void TwoGamesAndARealServer_ThePetsOfOneAreShownByTheOther_ThroughEveryChange()
    {
        const int mapId = SaveStore.StartMap;
        var ground = new FootholdItem { X1 = 0, Y1 = 100, X2 = 1000, Y2 = 100 };
        var map = new MapData { Info = new MapInfo { SpawnX = 300, SpawnY = 100, ReturnMap = mapId }, Footholds = [ground] };
        var character = new CharaSlot { Name = "Alice" };
        Inventory.Ensure(character);
        using var senderGame = TestGame.Loaded("pets-sender.png", character);
        using var receiverGame = TestGame.Loaded("pets-receiver.png", new CharaSlot());
        foreach (var game in new[] { senderGame, receiverGame })
        {
            TestGame.Get<MapSession>(game, "_mapSession").StandUp(mapId, map, ground);
            TestGame.Get<PlayerMover>(game, "_mover").Map = map;
            var charas = TestGame.Get<Dictionary<(int skin, string action), CharaData>>(game, "_charas");
            charas[(0, "stand1")].Frames.Add(new CharaFrame());
        }
        TestGame.Get<PlayerMover>(senderGame, "_mover").Land(300, 100, ground);
        TestGame.Get<PlayerMover>(receiverGame, "_mover").Land(600, 100, ground);

        using var server = new GameServer(_ => { }, TestGame.Get<string>(senderGame, "_assetsDir"), 0); // port 0: the system gives a free one, nothing can take it between the choice and the listen
        server.Start();
        int port = server.Port;
        using var sender = new NetClient(_ => { });
        using var receiver = new NetClient(_ => { });
        sender.Connect("127.0.0.1", port);
        receiver.Connect("127.0.0.1", port);
        TestGame.Get<NetworkSession>(senderGame, "_network").Client = sender;
        TestGame.Get<NetworkSession>(receiverGame, "_network").Client = receiver;
        var peers = TestGame.Get<Dictionary<int, PeerArt>>(receiverGame, "_remotes");
        TestGame.Call(receiverGame, "PumpNet"); // the receiver is on the map for the server

        void SenderFrame(double ms)
        {
            Time(senderGame, ms);
            TestGame.Call(senderGame, "SyncPets");
            TestGame.Call(senderGame, "PumpNet");
        }
        List<PetView> Shown() => peers.TryGetValue(sender.PlayerId, out var p) ? p.Owner.Get<PeerPets>()!.Views : new List<PetView>();
        void Until(Func<bool> ready)
        {
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (!ready() && timeout.Elapsed < TimeSpan.FromSeconds(10))
            {
                TestGame.Call(receiverGame, "PumpNet");
                Thread.Sleep(10);
            }
            Assert.IsTrue(ready(), "network event did not arrive");
        }

        // two pets go on
        character.PetSlots = new List<CashPiece?> { new() { ItemId = Dusk, Uid = 1 }, new() { ItemId = Mazurka, Uid = 2 }, null };
        SenderFrame(1000);
        Until(() => Shown().Count == 2);
        CollectionAssert.AreEqual(new[] { Dusk, Mazurka }, Shown().Select(v => v.ItemId).ToArray());
        Assert.IsTrue(Shown().All(v => v.Owner.Parent == peers[sender.PlayerId].Owner), "they hang on the peer");

        // a piece on the first one, a third pet in the empty box
        character.PetSlots[0]!.Gear = new CashPiece { ItemId = DuskPiece, Uid = 9 };
        character.PetSlots[2] = new CashPiece { ItemId = Florian, Uid = 3 };
        SenderFrame(1016);
        Until(() => Shown().Count == 3);
        Assert.AreEqual(DuskPiece, Shown()[0].GearId, "the piece shows at once");
        Assert.AreEqual(0, Shown()[1].GearId);

        // the middle one is taken back
        character.PetSlots[1] = null;
        SenderFrame(1032);
        Until(() => Shown().Count == 2);
        CollectionAssert.AreEqual(new[] { Dusk, Florian }, Shown().Select(v => v.ItemId).ToArray());

        // a player who comes in later: the server stored nothing, the sender's next list is what reaches him (within PetStateSync.KeepAliveMs)
        using var late = new NetClient(_ => { });
        late.Connect("127.0.0.1", port);
        late.SendState(mapId, 700, 100, Net.ActStand, 0, true);
        SenderFrame(1100);
        Thread.Sleep(100);
        Assert.IsFalse(late.TryTakePetState(out _), "nothing at once: the list did not change and 500 ms are not up");
        SenderFrame(1532);
        PetStateEvent heard = default;
        Assert.IsTrue(SpinWait.SpinUntil(() => late.TryTakePetState(out heard), 5000), "the repeat reaches him");
        Assert.AreEqual(sender.PlayerId, heard.Id);
        CollectionAssert.AreEqual(new[] { new PetStateEntry(Dusk, DuskPiece), new PetStateEntry(Florian, 0) }, heard.Pets);

        // every pet taken back, then the link ends
        character.PetSlots[0] = null;
        character.PetSlots[2] = null;
        SenderFrame(1548);
        Until(() => peers.ContainsKey(sender.PlayerId) && Shown().Count == 0); // (the late player is a peer too)
        var peerObject = peers[sender.PlayerId].Owner;
        character.PetSlots[0] = new CashPiece { ItemId = Mazurka, Uid = 4 };
        SenderFrame(1564);
        Until(() => Shown().Count == 1);
        var petObject = Shown()[0].Owner;
        sender.Dispose();
        Until(() => !peers.ContainsKey(sender.PlayerId));
        var world = TestGame.Get<GameObject>(receiverGame, "_world");
        Assert.IsFalse(InTree(world, peerObject) || InTree(world, petObject), "the peer and his pet are gone from the receiver's world");
    }

    // The pets of other players take nothing and no drop flies to them (T-20261216115107, T-20261212142743: not done on purpose): the pickup scan walks our own pets only, so
    // a drop that lies at the feet of a peer's pets is asked for by none of them, and when a pet of ours asks it is that pet and never a view of the peer.
    [TestMethod]
    public void ADropAtTheFeetOfAPeersPets_IsNeverAskedForByThem_AndAPetOfOursStillIs()
    {
        using var host = new FakeHost();
        using var game = WithThreePets(host);
        Step(game, 120); // they stand on their spots beside him at 135
        var theirs = PetsOf(game);
        var ours = TestGame.Get<List<PetView>>(game, "_pets");
        int me = host.Client.PlayerId;
        float y = GroundY(game, 135);
        TestGame.Call(game, "ApplyDropSpawn", 8001, 135f, y, 135f, y, "use", DropKind.Item, 2000002, 1, 0L, false, null, me);
        var drop = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops")[8001];
        Time(game, 0);
        TestGame.Call(game, "PetPickupTick");
        Assert.IsNull(drop.PetPicker, "we have no pet out: nobody asks, though three of his stand on it");

        game.Chara!.PetSlots = new List<CashPiece?> { new() { ItemId = Dusk, Uid = 1 }, null, null };
        TestGame.Call(game, "SyncPets");
        foreach (var pet in ours) { pet.X = 135; pet.Y = y; pet.OnBack = false; }
        Time(game, 1000);
        TestGame.Call(game, "PetPickupTick");
        Assert.IsNotNull(drop.PetPicker, "a pet of ours asks for it");
        Assert.IsTrue(ours.Contains(drop.PetPicker!), "and it is ours");
        Assert.IsFalse(theirs.Contains(drop.PetPicker!), "never one of his");
    }
}
