using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The enhancement window starts the full-screen show for a success or a destroy that goes to 20 stars or more (T-20261206230355), and the window show below that.
// The attempt is paid and judged at the click; the full-screen show sits in the game's modal root, the window keeps the piece as it was under it, and the second
// click after the result stage closes it. The roll is fixed (Attempt takes it): a roll of 0.0 succeeds, 0.999 destroys.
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

    // A click on the show: the silent cover over the whole screen.
    private static void ClickShow(MushTownGame game) => FullHost(game).Children.Single().Get<Button>()!.Press();

    private static void Wait(MushTownGame game, float seconds) => TreeUpdate.UpdateObject(FullHost(game), seconds);

    private static int StarsOnShow(EnhanceWindow window) => ((EquipEnhance?)Call(window, "Enhance"))?.Stars ?? 0;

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
            Wait(game, 1.3f);
            ClickShow(game);
            Wait(game, 2.1f);
            ClickShow(game);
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

            ClickShow(game); // too early: the start stage has not played
            Assert.IsTrue(FullHost(game).Enabled);
            Wait(game, 1.3f);
            ClickShow(game); // the result
            Assert.IsTrue(FullHost(game).Enabled);
            ClickShow(game); // too early: the end stage has not played
            Assert.IsTrue(FullHost(game).Enabled);
            Wait(game, 2.1f);
            ClickShow(game); // close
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
            Wait(game, 1.3f);
            ClickShow(game);
            Wait(game, 2.1f);
            ClickShow(game);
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
