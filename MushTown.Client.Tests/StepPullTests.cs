using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class StepPullTests
{
    private static string RepoAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string assets = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(assets) && File.Exists(Path.Combine(assets, "maps", "105200810.json")))
                return assets;
        }
        Assert.Inconclusive("exported CRA map assets not found");
        return "";
    }

    [TestMethod]
    public void StepPull_CrossesMultiple90pxFootholds_OnVellumAndQueenMaps()
    {
        string assets = RepoAssetsDir();
        foreach (var (mapId, startX, targetX, groundY) in new[]
        {
            (CraData.VellumMap, -400f, -1200f, CraData.VellumGroundY),
            (CraData.QueenMap, -300f, 150f, CraData.QueenGroundY),
        })
        {
            var mapData = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", $"{mapId}.json")))!;
            using var game = TestGame.Loaded("step-pull.png", new CharaSlot { Level = 200 });
            var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
            mapSession.StandUp(mapId, mapData);
            var mover = TestGame.Get<PlayerMover>(game, "_mover");
            mover.X = startX;
            mover.Y = groundY;
            mover.Ground = SceneMath.GroundBelow(mapSession.Map.Footholds, (int)startX, groundY - 2);
            Assert.IsNotNull(mover.Ground, $"map {mapId} must have initial ground at {startX}");
            var startGround = mover.Ground;

            game.StartPull(targetX, 5_000f);
            for (int i = 0; i < 80; i++) game.StepPull(50f);

            float moved = Math.Abs(mover.X - startX);
            Assert.IsTrue(moved > 300f, $"map {mapId}: StepPull stalled on a 90px foothold (moved only {moved:F1}px)");
            Assert.AreNotSame(startGround, mover.Ground, $"map {mapId}: _mover.Ground must update as player crosses segments");
        }
    }

    [TestMethod]
    public void MobArt_LoopsOnlyVonBonShieldOrFail_AndVellumAttack10()
    {
        static MobArt MakeMob(int mobId, string action)
        {
            var data = new MobData
            {
                Actions = new List<MobAction>
                {
                    new() { Name = "stand", Frames = new List<MobFrame> { new() { Delay = 100 } } },
                    new() { Name = action, Frames = new List<MobFrame> { new() { Delay = 100 } } },
                },
            };
            var art = new MobArt { Mob = mobId, Data = data };
            art.SetAction(action);
            return art;
        }

        // Von Bon 8910000: skillAfter1 & skillFail loop past frame end.
        foreach (string a in new[] { "skillAfter1", "skillFail" })
        {
            var vb = MakeMob(CraData.VonBonBossMob, a);
            vb.Update(0.15f);
            Assert.AreEqual(a, vb.Action, $"Von Bon {a} must keep looping");
        }

        // Vellum 8930000: attack10 loops past 1 cycle to fill 4210ms deep breath.
        var vellum = MakeMob(CraData.VellumBossMob, "attack10");
        vellum.Update(0.15f);
        Assert.AreEqual("attack10", vellum.Action, "Vellum attack10 must keep looping");

        // Red Pierre 8900001: skillAfter1 MUST NOT loop (returns to stand).
        var pierre = MakeMob(CraData.PierreRedMob, "skillAfter1");
        pierre.Update(0.15f);
        Assert.AreEqual("stand", pierre.Action, "Pierre red skillAfter1 must return to stand");
    }

    [TestMethod]
    public void VellumDeepBreath_BidirectionalPull_KeepsActiveAndIsWalkResistible()
    {
        string assets = RepoAssetsDir();
        var mapData = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "105200810.json")))!;
        using var game = TestGame.Loaded("vellum-bidir-pull.png", new CharaSlot { Level = 200 });
        var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
        mapSession.StandUp(CraData.VellumMap, mapData);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        float mouthX = -500f;
        mover.X = mouthX;
        mover.Y = CraData.VellumGroundY;
        mover.Ground = SceneMath.GroundBelow(mapSession.Map.Footholds, (int)mouthX, CraData.VellumGroundY - 2);

        // Reaching mouthX must NOT cancel _pullLeftMs for counterable wind suction (Value=1).
        game.StartPull(mouthX, 4_000f, counterable: true);
        game.StepPull(100f);
        Assert.IsTrue(game.Pulling, "counterable wind pull must remain active at target X");
        Assert.AreEqual(mouthX, mover.X, 0.5f);

        // Walk past mouth to the left -> pulled right back toward mouth.
        mover.X = mouthX - 150f;
        game.StepPull(500f);
        Assert.IsTrue(mover.X > mouthX - 150f && mover.X <= mouthX, $"left of mouth must pull right (x={mover.X})");

        // Walk past mouth to the right -> pulled left back toward mouth.
        mover.X = mouthX + 150f;
        game.StepPull(500f);
        Assert.IsTrue(mover.X < mouthX + 150f && mover.X >= mouthX, $"right of mouth must pull left (x={mover.X})");

        // CannotAct must be false during counterable wind pull (regardless of map).
        bool cannotAct = (bool)typeof(MushTownGame)
            .GetProperty("CannotAct", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(game)!;
        Assert.IsFalse(cannotAct, "counterable wind pull must allow walking resistance");
        Assert.IsTrue(CraData.VellumDeepBreathPullSpeedPxPerSec < 140f, "pull speed must be weaker than base walk speed (140 px/s)");

        // Non-counterable charm pull (Value=0, e.g. Gollux) locks CannotAct and clears when reaching target X.
        game.StartPull(mouthX, 2_000f, counterable: false);
        Assert.IsTrue((bool)typeof(MushTownGame)
            .GetProperty("CannotAct", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(game)!);
        mover.X = mouthX;
        game.StepPull(100f);
        Assert.IsFalse(game.Pulling, "non-counterable pull must clear on reaching target X");
    }
}
