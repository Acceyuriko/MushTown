using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxRoomTests
{
    private const int Lobby = 863010000;
    private const int Heart = 863010500;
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

    private static void AddGolluxAssets(TempAssets assets)
    {
        assets.AddMap(Lobby);
        assets.AddMap(Heart);
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 70_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 3_510_000L, def: 0.2, speed: 30);
        assets.AddMap(GolluxData.RewardMap);
        assets.AddMob(GolluxData.RewardHeartMob, 10_000_000L, def: 0);
    }

    [TestMethod]
    public void GolluxRewardMap_RequiresOneShotTicket_AndRejectsDirectOrRepeatEntry()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0));

        // Direct entry without ticket (first == true) -> rejected with Map=RewardMap, TargetMap=Lobby.
        a.SendState(GolluxData.RewardMap, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => a.TryTake<BossLeaveEvent>(out var lv) && lv.Map == GolluxData.RewardMap && lv.TargetMap == GolluxData.LobbyMap));
        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        Assert.AreSame(globalWorld, RoomOf(server, a), "unauthorized entry must never allocate a reward room");

        // Issue one-shot ticket (as P3 clear does) -> entry succeeds into isolated reward room and consumes ticket.
        typeof(GameServer).GetMethod("IssueRewardTicket", Priv)!.Invoke(server, new object[] { a.PlayerId, GolluxData.RewardMap });
        while (a.TryTake<BossLeaveEvent>(out _)) { }
        a.SendState(GolluxData.RewardMap, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld));
        Assert.IsFalse((bool)typeof(GameServer).GetMethod("HasRewardTicket", Priv)!.Invoke(server, new object[] { a.PlayerId, GolluxData.RewardMap })!);

        // Leave to lobby (now first == false, old.map == Lobby) -> reward room destroyed; attempting to re-enter without a new ticket is rejected with Map=RewardMap.
        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) == globalWorld));
        while (a.TryTake<BossLeaveEvent>(out _)) { }
        a.SendState(GolluxData.RewardMap, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => a.TryTake<BossLeaveEvent>(out var lv) && lv.Map == GolluxData.RewardMap && lv.TargetMap == GolluxData.LobbyMap));
        Assert.AreSame(globalWorld, RoomOf(server, a), "repeat entry without new P3 kill must be rejected");
    }

    [TestMethod]
    public void WillOfErda_OnSkill_ClearsServerGolluxBomb()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);
        string wzDir = Path.Combine(assets.Dir, "skill", "wz");
        Directory.CreateDirectory(wzDir);
        File.WriteAllText(Path.Combine(wzDir, $"{WzSkillData.WillOfErda}.json"),
            "{\"SkillId\":" + WzSkillData.WillOfErda + ",\"Name\":\"Will of Erda\",\"Kind\":" + WzSkillData.KindBuff + ",\"Common\":{\"hpCon\":[100],\"cooltime\":[330],\"time\":[1]}}");

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0));

        // Enter Head, advance to P2, seed a reverse bomb on Player A, then cast Will of Erda (400001009).
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a).GolluxOf(Head) != null));
        var room = RoomOf(server, a);
        var p1Boss = room.Lives.First(m => m.MobId == GolluxData.P1JawMob);
        p1Boss.Hp = 1;
        room.Pipeline.Resolve(new[] { p1Boss }, new HitPipeline.Attack { Build = new Build(1000, 1000, 1000, 0, 0, Level: 200), Rng = new Random(1), Attacker = a.PlayerId, Map = Head, Pct = 100 });
        var eye = room.GolluxEyeOf(Head);
        Assert.IsNotNull(eye);
        var bombsDict = (Dictionary<int, int>)typeof(GolluxEyeAi).GetField("_bombs", Priv)!.GetValue(eye)!;
        bombsDict[a.PlayerId] = 3_000;
        a.SendSkillCast(WzSkillData.WillOfErda, 0);

        Assert.IsTrue(WaitFor(() => a.TryTake<GolluxBombEvent>(out var b) && b.LeftMs == 0), "server OnSkill must emit GolluxBombEvent(LeftMs: 0)");
        Assert.IsFalse(eye!.Bombs.ContainsKey(a.PlayerId), "server must remove active bomb on StatusImmune cast");
    }

    [TestMethod]
    public void GolluxHeartAndHead_AreBossBattleMaps_ShareOneRoom_AndDoNotStartInHeart()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);

        var world = new MobWorld(assets.Dir);
        Assert.IsFalse(world.IsBossBattleMap(Lobby));
        Assert.IsTrue(world.IsBossBattleMap(Heart));
        Assert.IsTrue(world.IsBossBattleMap(Head));
        var room = world.JoinRoom(Heart, 1);
        Assert.IsNotNull(room, "Heart opens shared 30-minute Gollux BossRoomState");
        Assert.AreEqual(GolluxData.TotalTimeLimitMs, room!.LeftMs);
        Assert.AreEqual(5, room.Deaths[1]);
        Assert.IsNull(world.GolluxOf(Head), "entering Heart must not spawn boss yet");
        world.Tick(5_000, new() { (1, Heart, 0, 0) });
        Assert.AreEqual(GolluxData.TotalTimeLimitMs, room.LeftMs, "clock must stay paused while only in Heart");
        Assert.IsFalse(world.TryAltarSacrifice(Head, 0, 0, "etc", ItemData.EyeOfFire, 1), "Zakum altar must never fire on Gollux");

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0 && b.PlayerId > 0));

        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        b.SendState(Heart, 0, 0, Net.ActStand, 0, false);

        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld && RoomOf(server, b) != globalWorld));
        Assert.AreNotSame(RoomOf(server, a), RoomOf(server, b), "each independent entry to Heart gets its own room");
        Assert.IsNull(RoomOf(server, a).GolluxOf(Head), "Heart entry must not start fight on server");
    }

    [TestMethod]
    public void GolluxOut00_ZeroStackBackToHeart_OneStackBlocksHeadToHeart_ExitToLobbyClearsStacksAndNoLock()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0));

        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld));
        var room1 = RoomOf(server, a);
        Assert.IsNull(room1.GolluxOf(Head));

        // Heart -> Head keeps the exact same room instance and spawns P1.
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room1.GolluxOf(Head) != null));
        Assert.AreSame(room1, RoomOf(server, a));
        a.SendBossReady(Head);
        Assert.IsTrue(WaitFor(() => room1.JoinRoom(Head, a.PlayerId)!.Started));

        // 0 stacks: Head -> Heart allowed (same room preserved), Heart -> Head resumes same fight.
        var g1 = room1.GolluxOf(Head)!;
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room1.Players.TryGetPos(a.PlayerId, out var p) && p.map == Heart));
        Assert.AreSame(room1, RoomOf(server, a));
        Assert.AreSame(g1, room1.GolluxOf(Head));
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room1.Players.TryGetPos(a.PlayerId, out var p) && p.map == Head));
        Assert.AreSame(g1, room1.GolluxOf(Head));

        // >=1 stacks: Head -> Heart MUST be blocked (pull client back to Head, throttle chat notice; resync sends full state).
        while (a.TryTake<BossStateEvent>(out _)) { }
        while (a.TryTake<BossLeaveEvent>(out _)) { }
        while (a.TryTakeChat(out _)) { }
        g1.RecordCenterHit();
        Assert.AreEqual(1, g1.Stacks);
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        int chatCount = 0;
        bool gotPullBack = false;
        Assert.IsTrue(WaitFor(() =>
        {
            while (a.TryTake<BossLeaveEvent>(out var lv)) if (lv.Map == Head && lv.TargetMap == Head) gotPullBack = true;
            while (a.TryTakeChat(out var ch)) if (ch.Text == GolluxData.Out00BlockedText) chatCount++;
            return gotPullBack && chatCount >= 1;
        }));
        Thread.Sleep(150);
        while (a.TryTakeChat(out var ch)) if (ch.Text == GolluxData.Out00BlockedText) chatCount++;
        Assert.AreEqual(1, chatCount, "repeated blocked attempts inside 2s must throttle chat notice");
        Assert.IsTrue(room1.Players.TryGetPos(a.PlayerId, out var stillHead) && stillHead.map == Head);
        Assert.AreSame(room1, RoomOf(server, a));
        // ResyncMobs: sending State(Head) after pullback re-pushes live boss mob spawn and full BossStateEvent with Stacks=1.
        while (a.TryTakeMob(out _)) { }
        while (a.TryTake<BossStateEvent>(out _)) { }
        a.SendState(Head, -804, 62, Net.ActStand, 0, false);
        bool gotBossSpawn = false, gotResyncState = false;
        Assert.IsTrue(WaitFor(() =>
        {
            while (a.TryTakeMob(out var m)) if (m.Spawn && m.Mob == GolluxData.P1JawMob) gotBossSpawn = true;
            while (a.TryTake<BossStateEvent>(out var st)) if (st.Map == Head && st.Stacks == 1) gotResyncState = true;
            return gotBossSpawn && gotResyncState;
        }));

        // Truly leaving to lobby destroys room immediately, clears stacks, and sets NO 30m lock.
        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) == globalWorld));
        Assert.IsNull(room1.GolluxOf(Head), "empty room must be cleared immediately");

        // Re-entering Lobby -> Heart -> Head starts a fresh room with Stacks == 0 (never blocked!).
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld && RoomOf(server, a) != room1));
        var room2 = RoomOf(server, a);
        a.SendState(Head, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room2.GolluxOf(Head) != null));
        Assert.AreEqual(0, room2.GolluxOf(Head)!.Stacks, "re-entering after leaving Boss room must start at 0 stacks");
    }

    [TestMethod]
    public void BossReady_WaitsForAllPlayersInBattleMap_AndTimesOutAfter15s()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);

        // Unit check on RequireBossReady: 2 players, B not ready -> 5s paused; B ready -> starts; timeout -> 15s fallback.
        var world = new MobWorld(assets.Dir) { RequireBossReady = true };
        world.EnterMap(Head);
        var players = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62), (2, Head, -300, 62) };
        world.Tick(100, players);
        var room = world.JoinRoom(Head, 1)!;
        Assert.IsFalse(room.Started);
        world.MarkBossReady(Head, 1);

        // Player 2 has not sent BossReady yet -> advance 5s.
        for (int i = 0; i < 50; i++) world.Tick(100, players);
        Assert.IsFalse(room.Started, "must wait while player 2 is not ready");
        Assert.AreEqual(GolluxData.TotalTimeLimitMs, room.LeftMs, "timer must not tick before BossReady");
        Assert.AreEqual(0, world.GolluxOf(Head)!.VeilstoneUids.Count, "no Veilstone before BossReady");
        Assert.IsFalse(world.Events.Take<MobActionEvent>().Any(), "boss must not attack before BossReady");

        // Player 2 sends BossReady -> fight and clock start.
        world.MarkBossReady(Head, 2);
        world.Tick(1000, players);
        Assert.IsTrue(room.Started);
        Assert.AreEqual(GolluxData.TotalTimeLimitMs - 1000, room.LeftMs);

        // Fallback 15s timeout when nobody sends BossReady.
        var fallback = new MobWorld(assets.Dir) { RequireBossReady = true };
        fallback.EnterMap(Head);
        var solo = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };
        fallback.Tick(14_900, solo);
        Assert.IsFalse(fallback.JoinRoom(Head, 1)!.Started);
        fallback.Tick(100, solo);
        Assert.IsTrue(fallback.JoinRoom(Head, 1)!.Started, "15s fallback must start the room");

        // Two-client server test: A + B in Head via Heart party call; A sends BossReady, B does not.
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0 && b.PlayerId > 0));

        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        b.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        a.SendPartyMake();
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 1));
        a.SendPartyInvite(b.PlayerId);
        Assert.IsTrue(WaitFor(() => b.TryTakePartyAsk(out _)));
        b.SendPartyAnswer(true);
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 2));

        // Leader enters Heart -> party member receives BossCall(Heart, room) and joins same Heart room.
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => b.TryTakeBossCall(out var c) && c.Map == Heart));
        var partyRoom = RoomOf(server, a);
        b.SendBossJoin(partyRoom.Number);
        b.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, b) == partyRoom));

        // Both move Heart -> Head (same room, no re-call). A sends BossReady, B holds off.
        while (b.TryTakeBossCall(out _)) { }
        a.SendState(Head, -300, 62, Net.ActStand, 0, false);
        b.SendState(Head, -300, 62, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => partyRoom.GolluxOf(Head) != null && partyRoom.Players.TryGetPos(b.PlayerId, out var bp) && bp.map == Head));
        Assert.IsFalse(b.TryTakeBossCall(out _), "Heart -> Head must never re-send BossCall");

        while (a.TryTake<MobActionEvent>(out _)) { }
        a.SendBossReady(Head);
        Assert.IsTrue(WaitFor(() => partyRoom.JoinRoom(Head, a.PlayerId)!.ReadyPlayers.Contains(a.PlayerId)));
        Thread.Sleep(400);
        Assert.IsFalse(partyRoom.JoinRoom(Head, a.PlayerId)!.Started, "server must keep waiting until B sends BossReady");
        Assert.AreEqual(GolluxData.TotalTimeLimitMs, partyRoom.RoomLeftMs(Head));
        Assert.AreEqual(0, partyRoom.GolluxOf(Head)!.VeilstoneUids.Count, "no Veilstone before B sends BossReady");
        Assert.IsFalse(a.TryTake<MobActionEvent>(out _), "boss must not act before B sends BossReady");

        b.SendBossReady(Head);
        Assert.IsTrue(WaitFor(() => partyRoom.JoinRoom(Head, a.PlayerId)!.Started));
    }

    [TestMethod]
    public void PartyRoomIsolation_ReenterHeartDoesNotOverwriteActiveRoom_AndRewardDoesNotDeleteOtherRoom()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);
        assets.AddMap(GolluxData.RewardMap);
        assets.AddMob(GolluxData.RewardHeartMob, 10_000_000L, def: 0);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0 && b.PlayerId > 0));

        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        b.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        a.SendPartyMake();
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 1));
        a.SendPartyInvite(b.PlayerId);
        Assert.IsTrue(WaitFor(() => b.TryTakePartyAsk(out _)));
        b.SendPartyAnswer(true);
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 2));

        // Both enter Heart -> Head in room1.
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => b.TryTakeBossCall(out var c) && c.Map == Heart));
        var room1 = RoomOf(server, a);
        b.SendBossJoin(room1.Number);
        b.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, b) == room1));
        a.SendState(Head, -300, 62, Net.ActStand, 0, false);
        b.SendState(Head, -300, 62, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room1.GolluxOf(Head) != null && room1.Players.TryGetPos(b.PlayerId, out var bp) && bp.map == Head));

        var golluxRooms = (Dictionary<int, MobWorld>)typeof(GameServer).GetField("_golluxRooms", Priv)!.GetValue(server)!;
        var globalWorld = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;

        // A returns to Lobby while B stays fighting in room1; A re-enters Heart -> gets room2 WITHOUT overwriting room1 registration.
        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) == globalWorld));
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != globalWorld && RoomOf(server, a) != room1));
        var room2 = RoomOf(server, a);
        Assert.AreNotSame(room1, room2);
        Assert.IsTrue(golluxRooms.Values.Contains(room1), "A re-entering Heart must not overwrite B's active room1");

        // A walks from room2's Heart into Head -> MUST stay in room2, never cross into B's room1.
        a.SendState(Head, -300, 62, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room2.Players.TryGetPos(a.PlayerId, out var ap) && ap.map == Head));
        Assert.AreSame(room2, RoomOf(server, a), "A moving Heart -> Head from room2 must never cross into room1");
        Assert.AreSame(room1, RoomOf(server, b));

        // Suppose registry currently points at room2; B leaving room1 into RewardMap must NOT delete room2.
        var lockObj = typeof(GameServer).GetField("_mobLock", Priv)!.GetValue(server)!;
        int key;
        lock (lockObj)
        {
            key = golluxRooms.First(kv => kv.Value == room1).Key;
            golluxRooms[key] = room2;
        }
        typeof(GameServer).GetMethod("IssueRewardTicket", Priv)!.Invoke(server, new object[] { b.PlayerId, GolluxData.RewardMap });
        b.SendState(GolluxData.RewardMap, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, b) != room1));
        lock (lockObj)
            Assert.AreSame(room2, golluxRooms.GetValueOrDefault(key), "RewardMap exit from room1 must not delete room2");
    }

    [TestMethod]
    public void ZakumBossReady_DeclinedCallDoesNotStallLeader_AcceptedCallWaitsForReady()
    {
        const int ZakumBattle = 280030000;
        using var assets = new TempAssets();
        assets.AddMap(Lobby);
        assets.AddMap(ZakumBattle, bossMobId: 8800102);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0 && b.PlayerId > 0));

        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        b.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        a.SendPartyMake();
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 1));
        a.SendPartyInvite(b.PlayerId);
        Assert.IsTrue(WaitFor(() => b.TryTakePartyAsk(out _)));
        b.SendPartyAnswer(true);
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 2));

        // Case 1: B declines BossCall (no BossJoin sent) -> A sending BossReady starts room immediately.
        a.SendState(ZakumBattle, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => b.TryTakeBossCall(out var c) && c.Map == ZakumBattle));
        var room1 = RoomOf(server, a);
        a.SendBossReady(ZakumBattle);
        Assert.IsTrue(WaitFor(() => room1.JoinRoom(ZakumBattle, a.PlayerId)!.Started), "declined party member must not stall leader BossReady");

        // Case 2: B accepts BossCall via BossJoin but holds off BossReady -> room MUST wait for B.
        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, a) != room1));
        while (b.TryTakeBossCall(out _)) { }
        a.SendState(ZakumBattle, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => b.TryTakeBossCall(out var c) && c.Map == ZakumBattle));
        var room2 = RoomOf(server, a);
        b.SendBossJoin(room2.Number);
        Assert.IsTrue(WaitFor(() => room2.JoinRoom(ZakumBattle, a.PlayerId)!.AwaitingCall.Contains(b.PlayerId)));
        a.SendBossReady(ZakumBattle);
        Thread.Sleep(400);
        Assert.IsFalse(room2.JoinRoom(ZakumBattle, a.PlayerId)!.Started, "accepted BossJoin member must hold BossReady");
        Assert.AreEqual(BossRoomState.TimeLimitMs, room2.RoomLeftMs(ZakumBattle));

        b.SendState(ZakumBattle, 0, 0, Net.ActStand, 0, false);
        b.SendBossReady(ZakumBattle);
        Assert.IsTrue(WaitFor(() => room2.JoinRoom(ZakumBattle, a.PlayerId)!.Started));
    }

    [TestMethod]
    public void LateBossJoin_ArrivingAtHeart_DoesNotStallLeaderInHead()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0 && b.PlayerId > 0));

        a.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        b.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        a.SendPartyMake();
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 1));
        a.SendPartyInvite(b.PlayerId);
        Assert.IsTrue(WaitFor(() => b.TryTakePartyAsk(out _)));
        b.SendPartyAnswer(true);
        Assert.IsTrue(WaitFor(() => a.TryTakeParty(out var p) && p.Members.Length == 2));

        // Leader enters Heart -> Head BEFORE member B sends BossJoin(room1).
        a.SendState(Heart, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => b.TryTakeBossCall(out var c) && c.Map == Heart));
        var room1 = RoomOf(server, a);
        a.SendState(Head, -300, 62, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => room1.GolluxOf(Head) != null));

        // Now B accepts BossJoin late and enters Heart (stays in Heart).
        b.SendBossJoin(room1.Number);
        b.SendState(Heart, 214, 220, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, b) == room1 && room1.Players.TryGetPos(b.PlayerId, out var bp) && bp.map == Heart));

        // Leader sends BossReady(Head) -> MUST start immediately without waiting 15s for B in Heart.
        a.SendBossReady(Head);
        Assert.IsTrue(WaitFor(() => room1.JoinRoom(Head, a.PlayerId)!.Started, 2000), "member lingering in Heart must not stall leader in Head");
    }

    [TestMethod]
    public void PartyEnteringRewardMap_DoesNotSendBossCall()
    {
        using var assets = new TempAssets();
        assets.AddMap(Lobby);
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMap(GolluxData.RewardMap);
        assets.AddMob(GolluxData.P1JawMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 70_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 3_510_000L, def: 0.2, speed: 30);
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

        // Drain any BossCall from Head entry, issue reward ticket, then move leader to RewardMap.
        while (member.TryTakeBossCall(out _)) { }
        typeof(GameServer).GetMethod("IssueRewardTicket", Priv)!.Invoke(server, new object[] { leader.PlayerId, GolluxData.RewardMap });
        leader.SendState(GolluxData.RewardMap, 0, 0, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => RoomOf(server, leader).MobsOn(GolluxData.RewardMap).Any(m => m.Mob == GolluxData.RewardHeartMob)));
        Thread.Sleep(150);
        Assert.IsFalse(member.TryTakeBossCall(out var call), $"reward map must not send BossCall, got map={call.Map}");
    }

    [TestMethod]
    public void Gollux_RespectsBind_AndLastDeathKeepsFight()
    {
        using var assets = new TempAssets();
        AddGolluxAssets(assets);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var players = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };
        world.Tick(100, players);
        var fight = world.GolluxOf(Head)!;
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        world.Events.Take<MobActionEvent>();
        world.Tick(1_500, players);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count(), "Bound Gollux must not start attacks");

        // Bind freezes Veilstone movement too.
        var veil = world.Lives.FirstOrDefault(m => fight.VeilstoneUids.Contains(m.Uid));
        if (veil != null)
        {
            veil.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
            float vx = veil.X;
            world.Tick(500, players);
            Assert.AreEqual(vx, veil.X, "Bound Veilstone must not advance toward center");
        }

        var room = world.JoinRoom(Head, 1)!;
        world.SetDead(1, true);
        room.Deaths[1] = 0;
        world.Tick(100, players);
        Assert.IsFalse(room.Ended);
        world.Tick(100, [(1, Heart, 0, 0)]);
        Assert.AreSame(room, world.JoinRoom(Heart, 1));
        Assert.AreSame(fight, world.GolluxOf(Head));
        Assert.AreEqual(boss.Uid, fight.BossUid);
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(Head));
    }
}
