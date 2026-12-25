using System.Collections;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class NetworkSessionTests
{
    [TestMethod]
    public void HostStartsBeforeConnectingAndGuestCanJoin()
    {
        using var game = TestGame.Loaded("network-host.png", new CharaSlot());
        string assets = TestGame.Get<string>(game, "_assetsDir");
        var lines = new ConcurrentQueue<string>();
        var host = new NetworkSession();
        var guest = new NetworkSession();
        try
        {
            host.Start(true, null, lines.Enqueue, assets, 0);
            Assert.IsNotNull(host.Server);
            Assert.IsTrue(host.Client!.Connected);
            var logs = lines.ToArray();
            int listening = Array.FindIndex(logs, line => line.Contains("server listening"));
            int connected = Array.FindIndex(logs, line => line.Contains("connected to"));
            Assert.IsTrue(listening >= 0 && connected > listening);
            guest.Start(false, "127.0.0.1", _ => { }, assets, host.Server.Port);
            Assert.IsNull(guest.Server);
            Assert.IsTrue(guest.Client!.Connected);
            Assert.AreNotEqual(host.Client.PlayerId, guest.Client.PlayerId);
            guest.SendChat("hello through the component");
            ChatEvent chat = default;
            Assert.IsTrue(SpinWait.SpinUntil(() => host.TryTakeChat(out chat), 5000));
            Assert.AreEqual("hello through the component", chat.Text);
            guest.Clear();
            Assert.IsNull(guest.Client);
            Assert.IsNull(guest.Server);
        }
        finally { guest.Clear(); host.Clear(); }
    }

    [TestMethod]
    public void BusyHostPortFailsWithoutCreatingAClient()
    {
        using var game = TestGame.Loaded("network-busy.png", new CharaSlot());
        var session = new NetworkSession();
        var listener = new TcpListener(IPAddress.Any, 0) { ExclusiveAddressUse = true };
        listener.Start();
        int busy = ((IPEndPoint)listener.LocalEndpoint).Port;
        try
        {
            var error = Assert.ThrowsException<IOException>(() => session.Start(true, null, _ => { }, TestGame.Get<string>(game, "_assetsDir"), busy));
            StringAssert.Contains(error.Message, $"cannot host: port {busy}");
            Assert.IsNull(session.Server);
            Assert.IsNull(session.Client);
        }
        finally { listener.Stop(); session.Clear(); }
    }

    [TestMethod]
    public void CashShopConsumesSocialMessagesAndDiscardsMapMessages()
    {
        using var game = TestGame.Loaded("network-shop.png", new CharaSlot());
        using var client = new NetClient(_ => { });
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var accepting = listener.AcceptTcpClientAsync();
        var connecting = Task.Run(() => client.Connect("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port));
        using var remote = accepting.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        var stream = remote.GetStream();
        stream.Write(Net.Encode(Net.Welcome, w => w.Write(7)));
        connecting.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        TestGame.Get<NetworkSession>(game, "_network").Client = client;
        stream.Write(Net.Encode(Net.Name, w => { w.Write(8); w.Write("Alice"); w.Write(0); }));
        stream.Write(Net.Encode(Net.Chat, w => { w.Write("Alice"); w.Write("hello"); }));
        stream.Write(Net.Encode(Net.State, w => { w.Write(8); w.Write(10000); w.Write(10f); w.Write(20f); w.Write(Net.ActStand); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); }));
        stream.Write(Net.Encode(Net.WorldRates, w => { w.Write((byte)15); w.Write((byte)25); w.Write((byte)35); }));
        Assert.IsTrue(SpinWait.SpinUntil(() => client.Rates == new WorldRates(15, 25, 35), 5000));
        var chat = TestGame.Get<ChatWindow>(game, "_chatWindow");
        var log = (ChatLog)typeof(ChatWindow).GetField("_log", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chat)!;
        var lines = (ICollection)typeof(ChatLog).GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(log)!;
        int before = lines.Count;
        TestGame.Call(game, "UpdateCashShop", 0f, 0, new GameTime());
        var names = TestGame.Get<Dictionary<int, NameEvent>>(game, "_names");
        Assert.AreEqual("Alice", names[8].Name);
        Assert.AreEqual(before + 1, lines.Count);
        Assert.IsFalse(client.TryTakeChat(out _));
        Assert.IsFalse(client.TryTake(out _));
        Assert.AreEqual(0, TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes").Count);
    }
}
