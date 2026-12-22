using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261221233534: the live-frame wiring the test surrogates used to fake. These run the
// empty-ShotOptions path (the real semantics, quiet): the input substitute must survive
// RunOneFrame (A3), and the world tree step must reach a mob's fade-in (A5).
[TestClass]
public sealed class FrameWiringTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    // A3: delegates preset through UseInput (TestGame.EmptyInput's mechanism) must still be
    // the game's input after real frames ran: UpdateFrame no longer overwrites the fields
    // with the device getters, and the frame must actually read through the substitute.
    [TestMethod]
    public void EmptyInput_SurvivesRunOneFrame_AndIsRead()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        int kbReads = 0, mouseReads = 0;
        Func<KeyboardState> kb = () => { kbReads++; return new KeyboardState(); };
        Func<MouseState> mouse = () => { mouseReads++; return new MouseState(); };
        game.UseInput(kb, mouse);
        game.RunOneFrame();
        game.RunOneFrame();

        Assert.AreSame(kb, TestGame.Get<Func<KeyboardState>>(game, "_readKeyboard"),
            "the substitute keyboard was replaced by the real getter");
        Assert.AreSame(mouse, TestGame.Get<Func<MouseState>>(game, "_readMouse"),
            "the substitute mouse was replaced by the real getter");
        Assert.IsTrue(kbReads > 0, "the frame never read the keyboard through the substitute");
        Assert.IsTrue(mouseReads > 0, "the frame never read the mouse through the substitute");
    }

    // A5: a hand-run tree step reaches a spawned mob's MobArt.Update (the per-frame
    // UpdateWorld traversal itself is not tested): half-way after 0.5 s of it and solid
    // after 1 s (Spawn_FadeIn_AllMobs only proved MobArt.Update called by hand).
    [TestMethod]
    public void TreeStep_AdvancesSpawnFadeIn()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        TestGame.Call(game, "ApplySpawn", 900050, 100000, 300f, 86f, 1000L, 1000L); // a snail
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        Assert.AreEqual(0f, mobs[900050].FadeAlpha, "transparent at spawn");
        Assert.IsTrue(mobs[900050].FadeIn);

        TreeUpdate.UpdateObject(mobs[900050].Owner, 0.5f);
        Assert.AreEqual(0.5f, mobs[900050].FadeAlpha, 0.001f, "the tree step advanced the fade-in halfway");
        TreeUpdate.UpdateObject(mobs[900050].Owner, 0.5f);
        Assert.AreEqual(1f, mobs[900050].FadeAlpha, "solid after 1 s of tree steps");
        Assert.IsFalse(mobs[900050].FadeIn);
    }
}
