using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class BossSpineSceneTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    private static Texture2D FirstPage(BossSpineRig rig) =>
        ((Dictionary<string, Texture2D>)typeof(BossSpineRig).GetField("_textures", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(rig)!).Values.First();

    // The arm spawn wiring (T-20261222101454): the Spawn's facing lands on the view,
    // a regenerated arm opens with regen (no generic fade) and ends back at stand,
    // and a 0-height arm rig anchors at its setup top while 8800107 keeps its
    // exported 230 height.
    [TestMethod]
    public void ArmSpawn_FacingRegenOpeningAndFallbackHeight()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");

        TestGame.Call(game, "ApplySpawnFull", 910001, 8800103, -40f, -64f, 10500000000L, 10500000000L, false, "regen");
        var regen = mobs[910001];
        Assert.AreEqual("regen", regen.Action);
        Assert.AreEqual("01_Arm_arm_create", regen.Spine!.AnimationName);
        Assert.IsFalse(regen.FadeIn, "the authored shaping replaces the generic spawn fade");
        Assert.AreEqual(1f, regen.FadeAlpha, 1e-6f);
        Assert.IsFalse(regen.FacingRight, "the left arm faces left");
        Assert.IsTrue(regen.BodyHeight > 300, $"the 0-height arm rig falls back to its setup top: {regen.BodyHeight}");
        regen.Update(2.1f);
        Assert.AreEqual("stand", regen.Action, "the shaping ends back at the idle");

        TestGame.Call(game, "ApplySpawnFull", 910002, 8800107, 60f, -64f, 10500000000L, 10500000000L, true, "");
        var open = mobs[910002];
        Assert.IsTrue(open.FacingRight, "the right arm faces right");
        Assert.AreEqual("stand", open.Action, "the opening spawn plays no create");
        Assert.IsTrue(open.FadeIn, "an ordinary spawn keeps the generic 1 s fade");
        Assert.AreEqual(230.37f, open.BodyHeight, 0.05f, "8800107 keeps its exported skeleton height");
    }

    [TestMethod]
    public void ApplySpawn_LoadsTheRig_AndAMapSwitchDisposesItsPages()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        const int uid = 900001;
        TestGame.Call(game, "ApplySpawn", uid, 8800102, -331f, -19f, 2100000000L, 2100000000L);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        Assert.IsTrue(mobs.TryGetValue(uid, out var mob), "the staged Spine mob was not added");
        Assert.AreEqual("stand", mob!.Action, "no hit1 is required: the mob starts on its Idle");
        Assert.AreEqual(460f, mob.BodyWidth);
        Assert.AreEqual(401f, mob.BodyHeight, 1e-2f);
        Assert.IsNotNull(mob.Spine);
        Assert.AreEqual("01_stand", mob.Spine!.AnimationName);
        mob.SetAction("hit1"); // 8800102 has no hit1: this must keep the current action
        Assert.AreEqual("stand", mob.Action);
        mob.SetSpinePage("4");
        mob.SetSpineSlot("L_arm", false);

        var rigs = TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines");
        Assert.AreEqual(1, rigs.Count);
        var rig = rigs.Values.Single();
        Assert.AreEqual(460f, rig.Data.Width, 1e-4f);
        Assert.AreEqual(22, rig.PageCount);
        Assert.IsTrue(rig.PageBytes > 20 * 1024 * 1024, $"pages were only {rig.PageBytes} bytes");
        Assert.IsTrue(rig.HasLook("3"));
        Assert.IsTrue(rig.HasLook("4"));
        Assert.IsFalse(rig.HasLook("5"));
        var page = FirstPage(rig);

        TestGame.Call(game, "TravelTo", 410013608);
        Assert.AreEqual(0, rigs.Count, "the old map's rig stayed cached");
        Assert.IsFalse(mobs.ContainsKey(uid), "the old map's mob stayed in the view");
        Assert.AreEqual(0, rig.PageCount);
        Assert.IsTrue(page.IsDisposed, "the old map's page texture was not disposed");
    }

    [TestMethod]
    public void AttackEvent_PlaysTheMatchingSpineEffect()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        const int uid = 900002;
        TestGame.Call(game, "ApplySpawn", uid, 8800102, -331f, -19f, 2100000000L, 2100000000L);
        var mob = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        mob.SetAction("attack4");
        mob.Update(19.3f);
        Assert.AreEqual("body_attack", mob.EffectName);
        Assert.IsNotNull(mob.Effect);
        Assert.AreEqual("bust_3", mob.Effect!.AnimationName, "the last bust event in range starts bust_3");
        Assert.AreEqual(0f, mob.Effect.Time, 1e-4f);
        var first = mob.Effect;
        TestGame.Call(game, "PlaySpineEffect", uid, "body_attack", "bust_4");
        Assert.AreSame(first, mob.Effect, "a repeating effect restarts the same animator");
        Assert.AreEqual("bust_4", mob.Effect!.AnimationName);
        mob.Update(0.5f);
        Assert.IsNotNull(mob.Effect);
        Assert.AreEqual(0.5f, mob.Effect.Time, 1e-3f);
        Assert.IsTrue(TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines")
            .ContainsKey("spineboss/8800102/effects/body_attack/rig.json"));
    }

    [TestMethod]
    public void Julieta_UsesTheInfoDefaultSkinAndDrawsOneFrame()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        const int uid = 900003;
        TestGame.Call(game, "ApplySpawn", uid, 9402270, -331f, -19f, 1000000000L, 1000000000L);
        var mob = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        var rig = TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines")
            .Values.Single(r => r.Data.Id.EndsWith("9402270", StringComparison.Ordinal));
        Assert.AreEqual("phase0", rig.Data.DefaultSkin);
        Assert.AreEqual(22, rig.PageCount);
        Assert.AreEqual("Stand1", mob.Spine!.AnimationName);
        game.RunOneFrame(); // draws; a phase-specific attachment may be hidden
    }

    [TestMethod]
    public void AllChaosZakumMobs_LoadThroughGameMobs()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        var ids = new[] { 8800102 }
            .Concat(Enumerable.Range(8800103, 8))
            .Concat(Enumerable.Range(8800111, 6))
            .Concat(new[] { 8800117, 8800118, 8800120 })
            .Concat(Enumerable.Range(8800130, 8));
        foreach (int id in ids)
        {
            var data = (MushTown.Shared.MobData)TestGame.Call(game, "LoadMob", id)!;
            Assert.AreEqual(id, data.MobId);
            if (id is >= 8800102 and <= 8800110)
            {
                Assert.IsNotNull(data.Spine, $"mob {id} should have Spine");
                Assert.IsTrue(data.MaxHp > int.MaxValue, $"mob {id} HP should exceed int.MaxValue");
            }
        }
    }
}
