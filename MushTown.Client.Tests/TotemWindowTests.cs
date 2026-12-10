using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The totem window of the equipment window (T-20261208121122): a box of its own on the left of the frame with three cells, drawn on the Equipment page. A worn totem sits in the box its piece
// names; a click picks it up, a drop on another totem box swaps the two, a bag totem dropped on a box goes into that box, and the tooltip is the piece's.
[TestClass]
public class TotemWindowTests
{
    private static readonly int[] Totems = { ItemData.StarterTotem1, ItemData.StarterTotem2, ItemData.StarterTotem3 };

    private sealed record Rig(MushTownGame Game, EquipWindow Equip, CharaSlot Chara);

    // A character wearing the three totems in boxes 1, 2, 3 and the window open on the Equipment page, laid out on the screen.
    private static Rig Setup(int worn = 3)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1000 };
        chara.Gear = Totems.Take(worn).Select((id, i) => { var p = chara.NewPiece(id); p.TotemBox = i + 1; return p; }).ToList();
        foreach (int id in Totems.Skip(worn)) Assert.IsTrue(Inventory.Add(chara, "equip", id, 1));
        var game = TestGame.Loaded("totem-window.png", chara);
        var equip = UiWindow.List.OfType<EquipWindow>().Last();
        equip.Show = true;
        equip.Sync();
        var scene = TestGame.Get<Scene>(game, "_uiScene");
        equip.Scene = scene;
        scene.Add(equip.Host);
        scene.Layout();
        return new Rig(game, equip, chara);
    }

    // The screen centre of totem box 1 to 3: the layout's numbers (the window box at -210,-8, the cells at 33,46 and 45 apart, 42 wide).
    private static (int X, int Y) Center(EquipWindow equip, int number) =>
        (equip.Pos.X - 210 + 33 + (number - 1) * 45 + 21, equip.Pos.Y - 8 + 46 + 21);

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var c in o.Children) found.AddRange(Nodes(c));
        return found;
    }

    private static GameObject WornBox(Rig rig, int itemId) =>
        Nodes(rig.Equip.Host).Single(o => o.Get<Button>() != null && o.Get<ItemTip>() is { } tip && tip.Piece?.Invoke()?.ItemId == itemId);

    // The window draws the totem box (198x127, left of the frame, top aligned) and the three worn totems on its three cells.
    [TestMethod]
    public void Equipment_DrawsTheTotemWindow_WithTheThreeWornTotemsOnItsCells()
    {
        var rig = Setup();
        using (rig.Game)
        {
            var canvas = Nodes(rig.Equip.Host).Single(o => o.Get<Rect>() is { } r && r.Size.X == 198 && r.Size.Y == 127);
            Assert.AreEqual(new Microsoft.Xna.Framework.Point(-210, -8), canvas.Get<Rect>()!.Offset, "left of the window, top aligned: the WZ totemLT");
            for (int i = 1; i <= 3; i++)
            {
                var (x, y) = Center(rig.Equip, i);
                Assert.AreEqual($"totem{i}", rig.Equip.SlotAt(x, y), "the cell under this point");
                var box = WornBox(rig, Totems[i - 1]);
                Assert.IsTrue(box.Get<Rect>()!.Screen.Contains(x, y), $"totem {i} is drawn on cell {i}");
            }
            Assert.IsNull(rig.Equip.SlotAt(Center(rig.Equip, 1).X, Center(rig.Equip, 1).Y - 60), "above the cells is no box");
        }
    }

    // The Outfits page has no totem window: no box there answers a totem point.
    [TestMethod]
    public void Outfits_HasNoTotemWindow()
    {
        var rig = Setup();
        using (rig.Game)
        {
            rig.Equip.ShowOutfits();
            rig.Equip.Sync();
            Assert.IsNull(Nodes(rig.Equip.Host).FirstOrDefault(o => o.Get<Rect>() is { } r && r.Size.X == 198 && r.Size.Y == 127));
            Assert.IsNull(rig.Equip.SlotAt(Center(rig.Equip, 2).X, Center(rig.Equip, 2).Y));
        }
    }

    // The tooltip of a worn totem is its piece (name, level and base stats come from the item def: the same ItemTip as the other boxes).
    [TestMethod]
    public void WornTotem_TooltipIsItsPiece()
    {
        var rig = Setup();
        using (rig.Game)
            for (int i = 0; i < 3; i++)
            {
                var tip = WornBox(rig, Totems[i]).Get<ItemTip>()!;
                Assert.AreEqual(Totems[i], tip.Piece!()!.ItemId);
                Assert.AreEqual(Totems[i], tip.Id());
                var def = rig.Game.Items[Totems[i]];
                Assert.AreEqual(100, def.ReqLevel);
                Assert.AreEqual("Totem", def.Category);
                Assert.AreEqual(30, def.Str);
                Assert.AreEqual(15, def.Atk);
                Assert.AreEqual(15, def.Mad);
                Assert.AreNotEqual("", def.Name);
            }
    }

    // A click picks the totem up; a drop on another totem box swaps the two and saves; a drop on its own box or outside a box is not a move (the click puts it back).
    [TestMethod]
    public void DropOnAnotherBox_SwapsTheTwoTotems()
    {
        var rig = Setup();
        using (rig.Game)
        {
            WornBox(rig, Totems[0]).Get<Button>()!.Press();
            Assert.IsTrue(rig.Game.WornHeld);
            var own = Center(rig.Equip, 1);
            Assert.IsFalse(rig.Equip.DropTotem(own.X, own.Y), "its own box is no move");
            var outside = (X: own.X, Y: own.Y - 60);
            Assert.IsFalse(rig.Equip.DropTotem(outside.X, outside.Y), "no box there");

            var third = Center(rig.Equip, 3);
            Assert.IsTrue(rig.Equip.DropTotem(third.X, third.Y));

            Assert.IsFalse(rig.Game.WornHeld, "the hand is empty");
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, rig.Chara.Gear!.Select(p => p.TotemBox).ToArray(), "Arthur went to box 3 and Red Beryl took box 1");
            rig.Equip.Sync();
            scene(rig).Layout();
            Assert.IsTrue(WornBox(rig, Totems[0]).Get<Rect>()!.Screen.Contains(third.X, third.Y), "the window shows it in box 3");
        }
    }

    private static Scene scene(Rig rig) => TestGame.Get<Scene>(rig.Game, "_uiScene");

    // A bag totem in the hand dropped on box 2 goes into box 2 and the totem that was there goes to the bag.
    [TestMethod]
    public void BagTotemDroppedOnABox_ReplacesTheTotemInThatBox()
    {
        var rig = Setup(worn: 2); // Red Beryl is in the bag, boxes 1 and 2 are full, 3 is free
        using (rig.Game)
        {
            var piece = rig.Chara.GearBag!.First(p => p?.ItemId == Totems[2])!;
            var hand = TestGame.Get<CarryHand>(rig.Game, "_hand");
            hand.Kind = "equip";
            hand.Id = piece.ItemId;
            hand.Uid = piece.Uid;
            var drop = Center(rig.Equip, 2);

            bool done = (bool)typeof(MushTownGame).GetMethod("DropBagOnEquip", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(rig.Game, new object[] { drop.X, drop.Y })!;

            Assert.IsTrue(done);
            Assert.AreEqual(2, rig.Chara.Gear!.Single(p => p.ItemId == Totems[2]).TotemBox, "into the box it was dropped on");
            Assert.IsTrue(rig.Chara.GearBag!.Any(p => p?.ItemId == Totems[1]), "Flash went back to the bag");
            Assert.AreEqual(1, rig.Chara.Gear!.Single(p => p.ItemId == Totems[0]).TotemBox, "box 1 is untouched");
            Assert.AreEqual(2, rig.Chara.Gear!.Count);
        }
    }

    // Dragged to the far left, the frame stops where the totem window (210 wide to the left of it) still shows in full; the Pet page has no totem window and keeps the old limit.
    [TestMethod]
    public void DraggedToTheLeft_TheTotemWindowStaysOnTheScreen()
    {
        var rig = Setup();
        using (rig.Game)
        {
            var pos = rig.Equip.ClampPos(new Microsoft.Xna.Framework.Point(-1000, 100));
            rig.Equip.Pos = pos;
            rig.Equip.Sync();
            scene(rig).Layout();
            var canvas = Nodes(rig.Equip.Host).Single(o => o.Get<Rect>() is { } r && r.Size.X == 198 && r.Size.Y == 127);
            Assert.IsTrue(canvas.Get<Rect>()!.Screen.Left >= 0, "the totem window is inside the screen");
            var cell = Center(rig.Equip, 1);
            Assert.AreEqual("totem1", rig.Equip.SlotAt(cell.X, cell.Y), "its first cell can be hit");

            var setPage = typeof(EquipWindow).GetMethod("SetPage", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var pet = Enum.ToObject(typeof(EquipWindow).GetNestedType("EquipPage", BindingFlags.NonPublic)!, 1);
            setPage.Invoke(rig.Equip, new[] { pet });
            Assert.AreEqual(-rig.Equip.Rect().Width + 80, rig.Equip.ClampPos(new Microsoft.Xna.Framework.Point(-1000, 100)).X, "no totem window on the Pet page: the plain limit");
        }
    }

    // A double click on a worn totem takes it off: it goes to the bag with its box cleared and the cell is empty.
    [TestMethod]
    public void DoubleClickOnAWornTotem_TakesItOffToTheBag_AndFreesTheBox()
    {
        var rig = Setup();
        using (rig.Game)
        {
            var piece = rig.Chara.Gear!.Single(p => p.ItemId == Totems[1]);
            var (x, y) = Center(rig.Equip, 2);
            TestGame.Set(rig.Game, "_timeMs", 1000.0);
            WornBox(rig, Totems[1]).Get<Button>()!.Press();
            TestGame.Set(rig.Game, "_timeMs", 1200.0);
            Assert.IsTrue(rig.Equip.TakeOffByDoubleClick(x, y));

            Assert.AreEqual(2, rig.Chara.Gear!.Count);
            Assert.IsFalse(rig.Chara.Gear.Any(p => p.ItemId == Totems[1]), "no longer worn");
            Assert.AreEqual(0, Inventory.FindBagPiece(rig.Chara, piece.Uid)!.TotemBox, "in the bag with its box cleared");
            rig.Equip.Sync();
            scene(rig).Layout();
            Assert.IsFalse(Nodes(rig.Equip.Host).Any(o => o.Get<ItemTip>()?.Piece?.Invoke()?.ItemId == Totems[1]), "box 2 draws no totem");
        }
    }

    // The enhance window refuses a totem outright (it takes the glove).
    [TestMethod]
    public void EnhanceWindow_CanEnhancePiece_RefusesTotems()
    {
        var rig = Setup();
        using (rig.Game)
        {
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            foreach (int id in Totems) Assert.IsFalse(window.CanEnhancePiece(id), $"totem {id}");
            Assert.IsTrue(window.CanEnhancePiece(1082609), "a glove still goes in");
        }
    }
}
