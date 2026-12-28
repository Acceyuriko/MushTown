using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The enhancement window starts its result show at the click of Enhance (T-20261206230334): the attempt is paid and judged at once, the page keeps showing the piece
// and the purse as they were, and the click is held until the show ends; then the page shows the real state. The roll is fixed (Attempt takes it) so each result is tested.
// At 16 stars the odds are 30% success, 68.53% fail, 1.47% destroy: a roll of 0.0 succeeds, 0.5 fails, 0.999 destroys.
[TestClass]
public class EnhanceFxWindowTests
{
    private const int Glove = 1082609;

    private static object? Call(EnhanceWindow w, string method, params object[] args) =>
        typeof(EnhanceWindow).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(w, args);

    private static T Get<T>(EnhanceWindow w, string field) =>
        (T)typeof(EnhanceWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!;

    private static void SetField(object o, Type type, string name, object? value) =>
        type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    // A game with a character holding one 16-star glove and 10 billion mesos, and the enhancement window showing that glove.
    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = 16 };
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("enhance-fx.png", chara);
        try
        {
            var window = UiWindow.List.OfType<EnhanceWindow>().Last(); // TestGame cleared the list, so this is this game's window
            window.SelectPiece(piece.Uid);
            return (game, window, chara, piece);
        }
        catch { game.Dispose(); throw; }
    }

    // The clock runs to the end of the show through the window's own tree: the layer's Update ends it.
    private static void RunShowToTheEnd(EnhanceWindow window)
    {
        var play = Get<EnhanceFxPlay?>(window, "_play")!;
        window.Build(); // the show's layer is in the built tree
        TreeUpdate.UpdateObject(window.Host, (play.Show!.TotalMs + 1) / 1000f);
    }

    private static int StarsOnShow(EnhanceWindow window) => ((EquipEnhance?)Call(window, "Enhance"))?.Stars ?? 0;

    [TestMethod]
    public void Success_ShowsTheOldStarsUntilTheShowEnds_ThenTheNewOnes()
    {
        var (game, window, chara, piece) = Setup();
        using (game)
        {
            long before = chara.Mesos;
            Call(window, "Attempt", 0.0);

            var play = Get<EnhanceFxPlay?>(window, "_play");
            Assert.IsNotNull(play, "the show started");
            Assert.AreEqual(16, play.Piece!.Enhance!.Stars, "the page keeps the stars from before");
            Assert.AreEqual(before, play.Meso, "and the purse from before");
            Assert.IsTrue(chara.Mesos < before, "the attempt was paid at the click");
            Assert.AreEqual(17, piece.Enhance!.Stars, "and judged at the click");
            Assert.AreEqual(16, StarsOnShow(window), "the window reads the copy");
            Assert.IsFalse((bool)Call(window, "CanEnhance")!, "no second click while the show plays");

            RunShowToTheEnd(window);
            Assert.IsNull(Get<EnhanceFxPlay?>(window, "_play"), "the show ended");
            Assert.IsTrue((bool)Call(window, "CanEnhance")!);
            Assert.AreEqual(17, StarsOnShow(window), "after the show the window reads the real piece");
        }
    }

    [TestMethod]
    public void Fail_KeepsTheStars_AndPaysTheCost()
    {
        var (game, window, chara, piece) = Setup();
        using (game)
        {
            long before = chara.Mesos;
            Call(window, "Attempt", 0.5);
            Assert.AreEqual("fail", Get<EnhanceFxPlay>(window, "_play").Show!.Item.Stem.Split('_')[1]);
            Assert.IsTrue(chara.Mesos < before);
            RunShowToTheEnd(window);
            Assert.AreEqual(16, piece.Enhance!.Stars);
            Assert.AreEqual(16, StarsOnShow(window));
        }
    }

    [TestMethod]
    public void Destroy_ShowsThePieceDuringTheShow_ThenItIsGone()
    {
        var (game, window, chara, piece) = Setup();
        using (game)
        {
            Call(window, "Attempt", 0.999);
            Assert.AreEqual("destroy", Get<EnhanceFxPlay>(window, "_play").Show!.Item.Stem.Split('_')[1]);
            Assert.IsNull(Inventory.FindBagPiece(chara, piece.Uid), "the piece left the bag at the click");
            Assert.AreEqual(Glove, (int)Call(window, "Piece")!, "the page still shows it while the show plays");
            RunShowToTheEnd(window);
            Assert.AreEqual(0, (int)Call(window, "Piece")!, "after the show the slot is empty");
        }
    }

    [TestMethod]
    public void SafeguardedDestroyRoll_PlaysProtected_AndKeepsThePiece()
    {
        var (game, window, chara, piece) = Setup();
        using (game)
        {
            SetField(window, typeof(EnhanceWindow), "_safeguard", true);
            Call(window, "Attempt", 0.999);
            Assert.AreEqual("protected", Get<EnhanceFxPlay>(window, "_play").Show!.Item.Stem.Split('_')[1]);
            Assert.IsNotNull(Inventory.FindBagPiece(chara, piece.Uid));
            Assert.AreEqual(16, piece.Enhance!.Stars);
        }
    }

    // The window cannot be closed while the Star Force show plays (Hide is what Esc, the key and the icon call); after it ended it closes.
    [TestMethod]
    public void Hide_DoesNothingWhileTheShowPlays()
    {
        var (game, window, _, _) = Setup();
        using (game)
        {
            window.Show = true;
            Call(window, "Attempt", 0.0);
            window.Hide();
            Assert.IsTrue(window.Show);
            Assert.IsNotNull(Get<EnhanceFxPlay?>(window, "_play"), "the show goes on");
            RunShowToTheEnd(window);
            window.Hide();
            Assert.IsFalse(window.Show);
        }
    }

    [TestMethod]
    public void ClosingTheWindow_DropsTheShow_ButNotTheResult()
    {
        var (game, window, _, piece) = Setup();
        using (game)
        {
            Call(window, "Attempt", 0.0);
            window.OnClosed();
            Assert.IsNull(Get<EnhanceFxPlay?>(window, "_play"));
            Assert.AreEqual(17, piece.Enhance!.Stars);
        }
    }
}
