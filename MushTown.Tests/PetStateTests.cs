using System.Net;
using System.Net.Sockets;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261212142743: the pets of a player in the net. The owner's client sends which pets are out and what they wear (PetState, 61), the server only
// relays it to the same map, and the other clients run the pets' follow rules themselves on his State (so no place goes on the wire). The first half
// is the message and the sending rule; the second half is the real server and real clients on loopback.
[TestClass]
public class PetStateTests
{
    private static PetStateEntry[] Pets(params (int Pet, int Gear)[] list) => list.Select(p => new PetStateEntry(p.Pet, p.Gear)).ToArray();

    // ---- the message ----

    [TestMethod]
    public void TheMessageNumber_Is61_AndNoOtherMessageUsesIt()
    {
        Assert.AreEqual(61, Net.PetState);
        var used = typeof(Net).GetFields().Where(f => f.IsLiteral && f.FieldType == typeof(byte) && f.Name != "Welcome" && !f.Name.StartsWith("Act") && !f.Name.StartsWith("State") && f.Name != "BlockPct")
            .Select(f => (byte)f.GetRawConstantValue()!).ToList();
        // Leave and StateDead are both 4 (a State flag and a message type): that old pair is the only repeat
        Assert.AreEqual(1, used.Count(v => v == 61));
    }

    [TestMethod]
    public void Encode_RoundTrips_ZeroToThreePets_WithTheirEquipment()
    {
        foreach (var pets in new[]
        {
            Pets(),
            Pets((5002197, 0)),
            Pets((5002197, 1802771), (5002561, 0)),
            Pets((5002197, 1802771), (5002561, 1802969), (5002665, 1803035)),
        })
        {
            byte[] frame = Net.PetStateFrame(new PetStateEvent(7, 200, pets));
            Assert.AreEqual(4 + 1 + 4 + 2 + 8 * pets.Length, frame.Length, "length header, type, id, warp, count, then 8 bytes a pet");
            Assert.AreEqual(Net.PetState, frame[4]);
            using var ms = new MemoryStream(frame, 5, frame.Length - 5);
            using var r = new BinaryReader(ms);
            var back = Net.ReadPetState(r, r.ReadInt32());
            Assert.AreEqual(ms.Length, ms.Position, "the body is read to its end");
            Assert.AreEqual(7, back.Id);
            Assert.AreEqual(200, back.Warp);
            CollectionAssert.AreEqual(pets, back.Pets);
        }
    }

    [TestMethod]
    public void Read_RefusesMoreThanThreePets_AndACutBody()
    {
        var four = Net.Encode(Net.PetState, w => { w.Write((byte)0); w.Write((byte)4); for (int i = 0; i < 8; i++) w.Write(i); });
        using (var ms = new MemoryStream(four, 5, four.Length - 5))
        using (var r = new BinaryReader(ms))
            Assert.ThrowsException<FormatException>(() => Net.ReadPetState(r, 1));
        var cut = Net.Encode(Net.PetState, w => { w.Write((byte)0); w.Write((byte)2); w.Write(5002197); w.Write(0); w.Write(5002561); });
        using (var ms = new MemoryStream(cut, 5, cut.Length - 5))
        using (var r = new BinaryReader(ms))
            Assert.ThrowsException<EndOfStreamException>(() => Net.ReadPetState(r, 1));
    }

    [TestMethod]
    public void TheClientBody_IsTheServerFrameWithoutItsIdAndHeader()
    {
        var pets = Pets((5002197, 1802771), (5002561, 0));
        byte[] sent = Net.Encode(Net.PetState, w => Net.WritePetState(w, 9, pets)); // what NetClient.SendPetState writes
        byte[] relayed = Net.PetStateFrame(new PetStateEvent(3, 9, pets));
        Assert.AreEqual(sent.Length + 4, relayed.Length, "the relay adds the sender's 4 byte id");
        CollectionAssert.AreEqual(sent[5..], relayed[9..]);
    }

    // ---- when it is sent ----

    [TestMethod]
    public void Rule_SendsAChange_AndRepeatsAfter500Ms_ButNotBefore()
    {
        var rule = new PetStateSync();
        var one = Pets((5002197, 0));
        Assert.IsTrue(rule.Due(one, 0, 1000), "the first list goes out");
        Assert.IsFalse(rule.Due(one, 0, 1016), "the same list a frame later does not");
        Assert.IsFalse(rule.Due(one, 0, 1499), "and not before 500 ms");
        Assert.IsTrue(rule.Due(one, 0, 1500), "at 500 ms it goes again (a newcomer needs it)");
        Assert.IsFalse(rule.Due(one, 0, 1516), "the repeat restarts the 500 ms");
        Assert.IsTrue(rule.Due(Pets((5002197, 1802771)), 0, 1520), "a worn piece is a change");
        Assert.IsTrue(rule.Due(Pets((5002197, 1802771), (5002561, 0)), 0, 1530), "a second pet is a change");
        Assert.IsTrue(rule.Due(Pets((5002561, 0), (5002197, 1802771)), 0, 1540), "so is the order");
        Assert.IsTrue(rule.Due(Pets((5002561, 0), (5002197, 1802771)), 1, 1550), "and a teleport of the pets (the warp count)");
    }

