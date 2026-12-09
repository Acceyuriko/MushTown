using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Hyper Stats window's own wiring (T-20261209142849): RESET asks in the system popup, then pays 10,000,000 mesos and puts every
// term back to 0; the question is modal, so no click behind it can open a second one; a term at 15 levels has no plus to click.
[TestClass]
public class HyperWindowTests
{
    // The window of the game just made: TestGame clears the static list before a game is built.
    private static HyperStatWindow Window() => UiWindow.List.OfType<HyperStatWindow>().Last();

    [TestMethod]
    public void Reset_AsksFirst_ThenPaysAndClearsEveryLevel()
    {
        var chara = new CharaSlot
        {
            Name = "hero",
            Level = 250, // 894 points: the three terms below cost 617
            Mesos = 20_000_000,
        };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 7, [HyperStat.Terms[5]] = 3, [HyperStat.Terms[13]] = 15 };
        using var game = TestGame.Loaded("hyper-reset.png", chara);
        var window = Window();
        window.Sync(); // built with the three levels above

        // The question alone changes nothing: Cancel leaves the mesos and every level alone.
        Clicks(ResetButton(window, chara))[0].Press();
        window.Sync();
        var question = Clicks(Question(window));
        Assert.AreEqual(2, question.Count, "Yes and Cancel");
        question[1].Press(); // Cancel
        Assert.AreEqual(20_000_000, chara.Mesos);
        Assert.AreEqual(617, HyperStat.Spent(chara));

        // Yes: the 10,000,000 go and every term drops to 0.
        Clicks(ResetButton(window, chara))[0].Press();
        window.Sync();
        Clicks(Question(window))[0].Press(); // Yes
        Assert.AreEqual(20_000_000 - 10_000_000, chara.Mesos);
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[2]));
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[5]));
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[13]));
        Assert.IsNull(chara.Hyper, "every level gone");
        Assert.AreEqual(894, HyperStat.Left(chara), "every point is back in hand");
    }

    // The question is modal (the first review's P1): its root swallows every click behind it, so no row's plus can open a second
    // popup while it is up.
    [TestMethod]
    public void ResetQuestion_IsModal()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250, Mesos = 20_000_000 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 7 };
        using var game = TestGame.Loaded("hyper-modal.png", chara);
        var window = Window();
        TestGame.Call(window, "AskResetForShot");
        window.Sync();

        var root = Question(window);
        Assert.IsTrue(root.Modal);
        Assert.AreEqual(1, root.Children.Count(c => c.Get<Button>() is { Kind: ButtonKind.Silent }), "the window-sized blocker under it");
        Assert.AreEqual(2, Clicks(root).Count, "Yes and Cancel");
    }

    // A term at 15 levels has no plus: its row draws the greyed art and takes no click, while a row that can still go up keeps its plus.
    [TestMethod]
    public void MaxedRow_HasNoPlusToClick()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 }; // the points come with the level: 894, minus the 550 of 15 levels
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 15 };
        using var game = TestGame.Loaded("hyper-max.png", chara);
        var window = Window();
        window.Sync();

        Assert.AreEqual(0, Clicks(Row(window, 2)).Count, "15 levels: no plus to click");
        Assert.AreEqual(1, Clicks(Row(window, 3)).Count, "the row under it still has its plus (344 points left)");
    }

    // The popup of a term at 15 levels still reads a whole bar: 15 and 15, the points in hand, and a dash where the cost would be
    // (the second review's P2-4: an empty right side and a 0 read like a part that was not drawn).
    [TestMethod]
    public void MaxedPopup_Reads15To15_AndADashForTheCost()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 15 };
        using var game = TestGame.Loaded("hyper-popup.png", chara);
        var popup = (GameObject)TestGame.Call(Window(), "Popup", 2, chara)!;

        CollectionAssert.AreEqual(new[] { "15", "15", "344", "-" }, Texts(popup));
    }

    // The question's root: the one node of the built tree that is Modal.
    private static GameObject Question(HyperStatWindow window) => Nodes(window.Host).Single(o => o.Modal);

    // The RESET button the window builds for that character (the same code its Build calls).
    private static GameObject ResetButton(HyperStatWindow window, CharaSlot chara) =>
        (GameObject)TestGame.Call(window, "ResetButton", chara)!;

    // One row of the built tree: its box is the window width and one row high, at its rowY.
    private static GameObject Row(HyperStatWindow window, int row)
    {
        int y = (int)TestGame.Call(window, "RowY", row)!;
        return Nodes(window.Host).First(o => o.Get<Rect>() is { } r && r.Offset.Y == y && r.Size == new Point(window.Rect().Width, 20));
    }

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var child in o.Children) found.AddRange(Nodes(child));
        return found;
    }

    // The click buttons of a tree, in draw order: the question's Yes, then Cancel (the blocker is Silent).
    private static List<Button> Clicks(GameObject o)
    {
        var found = new List<Button>();
        if (o.Get<Button>() is { Kind: ButtonKind.Click } button) found.Add(button);
        foreach (var child in o.Children) found.AddRange(Clicks(child));
        return found;
    }

    // The lines of a tree, in draw order: the popup's level, target level, points and cost.
    private static List<string> Texts(GameObject o)
    {
        var found = new List<string>();
        if (o.Get<Text>() is { } text) found.Add(text.Value());
        foreach (var child in o.Children) found.AddRange(Texts(child));
        return found;
    }
}
