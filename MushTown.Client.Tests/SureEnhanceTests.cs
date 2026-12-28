using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207172102: the --sure-enhance switch makes every Star Force attempt of the window a success (the roll is forced to the lowest), with the cost, the +1 star and the cap
// as they are. Without it nothing changes. The attempt is done through the window's own Attempt with the worst roll (0.999: a destroy where there is a destroy chance).
[TestClass]
public class SureEnhanceTests
{
    private const int Glove = 1082609;

    private static object? Call(object o, string method, params object[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup(int stars, bool sure)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = long.MaxValue / 4 };
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = stars };
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("sure-enhance.png", chara, sure);
        try
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); !File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfull", "fx.json")); d = d.Parent!)
                if (d.Parent == null) Assert.Inconclusive("no exported assets/ui/enchfull/fx.json above the test output (run: dotnet run --project MushTown.Exporter -- panel enhance)");
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            window.SelectPiece(piece.Uid);
            return (game, window, chara, piece);
        }
        catch { game.Dispose(); throw; }
    }

    // The show of the attempt is over (the window show or the full-screen one): the next click is allowed.
    private static void EndShow(MushTownGame game, EnhanceWindow window)
    {
        if (TestGame.Get<GameObject>(game, "_fullHost").Enabled) Call(window, "EndFull");
        else Call(window, "EndPlay");
    }

    [TestMethod]
    public void SwitchOn_EveryAttemptFrom0To30Succeeds_AndPays()
    {
        var (game, window, chara, piece) = Setup(0, sure: true);
        using (game)
        {
            Assert.IsTrue(game.SureEnhance);
            for (int star = 0; star < 30; star++)
            {
                long before = chara.Mesos;
                Call(window, "Attempt", 0.999); // the worst roll
                Assert.AreEqual(star + 1, piece.Enhance!.Stars, $"{star} > {star + 1}");
                Assert.IsTrue(chara.Mesos < before, "the cost is paid");
                Assert.IsNotNull(chara.FindPiece(piece.Uid) ?? Inventory.FindBagPiece(chara, piece.Uid), "the piece is never destroyed");
                EndShow(game, window);
            }
            long atCap = chara.Mesos;
            Call(window, "Attempt", 0.999);
            Assert.AreEqual(30, piece.Enhance!.Stars, "the cap holds");
            Assert.AreEqual(atCap, chara.Mesos, "and nothing is paid at the cap");
        }
    }

    [TestMethod]
    public void SwitchOn_AGuardedAttemptStillPaysTheGuardCost()
    {
        var (game, window, chara, piece) = Setup(16, sure: true);
        using (game)
        {
            typeof(EnhanceWindow).GetField("_safeguard", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, true);
            long cost = (long)Call(window, "AttemptCost")!;
            long before = chara.Mesos;
            Call(window, "Attempt", 0.999);
            Assert.AreEqual(before - cost, chara.Mesos, "the same cost as without the switch");
            Assert.AreEqual(17, piece.Enhance!.Stars);
        }
    }

    [TestMethod]
    public void SwitchOff_TheSameRollStillDestroysAt16()
    {
        var (game, window, chara, piece) = Setup(16, sure: false);
        using (game)
        {
            Assert.IsFalse(game.SureEnhance);
            Call(window, "Attempt", 0.999);
            Assert.IsNull(Inventory.FindBagPiece(chara, piece.Uid), "16 stars, roll 0.999: destroyed as before");
        }
    }

    // The window says so while the switch is on, and says nothing without it.
    private static bool HasTestLine(GameObject o)
    {
        if (o.Get<Text>() is { } text && text.Value() == "TEST: always success") return true;
        return o.Children.Any(HasTestLine);
    }

    [TestMethod]
    public void TheStarPage_ShowsTheTestLine_OnlyWithTheSwitch()
    {
        foreach (bool sure in new[] { true, false })
        {
            var (game, window, _, _) = Setup(5, sure);
            using (game)
            {
                window.Sync();
                Assert.AreEqual(sure, HasTestLine(window.Host));
            }
        }
    }
}
