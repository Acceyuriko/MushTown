using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Medal of Honor pickup (T-20261210111044): the pickup adds its Honor EXP at once and never enters the bag, a full bag does not stop it, an old save with
// no Honor starts from the default, and the open reroll window redraws (its Use goes from greyed to live).
[TestClass]
public class HonorDropTests
{
    private const int Medal = 2431174, BossMedal = 2433103;

    private static CharaSlot Hero(long? honor) => new()
    {
        Name = "hero",
        Level = 200,
        AbilityGrade = PotentialGrade.Legendary,
        Honor = honor,
        AbilityLines = new List<AbilityLine> { new() { Kind = AbilityKind.Boss, Value = 18, Grade = PotentialGrade.Legendary }, new() { Kind = AbilityKind.CritRate, Value = 17, Grade = PotentialGrade.Unique }, new() { Kind = AbilityKind.Matt, Value = 9, Grade = PotentialGrade.Unique } },
    };

    private static void Take(MushTownGame game, int id) => TestGame.Call(game, "ApplyDropTake", 9, -1, true, DropKind.Item, id, 1, 0L);

    [TestMethod]
    public void TheMedals_AddTheirHonorExp_AndNeverEnterTheBag()
    {
        var chara = Hero(100);
        using var game = TestGame.Loaded("honor-take.png", chara);
        Take(game, Medal);
        Assert.AreEqual(110, chara.Honor);
        Take(game, BossMedal);
        Assert.AreEqual(260, chara.Honor);
        foreach (string tab in new[] { "use", "equip", "cash", "dec" })
            Assert.AreEqual(0, Inventory.Used(chara, tab), tab);
    }

    [TestMethod]
    public void AFullBag_DoesNotStopTheMedal()
    {
        var chara = Hero(0);
        using var game = TestGame.Loaded("honor-full.png", chara);
        for (int i = 0; i < Inventory.Capacity; i++) Assert.IsTrue(Inventory.Add(chara, "use", 2000000 + i, 1));
        Assert.IsFalse(Inventory.CanAdd(chara, "use", 2000000 + Inventory.Capacity, 1), "the bag is full");
        var art = new DropArt { Kind = DropKind.Item, Id = Medal, Count = 1, Tab = "use" };
        Assert.IsTrue((bool)TestGame.Call(game, "CanTakeDrop", art, chara)!);
        Take(game, Medal);
        Assert.AreEqual(10, chara.Honor);
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "use"));
    }

    [TestMethod]
    public void AnOldSave_WithNoHonor_StartsFromTheDefault()
    {
        var chara = Hero(null);
        using var game = TestGame.Loaded("honor-old.png", chara);
        Take(game, BossMedal);
        Assert.AreEqual(InnerAbility.StartHonor + 150, chara.Honor);
    }

    // The reroll window is open with 7,850 Honor EXP (the Legendary reroll costs 8,000): Use is greyed. One Boss Medal makes it 8,000 and the very next draw of the window has Use live.
    [TestMethod]
    public void ThePickup_RedrawsTheOpenRerollWindow()
    {
        var chara = Hero(7_850);
        using var game = TestGame.Loaded("honor-window.png", chara);
        var window = UiWindow.List.OfType<AbilityResetWindow>().Last();
        window.Sync();
        Assert.IsFalse(window.Dirty);
        Assert.IsNull(Use(window).Get<Button>(), "greyed: 7,850 is short of 8,000");
        Take(game, BossMedal);
        Assert.IsTrue(window.Dirty);
        window.Sync();
        Assert.AreEqual(8_000, chara.Honor);
        Assert.IsNotNull(Use(window).Get<Button>(), "live: 8,000 covers the cost");
    }

    private static GameObject Use(AbilityResetWindow window) =>
        Nodes(window.Host.Children[0]).Single(o => o.Get<Rect>() is { } r && r.Offset == new Point(10, 363) && r.Size == new Point(228, 36));

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var child in o.Children) found.AddRange(Nodes(child));
        return found;
    }
}
