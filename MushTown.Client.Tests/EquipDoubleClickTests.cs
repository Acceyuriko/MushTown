using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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

    private sealed record Rig(MushTownGame Game, EquipWindow Equip, CharaSlot Chara, EquipPiece Worn, GameObject Box, int X, int Y) : IDisposable
    {
        public void Dispose() => Game.Dispose();
    }

    private static Rig Setup()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1000 };
        var worn = chara.NewPlainPiece(Glove);
        worn.Enhance = new EquipEnhance { Stars = 16 };
        chara.Gear = new List<EquipPiece> { worn };
        var game = TestGame.Loaded("equip-double-click.png", chara);
        try
        {
            var equip = UiWindow.List.OfType<EquipWindow>().Last();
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
        catch { game.Dispose(); throw; }
    }

    private static GameObject? FindBox(GameObject o)
    {
        if (o.Get<ItemTip>() != null && o.Get<Button>() != null) return o;
        foreach (var c in o.Children) if (FindBox(c) is { } found) return found;
        return null;
    }

    // A damage skin coupon taken into the hand (the Damage Skins page's own pick-up).
    private static void PickSkin(MushTownGame game, int couponId) => game.PickUpSkin(couponId);

    // What HudBar does with the second click: the window gets the point.
    private static bool SecondClick(Rig rig) => rig.Equip.TakeOffByDoubleClick(rig.X, rig.Y);

    [TestMethod]
    public void Outfits_DoubleClickSkinAndDropItBackOnItsBox()
    {
        int id = ItemData.SkinItem(4);
        var chara = new CharaSlot { Name = "hero", Skin = 4, CashWorn = new() { id } };
        using var game = TestGame.Loaded("skin-box.png", chara);
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var equip = UiWindow.List.OfType<EquipWindow>().Single();
        equip.Show = true;
        equip.ShowOutfits();
        equip.Sync();
        equip.Scene = TestGame.Get<Scene>(game, "_uiScene");
        equip.Scene.Add(equip.Host);
        equip.Scene.Layout();
        var box = FindBox(equip.Host)!;
        Assert.IsNotNull(box.Get<LookBust>());
        var center = box.Get<Rect>()!.Screen.Center;
        Assert.AreEqual("skin", equip.SlotAt(center.X, center.Y));
        box.Get<Button>()!.Press();
        Assert.IsTrue(equip.TakeOffByDoubleClick(center.X, center.Y));
        Assert.AreEqual(0, chara.Skin);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
        equip.Sync();
        equip.Scene.Layout();
        TestGame.Call(game, "ClickSlot", "dec", chara.DecOrder!.IndexOf(id));
        Assert.IsTrue((bool)TestGame.Call(game, "DropBagOnCashSlot", center.X, center.Y)!);
        Assert.AreEqual(4, chara.Skin);
        Assert.AreEqual(0, Inventory.Count(chara, "dec", id));
        CollectionAssert.AreEqual(new[] { id }, chara.CashWorn);
    }

    [TestMethod]
    public void DoubleClick_TakesTheWornPieceOffToTheBag()
    {
        using var rig = Setup();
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
        using var rig = Setup();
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
        using var rig = Setup();
        using (rig.Game)
        {
            int filled = 0;
            while (Inventory.AddPiece(rig.Chara, rig.Chara.NewPlainPiece(Boots))) filled++;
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
        using var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1600.0); // the window is 500 ms
            Assert.IsFalse(SecondClick(rig));
            Assert.AreEqual(1, rig.Chara.Gear!.Count);
        }
    }

    [TestMethod]
    public void SecondClickElsewhere_DoesNotTakeItOff()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1100.0);
            Assert.IsFalse(rig.Equip.TakeOffByDoubleClick(rig.X + 150, rig.Y));
            Assert.AreEqual(1, rig.Chara.Gear!.Count);
        }
    }

    // T-20261213205909: the worn piece is carried by the shared hand (HandOrigin.Worn). It is a piece in hand like the others for the
    // hand's own rules, and it keeps what it kept before: a click anywhere else puts it back and the click is eaten.
    [TestMethod]
    public void WornPieceInTheSharedHand_CarriesTheKindAndTheUid_AndAnyOtherClickPutsItBack()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            var hand = TestGame.Get<CarryHand>(rig.Game, "_hand");
            rig.Box.Get<Button>()!.Press();
            Assert.IsTrue(rig.Game.WornHeld);
            Assert.AreEqual(HandOrigin.Worn, hand.Origin);
            Assert.AreEqual("worn", hand.Kind);
            Assert.AreEqual(rig.Worn.Uid, rig.Game.WornHeldUid);
            Assert.AreEqual(Glove, (int)TestGame.Call(rig.Game, "HeldItemId")!, "the cursor carries the piece");

            typeof(MushTownGame).GetMethod("UpdateHudClick", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(rig.Game, new object[] { 5, 5 });
            Assert.IsFalse(rig.Game.WornHeld, "a click on nothing puts it back");
            Assert.IsTrue(hand.Empty);
            Assert.AreEqual(1, rig.Chara.Gear!.Count, "and it is still worn");
            Assert.AreEqual(0, (int)TestGame.Call(rig.Game, "HeldItemId")!);
        }
    }

    // T-20261213205909 (the old rules, asserted on the code before and after the merge): what a click does with a worn item in hand.
    private static void Click(Rig rig, int x, int y) =>
        typeof(MushTownGame).GetMethod("UpdateHudClick", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(rig.Game, new object[] { x, y });

    [TestMethod]
    public void WornInHand_AClickOnAnEquipBoxOutsideTheDoubleClickWindow_PutsItBackAndNothingElseHappens()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            rig.Box.Get<Button>()!.Press();
            Assert.IsTrue(rig.Game.WornHeld);
            TestGame.Set(rig.Game, "_timeMs", 2000.0); // far past the double-click window: not a take-off
            rig.Equip.Dirty = false;
            Click(rig, rig.X, rig.Y);
            Assert.IsFalse(rig.Game.WornHeld, "the click put it back");
            Assert.AreEqual(1, rig.Chara.Gear!.Count, "it is still worn");
            Assert.AreEqual(0, Inventory.Used(rig.Chara, "equip"), "nothing went to the bag");
            Assert.IsTrue(rig.Equip.Dirty, "the equipment window repaints");
        }
    }

    [TestMethod]
    public void WornInHand_AClickOnAPetPageBox_PutsItBackAndNoPetIsWorn()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            rig.Equip.ShowPet();
            TestGame.Get<Scene>(rig.Game, "_uiScene").Layout();
            rig.Game.PickUpWorn(Glove, false, rig.Worn.Uid);
            Assert.IsTrue(rig.Game.WornHeld);
            rig.Equip.Dirty = false;
            Click(rig, rig.Equip.Pos.X + 31 + 20, rig.Equip.Pos.Y + 114 + 20); // the first pet box (empty)
            Assert.IsFalse(rig.Game.WornHeld);
            Assert.AreEqual(1, rig.Chara.Gear!.Count, "it is still worn");
            Assert.IsTrue(rig.Chara.PetSlots == null || rig.Chara.PetSlots.All(p => p == null), "nothing was worn on the Pet page");
            Assert.IsTrue(rig.Equip.Dirty);
        }
    }

    [TestMethod]
    public void SkinAndWornCashItemInHand_AClickOnNothingPutsThemBack()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            rig.Chara.CashWorn = new List<int> { 1042000 };
            rig.Game.PickUpWorn(1042000, true); // a worn cash item
            Assert.IsTrue(rig.Game.WornHeld);
            Assert.AreEqual(0, rig.Game.WornHeldUid);
            rig.Equip.Dirty = false;
            Click(rig, 5, 5);
            Assert.IsFalse(rig.Game.WornHeld);
            CollectionAssert.AreEqual(new[] { 1042000 }, rig.Chara.CashWorn, "still worn");
            Assert.IsTrue(rig.Equip.Dirty);

            PickSkin(rig.Game, 2431965); // a damage skin coupon
            Assert.IsTrue(rig.Game.WornHeld);
            Assert.AreEqual(0, rig.Game.WornHeldUid, "a skin is no worn piece");
            rig.Equip.Dirty = false;
            Click(rig, 5, 5);
            Assert.IsFalse(rig.Game.WornHeld, "the skin is back where it was");
            Assert.IsTrue(rig.Equip.Dirty);
        }
    }

    [TestMethod]
    public void EnteringTheCashShop_PutsAWornItemBackAndTheEquipmentWindowRepaints()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            foreach (bool skin in new[] { false, true })
            {
                if (skin) PickSkin(rig.Game, 2431965); else rig.Game.PickUpWorn(Glove, false, rig.Worn.Uid);
                Assert.IsTrue(rig.Game.WornHeld);
                rig.Equip.Dirty = false;
                TestGame.Call(rig.Game, "EnterCashShop");
                Assert.IsFalse(rig.Game.WornHeld, "the hand is empty");
                Assert.IsTrue(rig.Equip.Dirty, "the equipment window repaints");
                Assert.AreEqual(1, rig.Chara.Gear!.Count);
            }
        }
    }

    // T-20261213205909 round 2: the potion key is not a click, so nothing swallows it. A worn piece or a damage skin in hand never blocked it (they were not in the bag hand);
    // a bag item in hand still does ("the bag hand owns the next click").
    private static int DrinkWith(Action<MushTownGame, CharaSlot, Rig> fillHand)
    {
        using var rig = Setup();
        using (rig.Game)
        {
            TestGame.Get<MapSession>(rig.Game, "_mapSession").StandUp(0, new MapData()); // a drink reads the map's potion cooldown (none here)
            rig.Chara.Use = new Dictionary<int, int> { [ItemData.RedPotion] = 3 };
            rig.Chara.Hp = 1;
            Inventory.Ensure(rig.Chara);
            TestGame.Call(rig.Game, "PushBuild"); // the max HP the potion heals against
            fillHand(rig.Game, rig.Chara, rig);
            rig.Game.Input.Install(new() { ["D1"] = $"Item:{ItemData.RedPotion}" });
            rig.Game.Input.Poll(default, Point.Zero, false, false, 0);
            rig.Game.Input.Poll(new KeyboardState(Keys.D1), Point.Zero, false, false, 600);
            TestGame.Call(rig.Game, "ItemHeld", true);
            return rig.Chara.Use![ItemData.RedPotion];
        }
    }

    [TestMethod]
    public void PotionKey_StillDrinksWhileAWornPieceOrASkinIsInHand()
    {
        Assert.AreEqual(2, DrinkWith((game, _, rig) => game.PickUpWorn(Glove, false, rig.Worn.Uid)), "a worn piece in hand");
        Assert.AreEqual(2, DrinkWith((game, _, _) => game.PickUpWorn(Glove, true)), "a worn cash item in hand");
        Assert.AreEqual(2, DrinkWith((game, _, _) => PickSkin(game, 2431965)), "a damage skin in hand");
        Assert.AreEqual(2, DrinkWith((_, _, _) => { }), "empty hands");
    }

    [TestMethod]
    public void PotionKey_DoesNotDrinkWhileABagItemIsInHand()
    {
        int left = DrinkWith((game, chara, _) =>
        {
            var hand = TestGame.Get<CarryHand>(game, "_hand");
            hand.Click(chara, "use", ItemData.RedPotion, game.Items, 1000, 1000, 0, 0);
            Assert.AreEqual(HandOrigin.Bag, hand.Origin);
        });
        Assert.AreEqual(3, left);
    }

    [TestMethod]
    public void WornInHand_EscAndRightClickPutItBack_AndTheEquipmentWindowRepaints()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            foreach (bool esc in new[] { true, false })
            {
                rig.Game.PickUpWorn(Glove, false, rig.Worn.Uid);
                Assert.IsTrue(rig.Game.WornHeld);
                rig.Equip.Dirty = false;
                if (esc) TestGame.Call(rig.Game, "CloseEscLayer");
                else RightClickFrame(rig.Game);
                Assert.IsFalse(rig.Game.WornHeld, "the hand is empty");
                Assert.IsTrue(rig.Equip.Dirty, "the equipment window repaints");
                Assert.AreEqual(1, rig.Chara.Gear!.Count);
            }
        }
    }
    // One HUD input step with the right button going down at the right edge: the put-back HudBar does for a right click.
    private static void RightClickFrame(MushTownGame game)
    {
        var frame = new FrameInput
        {
            Ms = new MouseState(600, 500, 0, ButtonState.Released, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Released),
            Mx = 600,
            My = 500,
        };
        object[] args = { 16f, frame };
        // The put-back is the first thing the step does; the HUD sync after it needs window textures a test game does not load.
        try { TestGame.Call(game, "UpdateHudInput", args); }
        catch (TargetInvocationException e) when (e.InnerException is NullReferenceException) { }
    }
}
