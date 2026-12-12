using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class CashInventoryScrollTests
{
    [TestMethod]
    public void FortyEightPieces_WheelAndThumbReachTheBottomAndKeepAllCells()
    {
        const int pet = 5002197;
        var chara = new CharaSlot { Name = "hero" };
        Inventory.Add(chara, "cash", pet, 48);
        using var game = TestGame.Loaded("cash-scroll-test.png", chara);
        TestGame.Get<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true };
        TestGame.Set(game, "_showInv", true);
        TestGame.Set(game, "_invTab", 4);
        TestGame.Set(game, "_invPos", new Point(100, 100));
        TestGame.Set(game, "_invPlaced", true);
        TestGame.Call(game, "BuildInvScene");
        var host = TestGame.Get<GameObject>(game, "_invHost");
        var scene = TestGame.Get<Scene>(game, "_uiScene");
        UiWindow.Place(host, new Point(100, 100), new Point(242, 593));
        host.Enabled = true;
        scene.Add(host);
        scene.Layout();
        var mouse = new Point(145, 220);
        scene.Hover(mouse.X, mouse.Y);
        game.Input.Poll(new KeyboardState(), mouse, false, false, -120);
        TestGame.Call(game, "UpdateInvWheel", mouse.X, mouse.Y);
        var rows = TestGame.Get<int[]>(game, "_invScroll");
        Assert.AreEqual(3, rows[4]);
        var bar = TestGame.Get<ScrollBar>(game, "_invBar");
        var track = bar.Owner.Get<Rect>()!.Screen;
        bar.Grab(track.Top);
        bar.Drag(false, track.Bottom);
        Assert.AreEqual(4, rows[4]);
        Assert.AreEqual(pet, Inventory.SlotId(chara, "cash", 47));
        Assert.AreEqual(48, chara.CashPieces!.Select(p => p.Uid).Distinct().Count());
        bar.Drag(true, track.Top);
        Assert.AreEqual(4, rows[4]);
    }
}
