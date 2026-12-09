using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Hyper Stats window's own wiring (T-20261209142849 / T-20261209231854): the level up popup's minus / plus / MAX only move the
// target, its Level Up applies it (the row's level and the points follow, the save after that), and its X or Esc drops it. The popup
// is modal and takes the clicks of its own box, it drags by its top bar and stays on the screen. RESET asks in the system popup, then
// pays 10,000,000 mesos and puts every term back to 0. A term at 15 levels has no plus.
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

    // The question is modal (the first review's P1): its root takes the clicks of the window, so no row's plus can open a second
    // popup while it is up.
    [TestMethod]
    public void ResetQuestion_IsModal()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250, Mesos = 20_000_000 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 7 };
        using var game = TestGame.Loaded("hyper-modal.png", chara);
        var window = Window();
        var scene = Shown(window);
        TestGame.Call(window, "AskResetForShot");
        window.Sync();

        Assert.AreEqual(2, Clicks(Question(window)).Count, "Yes and Cancel");

        // A row's plus under the question: the question's root takes the press, so nothing opens over it and no row moves.
        var plus = Row(window, 3).Children.Single(o => o.Get<Button>() is { Kind: ButtonKind.Click });
        var at = Row(window, 3).Get<Rect>()!.Offset;
        var press = scene.Click(window.Pos.X + at.X + 146, window.Pos.Y + at.Y + 7);
        Assert.AreNotSame(plus, press, "the plus is not what a press there reaches");
        window.Sync();
        Assert.AreEqual(1, Nodes(window.Host).Count(o => o.Modal), "the question is still the only modal");
        Assert.AreEqual(7, HyperStat.LevelOf(chara, HyperStat.Terms[2]), "the row did not move");
    }

    // The minus, the plus and MAX only move the target: the row, the points in hand and the save stay as they were.
    [TestMethod]
    public void TheThreeButtons_OnlyMoveTheTarget()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 }; // 894 points
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 }; // 3 levels cost 7 points
        using var game = TestGame.Loaded("hyper-target.png", chara);
        var window = Window();
        TestGame.Call(window, "OpenRowForShot", 9, 3);
        window.Sync();

        // At the row's own level the minus and the Level Up are dead: the X, the plus and MAX.
        var clicks = PopupClicks(window);
        Assert.AreEqual(3, clicks.Count);
        clicks[1].Press(); // +

        window.Sync();
        // One level above it: the X, the minus, the plus, MAX and the Level Up.
        clicks = PopupClicks(window);
        Assert.AreEqual(5, clicks.Count);
        clicks[2].Press(); // +
        window.Sync();
        Assert.AreEqual("5", Texts(OpenPopup(window))[2], "two plus clicks reach the target 5");
        Assert.AreEqual(3, HyperStat.LevelOf(chara, HyperStat.Terms[9]), "the row itself did not move");
        Assert.AreEqual(7, HyperStat.Spent(chara), "and nothing was spent");
        Assert.AreEqual(887, HyperStat.Left(chara));

        PopupClicks(window)[1].Press(); // -
        window.Sync();
        Assert.AreEqual("4", Texts(OpenPopup(window))[2]);

        PopupClicks(window)[3].Press(); // MAX
        window.Sync();
        Assert.AreEqual("15", Texts(OpenPopup(window))[2], "894 points cover the 15 level cap");
        Assert.AreEqual(7, HyperStat.Spent(chara), "MAX writes nothing either");
    }

    // Level Up is the one button that applies the target: the row's level, the points and the window's number follow, and the popup
    // closes.
    [TestMethod]
    public void LevelUp_AppliesTheTarget_AndSpendsThePoints()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-up.png", chara);
        var window = Window();
        TestGame.Call(window, "OpenRowForShot", 9, 5);
        window.Sync();

        Assert.AreEqual(5, PopupClicks(window).Count, "the X, the minus, the plus, MAX and Level Up");
        PopupClicks(window)[4].Press(); // the big Level Up
        Assert.AreEqual(5, HyperStat.LevelOf(chara, HyperStat.Terms[9]));
        Assert.AreEqual(25, HyperStat.Spent(chara), "5 levels cost 25 points");
        Assert.AreEqual(894 - 25, HyperStat.Left(chara));

        window.Sync();
        Assert.IsFalse(Nodes(window.Host).Any(o => o.Modal), "Level Up closes the popup");
        Assert.IsTrue(Texts(window.Host).Contains("869"), "the main window's POINT number follows");
    }

    // Esc drops the target: the row keeps its level and nothing is written.
    [TestMethod]
    public void Esc_DropsTheTarget()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-esc.png", chara);
        var window = Window();
        TestGame.Call(window, "OpenRowForShot", 9, 5);
        window.Sync();

        Assert.IsTrue((bool)TestGame.Call(window, "EscPopup")!, "Esc takes the popup first");
        window.Sync();
        Assert.IsFalse(Nodes(window.Host).Any(o => o.Modal), "the popup is gone");
        Assert.AreEqual(3, HyperStat.LevelOf(chara, HyperStat.Terms[9]), "the target was dropped");
        Assert.AreEqual(7, HyperStat.Spent(chara));
        Assert.IsFalse((bool)TestGame.Call(window, "EscPopup")!, "a second Esc has nothing to take");
    }

    // MAX stops at the points in hand: 339 points cover 12 levels (265) and not 13 (345).
    [TestMethod]
    public void Max_StopsAtThePointsCovered()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200 }; // 339 points
        using var game = TestGame.Loaded("hyper-maxpoints.png", chara);
        var window = Window();
        TestGame.Call(window, "OpenRowForShot", 9, 0);
        window.Sync();

        // At level 0 the minus and the Level Up are dead: the X, the plus and MAX.
        var clicks = PopupClicks(window);
        Assert.AreEqual(3, clicks.Count);
        clicks[2].Press(); // MAX
        window.Sync();
        Assert.AreEqual("12", Texts(OpenPopup(window))[2]);
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[9]), "MAX writes nothing");

        // At the top the plus and MAX are dead: the X, the minus and the Level Up.
        clicks = PopupClicks(window);
        Assert.AreEqual(3, clicks.Count);
        clicks[2].Press(); // Level Up
        Assert.AreEqual(12, HyperStat.LevelOf(chara, HyperStat.Terms[9]));
        Assert.AreEqual(339 - 265, HyperStat.Left(chara));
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

    // The popup of a term at 15 levels still reads a whole bar: its name, 15 and 15, the points in hand, and a dash where the cost
    // would be (the second review's P2-4: an empty right side and a 0 read like a part that was not drawn).
    [TestMethod]
    public void MaxedPopup_Reads15To15_AndADashForTheCost()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 15 };
        using var game = TestGame.Loaded("hyper-popup.png", chara);
        var window = Window();
        TestGame.Call(window, "OpenRowForShot", 2, 15);

        CollectionAssert.AreEqual(new[] { "INT", "15", "15", "344", "-" }, Texts(Popup(window, 2, chara)));
    }

    // The popup is modal, and its own box takes the clicks of its area (a node with a Rect takes them): a blank spot of it is not a
    // way through to the window, and the row plus behind it is dead while it is up. Its default spot is on the window's top edge,
    // left edge on the window's.
    [TestMethod]
    public void Popup_BlocksItsOwnBox_AndSitsOnTheWindow()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-block.png", chara);
        var window = Window();
        var scene = Shown(window);
        TestGame.Call(window, "OpenRowForShot", 9, 5);
        window.Sync();

        var popup = OpenPopup(window);
        var box = popup.Get<Rect>()!;
        Assert.AreEqual(window.Rect().Top, box.Offset.Y + box.Size.Y, "its bottom edge sits on the window's top edge");
        Assert.AreEqual(window.Rect().X, box.Offset.X, "and its left edge on the window's left edge");

        // A blank spot of the popup (under the Lv. bar, above the big button): the popup itself, so no click goes past it.
        Assert.AreSame(popup, scene.TopAt(window.Pos.X + box.Offset.X + 60, window.Pos.Y + box.Offset.Y + 171));

        // A row's plus behind the popup: the modal root takes the press, so the row's popup does not open.
        var plus = Row(window, 3).Children.Single(o => o.Get<Button>() is { Kind: ButtonKind.Click });
        var at = Row(window, 3).Get<Rect>()!.Offset;
        var press = scene.Click(window.Pos.X + at.X + 146, window.Pos.Y + at.Y + 7);
        Assert.AreNotSame(plus, press, "the plus behind the popup is not what a press there reaches");
        Assert.AreEqual("Ignore Defense", Texts(OpenPopup(window))[0], "the popup is still the row it was opened for");
    }

    // The popup's top bar drags the popup alone: it follows the mouse by the move, the window stays, and a move after the button
    // was let go does not take it again. The grab point is the scene's click, the same one a player's press makes.
    [TestMethod]
    public void Popup_DragsByItsTopBar_AndStopsWhenLetGo()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-drag.png", chara);
        var window = Window();
        var scene = Shown(window);
        TestGame.Call(window, "OpenRowForShot", 9, 3);
        window.Sync();

        var popup = OpenPopup(window);
        var at = popup.Get<Rect>()!.Offset;
        var pos = window.Pos;
        var strip = Nodes(popup).Single(o => o.Get<Rect>() is { } r && r.Size == new Point(212, 62) && o.Get<Button>() != null);
        int x = window.Pos.X + at.X + 100, y = window.Pos.Y + at.Y + 20;
        Assert.AreSame(strip, scene.TopAt(x, y), "the top bar is what a press there takes");

        scene.Click(x, y); // the press sets the grab point
        window.DragPart(true, x + 60, y + 40);
        window.Sync();
        Assert.AreEqual(new Point(at.X + 60, at.Y + 40), OpenPopup(window).Get<Rect>()!.Offset, "the popup moved by the mouse's move");
        Assert.AreEqual(pos, window.Pos, "the window did not move with it");

        window.DragPart(false, x + 60, y + 40); // let go
        window.DragPart(true, x + 300, y + 200);
        window.Sync();
        Assert.AreEqual(new Point(at.X + 60, at.Y + 40), OpenPopup(window).Get<Rect>()!.Offset, "a later move does not take it again");
    }

    // The popup stays on the screen (the first review's P1): a window against the top edge would open it out of sight, and a drag
    // cannot take it off either side either.
    [TestMethod]
    public void Popup_StaysOnTheScreen()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-onscreen.png", chara);
        var window = Window();
        var scene = Shown(window);
        window.Pos = new Point(235, 0); // the window against the top edge: the default spot (-230) is above the screen
        TestGame.Call(window, "OpenRowForShot", 9, 3);
        window.Sync();

        var at = OpenPopup(window).Get<Rect>()!.Offset;
        Assert.AreEqual(0, at.Y, "the popup is pulled down to the top edge");
        Assert.AreEqual(0, at.X, "and keeps its left edge on the window's");

        // The grab is taken at the spot the popup is drawn at: the first move follows the mouse by its own move (a grab taken at the
        // unclamped -230 would sit dead for the 230px the clamp moved it, then jump).
        scene.Click(window.Pos.X + at.X + 100, window.Pos.Y + at.Y + 20);
        window.DragPart(true, window.Pos.X + at.X + 110, window.Pos.Y + at.Y + 30);
        window.Sync();
        Assert.AreEqual(new Point(10, 10), OpenPopup(window).Get<Rect>()!.Offset, "the first move follows the mouse");

        // Dragged far right and down: its right and bottom edges stop on the screen's.
        window.DragPart(true, 2000, 2000);
        window.Sync();
        Assert.AreEqual(new Point(1366 - 212 - 235, 768 - 230), OpenPopup(window).Get<Rect>()!.Offset);
    }

    // A row's plus opens that row's popup at the row's own level.
    [TestMethod]
    public void TheRowPlus_OpensThePopup()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-plus.png", chara);
        var window = Window();
        window.Sync();

        Clicks(Row(window, 9)).Single().Press(); // the row's only button is its plus
        window.Sync();
        var root = Question(window);
        Assert.IsTrue(root.Modal);
        Assert.AreEqual("Ignore Defense", Texts(OpenPopup(window))[0], "the green bar names the row it was opened for");
        Assert.AreEqual("3", Texts(OpenPopup(window))[2], "and the target starts at the row's level");
    }

    // The window's own X closes it (the WZ frame has no close node, so it is the stat window's 11x11 art). Closing the window also
    // drops a target the popup held, so opening it again shows no popup.
    [TestMethod]
    public void TheWindowX_Closes_AndDropsTheTarget()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250 };
        chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 };
        using var game = TestGame.Loaded("hyper-x.png", chara);
        var window = Window();
        window.Sync();
        TestGame.Call(window, "OpenRowForShot", 9, 5);
        window.Sync(); // the popup is in the tree now: its own X is an 11x11 too

        // The X of the window is the root's own 11x11 child; the popup's X sits deeper, inside the modal root.
        var x = window.Host.Children[0].Children.Single(o => o.Get<Rect>() is { } r && r.Size == new Point(11, 11));
        x.Get<Button>()!.Press();
        Assert.IsFalse(window.Show, "the X closes the window");
        Assert.AreEqual(3, HyperStat.LevelOf(chara, HyperStat.Terms[9]), "the target it held was dropped");

        window.Show = true; // the Character Info window's button opens it again
        window.Dirty = true;
        window.Sync();
        Assert.IsFalse(Nodes(window.Host).Any(o => o.Modal), "reopened: no popup");
    }

    // The question's root: the one node of the built tree that is Modal.
    private static GameObject Question(HyperStatWindow window) => Nodes(window.Host).Single(o => o.Modal);

    // The window in a scene of its own, live at the layout spot: the game's HUD holds its host too, but a host is only hit while it
    // is shown, and these checks read the scene the window's own clicks go through (its drag takes the grab from the scene's click).
    private static Scene Shown(HyperStatWindow window)
    {
        var scene = new Scene();
        window.Scene = scene;
        window.Pos = window.LayoutPos();
        window.Show = true;
        window.Host.Enabled = true;
        scene.Add(window.Host);
        return scene;
    }

    // The popup of the built tree: the question's last child (the blockers come first).
    private static GameObject OpenPopup(HyperStatWindow window) => Question(window).Children[^1];

    // Its click buttons in draw order: the X (the target is dropped), then the minus, the plus, MAX and the big Level Up. A button
    // that is dead for the target it was built with draws the greyed art and is not in the list, so the indexes follow the state.
    private static List<Button> PopupClicks(HyperStatWindow window) => Clicks(OpenPopup(window));

    // The popup the window builds for one row, without the modal root (its buttons and its lines).
    private static GameObject Popup(HyperStatWindow window, int row, CharaSlot chara) =>
        (GameObject)TestGame.Call(window, "Popup", row, chara)!;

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

    // The lines of a tree, in draw order: the popup's name, level, target level, points in hand and cost.
    private static List<string> Texts(GameObject o)
    {
        var found = new List<string>();
        if (o.Get<Text>() is { } text) found.Add(text.Value());
        foreach (var child in o.Children) found.AddRange(Texts(child));
        return found;
    }
}
