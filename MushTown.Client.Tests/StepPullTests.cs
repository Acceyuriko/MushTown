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
            for (int i = 0; i < 60; i++) game.StepPull(50f);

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
}
