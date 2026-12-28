using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207172102 round 1: --enhance-start-stars N. A piece with no stars that is put into the enhancement window really gets N stars (stats and save follow, GearChanged);
// a piece with stars is never changed; N = 0 is off.
[TestClass]
public class EnhanceStartStarsTests
{
    private const int Glove = 1082609;

    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup(int startStars, int pieceStars, bool worn = false)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var piece = chara.NewPlainPiece(Glove);
        if (pieceStars > 0) piece.Enhance = new EquipEnhance { Stars = pieceStars };
        if (worn) chara.Gear = new List<EquipPiece> { piece };
        else Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("enhance-start-stars.png", chara, startStars: startStars);
        try
        {
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            return (game, window, chara, piece);
        }
        catch { game.Dispose(); throw; }
    }

    private static bool HasLine(GameObject o, string text)
    {
        if (o.Get<Text>() is { } t && t.Value() == text) return true;
        return o.Children.Any(c => HasLine(c, text));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(17)]
    [DataRow(30)]
    public void AZeroStarPiece_GetsNStars_WhenPutIn(int n)
    {
        var (game, window, _, piece) = Setup(n, 0);
        using (game)
        {
            window.SelectPiece(piece.Uid);
            Assert.AreEqual(n, piece.Enhance!.Stars, "the piece really has the stars");
            window.Sync();
            Assert.IsTrue(HasLine(window.Host, $"TEST: start at {n} stars"));
        }
    }

    [TestMethod]
    public void AWornZeroStarPiece_GetsNStars()
    {
        var (game, window, chara, piece) = Setup(20, 0, worn: true);
        using (game)
        {
            window.SelectPiece(piece.Uid);
            Assert.AreEqual(20, chara.FindPiece(piece.Uid)!.Enhance!.Stars);
        }
    }

    [TestMethod]
    public void APieceWithStars_IsNotChanged()
    {
        var (game, window, _, piece) = Setup(20, 5);
        using (game)
        {
            window.SelectPiece(piece.Uid);
            Assert.AreEqual(5, piece.Enhance!.Stars);
        }
    }

    [TestMethod]
    public void SwitchOff_ANewPieceStaysAtZero_AndNoLine()
    {
        var (game, window, _, piece) = Setup(0, 0);
        using (game)
        {
            window.SelectPiece(piece.Uid);
            Assert.AreEqual(0, piece.Enhance?.Stars ?? 0);
            window.Sync();
            Assert.IsFalse(HasLine(window.Host, "TEST: start at 0 stars"));
        }
    }

    [TestMethod]
    public void WithSureEnhance_ThePieceGoesOnFromTheStartStars()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var piece = chara.NewPlainPiece(Glove);
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        using var game = TestGame.Loaded("enhance-start-stars.png", chara, sureEnhance: true, startStars: 19);
        var window = UiWindow.List.OfType<EnhanceWindow>().Last();
        window.SelectPiece(piece.Uid);
        typeof(EnhanceWindow).GetMethod("Attempt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(window, new object[] { 0.999 });
        Assert.AreEqual(20, piece.Enhance!.Stars, "19 > 20, the full-screen show is the next thing the user sees");
        Assert.IsTrue(TestGame.Get<GameObject>(game, "_fullHost").Enabled);
    }
}
