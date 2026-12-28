using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class ChairSitTests
{
    private static string? FindAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(candidate)) return candidate;
            if (d.Parent == null) return null;
        }
    }

    private static MushTownGame MakeGame(CharaSlot chara)
    {
        Inventory.Ensure(chara);
        var game = TestGame.Loaded("chair-test.png", chara);
        TestGame.Call(game, "LoadChairs");
        return game;
    }

    [TestMethod]
    public void SitAndStand_AutoStandsOnInputs_AndRecoversEvery10Seconds()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !Directory.Exists(Path.Combine(assets, "chair")))
            Assert.Inconclusive("exported assets/chair missing; run: dotnet run --project MushTown.Exporter -- chairs");

        var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200, Hp = 100, Mp = 100 };
        Inventory.Ensure(chara);
        Inventory.Add(chara, "setup", 3010515, 1);
        using var game = MakeGame(chara);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Ground = new FootholdItem { X1 = 0, Y1 = 100, X2 = 500, Y2 = 100 };
        var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
        mapSession.StandUp(10000);
        TestGame.Call(game, "RefreshStats");
        chara.Hp = 100;

        // Sit on Vellum Rock Chair -> pose switches to "sit".
        Assert.IsTrue(game.SitOnChair(3010515));
        Assert.AreEqual(3010515, game.ChairId);
        Assert.AreEqual("sit", mover.PoseAction);
        Assert.AreEqual("sit", mover.Action);

        // Wait 9.9s: no tick yet; reach 10.0s: recovers +50 HP.
        game.StepChair(9_900f, 0, false, false, false);
        Assert.AreEqual(100, chara.Hp);
        game.StepChair(100f, 0, false, false, false);
        Assert.AreEqual(150, chara.Hp, $"maxHp={TestGame.Call(game, "MaxHpNow")} chairId={game.ChairId} canSit={game.CanSitNow()} inBoss={game.InBossField}");

        // Move left/right auto-stands.
        game.StepChair(16f, dirNow: 1, down: false, freshAlt: false, freshUp: false);
        Assert.AreEqual(0, game.ChairId);
        Assert.IsNull(mover.PoseAction);

        // Hotkey picks first chair in Set-up; jump auto-stands.
        game.ToggleSitHotkey();
        Assert.AreEqual(3010515, game.ChairId);
        game.StepChair(16f, dirNow: 0, down: false, freshAlt: true, freshUp: false);
        Assert.AreEqual(0, game.ChairId);

        // Sitting and pressing same chair toggles back to standing.
        Assert.IsTrue(game.SitOnChair(3010515));
        Assert.IsFalse(game.SitOnChair(3010515));
        Assert.AreEqual(0, game.ChairId);

        // Sitting in a boss battle map does not heal via chair recovery.
        Assert.IsTrue(game.SitOnChair(3010515));
        mapSession.StandUp(CraData.VellumMap);
        long hpBefore = chara.Hp;
        game.StepChair(10_000f, 0, false, false, false);
        Assert.AreEqual(hpBefore, chara.Hp, "boss battle map must not allow chair recovery tick");

        // Double-click in Set-up via CarryHand triggers HandAct.SitChair.
        var hand = new CarryHand();
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "setup", 3010515, game.Items, 1000, 1000, 0, 0));
        Assert.AreEqual(HandAct.SitChair, hand.Click(chara, "setup", 3010515, game.Items, 1000, 1000, 100, 0));
    }

    [TestMethod]
    public void ChairFrameAt_LoopsAcrossFrames()
    {
        var layer = new ChairLayer
        {
            Name = "effect",
            Z = -1,
            Frames = new List<ChairFrame>
            {
                new() { Image = "a.png", Delay = 150 },
                new() { Image = "b.png", Delay = 150 },
                new() { Image = "c.png", Delay = 150 },
            },
        };
        Assert.AreEqual("a.png", MushTownGame.ChairFrameAt(layer, 0f)!.Image);
        Assert.AreEqual("b.png", MushTownGame.ChairFrameAt(layer, 160f)!.Image);
        Assert.AreEqual("c.png", MushTownGame.ChairFrameAt(layer, 310f)!.Image);
        Assert.AreEqual("a.png", MushTownGame.ChairFrameAt(layer, 460f)!.Image);
    }

    [TestMethod]
    public void RemovePeer_ClearsPendingChairBeforeResurrectingPeer()
    {
        var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200 };
        using var game = MakeGame(chara);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(10000);

        // Simulate receiving ChairEvent(2, 3010515), spawning peer 2, then peer leaving.
        TestGame.Get<Dictionary<int, int>>(game, "_peerChairs")[2] = 3010515;
        TestGame.Call(game, "ApplyRemote", new RemoteEvent(false, 2, 10000, 100f, 100f, Net.ActSit, 0, true));
        Assert.AreEqual(3010515, TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes")[2].ChairId);

        TestGame.Call(game, "RemovePeer", 2);
        Assert.IsFalse(TestGame.Get<Dictionary<int, int>>(game, "_peerChairs").ContainsKey(2));

        // Peer re-enters standing: must not inherit ghost chair 3010515.
        TestGame.Call(game, "ApplyRemote", new RemoteEvent(false, 2, 10000, 100f, 100f, Net.ActStand, 0, true));
        Assert.AreEqual(0, TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes")[2].ChairId);
    }

    [TestMethod]
    public void EnterMap_AutomaticallyStandsUpFromChair()
    {
        var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200 };
        Inventory.Ensure(chara);
        Inventory.Add(chara, "setup", 3010515, 1);
        using var game = MakeGame(chara);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(10000);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Ground = new FootholdItem { X1 = 0, Y1 = 100, X2 = 500, Y2 = 100 };

        Assert.IsTrue(game.SitOnChair(3010515));
        Assert.AreEqual(3010515, game.ChairId);

        // Headless test has no NPC defs/GPU for LoadMapData/LoadMapTextures; EnterMap stands up before LoadMapData.
        try { TestGame.Call(game, "EnterMap", 10000); }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is NullReferenceException or InvalidOperationException or InvalidDataException or FileNotFoundException or DirectoryNotFoundException)
        {
        }
        Assert.AreEqual(0, game.ChairId);
        Assert.IsNull(mover.PoseAction);
    }

    [TestMethod]
    public void DualClientChairSync_PeerSeesChairAndSitActionThenStandUp()
    {
        string? assets = FindAssetsDir();
        if (assets == null) Assert.Inconclusive("missing assets dir");

        var server = new GameServer(_ => { }, assets, port: 0);
        server.Start();
        var a = new NetClient(_ => { });
        var b = new NetClient(_ => { });
        try
        {
            a.Connect("127.0.0.1", server.Port);
            b.Connect("127.0.0.1", server.Port);
            Assert.IsTrue(WaitUntil(() => a.Connected && a.PlayerId > 0 && b.Connected && b.PlayerId > 0, 3000));

            a.SendState(10000, 100f, 100f, Net.ActStand, 0, true);
            b.SendState(10000, 140f, 100f, Net.ActStand, 0, false);
            Assert.IsTrue(WaitUntil(() => b.TryTake(out var e) && !e.Gone && e.Id == a.PlayerId, 3000));

            // A sits on Vellum Rock Chair.
            a.SendChair(3010515);
            a.SendState(10000, 100f, 100f, Net.ActSit, 0, true);

            ChairEvent sitChair = default;
            RemoteEvent sitState = default;
            Assert.IsTrue(WaitUntil(() =>
            {
                while (b.TryTakeChair(out var ce)) if (ce.Id == a.PlayerId && ce.ChairId == 3010515) sitChair = ce;
                while (b.TryTake(out var re)) if (!re.Gone && re.Id == a.PlayerId && re.Action == Net.ActSit) sitState = re;
                return sitChair.ChairId == 3010515 && sitState.Action == Net.ActSit;
            }, 3000), "peer B must see chair 3010515 and ActSit");

            // A stands up via Net.Died (server clears _chairs and immediately broadcasts ChairFrame(A, 0)).
            a.SendChair(3010515);
            Assert.IsTrue(WaitUntil(() =>
            {
                while (b.TryTakeChair(out var ce)) if (ce.Id == a.PlayerId && ce.ChairId == 3010515) return true;
                return false;
            }, 3000));
            a.SendDied();
            bool diedChairCleared = false;
            Assert.IsTrue(WaitUntil(() =>
            {
                while (b.TryTakeChair(out var ce)) if (ce.Id == a.PlayerId && ce.ChairId == 0) diedChairCleared = true;
                return diedChairCleared;
            }, 3000), "peer B must see chair cleared (0) immediately on Net.Died");

            // A explicitly sends chair 0 + ActStand after revive.
            a.SendChair(0);
            a.SendState(10000, 100f, 100f, Net.ActStand, 0, true);

            bool stoodChair = false, stoodState = false;
            Assert.IsTrue(WaitUntil(() =>
            {
                while (b.TryTakeChair(out var ce)) if (ce.Id == a.PlayerId && ce.ChairId == 0) stoodChair = true;
                while (b.TryTake(out var re)) if (!re.Gone && re.Id == a.PlayerId && re.Action == Net.ActStand) stoodState = true;
                return stoodChair && stoodState;
            }, 3000), "peer B must see chair cleared (0) and ActStand");
        }
        finally
        {
            a.Dispose();
            b.Dispose();
            server.Dispose();
        }
    }

    private static bool WaitUntil(Func<bool> cond, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (cond()) return true;
            Thread.Sleep(10);
        }
        return cond();
    }
}