    [TestMethod]
    public void Rule_TakingEveryPetBack_SendsOneEmptyList_AndAPlayerWithNoPetSendsNothing()
    {
        var rule = new PetStateSync();
        Assert.IsFalse(rule.Due(Pets(), 0, 0), "never had a pet: nothing on the wire");
        Assert.IsFalse(rule.Due(Pets(), 3, 5000), "not after any time either, or after a warp");
        Assert.IsTrue(rule.Due(Pets((5002197, 0)), 3, 6000));
        Assert.IsTrue(rule.Due(Pets(), 3, 6016), "all taken back: the empty list goes out once");
        Assert.IsFalse(rule.Due(Pets(), 3, 6032));
        Assert.IsFalse(rule.Due(Pets(), 4, 9000), "and it is not repeated");
        Assert.IsTrue(rule.Due(Pets((5002197, 0)), 4, 9016), "a pet again: the list goes out at once");
    }

    // ---- the ground a peer stands on ----

    private static MapData MapOf(params FootholdItem[] footholds) => new() { Footholds = footholds.ToList() };

    [TestMethod]
    public void OwnerGround_IsTheFootholdUnderHisFeet_AndNullInTheAir()
    {
        var floor = new FootholdItem { X1 = 0, Y1 = 100, X2 = 400, Y2 = 100 };
        var upper = new FootholdItem { X1 = 100, Y1 = 40, X2 = 300, Y2 = 40 };
        var map = MapOf(floor, upper);
        Assert.AreSame(floor, PetFollow.OwnerGround(map, 50, 100), "feet on the floor");
        Assert.AreSame(floor, PetFollow.OwnerGround(map, 50.4f, 99.6f), "within a pixel of it");
        Assert.AreSame(upper, PetFollow.OwnerGround(map, 150, 40), "the upper one where he stands on it");
        Assert.IsNull(PetFollow.OwnerGround(map, 150, 70), "in the air between them: no ground");
        Assert.IsNull(PetFollow.OwnerGround(map, 50, 60), "a jump above the floor");
        Assert.IsNull(PetFollow.OwnerGround(map, 500, 100), "off the end of every floor");
    }

    // ---- the real server and real clients ----

