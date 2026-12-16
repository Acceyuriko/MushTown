using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class WorldRatesWindowTests
{
    private const string SoundCancelNote = "Cancel only restores sound.";
    private const string RatesSaveNote = "Rates save now. " + SoundCancelNote;

    [TestMethod]
    public void SettingsSlidersSaveAtOnceAndKeepTheValuesAfterReopeningAndRestart()
    {
        string path = Path.GetTempFileName();
        try
        {
            using (var game = TestGame.Loaded("world-rates.png", new CharaSlot()))
            {
                TestGame.Get<CharaSession>(game, "_session").SettingsPath = path;
                TestGame.Call(game, "LoadSettings");
                var tracks = Tracks(BuildRates(game));
                Click(game, tracks[0], high: false);
                Click(game, tracks[1], high: true);
                Click(game, tracks[2], high: false);
                var expected = new WorldRates(5, 100, 5);
                Assert.AreEqual(expected, GameSettings.Load(path).Rates, "saved without releasing the last slider");
                game.CloseSettings();
                game.OpenSettings();
                Assert.AreEqual(expected, CurrentRates(game));
            }
            using var restarted = TestGame.Loaded("world-rates-restarted.png", new CharaSlot());
            TestGame.Get<CharaSession>(restarted, "_session").SettingsPath = path;
            TestGame.Call(restarted, "LoadSettings");
            restarted.OpenSettings();
            Assert.AreEqual(new WorldRates(5, 100, 5), CurrentRates(restarted));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SettingsSlidersRecoverAfterAWriteFailure(bool host)
    {
        string root = Directory.CreateTempSubdirectory("mushtown-rates-").FullName;
        string path = Path.Combine(root, "data", "settings.json");
        string blocked = path + ".tmp";
        try
        {
            using var game = TestGame.Loaded("world-rates-save.png", new CharaSlot());
            GameSettings.Save(path, settings => settings.Rates = WorldRates.Default);
            const int port = Net.Port + 232;
            using var server = host ? MakeServer(game, root, port, _ => { }) : null;
            using var peer = host ? new TcpClient() : null;
            if (server != null)
            {
                server.Start();
                peer!.Connect("127.0.0.1", port);
                peer.ReceiveTimeout = 5000;
                var stream = peer.GetStream();
                Assert.AreEqual(Net.Welcome, ReadFrame(stream)[0]);
                Assert.AreEqual(WorldRates.Default, ReadRates(stream));
            }
            else
            {
                TestGame.Get<CharaSession>(game, "_session").SettingsPath = path;
                TestGame.Get<MapSession>(game, "_mapSession").Id = 450001000;
                TestGame.Call(game, "StartLocalWorld");
            }
            var card = BuildRates(game);
            var track = Tracks(card)[0];

            Directory.CreateDirectory(blocked);
            Click(game, track, high: true);
            Assert.AreEqual(WorldRates.Default, CurrentRates(game));
            Assert.AreEqual(WorldRates.Default, GameSettings.Load(path).Rates);
            CollectionAssert.AreEqual(new[] { "Save failed", SoundCancelNote, "10×", "10×", "10×" }, RateText(card));
            if (peer != null)
            {
                peer.ReceiveTimeout = 300;
                Assert.ThrowsException<IOException>(() => ReadFrame(peer.GetStream()));
                peer.ReceiveTimeout = 5000;
            }

            Directory.Delete(blocked);
            Click(game, track, high: true);
            var saved = new WorldRates(100, 10, 10);
            Assert.AreEqual(saved, CurrentRates(game));
            Assert.AreEqual(saved, GameSettings.Load(path).Rates);
            CollectionAssert.AreEqual(new[] { "5×–100×", RatesSaveNote, "100×", "10×", "10×" }, RateText(card));
            if (peer != null) Assert.AreEqual(saved, ReadRates(peer.GetStream()));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void HostSlidersKeepSavingWhileAnEarlierBroadcastIsBlocked()
    {
        string root = Directory.CreateTempSubdirectory("mushtown-rates-").FullName;
        string path = Path.Combine(root, "data", "settings.json");
        try
        {
            using var game = TestGame.Loaded("host-world-rates.png", new CharaSlot());
            using var lateAccepted = new ManualResetEventSlim();
            const int port = Net.Port + 233;
            using var server = MakeServer(game, root, port, line => { if (line == "client 2 connected") lateAccepted.Set(); });
            server.Start();
            using var peer = new TcpClient("127.0.0.1", port) { ReceiveTimeout = 5000 };
            using var late = new TcpClient { ReceiveTimeout = 5000 };
            var stream = peer.GetStream();
            Assert.AreEqual(Net.Welcome, ReadFrame(stream)[0]);
            Assert.AreEqual(WorldRates.Default, ReadRates(stream));

            var clients = (IDictionary)ServerField("_clients").GetValue(server)!;
            var mobLock = ServerField("_mobLock").GetValue(server)!;
            object sendLock;
            lock (mobLock)
            {
                var client = clients[1]!;
                sendLock = client.GetType().GetField("SendLock")!.GetValue(client)!;
            }
            var tracks = Tracks(BuildRates(game));
            var final = new WorldRates(100, 5, 100);
            lock (sendLock)
            {
                lock (mobLock)
                    Task.Run(() => Click(game, tracks[0], high: true)).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    if (!Monitor.TryEnter(mobLock)) return true;
                    Monitor.Exit(mobLock);
                    return false;
                }, 5000), "the tick has entered the send");
                late.Connect("127.0.0.1", port);
                Assert.IsTrue(lateAccepted.Wait(5000), "the new connection is waiting to receive its first snapshot");
                Task.Run(() =>
                {
                    Click(game, tracks[1], high: false);
                    Click(game, tracks[2], high: true);
                }).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Assert.AreEqual(final, CurrentRates(game));
                Assert.AreEqual(final, GameSettings.Load(path).Rates);
            }

            Assert.AreEqual(new WorldRates(100, 10, 10), ReadRates(stream));
            Assert.AreEqual(final, ReadRates(stream));
            var lateStream = late.GetStream();
            Assert.AreEqual(Net.Welcome, ReadFrame(lateStream)[0]);
            Assert.AreEqual(final, ReadRates(lateStream));

            Click(game, tracks[0], high: false);
            var next = new WorldRates(5, 5, 100);
            Assert.AreEqual(next, ReadRates(stream));
            var lateNext = ReadRates(lateStream);
            if (lateNext == final) lateNext = ReadRates(lateStream); // the tick may repeat the initial snapshot
            Assert.AreEqual(next, lateNext);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void GuestSlidersWaitForTheInitialSnapshotAndIgnoreClicks()
    {
        using var game = TestGame.Loaded("guest-world-rates.png", new CharaSlot());
        using var guest = new NetClient(_ => { });
        using var server = ConnectGuest(guest);
        TestGame.Get<NetworkSession>(game, "_network").Client = guest;
        var card = BuildRates(game);
        var tracks = Tracks(card);
        Assert.IsTrue(guest.Connected);
        Assert.IsNull(CurrentRates(game));
        CollectionAssert.AreEqual(new[] { "Loading…", SoundCancelNote, "—", "—", "—" }, RateText(card));
        Click(game, tracks[0], high: true);
        Assert.IsNull(CurrentRates(game));

        var hostRates = new WorldRates(15, 25, 35);
        SendRates(server, guest, hostRates);
        Assert.AreEqual(hostRates, CurrentRates(game));
        CollectionAssert.AreEqual(new[] { "Host only", SoundCancelNote, "15×", "25×", "35×" }, RateText(card));
        Click(game, tracks[0], high: true);
        Click(game, tracks[1], high: false);
        Click(game, tracks[2], high: true);
        Assert.AreEqual(hostRates, CurrentRates(game));
        Assert.AreEqual(WorldRates.Default, TestGame.Get<GameSettings>(game, "_settings").Rates);
    }

    [TestMethod]
    public void DisconnectedGuestReloadsLocalRatesWithoutChangingVolume()
    {
        string path = Path.GetTempFileName();
        try
        {
            using var game = TestGame.Loaded("disconnected-world-rates.png", new CharaSlot());
            using var guest = new NetClient(_ => { });
            using var server = ConnectGuest(guest);
            TestGame.Get<CharaSession>(game, "_session").SettingsPath = path;
            TestGame.Call(game, "LoadSettings");
            TestGame.Call(game, "SetVolume", true, 31);
            TestGame.Call(game, "SetVolume", false, 43);
            TestGame.Get<MapSession>(game, "_mapSession").Id = 450001000; // a town without mobs or sprite loading
            TestGame.Get<NetworkSession>(game, "_network").Client = guest;
            SendRates(server, guest, new WorldRates(50, 75, 100));
            var card = BuildRates(game);
            CollectionAssert.AreEqual(new[] { "Host only", SoundCancelNote, "50×", "75×", "100×" }, RateText(card));

            var saved = new WorldRates(5, 100, 25);
            GameSettings.Save(path, settings => settings.Rates = saved);
            server.Close();
            Assert.IsTrue(SpinWait.SpinUntil(() => !guest.Connected, 5000));
            TestGame.Call(game, "PumpNet");

            Assert.AreEqual(saved, CurrentRates(game));
            CollectionAssert.AreEqual(new[] { "5×–100×", RatesSaveNote, "5×", "100×", "25×" }, RateText(card));
            var local = TestGame.Get<MapSession>(game, "_mapSession").Local!;
            Assert.AreEqual(saved, local.Rates);
            Assert.AreEqual(10_000L, local.KillExp(100, Progression.Beginner));
            Assert.AreEqual(31, TestGame.Get<BgmPlayer>(game, "_bgm").Volume);
            Assert.AreEqual(43, TestGame.Get<int>(game, "_sfxVol"));
            Assert.AreEqual(saved, GameSettings.Load(path).Rates);
        }
        finally { File.Delete(path); }
    }

    private static WorldRates? CurrentRates(MushTownGame game) => (WorldRates?)TestGame.Call(game, "get_CurrentWorldRates");

    private static FieldInfo ServerField(string name) => typeof(GameServer).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static GameServer MakeServer(MushTownGame game, string root, int port, Action<string> log)
    {
        string assets = Directory.CreateDirectory(Path.Combine(root, "assets")).FullName;
        string symbols = Directory.CreateDirectory(Path.Combine(root, "drops", "symbols")).FullName;
        File.WriteAllText(Path.Combine(symbols, "arcane.json"), """{"Areas":[]}""");
        var server = new GameServer(log, assets, port);
        TestGame.Get<NetworkSession>(game, "_network").Server = server;
        return server;
    }

    private static byte[] ReadFrame(NetworkStream stream)
    {
        Span<byte> size = stackalloc byte[4];
        stream.ReadExactly(size);
        var frame = new byte[BitConverter.ToInt32(size)];
        stream.ReadExactly(frame);
        return frame;
    }

    private static WorldRates ReadRates(NetworkStream stream)
    {
        var frame = ReadFrame(stream);
        Assert.AreEqual(Net.WorldRates, frame[0]);
        Assert.AreEqual(4, frame.Length);
        return new WorldRates(frame[1], frame[2], frame[3]);
    }

    private static TcpClient ConnectGuest(NetClient guest)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var connecting = Task.Run(() => guest.Connect("127.0.0.1", port));
        var server = listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        server.GetStream().Write(Net.Encode(Net.Welcome, w => w.Write(7)));
        connecting.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        return server;
    }

    private static void SendRates(TcpClient server, NetClient guest, WorldRates rates)
    {
        server.GetStream().Write(Net.Encode(Net.WorldRates, w =>
        {
            w.Write((byte)rates.Meso);
            w.Write((byte)rates.Exp);
            w.Write((byte)rates.Drop);
        }));
        Assert.IsTrue(SpinWait.SpinUntil(() => guest.Rates == rates, 5000));
    }

    private static GameObject BuildRates(MushTownGame game)
    {
        var body = new GameObject();
        TestGame.Call(game, "AddWorldRateSliders", body);
        var scene = TestGame.Get<Scene>(game, "_uiScene");
        scene.Add(body);
        scene.Layout();
        return body.Children.Single();
    }

    private static Rectangle[] Tracks(GameObject card) =>
        card.Children.Where(o => o.Get<Slider>() != null).Select(o => o.Get<Rect>()!.Screen).ToArray();

    private static string[] RateText(GameObject card)
    {
        var row = typeof(LiveTint).GetField("_row", BindingFlags.NonPublic | BindingFlags.Instance)!;
        return card.Components.OfType<LiveTint>().Select(label => ((Func<(string Text, Color Ink)>)row.GetValue(label)!)().Text).ToArray();
    }

    private static void Click(MushTownGame game, Rectangle track, bool high)
    {
        int x = high ? track.Right - 1 : track.Left;
        Assert.IsNotNull(TestGame.Get<Scene>(game, "_uiScene").Click(x, track.Center.Y));
    }
}
