using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxRoomTests
{
    private const int Lobby = 863010000;
    private const int Head = 863010600;
    private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    private static MobWorld RoomOf(GameServer server, NetClient client) =>
        (MobWorld)typeof(GameServer).GetMethod("WorldOf", Priv)!.Invoke(server, new object[] { client.PlayerId })!;

    private static bool WaitFor(Func<bool> check, int ms = 3000)
    {
        var end = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < end)
        {
            if (check()) return true;
            Thread.Sleep(15);
        }
        return check();
    }

    [TestMethod]
    public void GolluxHead_IsBossBattleMap_WithoutZakumTimer_AndOpensSeparateRooms()
    {
        using var assets = new TempAssets();
        assets.AddMap(Lobby);
        assets.AddMap(Head);

        var world = new MobWorld(assets.Dir);
        Assert.IsFalse(world.IsBossBattleMap(Lobby));
        Assert.IsTrue(world.IsBossBattleMap(Head));
        Assert.IsNull(world.JoinRoom(Head, 1), "BossMobId == 0: must not attach Zakum 20-minute BossRoomState yet");

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0 && b.PlayerId > 0));

        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        b.SendState(Head, 0, 0, Net.ActStand, 0, false);

        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld && RoomOf(server, b) != globalWorld));
        Assert.AreNotSame(RoomOf(server, a), RoomOf(server, b), "each independent entry to 863010600 gets its own room");
    }
}