    private static PetStateEvent WaitPets(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakePetState(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a pet state");
        throw new InvalidOperationException("unreachable");
    }

    private static void NoPets(NetClient client)
    {
        Thread.Sleep(300);
        Assert.IsFalse(client.TryTakePetState(out _), "a pet state arrived that should not have");
    }

    private static void Sync(params NetClient[] clients)
    {
        foreach (var c in clients) // each client sees the State of every other one on the wire: the server has them all placed
            for (int i = 0; i < clients.Length - 1; i++)
            {
                for (int tries = 0; tries < 500 && !c.TryTake(out _); tries++) Thread.Sleep(10);
            }
    }

    [TestMethod]
    public void Loopback_APetState_ReachesTheSameMap_WithTheSendersId_AndNobodyElse()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        assets.AddMap(2);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 238);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        using var c = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 238);
        b.Connect("127.0.0.1", Net.Port + 238);
        c.Connect("127.0.0.1", Net.Port + 238);
        a.SendState(1, 10, 20, Net.ActStand, 0, true);
        b.SendState(1, 30, 40, Net.ActStand, 0, true);
        c.SendState(2, 50, 60, Net.ActStand, 0, true);
        Sync(a, b, c);

        var pets = Pets((5002197, 1802771), (5002561, 0), (5002665, 1803035));
        a.SendPetState(5, pets);
        var atB = WaitPets(b);
        Assert.AreEqual(a.PlayerId, atB.Id, "the id is the server's, from the connection");
        Assert.AreEqual(5, atB.Warp);
        CollectionAssert.AreEqual(pets, atB.Pets);
        NoPets(c);
        NoPets(a);

        a.SendPetState(5, Pets());
        var empty = WaitPets(b);
        Assert.AreEqual(a.PlayerId, empty.Id);
        Assert.AreEqual(0, empty.Pets.Length, "taken back: the empty list reaches the map too");
    }

    [TestMethod]
    public void Loopback_AMapSwitch_MovesTheListsToTheNewMap_AndTheServerKeepsNothing()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        assets.AddMap(2);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 239);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        using var c = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 239);
        b.Connect("127.0.0.1", Net.Port + 239);
        c.Connect("127.0.0.1", Net.Port + 239);
        a.SendState(1, 10, 20, Net.ActStand, 0, true);
        b.SendState(1, 30, 40, Net.ActStand, 0, true);
        c.SendState(2, 50, 60, Net.ActStand, 0, true);
        Sync(a, b, c);
        a.SendPetState(0, Pets((5002197, 0)));
        WaitPets(b);

        a.SendState(2, 11, 21, Net.ActStand, 0, true); // a goes to c's map: the server tells b he left
        while (!(WaitTake(b) is { Gone: true })) { }
        a.SendPetState(0, Pets((5002197, 0), (5002561, 0)));
        var atC = WaitPets(c);
        Assert.AreEqual(a.PlayerId, atC.Id);
        Assert.AreEqual(2, atC.Pets.Length);
        NoPets(b); // the old map hears nothing more of him

        // a newcomer on a's map gets no stored list: the server has none, a's next one (500 ms later) is what brings it
        using var d = new NetClient(_ => { });
        d.Connect("127.0.0.1", Net.Port + 239);
        d.SendState(2, 70, 80, Net.ActStand, 0, true);
        NoPets(d);
        a.SendPetState(0, Pets((5002197, 0), (5002561, 0)));
        Assert.AreEqual(a.PlayerId, WaitPets(d).Id);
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

    [TestMethod]
    public void Loopback_AListBeforeTheFirstState_IsDropped_AndTheConnectionStays()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 240);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 240);
        b.Connect("127.0.0.1", Net.Port + 240);
        b.SendState(1, 30, 40, Net.ActStand, 0, true);
        Thread.Sleep(100);
        a.SendPetState(0, Pets((5002197, 0))); // a has no map for the server yet
        NoPets(b);
        a.SendState(1, 10, 20, Net.ActStand, 0, true);
        WaitTake(b);
        a.SendPetState(0, Pets((5002197, 0)));
        Assert.AreEqual(a.PlayerId, WaitPets(b).Id, "the next list after his State arrives");
    }

    [TestMethod]
    public void Loopback_ABadPetState_DropsThatConnection_AndNobodyElse()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 241);
        server.Start();
        using var b = new NetClient(_ => { });
        b.Connect("127.0.0.1", Net.Port + 241);
        b.SendState(1, 30, 40, Net.ActStand, 0, true);

        foreach (var bad in new[]
        {
            Net.Encode(Net.PetState, w => { w.Write((byte)0); w.Write((byte)4); for (int i = 0; i < 8; i++) w.Write(i); }), // four pets
            Net.Encode(Net.PetState, w => { w.Write((byte)0); w.Write((byte)2); w.Write(5002197); w.Write(0); }),            // cut: one pet short
            Net.Encode(Net.PetState, w => { w.Write((byte)0); w.Write((byte)1); w.Write(5002197); w.Write(0); w.Write(1); }), // bytes left
        })
        {
            using var raw = new TcpClient("127.0.0.1", Net.Port + 241);
            var stream = raw.GetStream();
            var welcome = new byte[9];
            for (int got = 0; got < welcome.Length;) got += stream.Read(welcome, got, welcome.Length - got);
            int id = BitConverter.ToInt32(welcome, 5);
            stream.Write(Net.Encode(Net.State, w => { w.Write(id); w.Write(1); w.Write(10f); w.Write(20f); w.Write(Net.ActStand); w.Write((byte)0); w.Write((byte)0); }));
            WaitTake(b);
            stream.Write(bad);
            NoPets(b);
            stream.ReadTimeout = 3000;
            try
            {
                while (stream.Read(new byte[256]) > 0) { } // the host's own frames first, then the end of the stream: the connection was dropped
            }
            catch (IOException ex) when (ex.InnerException is SocketException { SocketErrorCode: not SocketError.TimedOut }) { } // a reset also ends it
        }
        b.SendState(1, 31, 41, Net.ActStand, 0, true); // the good connection is still served
        Thread.Sleep(100);
        Assert.IsTrue(b.Connected);
    }

    [TestMethod]
    public void NetClient_IgnoresAMalformedPetState_AndKeepsTheLink()
    {
        var listener = new TcpListener(IPAddress.Loopback, Net.Port + 242);
        listener.Start();
        var log = new List<string>();
        using var client = new NetClient(line => { lock (log) log.Add(line); });
        var accept = listener.AcceptTcpClientAsync();
        var connect = Task.Run(() => client.Connect("127.0.0.1", Net.Port + 242));
        using var server = accept.Result;
        var stream = server.GetStream();
        stream.Write(Net.Encode(Net.Welcome, w => w.Write(1)));
        connect.Wait();
        stream.Write(Net.Encode(Net.PetState, w => { w.Write(7); w.Write((byte)0); w.Write((byte)4); for (int i = 0; i < 8; i++) w.Write(i); })); // four pets
        stream.Write(Net.Encode(Net.PetState, w => { w.Write(7); w.Write((byte)0); w.Write((byte)1); w.Write(5002197); })); // cut
        stream.Write(Net.PetStateFrame(new PetStateEvent(7, 2, Pets((5002197, 0)))));
        var good = WaitPets(client);
        Assert.AreEqual(7, good.Id);
        Assert.AreEqual(2, good.Warp);
        NoPets(client);
        Assert.IsTrue(client.Connected);
        lock (log) Assert.AreEqual(2, log.Count(m => m.StartsWith("bad message (type 61")));
        listener.Stop();
    }
}
