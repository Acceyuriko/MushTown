using System.Net;
using System.Net.Sockets;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class PeerDeathTests
{
    private static void PumpUntil(MushTownGame game, Func<bool> ready)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!ready() && timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            TestGame.Call(game, "PumpNet");
            Thread.Sleep(10);
        }
        Assert.IsTrue(ready(), "network event did not arrive");
    }

    [TestMethod]
    public void LoopbackGameDeathAndRevivalSendActualStateToTheOtherGame()
    {
        const int mapId = SaveStore.StartMap;
        var ground = new FootholdItem { X1 = 0, Y1 = 100, X2 = 100, Y2 = 100 };
        var map = new MapData
        {
            Info = new MapInfo { SpawnX = 10, SpawnY = 100, ReturnMap = mapId },
            Footholds = [ground],
        };
        var character = new CharaSlot { Name = "Alice", Hp = 1, Mp = 1 };
        using var senderGame = TestGame.Loaded("death-sender.png", character);
        using var receiverGame = TestGame.Loaded("death-receiver.png", new CharaSlot());
        foreach (var game in new[] { senderGame, receiverGame })
        {
            TestGame.Get<MapSession>(game, "_mapSession").Id = mapId;
            TestGame.Get<MapSession>(game, "_mapSession").Map = map;
            TestGame.Get<MapSession>(game, "_mapSession").SpawnGround = ground;
            var charas = TestGame.Get<Dictionary<(int skin, string action), CharaData>>(game, "_charas");
            charas[(0, "stand1")].Frames.Add(new CharaFrame());
        }
        TestGame.Call(senderGame, "RefreshStats");
        var senderMover = TestGame.Get<PlayerMover>(senderGame, "_mover");
        senderMover.X = 10;
        senderMover.Y = 50;
        senderMover.FacingRight = true;

        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        using var server = new GameServer(_ => { }, TestGame.Get<string>(senderGame, "_assetsDir"), port);
        server.Start();
        using var sender = new NetClient(_ => { });
        using var receiver = new NetClient(_ => { });
        sender.Connect("127.0.0.1", port);
        receiver.Connect("127.0.0.1", port);
        TestGame.Get<NetworkSession>(senderGame, "_network").Client = sender;
        TestGame.Get<NetworkSession>(receiverGame, "_network").Client = receiver;
        var peers = TestGame.Get<Dictionary<int, PeerArt>>(receiverGame, "_remotes");

        TestGame.Call(senderGame, "PumpNet");
        PumpUntil(receiverGame, () => peers.ContainsKey(sender.PlayerId));
        var peer = peers[sender.PlayerId];
        Assert.IsFalse(peer.Death.Dead);
        character.Hp = 0;
        TestGame.Call(senderGame, "Die");
        Assert.IsTrue(TestGame.Get<CombatSession>(senderGame, "_combat").Death.Dead);
        TestGame.Call(senderGame, "PumpNet");
        PumpUntil(receiverGame, () => peer.Death.Dead);
        Assert.AreEqual(100f, peer.Death.GroundY);
        Assert.AreEqual(0f, peer.Death.FallMs);

        TestGame.Call(senderGame, "Revive");
        Assert.IsFalse(TestGame.Get<CombatSession>(senderGame, "_combat").Death.Dead);
        TestGame.Call(senderGame, "PumpNet");
        PumpUntil(receiverGame, () => !peer.Death.Dead);
        Assert.AreEqual(senderMover.X, peer.X);
        Assert.AreEqual(senderMover.Y, peer.Y);
    }

    [TestMethod]
    public void LoopbackDeathAnimatesOnceRevivesAndClearsAcrossMapsAndDisconnect()
    {
        using var game = TestGame.Loaded("peer-death-test.png", new CharaSlot());
        const int map = SaveStore.StartMap;
        TestGame.Get<MapSession>(game, "_mapSession").Id = map;
        TestGame.Get<MapSession>(game, "_mapSession").Map = new MapData { Footholds = [new FootholdItem { X1 = 0, Y1 = 100, X2 = 100, Y2 = 100 }] };
        var charas = TestGame.Get<Dictionary<(int skin, string action), CharaData>>(game, "_charas");
        charas[(0, "stand1")].Frames.Add(new CharaFrame());
        charas[(0, "jump")].Frames.Add(new CharaFrame());
        TestGame.Call(game, "LoadDeathArt");

        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        using var server = new GameServer(_ => { }, TestGame.Get<string>(game, "_assetsDir"), port);
        server.Start();
        using var sender = new NetClient(_ => { });
        using var receiver = new NetClient(_ => { });
        sender.Connect("127.0.0.1", port);
        receiver.Connect("127.0.0.1", port);
        TestGame.Get<NetworkSession>(game, "_network").Client = receiver;
        var peers = TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes");

        sender.SendName("Alice", 0);
        sender.SendAppearance(new CharaSlot { Skin = 0, Hair = 30020, Face = 20000 });
        sender.SendState(map, 10, 50, Net.ActJump, 0, true);
        PumpUntil(game, () => peers.TryGetValue(sender.PlayerId, out var peer) && peer.Owner.Get<PlateArt>()!.HasName);
        var p = peers[sender.PlayerId];
        Assert.AreEqual("Alice", p.Owner.Get<PlateArt>()!.Name);
        Assert.IsTrue(p.FacingRight);
        Assert.IsFalse(p.Death.Dead);

        sender.SendState(map, 10, 50, Net.ActJump, 0, true, dead: true);
        PumpUntil(game, () => p.Death.Dead);
        Assert.AreEqual(10f, p.Death.X);
        Assert.AreEqual(100f, p.Death.GroundY, "airborne death uses the platform below");
        Assert.AreEqual(-400f, p.Death.TombY);
        Assert.IsTrue((int)TestGame.Call(game, "TombFrame", p.Death)! < 12);
        TreeUpdate.UpdateObject(p.Owner, 0.2f);
        Assert.IsFalse(p.Death.Landed);
        Assert.IsTrue(p.Death.TombY > -400f);
        float elapsed = p.Death.FallMs;
        sender.SendState(map, 10, 50, Net.ActJump, 0, true, dead: true);
        RemoteEvent repeated = default;
        Assert.IsTrue(SpinWait.SpinUntil(() => receiver.TryTake(out repeated) && repeated.Id == sender.PlayerId && repeated.Dead, 5000));
        TestGame.Call(game, "ApplyRemote", repeated);
        Assert.AreEqual(elapsed, p.Death.FallMs, "repeated dead states must not restart the tomb");
        Assert.AreEqual("Alice", p.Owner.Get<PlateArt>()!.Name);
        Assert.AreEqual(30020, p.Hair);
        Assert.AreEqual(20000, p.Face);
        Assert.IsTrue(p.FacingRight);
        TreeUpdate.UpdateObject(p.Owner, 0.4f);
        Assert.IsTrue(p.Death.Landed);
        Assert.AreEqual(12, (int)TestGame.Call(game, "TombFrame", p.Death)!);
        TreeUpdate.UpdateObject(p.Owner, 0.1f);
        Assert.IsTrue((int)TestGame.Call(game, "TombFrame", p.Death)! < 19);
        TreeUpdate.UpdateObject(p.Owner, 3f);
        Assert.AreEqual(19, (int)TestGame.Call(game, "TombFrame", p.Death)!);

        sender.SendState(map, 10, 100, Net.ActStand, 0, false);
        PumpUntil(game, () => !p.Death.Dead);
        Assert.IsFalse(p.FacingRight);
        Assert.AreEqual("Alice", p.Owner.Get<PlateArt>()!.Name);
        sender.SendState(map, 10, 50, Net.ActJump, 0, true, dead: true);
        PumpUntil(game, () => p.Death.Dead);
        Assert.AreEqual(0f, p.Death.FallMs);

        using var late = new NetClient(_ => { });
        late.Connect("127.0.0.1", port);
        using var lateGame = TestGame.Loaded("late-peer-death-test.png", new CharaSlot());
        TestGame.Get<MapSession>(lateGame, "_mapSession").Id = map;
        TestGame.Get<MapSession>(lateGame, "_mapSession").Map = new MapData { Footholds = [new FootholdItem { X1 = 0, Y1 = 100, X2 = 100, Y2 = 100 }] };
        var lateCharas = TestGame.Get<Dictionary<(int skin, string action), CharaData>>(lateGame, "_charas");
        lateCharas[(0, "stand1")].Frames.Add(new CharaFrame());
        lateCharas[(0, "jump")].Frames.Add(new CharaFrame());
        TestGame.Call(lateGame, "LoadDeathArt");
        TestGame.Get<NetworkSession>(lateGame, "_network").Client = late;
        var latePeers = TestGame.Get<Dictionary<int, PeerArt>>(lateGame, "_remotes");
        late.SendState(map, 30, 100, Net.ActStand, 0, true);
        sender.SendState(map, 10, 50, Net.ActJump, 0, true, dead: true);
        PumpUntil(lateGame, () => latePeers.TryGetValue(sender.PlayerId, out var peer) && peer.Death.Dead);
        var latePeer = latePeers[sender.PlayerId];
        Assert.AreEqual(0f, latePeer.Death.FallMs, "the later observer starts its own animation");
        Assert.AreEqual(100f, latePeer.Death.GroundY);
        Assert.AreEqual(-400f, latePeer.Death.TombY);
        Assert.IsTrue((int)TestGame.Call(lateGame, "TombFrame", latePeer.Death)! < 12);
        TreeUpdate.UpdateObject(latePeer.Owner, 0.2f);
        Assert.IsFalse(latePeer.Death.Landed);
        Assert.IsTrue(latePeer.Death.TombY > -400f);
        TreeUpdate.UpdateObject(latePeer.Owner, 0.4f);
        Assert.IsTrue(latePeer.Death.Landed);
        Assert.AreEqual(12, (int)TestGame.Call(lateGame, "TombFrame", latePeer.Death)!);
        TreeUpdate.UpdateObject(latePeer.Owner, 3f);
        Assert.AreEqual(19, (int)TestGame.Call(lateGame, "TombFrame", latePeer.Death)!);

        sender.SendState(450001010, 10, 50, Net.ActJump, 0, true, dead: true);
        PumpUntil(game, () => !peers.ContainsKey(sender.PlayerId));
        Assert.IsNull(p.Owner.Parent, "switching maps removes the old death object");
        sender.SendState(map, 10, 50, Net.ActJump, 0, true, dead: true);
        PumpUntil(game, () => peers.TryGetValue(sender.PlayerId, out var again) && again.Death.Dead);
        var returned = peers[sender.PlayerId];
        Assert.AreNotSame(p, returned);
        Assert.AreEqual(0f, returned.Death.FallMs);
        sender.Dispose();
        PumpUntil(game, () => !peers.ContainsKey(sender.PlayerId));
        Assert.IsNull(returned.Owner.Parent, "peer disconnect removes the death object");

        using var other = new NetClient(_ => { });
        other.Connect("127.0.0.1", port);
        other.SendState(map, 10, 50, Net.ActJump, 0, true, dead: true);
        PumpUntil(game, () => peers.TryGetValue(other.PlayerId, out var again) && again.Death.Dead);
        var beforeDisconnect = peers[other.PlayerId];
        receiver.Dispose();
        Assert.IsTrue(SpinWait.SpinUntil(() => !receiver.Connected, 5000));
        TestGame.Call(game, "PumpNet");
        Assert.AreEqual(0, peers.Count, "losing our link clears every peer");
        Assert.IsNull(beforeDisconnect.Owner.Parent);
        Assert.IsNotNull(TestGame.Get<MapSession>(game, "_mapSession").Local);
    }
}
