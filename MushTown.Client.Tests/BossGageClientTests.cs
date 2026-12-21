using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261220213444: the MobGage top boss bar. FindBoss picks the Gage main body (never an
// arm), and the exported MobGage/DeathCountInfo art the bar draws is on disk.
[TestClass]
public sealed class BossGageClientTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    // An arm staged first must not steal the bar from the body; with the body dead the
    // bar goes away arm or no arm.
    [TestMethod]
    public void FindBoss_PicksTheGageBody_NotTheArm()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        TestGame.Call(game, "ApplySpawn", 900011, 8800103, 100f, 86f, 10_500_000_000L, 5_000_000_000L); // arm first
        TestGame.Call(game, "ApplySpawn", 900012, 8800102, 500f, 86f, 56_700_000_000L, 28_350_000_000L); // then the body

        var boss = ((MobData, long, long)?)TestGame.Call(game, "FindBoss");
        Assert.IsNotNull(boss, "the Gage body is alive");
        Assert.AreEqual(8800102, boss!.Value.Item1.MobId, "the main body wears the bar, not the arm");
        Assert.AreEqual(28_350_000_000L, boss.Value.Item2);

        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        mobs[900012].Hp = 0;
        Assert.IsNull(TestGame.Call(game, "FindBoss"), "a dead body leaves no bar (the arm does not take over)");
    }

    // Everything the MobGage bar (and the child ticket's effect/plates/death box) draws
    // was exported by panel boss.
    [TestMethod]
    public void MobGageArt_IsExported()
    {
        string assets = AssetsDir();
        var files = new List<string>
        {
            "ui/mobgage/frame.png", "ui/mobgage/left.png", "ui/mobgage/mid.png", "ui/mobgage/right.png",
            "ui/mobgage/gage_4_bg.png", "ui/mobgage/gage_4_fill.png", "ui/mobgage/gage_5_bg.png", "ui/mobgage/gage_5_fill.png",
            "ui/mobgage/border_0.png", "ui/mobgage/border_1.png",
            "ui/deathcount/backgrd.png", "ui/boss_icon_1.png",
        };
        for (int d = 0; d <= 9; d++)
        {
            files.Add($"ui/mobgage/number_{d}.png");
            files.Add($"ui/deathcount/number_{d}.png");
        }
        for (int n = 1; n <= 22; n++)
        {
            files.Add($"ui/mobgage/gage_{n}_bg.png");
            files.Add($"ui/mobgage/gage_{n}_fill.png");
        }
        for (int i = 0; i < 8; i++) files.Add($"ui/mobgage/effect_{i}.png");
        for (int n = 5; n <= 14; n++) files.Add($"ui/mobgage/plate_{n}.png");
        foreach (string file in files)
            Assert.IsTrue(File.Exists(Path.Combine(assets, file)), $"missing exported art: {file}");
    }
}
