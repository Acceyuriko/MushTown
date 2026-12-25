using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The buttons of the equipment window and of the Arcane Equipment window (T-20261211110132): the Decorations / Equipment buttons sit at one y, a window that is built again
// does not flash its button (the hover is read again after the build), the official buttons with no job are drawn on their pages and do nothing, and the SYMBOL button is a
// plain switch while the Arcane window has its own X.
[TestClass]
public class EquipButtonTests
{
    private sealed record Rig(MushTownGame Game, EquipWindow Equip, ArcWindow Arc, Scene Scene) : IDisposable
    {
        public void Dispose() => Game.Dispose();
    }

    private static Rig Setup()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1000 };
        var game = TestGame.Loaded("equip-buttons.png", chara);
        try
        {
            var equip = UiWindow.List.OfType<EquipWindow>().Last();
            var arc = UiWindow.List.OfType<ArcWindow>().Last();
            var scene = TestGame.Get<Scene>(game, "_uiScene");
            foreach (var w in UiWindow.List) { w.Show = false; w.Scene = scene; scene.Add(w.Host); } // the one UI tree with the windows; the minimap and the chat are open from the start and need a map
            equip.Show = true;
            equip.Sync();
            scene.Layout();
            return new Rig(game, equip, arc, scene);
        }
        catch { game.Dispose(); throw; }
    }

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var c in o.Children) found.AddRange(Nodes(c));
        return found;
    }

    // The button of a window whose box starts at (x, y) in the window.
    private static GameObject ButtonAt(UiWindow window, int x, int y) =>
        Nodes(window.Host).Single(o => o.Get<Button>() != null && o.Get<Rect>() is { } r && r.Offset == new Point(x, y));

    private static Point Center(UiWindow window, GameObject button)
    {
        var size = button.Get<Rect>()!.Size;
        var at = button.Get<Rect>()!.Offset;
        return new Point(window.Pos.X + at.X + size.X / 2, window.Pos.Y + at.Y + size.Y / 2);
    }

    private static void Rebuild(Rig rig)
    {
        rig.Equip.Sync();
        rig.Scene.Layout();
    }

    // The Decorations button (Equipment page) and the Equipment button (Outfits page) have one box: the button does not jump when the page changes (the WZ has them 2 px apart; the
    // user asked for 72 on both).
    [TestMethod]
    public void DecorationsAndEquipmentButtons_SitAtTheSameBox_OnBothPages()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            var onEquipment = ButtonAt(rig.Equip, 251, 72).Get<Rect>()!;
            Assert.AreEqual(new Point(89, 22), onEquipment.Size);
            ButtonAt(rig.Equip, 251, 72).Get<Button>()!.Press(); // Decorations
            Assert.IsTrue(rig.Equip.CashPage);
            Rebuild(rig);
            var onOutfits = ButtonAt(rig.Equip, 251, 72).Get<Rect>()!;
            Assert.AreEqual(onEquipment.Offset, onOutfits.Offset, "the same spot on the Outfits page");
            Assert.AreEqual(onEquipment.Size, onOutfits.Size);
        }
    }

    // A click that builds the window again (the VALUABLE button opens and closes the totem window): the buttons are new objects, and without a fresh hover the one under the mouse draws
    // its normal art for one frame. SyncWindowsAt (the draw's sync of the windows) reads the hover again, so the new button is the hovered one in the same frame. SyncWindowsAt never calls SfxOnHover (the hover sound is played by UpdateHudHover, once per Update, from the buttons' own ids), so a rebuild adds no sound: there is nothing to assert about it here.
    [TestMethod]
    public void RebuiltWindow_TheNewButtonIsHoveredInTheSameFrame()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            var old = ButtonAt(rig.Equip, 98, 414);
            var at = Center(rig.Equip, old);
            Assert.AreSame(old, rig.Scene.TopAt(at.X, at.Y), "the mouse is on the button");
            rig.Scene.Hover(at.X, at.Y);
            Assert.AreSame(old, rig.Scene.Hovered);

            rig.Equip.ToggleTotem(); // the click: the window is dirty
            at = Center(rig.Equip, old);
            TestGame.Call(rig.Game, "SyncWindowsAt", new Point(at.X, at.Y));

            var rebuilt = ButtonAt(rig.Equip, 98, 414);
            Assert.AreNotSame(old, rebuilt, "the window was built again");
            Assert.AreSame(rebuilt, rig.Scene.Hovered, "the new button holds the hover before the draw");

            // Nothing was rebuilt this time: the hover is left as it is.
            rig.Scene.ClearHover();
            TestGame.Call(rig.Game, "SyncWindowsAt", new Point(at.X, at.Y));
            Assert.IsNull(rig.Scene.Hovered, "no build, no new hover");
        }
    }

    // The buttons the official pages have and the window gives no job: each page draws its own, at the WZ spot and size, and a click changes nothing.
    [TestMethod]
    public void NoJobButtons_AreOnTheirPages_AtTheWzBoxes_AndDoNothing()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            var pages = new (Action Show, (string Name, int X, int Y, int W, int H)[] Buttons)[]
            {
                (() => { }, new[] { ("titleSkin", 11, 414, 84, 23), ("preset1", 184, 379, 18, 18), ("preset2", 214, 379, 18, 18), ("preset3", 244, 379, 18, 18), ("presetApply", 282, 376, 58, 25) }),
                (rig.Equip.ShowPet, new[] { ("petPouch", 27, 389, 190, 29), ("petCure", 320, 276, 24, 16) }),
                (rig.Equip.ShowOutfits, new[] { ("coordiPreset", 255, 414, 101, 23), ("beautySalon", 11, 414, 101, 23), ("effectSetting", 248, 376, 92, 25) }),
                (rig.Equip.ShowAndroid, new[] { ("androidShop", 255, 414, 101, 23) }),
            };
            foreach (var (show, buttons) in pages)
            {
                show();
                Rebuild(rig);
                foreach (var (name, x, y, w, h) in buttons)
                {
                    var button = ButtonAt(rig.Equip, x, y);
                    Assert.AreEqual(new Point(w, h), button.Get<Rect>()!.Size, name);
                    var image = typeof(Image).GetField("_stem", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(button.Get<Image>()!);
                    Assert.AreEqual("ui/equip_btn_" + name, image, "its three-state art");
                    bool equipPage = rig.Equip.EquipmentPage, cashPage = rig.Equip.CashPage;
                    button.Get<Button>()!.Press();
                    Assert.AreEqual(equipPage, rig.Equip.EquipmentPage, $"{name}: the click does not change the page");
                    Assert.AreEqual(cashPage, rig.Equip.CashPage, name);
                    Assert.IsTrue(rig.Equip.Show, name);
                }
            }
        }
    }

    private static bool On(GameObject button) =>
        ((Func<bool>?)typeof(Image).GetField("_on", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(button.Get<Image>()!))?.Invoke() == true;

    // The SYMBOL button is a switch: the first click opens the Arcane window, the second closes it (the window may sit behind the equipment window, which the click has just
    // raised: the hotkey's rule would only raise it). While the window is open the button wears its pressed art (its "on" is true).
    [TestMethod]
    public void SymbolButton_OpensThenCloses_AndIsPressedWhileOpen()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            Assert.IsFalse(rig.Arc.Show);
            Assert.IsFalse(On(ButtonAt(rig.Equip, 255, 414)));
            ButtonAt(rig.Equip, 255, 414).Get<Button>()!.Press();
            Assert.IsTrue(rig.Arc.Show, "the first click opens it");
            Assert.IsTrue(On(ButtonAt(rig.Equip, 255, 414)), "pressed art while it is open");

            TestGame.Call(rig.Game, "Raise", rig.Equip); // the equipment window is in front, the Arcane window behind it
            ButtonAt(rig.Equip, 255, 414).Get<Button>()!.Press();
            Assert.IsFalse(rig.Arc.Show, "the second click closes it, though it is not in front");
            Assert.IsFalse(On(ButtonAt(rig.Equip, 255, 414)));

            ButtonAt(rig.Equip, 255, 414).Get<Button>()!.Press();
            Assert.IsTrue(rig.Arc.Show, "and it opens again");
        }
    }

    // The Arcane window has an X at the top right (the equipment window's dark-frame X, 11x11): a click closes it, and it is added after the title strip so it is not a drag.
    [TestMethod]
    public void ArcWindow_XClosesIt()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            ButtonAt(rig.Equip, 255, 414).Get<Button>()!.Press();
            rig.Arc.Sync();
            rig.Scene.Layout();
            var x = ButtonAt(rig.Arc, 166, 5);
            Assert.AreEqual(new Point(11, 11), x.Get<Rect>()!.Size);
            var at = Center(rig.Arc, x);
            Assert.AreSame(x, rig.Scene.TopAt(at.X, at.Y), "the X is above the title strip");
            x.Get<Button>()!.Press();
            Assert.IsFalse(rig.Arc.Show);
        }
    }
}
