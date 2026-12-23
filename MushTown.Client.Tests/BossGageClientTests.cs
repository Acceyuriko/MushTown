using System.Reflection;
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
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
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

    // Every mob's spawn fade-in (T-20261221230603): transparent at the spawn frame,
    // half after 0.5 s, solid after 1 s — the body, an arm and a plain mob alike.
    [TestMethod]
    public void Spawn_FadeIn_AllMobs()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        TestGame.Call(game, "ApplySpawn", 900020, 8800102, 500f, 86f, 56_700_000_000L, 56_700_000_000L);
        TestGame.Call(game, "ApplySpawn", 900021, 8800103, 100f, 86f, 10_500_000_000L, 10_500_000_000L);
        TestGame.Call(game, "ApplySpawn", 900022, 100000, 300f, 86f, 1000L, 1000L); // a snail: a plain mob
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");

        foreach (int uid in new[] { 900020, 900021, 900022 })
        {
            Assert.AreEqual(0f, mobs[uid].FadeAlpha, $"uid {uid}: transparent at spawn");
            Assert.IsTrue(mobs[uid].FadeIn, $"uid {uid}");
            mobs[uid].Update(0.5f);
            Assert.AreEqual(0.5f, mobs[uid].FadeAlpha, 0.001f, $"uid {uid}: half-way at 0.5 s");
            mobs[uid].Update(0.5f);
            Assert.AreEqual(1f, mobs[uid].FadeAlpha, $"uid {uid}: solid at 1 s");
            Assert.IsFalse(mobs[uid].FadeIn, $"uid {uid}");
        }
    }

    // Live play never load-on-reads (T-20261221230603): the bar's fixed pieces must be
    // in the startup HudFiles list, or every stroke draws the 1x1 transparent fallback
    // and the bar is invisible in a real game (shots load on read, so they never saw it).
    [TestMethod]
    public void BossBar_FixedPieces_InHudFiles()
    {
        var files = (string[])typeof(MushTownGame).GetField("HudFiles", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var expected = new List<string> { "mobgage/frame.png", "mobgage/left.png", "mobgage/mid.png", "mobgage/right.png" };
        for (int d = 0; d <= 9; d++) expected.Add($"mobgage/number_{d}.png");
        expected.Add("bosstimer/backgrnd.png"); // the two boxes of a boss battle map (T-20261221183116)
        expected.Add("deathcount/backgrd.png");
        for (int d = 0; d <= 9; d++)
        {
            expected.Add($"bosstimer/number_{d}.png");
            expected.Add($"deathcount/number_{d}.png");
        }
        foreach (string f in expected) CollectionAssert.Contains(files, f, $"HudFiles is missing {f}");
    }

    // The per-mob pieces ApplySpawn loads: same paths and conditions as the draw side.
    [TestMethod]
    public void BossBarTextures_BodyData_ThreePaths()
    {
        var data = new MobData { Gage = true, HpTagColor = 4, HpTagBgcolor = 5, GageIcon = "ui/boss_icon_1.png" };
        CollectionAssert.AreEqual(
            new[] { "ui/boss_icon_1.png", "ui/mobgage/gage_5_bg.png", "ui/mobgage/gage_4_fill.png" },
            BossBar.BossBarTextures(data));
        Assert.AreEqual(0, BossBar.BossBarTextures(new MobData { Gage = true }).Count,
            "no icon and no colour codes: nothing to load");
    }

    // The front layer (T-20261221213322) is the Zakum body, its arms and summons only: a plain
    // Boss-flagged mob (or the Flame) stays in the crowd by feet height. In it the arms draw first, then the body, then the summons over it.
    [TestMethod]
    public void ZakumFrontLayer_OnlyTheBodyArmsAndSummons()
    {
        var m = typeof(MushTownGame).GetMethod("ZakumFrontLayer", BindingFlags.NonPublic | BindingFlags.Static)!;
        bool Front(int id) => (bool)m.Invoke(null, new object[] { id })!;
        Assert.IsTrue(Front(8800102), "the body");
        for (int id = 8800103; id <= 8800110; id++) Assert.IsTrue(Front(id), $"arm {id}");
        var rank = typeof(MushTownGame).GetMethod("ZakumFrontRank", BindingFlags.NonPublic | BindingFlags.Static)!;
        int Rank(int id) => (int)rank.Invoke(null, new object[] { id })!;
        for (int id = 8800111; id <= 8800116; id++)
        {
            Assert.IsTrue(Front(id), $"summon {id}");
            Assert.IsTrue(Rank(id) > Rank(8800102), $"summon {id} draws over the body");
        }
        Assert.IsTrue(Rank(8800102) > Rank(8800103), "the body draws over the arms");
        Assert.IsFalse(Front(8800117), "Fury's Flame is not raised");
        Assert.IsFalse(Front(8800101), "just below the body");
        Assert.IsFalse(Front(9300000), "a plain Boss-flagged mob stays in the crowd");
    }

    // Colour-code-0 guard (T-20261221233534): a body whose data carries no colour codes
    // (0) draws its bar without the strips and never crashes the frame (T-20261221213322).
    // This proves only that colour 0 does not blow up the frame — not that the bar is visible.
    [TestMethod]
    public void BossBar_ZeroColorCodes_FrameSurvives()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        TestGame.Call(game, "ApplySpawn", 900030, 8800102, 500f, 86f, 56_700_000_000L, 56_700_000_000L);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        mobs[900030].Data.HpTagColor = 0;
        mobs[900030].Data.HpTagBgcolor = 0;
        game.RunOneFrame(); // the colour-0 guard: the frame survives (visibility is not asserted)
        game.RunOneFrame();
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
            "ui/deathcount/backgrd.png", "ui/boss_icon_1.png", "ui/bosstimer/backgrnd.png",
        };
        for (int d = 0; d <= 9; d++)
        {
            files.Add($"ui/bosstimer/number_{d}.png");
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
