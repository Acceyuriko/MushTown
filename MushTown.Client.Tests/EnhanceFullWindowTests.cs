using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The enhancement window starts the full-screen show for a success or a destroy that goes to 20 stars or more (T-20261206230355), and the window show below that.
// The attempt is paid and judged at the click. The window keeps the old piece visible until the second phase ends.
[TestClass]
public class EnhanceFullWindowTests
{
    private const int Glove = 1082609;

    private static object? Call(object o, string method, params object[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    private static T Get<T>(object o, string field) =>
        (T)o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup(int stars)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var piece = chara.NewPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = stars };
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("enhance-full.png", chara);
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); !File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfull", "fx.json")); d = d.Parent!)
            if (d.Parent == null) Assert.Inconclusive("no exported assets/ui/enchfull/fx.json above the test output (run: dotnet run --project MushTown.Exporter -- panel enhance)");
        var window = UiWindow.List.OfType<EnhanceWindow>().Last(); // TestGame cleared the list, so this is this game's window
        window.SelectPiece(piece.Uid);
        return (game, window, chara, piece);
    }

    private static GameObject FullHost(MushTownGame game) => TestGame.Get<GameObject>(game, "_fullHost");

    private static void FinishStage(MushTownGame game, EnhanceWindow window)
    {
        var show = Get<EnhanceFullLayer>(window, "_fullLayer").Show;
        Wait(game, (show.Set.LengthMs(show.FirstStage) + show.Set.LengthMs("loop") + 1) / 1000f);
        window.FinishFullStage();
    }
    private static void Wait(MushTownGame game, float seconds) => TreeUpdate.UpdateObject(FullHost(game), seconds);

    private static int StarsOnShow(EnhanceWindow window) => ((EquipEnhance?)Call(window, "Enhance"))?.Stars ?? 0;

    [TestMethod]
    public void OrdinaryShowPausesQueuedMacroAndResumesFromTheNextSkill()
    {
        var (game, window, _, _) = Setup(18);
        using (game)
        {
            var run = TestGame.Get<CombatSession>(game, "_combat").Macro;
            var cast = new List<int>();
            run.Start(new[] { -1, -2 });
            run.Step(() => cast.Count > 0, cast.Add);
            CollectionAssert.AreEqual(new[] { -1 }, cast);

            Call(window, "Attempt", 0.0);
            for (int frame = 0; frame < 2; frame++) TestGame.Call(game, "UpdateMacro", true);
            CollectionAssert.AreEqual(new[] { -1, -2 }, Get<int[]>(run, "_skills"));
            Assert.AreEqual(1, Get<int>(run, "_next"));

            Call(window, "EndShow");
            TestGame.Call(game, "UpdateMacro", false);
            Assert.AreEqual(2, Get<int>(run, "_next"), "the world update advances the queued second entry");
            Assert.IsNull(Get<int[]?>(run, "_skills"));
        }
    }

    [TestMethod]
    [DataRow("death")]
    [DataRow("modal")]
    [DataRow("full-screen")]
    public void ExistingMacroCancelConditionsStillApplyDuringEnhancement(string cause)
    {
        var (game, window, _, _) = Setup(cause == "full-screen" ? 19 : 18);
        using (game)
        {
            var run = TestGame.Get<CombatSession>(game, "_combat").Macro;
            run.Start(new[] { -1 });
            Call(window, "Attempt", 0.0);
            var scene = TestGame.Get<Scene>(game, "_uiScene");
            switch (cause)
            {
                case "death": TestGame.Get<CombatSession>(game, "_combat").Death.Die(0, 0); break;
                case "modal": scene.Add(new GameObject { Modal = true }); break;
                case "full-screen": scene.Add(FullHost(game)); break;
            }

            TestGame.Call(game, "UpdateMacro", true);
            Assert.IsNull(Get<int[]?>(run, "_skills"));
        }
    }

    [TestMethod]
    [DataRow(0.0, EnhanceFullData.Success)]
    [DataRow(0.999, EnhanceFullData.Destroy)]
    public void FirstResultFrameHasEveryTextureReady(double roll, string result)
    {
        var (game, window, _, _) = Setup(19);
        using (game)
        {
            Call(window, "Attempt", roll);
            FinishStage(game, window);
            var layer = Get<EnhanceFullLayer>(window, "_fullLayer");
            var show = layer.Show;
            Assert.AreEqual(EnhanceFullPhase.Result, show.Phase);
            Assert.AreEqual(result, show.SetName);
            Assert.AreEqual(0f, show.Ms);

            // These are the texture keys Draw reads, before any second scene tick.
            var keys = show.Layers().Select(f => $"ui/enchfull/{result}_{f.Clip}_{f.Index}.png").ToList();
            keys.Add($"ui/enchfull/{show.Set.Background.Stem}.png");
            keys.Add($"ui/enchfull/{show.InfoBar!.Stem}.png");
            CollectionAssert.AreEquivalent(keys, Get<HashSet<string>>(layer, "_held").ToArray());
        }
    }

    [TestMethod]
    [DataRow(18)]
    [DataRow(19)]
    public void ShowConsumesKeyboardAndMouseBeforeHudAndWorld(int stars)
    {
        var (game, window, _, _) = Setup(stars);
        using (game)
        {
            Call(window, "Attempt", 0.0);
            game.Input.Install(new() { ["D1"] = $"Item:{ItemData.RedPotion}" });
            game.Input.Poll(default, new Point(10, 20), false, false, 120);
            var kb = new KeyboardState(Keys.Right, Keys.Escape, Keys.D1);
            var ms = new MouseState(600, 500, 480, ButtonState.Pressed, ButtonState.Released,
                ButtonState.Pressed, ButtonState.Released, ButtonState.Released);
            var frameType = typeof(MushTownGame).GetNestedType("FrameInput", BindingFlags.NonPublic)!;
            object[] args = { new GameTime(), kb, ms, Activator.CreateInstance(frameType)! };
            Assert.AreEqual(true, TestGame.Call(game, "UpdateInput", args));
            Assert.AreEqual(true, frameType.GetField("Blocked")!.GetValue(args[3]));
            Assert.AreEqual(default(KeyboardState), frameType.GetField("Kb")!.GetValue(args[3]));
            Assert.IsFalse(game.Input.Click);
            Assert.IsFalse(game.Input.Held);
            Assert.IsFalse(game.Input.Actions.Single().Fire);
            Assert.AreEqual(120, game.Input.Wheel);
            Assert.AreEqual(new Point(10, 20), game.Input.Mouse);
            Assert.IsTrue(TestGame.Get<bool>(game, "_mouseWasDown"));
            Assert.IsTrue(TestGame.Get<bool>(game, "_rightWasDown"));

            TestGame.Set(game, "_loadBeat", 2);
            var bubbles = TestGame.Get<GameObject>(game, "_npcSayLayer");
            TestGame.Call(game, "UpdateHudFrame", args[0], args[3]);
            Assert.AreEqual(1, TestGame.Get<int>(game, "_loadBeat"), "one HUD frame advances the black beat once during the show");
            Assert.IsFalse(bubbles.Enabled);
            TestGame.Call(game, "UpdateHudFrame", args[0], args[3]);
            Assert.AreEqual(0, TestGame.Get<int>(game, "_loadBeat"));
            Assert.IsTrue(bubbles.Enabled, "the bubbles return when the black beat ends");

            if (stars == 19)
            {
                FinishStage(game, window);
                FinishStage(game, window);
            }
            else Call(window, "EndShow");
            Assert.IsFalse(window.Playing);
            game.Input.Capture = false;
            game.Input.Poll(kb, Point.Zero, false, false, 480);
            Assert.IsFalse(game.Input.Actions.Single().Fire, "a key held beyond the show waits for release");
            Assert.AreEqual(120, game.Input.Wheel);
            game.Input.Poll(default, Point.Zero, false, false, 480);
            game.Input.Poll(new KeyboardState(Keys.D1), Point.Zero, false, false, 600);
            Assert.IsTrue(game.Input.Actions.Single().Fire);
            Assert.AreEqual(240, game.Input.Wheel);
        }
    }

    // The window cannot be closed while the full-screen show plays; after the show it closes.
    [TestMethod]
    public void Hide_DoesNothingWhileTheFullScreenShowPlays()
    {
        var (game, window, _, _) = Setup(19);
        using (game)
        {
            window.Show = true;
            Call(window, "Attempt", 0.0);
            window.Hide();
            Assert.IsTrue(window.Show);
            Assert.IsTrue(FullHost(game).Enabled, "the show goes on");
            FinishStage(game, window);
            FinishStage(game, window);
            Assert.IsFalse(FullHost(game).Enabled);
            window.Hide();
            Assert.IsFalse(window.Show);
        }
    }

    [TestMethod]
    public void SuccessTo20_PlaysTheFullScreenShow_AndTheWindowShowsTheRealStarsAfterIt()
    {
        var (game, window, chara, piece) = Setup(19);
        using (game)
        {
            long before = chara.Mesos;
            Call(window, "Attempt", 0.0);
            Assert.IsTrue(FullHost(game).Enabled, "the full-screen show is on");
            Assert.IsNull(Get<EnhanceFxPlay>(window, "_play").Show, "the window plays no show of its own");
            Assert.AreEqual(20, piece.Enhance!.Stars, "judged at the click");
            Assert.IsTrue(chara.Mesos < before, "and paid");
            Assert.AreEqual(19, StarsOnShow(window), "the window keeps the stars from before under the show");

            window.FinishFullStage();
            Assert.IsTrue(FullHost(game).Enabled);
            FinishStage(game, window);
            Assert.IsTrue(FullHost(game).Enabled);
            window.FinishFullStage();
            Assert.IsTrue(FullHost(game).Enabled);
            FinishStage(game, window);
            Assert.IsFalse(FullHost(game).Enabled, "closed");
            Assert.IsNull(Get<EnhanceFxPlay?>(window, "_play"), "the window left its frozen state");
            Assert.AreEqual(20, StarsOnShow(window), "the window shows the real stars");
        }
    }

    [TestMethod]
    public void DestroyAt19_PlaysTheFullScreenShow_ThenThePieceIsGone()
    {
        var (game, window, chara, piece) = Setup(19);
        using (game)
        {
            Call(window, "Attempt", 0.999);
            Assert.IsTrue(FullHost(game).Enabled);
            Assert.IsNull(Inventory.FindBagPiece(chara, piece.Uid), "gone at the click");
            Assert.AreEqual(Glove, (int)Call(window, "Piece")!, "the window still holds it under the show");
            FinishStage(game, window);
            FinishStage(game, window);
            Assert.IsFalse(FullHost(game).Enabled);
            Assert.AreEqual(0, (int)Call(window, "Piece")!, "after the show the slot is empty");
            window.Sync();
        }
    }

    [TestMethod]
    public void SuccessTo19_StaysInTheWindow()
    {
        var (game, window, _, piece) = Setup(18);
        using (game)
        {
            Call(window, "Attempt", 0.0);
            Assert.IsFalse(FullHost(game).Enabled, "18 > 19 is below the line");
            Assert.IsNotNull(Get<EnhanceFxPlay>(window, "_play").Show, "the window show plays");
            Assert.AreEqual(19, piece.Enhance!.Stars);
        }
    }

    [TestMethod]
    public void FailAt25_StaysInTheWindow_BecauseTheWzHasNoFullScreenFailSet()
    {
        var (game, window, _, piece) = Setup(25);
        using (game)
        {
            Call(window, "Attempt", 0.5); // 25 stars: 0.5 is a fail
            Assert.AreEqual(25, piece.Enhance!.Stars);
            Assert.IsFalse(FullHost(game).Enabled);
            Assert.IsNotNull(Get<EnhanceFxPlay>(window, "_play").Show);
        }
    }

    [TestMethod]
    public void TheShotPoses_ShowTheResultInfoBar()
    {
        var (game, window, _, _) = Setup(19);
        using (game)
        {
            window.ShowFullForShot("success", EnhanceFullPhase.Result, 3000);
            Assert.IsTrue(FullHost(game).Enabled);
            window.Sync();
        }
    }

    // Item 7: the Safeguard label box and its switch are not drawn where StarForce.CanSafeguard is false (the Sunny Sunday event makes 15 a sure success).
    private static List<string> GuardArt(GameObject o)
    {
        var found = new List<string>();
        void Walk(GameObject n)
        {
            if (n.Get<Picture>() is { } pic
                && (string?)typeof(Picture).GetField("_key", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(pic) is { } key && key.Contains("ench_guard")) found.Add(key);
            foreach (var c in n.Children) Walk(c);
        }
        Walk(o);
        return found;
    }

    [TestMethod]
    [DataRow(5, false)]
    [DataRow(14, false)]
    [DataRow(15, false)]
    [DataRow(16, true)]
    [DataRow(17, true)]
    [DataRow(18, false)]
    [DataRow(25, false)]
    public void SafeguardSwitch_IsDrawnOnlyWhereItCanBeUsed(int stars, bool shown)
    {
        var (game, window, _, _) = Setup(stars);
        using (game)
        {
            window.Sync();
            Assert.AreEqual(shown, GuardArt(window.Host).Count > 0, $"{stars} stars");
            Assert.AreEqual(shown, StarForce.CanSafeguard(stars), "the rule is StarForce.CanSafeguard");
        }
    }
}
