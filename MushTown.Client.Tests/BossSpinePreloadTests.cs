using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class BossSpinePreloadTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "mob", "8800102.json")))
                return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: run export/zakum first");
        }
    }

    [TestMethod]
    public void Plan_ForZakum8800102_DerivesMainTwoEffectsEightArmsThreeFlashPagesGroundPicturesAndFightMobs()
    {
        string assets = AssetsDir();
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8800102.json")))!;
        var mainRig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(assets, mob.Spine!.Rig)))!;

        var plan = BossSpinePreloadPlan.Build(mob, mainRig);
        Assert.AreEqual(8800102, plan.MobId);
        Assert.AreEqual("spineboss/8800102/rig.json", plan.MainRig);
        CollectionAssert.AreEqual(
            new[] { "spineboss/8800102/effects/body_attack/rig.json", "spineboss/8800102/effects/puple/rig.json" },
            plan.EffectRigs.ToArray());
        CollectionAssert.AreEqual(
            new[] { (0, ""), (0, "3"), (0, "4") },
            plan.FlashKeys.ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(8800103, 8).ToArray(), plan.SlamArms.ToArray());
        Assert.AreEqual(56, plan.GroundImages.Count); // the green box's 36 frames and the rock's 20
        CollectionAssert.AreEqual(
            new[] { 8800111, 8800112, 8800113, 8800114, 8800115, 8800116, 8800117, 8800118, 8800120, 8800130, 8800131, 8800132, 8800133, 8800134, 8800135, 8800136, 8800137 },
            plan.FightMobs.ToArray());
        Assert.AreEqual(32, plan.Total);
    }

    [TestMethod]
    public void EnterZakumRoom_PreloadsOnBlackBeat_ThenSpawnHitAndEffectDoNoSyncLoad()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        int loadsBefore = TestGame.Get<int>(game, "_spineRigDiskLoads");
        TestGame.Call(game, "TravelTo", 280030000);

        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        var rigs = TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines");
        Assert.IsTrue(preload.Active);
        Assert.AreEqual(0, preload.Done);
        Assert.AreEqual(33, preload.Total); // 32 Spine/arm/ground/mob/flash steps + 1 effect sheets step
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        var ground = preload.Plan!.GroundImages;
        Assert.IsFalse(ground.Any(textures.ContainsKey), "no ground picture is read before the black beat");
        Assert.IsTrue(TestGame.Get<int>(game, "_loadBeat") > 0);
        Assert.AreEqual(loadsBefore, TestGame.Get<int>(game, "_spineRigDiskLoads"), "entering the map must not sync-load textures yet");
        Assert.AreEqual(0, rigs.Count);

        var mobData = TestGame.Get<Dictionary<int, MobData>>(game, "_mobData");
        var planted = preload.Plan.FightMobs;
        Assert.IsFalse(planted.Any(mobData.ContainsKey), "no fight mob is read before the black beat");
        for (int i = 1; i <= 33; i++)
        {
            Assert.IsTrue(preload.Step());
            Assert.AreEqual(i, preload.Done);
            Assert.AreEqual((float)i / 33f, preload.Progress, 1e-4f);
            Assert.IsTrue(preload.Active, "100% frame stays active for one draw");
        }
        Assert.IsFalse(preload.Step());
        Assert.IsFalse(preload.Active);
        Assert.IsTrue(ground.All(textures.ContainsKey), "the body's ground pictures are read before it spawns");
        Assert.IsTrue(planted.All(id => mobData[id].Actions.SelectMany(a => a.Frames).All(f => textures.ContainsKey(f.Image))),
            "the summons' pictures are read before the charge plants them");

        Assert.AreEqual(22, rigs.Count); // the body, its two effects, each arm with its slam effect, and the clap effect of Arm 5..7
        for (int arm = 8800103; arm <= 8800110; arm++)
            Assert.IsTrue(rigs.ContainsKey($"spineboss/{arm}/effects/attack_01_effect/rig.json"), $"{arm}");
        for (int arm = 8800107; arm <= 8800109; arm++)
            Assert.IsTrue(rigs.ContainsKey($"spineboss/{arm}/effects/04_Arm_attack01-01/rig.json"), $"{arm} clap");
        Assert.IsTrue(rigs.ContainsKey("spineboss/8800102/rig.json"));
        Assert.IsTrue(rigs.ContainsKey("spineboss/8800102/effects/body_attack/rig.json"));
        Assert.IsTrue(rigs.ContainsKey("spineboss/8800102/effects/puple/rig.json"));
        var mainRig = rigs["spineboss/8800102/rig.json"];
        Assert.AreEqual(3, mainRig.FlashPageCount);
        Assert.IsTrue(mainRig.HasFlashPage(0, ""));
        Assert.IsTrue(mainRig.HasFlashPage(0, "3"));
        Assert.IsTrue(mainRig.HasFlashPage(0, "4"));

        int loadsAfterPreload = TestGame.Get<int>(game, "_spineRigDiskLoads");
        int flashBuildsAfterPreload = mainRig.FlashBuildCount;
        TestGame.Set(game, "_loadBeat", 0);

        const int uid = 900001;
        TestGame.Call(game, "ApplySpawn", uid, 8800102, 10f, 86f, 56_700_000_000L, 56_700_000_000L);
        var mob = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        TestGame.Call(game, "ApplyHit", uid, 1000L, 56_699_999_000L, true, 0L, 0, false, true, 0, false);
        foreach (string look in new[] { "", "3", "4" })
        {
            mob.SetSpinePage(look);
            Assert.IsTrue(mob.HitBlendOn, $"expected HitBlendOn while drawing look '{look}'");
            game.RunOneFrame();
        }
        Assert.IsTrue((bool)TestGame.Call(game, "PlaySpineEffect", uid, "body_attack", "bust_1")!);
        game.RunOneFrame();
        Assert.IsTrue((bool)TestGame.Call(game, "PlaySpineEffect", uid, "puple", "puple")!);
        game.RunOneFrame();

        Assert.AreEqual(loadsAfterPreload, TestGame.Get<int>(game, "_spineRigDiskLoads"), "spawn/effect must reuse preloaded rigs");
        Assert.AreEqual(flashBuildsAfterPreload, mainRig.FlashBuildCount, "hit flash must reuse preloaded flash pages");
    }

    [TestMethod]
    public void Update_DuringBossPreload_IgnoresEscAndAdvancesStep()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var screenEnum = typeof(MushTownGame).GetNestedType("Screen", System.Reflection.BindingFlags.NonPublic)!;
        TestGame.Set(game, "_screen", Enum.Parse(screenEnum, "Game"));
        TestGame.Call(game, "TravelTo", 280030000);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        var menu = TestGame.Get<MenuWindow>(game, "_menuWindow");
        Assert.IsTrue(preload.Active);
        Assert.AreEqual(0, preload.Done);
        Assert.IsFalse(menu.Show);

        game.UseInput(() => new KeyboardState(Keys.Escape), () => new MouseState());
        TestGame.Call(game, "Update", new GameTime(TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16)));
        Assert.AreEqual(1, preload.Done, "Esc during preload must still advance one preload step");
        Assert.IsFalse(menu.Show, "Esc during preload must not open the menu");
    }

    [TestMethod]
    public void EnterNormalMap_AndBossLobby_DoNotTriggerBossPreload()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        var rigs = TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines");

        TestGame.Call(game, "TravelTo", 410013608);
        Assert.IsFalse(preload.Active);
        Assert.AreEqual(0, rigs.Count);

        TestGame.Call(game, "TravelTo", MushTownGame.ZakumLobbyMap);
        Assert.IsFalse(preload.Active);
        Assert.AreEqual(0, rigs.Count);
    }

    [TestMethod]
    public void BossLoadingLayout_LoadsAndRejectsBadValues()
    {
        var saved = (BossLoadingLayout.BarW, BossLoadingLayout.BarH, BossLoadingLayout.BarY, BossLoadingLayout.Border, BossLoadingLayout.TextGap);
        string path = Path.Combine(Path.GetTempPath(), $"boss-loading-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{"barW":400,"barH":16,"barY":500,"border":3,"textGap":10}""");
            BossLoadingLayout.Load(path);
            Assert.AreEqual((400, 16, 500, 3, 10), (BossLoadingLayout.BarW, BossLoadingLayout.BarH, BossLoadingLayout.BarY, BossLoadingLayout.Border, BossLoadingLayout.TextGap));

            File.WriteAllText(path, """{"barW":320}""");
            BossLoadingLayout.Load(path);
            Assert.AreEqual((320, 16, 500, 3, 10), (BossLoadingLayout.BarW, BossLoadingLayout.BarH, BossLoadingLayout.BarY, BossLoadingLayout.Border, BossLoadingLayout.TextGap));

            File.WriteAllText(path, """{"barW":0,"barH":20}""");
            Assert.ThrowsException<JsonException>(() => BossLoadingLayout.Load(path));
            Assert.AreEqual((320, 16, 500, 3, 10), (BossLoadingLayout.BarW, BossLoadingLayout.BarH, BossLoadingLayout.BarY, BossLoadingLayout.Border, BossLoadingLayout.TextGap));
        }
        finally
        {
            (BossLoadingLayout.BarW, BossLoadingLayout.BarH, BossLoadingLayout.BarY, BossLoadingLayout.Border, BossLoadingLayout.TextGap) = saved;
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
