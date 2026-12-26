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
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 15_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 2_510_000L, def: 0.2, speed: 20);

        var world = new MobWorld(assets.Dir);
        Assert.IsFalse(world.IsBossBattleMap(Lobby));
        Assert.IsTrue(world.IsBossBattleMap(Head));
        var room = world.JoinRoom(Head, 1);
        Assert.IsNotNull(room, "BossMobId=9390600 opens 30-minute Gollux BossRoomState");
        Assert.AreEqual(GolluxData.TotalTimeLimitMs, room!.LeftMs);
        Assert.AreEqual(5, room.Deaths[1]);
        Assert.IsFalse(world.TryAltarSacrifice(Head, 0, 0, "etc", ItemData.EyeOfFire, 1), "Zakum altar must never fire on Gollux");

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

    [TestMethod]
    public void GolluxOut00_ZeroStackResumes_OneStackBlocksSoloAfterLeavingAndExpires()
    {
        using var assets = new TempAssets();
        assets.AddMap(Lobby);
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 15_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 2_510_000L, def: 0.2, speed: 20);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0));

        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld));
        var room1 = RoomOf(server, a);
        Assert.IsTrue(WaitFor(() => room1.GolluxOf(Head) != null));

        // Leave to lobby with 0 stacks -> re-enter resumes exact same instance.
        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) == globalWorld));
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) == room1));

        // Record 1 Veilstone stack, leave solo (room becomes empty), then try re-entering -> MUST be blocked!
        room1.GolluxOf(Head)!.RecordCenterHit();
        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) == globalWorld));

        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        bool gotLeave = false, gotBlockedText = false;
        Assert.IsTrue(WaitFor(() =>
        {
            while (a.TryTake<BossLeaveEvent>(out var lv)) if (lv.Map == Head) gotLeave = true;
            while (a.TryTakeChat(out var ch)) if (ch.Text == GolluxData.ReentryBlockedText) gotBlockedText = true;
            return gotLeave && gotBlockedText;
        }));
        Assert.AreSame(globalWorld, RoomOf(server, a), "blocked solo player must stay in lobby world, not join existing or open new room");

        // Confirm the server tick loop actually cleaned up the empty stacks>=1 MobWorld while keeping the re-entry block alive.
        Assert.IsTrue(WaitFor(() => room1.GolluxOf(Head) == null));
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => a.TryTake<BossLeaveEvent>(out var lv) && lv.Map == Head));
        Assert.AreSame(globalWorld, RoomOf(server, a));

        // After 30m attempt expiry, player can start a fresh room.
        var lockObj = typeof(GameServer).GetField("_mobLock", Priv)!.GetValue(server)!;
        lock (lockObj) server.PruneGolluxRooms(GolluxData.TotalTimeLimitMs);
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld && RoomOf(server, a) != room1));
    }

    [TestMethod]
    public void PartyEnteringRewardMap_DoesNotSendBossCall()
    {
        using var assets = new TempAssets();
        assets.AddMap(Lobby);
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMap(GolluxData.RewardMap);
        assets.AddMob(GolluxData.P1JawMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 15_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 2_510_000L, def: 0.2, speed: 20);
        assets.AddMob(GolluxData.RewardHeartMob, 10_000_000L, def: 0);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var leader = new NetClient(_ => { });
        using var member = new NetClient(_ => { });
        leader.Connect("127.0.0.1", server.Port);
        member.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => leader.PlayerId > 0 && member.PlayerId > 0));

        // Form a party with both members on HeadMap.
        leader.SendPartyMake();
        Assert.IsTrue(WaitFor(() => leader.TryTakeParty(out var p) && p.Members.Length == 1));
        leader.SendPartyInvite(member.PlayerId);
        Assert.IsTrue(WaitFor(() => member.TryTakePartyAsk(out _)));
        member.SendPartyAnswer(true);
        Assert.IsTrue(WaitFor(() => member.TryTakeParty(out var p) && p.Members.Length == 2));

        leader.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, leader).GolluxOf(Head) != null));
        member.SendState(Head, 0, 0, Net.ActStand, 0, false);
        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        Assert.IsTrue(WaitFor(() => RoomOf(server, member) != globalWorld));

        // Drain any BossCall from Head entry, then move leader to RewardMap.
        while (member.TryTakeBossCall(out _)) { }
        leader.SendState(GolluxData.RewardMap, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, leader).MobsOn(GolluxData.RewardMap).Any(m => m.Mob == GolluxData.RewardHeartMob)));
        Thread.Sleep(150);
        Assert.IsFalse(member.TryTakeBossCall(out var call), $"reward map must not send BossCall, got map={call.Map}");
    }
}
