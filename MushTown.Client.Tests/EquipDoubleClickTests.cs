using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261206230355 item 8: a double click on a worn box of the equipment window takes the piece off to the bag, like dropping it on the bag does. The first click
// picks the piece up (the existing pick-up), the second one on the same box inside the double-click window takes it off. A full bag keeps it worn.
[TestClass]
public class EquipDoubleClickTests
{
    private const int Glove = 1082609;
    private const int Boots = 1072968;

    private sealed record Rig(MushTownGame Game, EquipWindow Equip, CharaSlot Chara, EquipPiece Worn, GameObject Box, int X, int Y);

    private static Rig Setup()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1000 };
        var worn = chara.NewPiece(Glove);
        worn.Enhance = new EquipEnhance { Stars = 16 };
        chara.Gear = new List<EquipPiece> { worn };
        var game = TestGame.Loaded("equip-double-click.png", chara);
        var equip = UiWindow.List.OfType<EquipWindow>().Last();
        UiWindow.List.RemoveAll(w => w is EquipWindow && w != equip); // the list is static and the game's WindowFor takes the first: only this game's window may be left
        equip.Show = true;
        equip.Sync();
        var scene = TestGame.Get<Scene>(game, "_uiScene"); // the game puts the windows in this scene when it builds its HUD; a test game does not
        equip.Scene = scene;
        scene.Add(equip.Host);
        scene.Layout(); // lays the boxes out on the screen
        var box = FindBox(equip.Host)!;
        var r = box.Get<Rect>()!.Screen;
        return new Rig(game, equip, chara, worn, box, r.X + r.Width / 2, r.Y + r.Height / 2);
    }

    private static GameObject? FindBox(GameObject o)
    {
        if (o.Get<ItemTip>() != null && o.Get<Button>() != null) return o;
        foreach (var c in o.Children) if (FindBox(c) is { } found) return found;
        return null;
    }

    // What HudBar does with the second click: the window gets the point.
    private static bool SecondClick(Rig rig) => rig.Equip.TakeOffByDoubleClick(rig.X, rig.Y);

    [TestMethod]
    public void DoubleClick_TakesTheWornPieceOffToTheBag()
    {
        var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press(); // the first click: the piece is in the hand
            Assert.IsTrue(rig.Game.WornHeld);
            TestGame.Set(rig.Game, "_timeMs", 1200.0);
            Assert.IsTrue(SecondClick(rig));
            Assert.AreEqual(0, rig.Chara.Gear!.Count, "no longer worn");
            Assert.IsNotNull(Inventory.FindBagPiece(rig.Chara, rig.Worn.Uid), "in the bag, enhancement kept");
            Assert.AreEqual(16, Inventory.FindBagPiece(rig.Chara, rig.Worn.Uid)!.Enhance!.Stars);
            Assert.IsFalse(rig.Game.WornHeld, "the hand is empty");
            rig.Equip.Sync();
            Assert.IsNull(FindBox(rig.Equip.Host), "the window was rebuilt: no box for it (GearChanged)");
        }
    }

    // The game's own click path (UpdateHudClick) reaches the take-off: nothing but the window method decides it.
    [TestMethod]
    public void DoubleClick_ThroughTheGamesClickPath_TakesTheWornPieceOff()
    {
        var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1200.0);
            typeof(MushTownGame).GetMethod("UpdateHudClick", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(rig.Game, new object[] { rig.X, rig.Y });
            Assert.AreEqual(0, rig.Chara.Gear!.Count, "taken off");
            Assert.IsNotNull(Inventory.FindBagPiece(rig.Chara, rig.Worn.Uid));
        }
    }

    [TestMethod]
    public void DoubleClick_WithAFullBag_KeepsThePieceWorn()
    {
        var rig = Setup();
        using (rig.Game)
        {
            int filled = 0;
            while (Inventory.AddPiece(rig.Chara, rig.Chara.NewPiece(Boots))) filled++;
            Assert.IsTrue(filled > 0);
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1200.0);
            Assert.IsTrue(SecondClick(rig), "the click is used up");
            Assert.AreEqual(1, rig.Chara.Gear!.Count, "still worn");
            Assert.IsFalse(rig.Game.WornHeld, "the piece is back in its box");
        }
    }

    [TestMethod]
    public void SecondClickTooLate_DoesNotTakeItOff()
    {
        var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1400.0); // the window is 350 ms
            Assert.IsFalse(SecondClick(rig));
            Assert.AreEqual(1, rig.Chara.Gear!.Count);
        }
    }

    [TestMethod]
    public void SecondClickElsewhere_DoesNotTakeItOff()
    {
        var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1100.0);
            Assert.IsFalse(rig.Equip.TakeOffByDoubleClick(rig.X + 150, rig.Y));
            Assert.AreEqual(1, rig.Chara.Gear!.Count);
        }
    }
}
