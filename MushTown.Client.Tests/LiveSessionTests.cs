using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class LiveSessionTests
{
    [TestMethod]
    public void PetSlotsDoubleClickPersistAndRefuseAFullBag()
    {
        const int pet = 5002197, gear = 1802771;
        string dir = NewData();
        try
        {
            int[] uids;
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    Assert.IsTrue(Inventory.Add(chara, "cash", pet, 4));
                    uids = chara.CashPieces!.Where(p => p.ItemId == pet).Select(p => p.Uid).ToArray();
                    TestGame.Set(game, "_showInv", true);
                    TestGame.Set(game, "_invTab", 4);
                    Call(game, "SyncLayers", (object?)null);
                    Point bag = Field<Point>(game, "_invPos");
                    void ClickBag(int cell, double time)
                    {
                        TestGame.Set(game, "_timeMs", time);
                        Call(game, "UpdateHudClick", bag.X + 28 + cell * 46 + 10, bag.Y + 101 + 10);
                        Call(game, "SyncLayers", (object?)null);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        ClickBag(i, 1000 + i * 1000);
                        ClickBag(i, 1100 + i * 1000);
                        Assert.AreEqual(uids[i], PetEquipment.At(chara, i)!.Uid);
                        Assert.IsNull(Inventory.FindCashPiece(chara, uids[i]));
                    }
                    ClickBag(3, 4000);
                    ClickBag(3, 4100);
                    Assert.AreEqual("You can equip up to three pets.", Field<string>(game, "_petNotice"));
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, uids[3]));
                    Call(game, "ClosePetNotice");
                    Call(game, "SortInv");
                    CollectionAssert.AreEqual(uids.Take(3).ToArray(), chara.PetSlots!.Select(p => p!.Uid).ToArray());
                    Assert.IsFalse(Shop.SellCashPiece(chara, uids[0], 100));
                    Call(game, "DropFromBag", chara, "cash", pet, 1, uids[0]);
                    Assert.AreEqual(uids[0], PetEquipment.At(chara, 0)!.Uid);
                }
                finally { game.ExitSession(); }
            }
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    CollectionAssert.AreEqual(uids.Take(3).ToArray(), chara.PetSlots!.Select(p => p!.Uid).ToArray());
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, uids[3]));
                    Assert.IsTrue(Inventory.Add(chara, "cash", gear, Inventory.Capacity - Inventory.Used(chara, "cash")));
                    var equip = UiWindow.List.OfType<EquipWindow>().Last();
                    equip.Show = true;
                    equip.ShowPet();
                    equip.Pos = new Point(500, 162);
                    Call(game, "SyncLayers", (object?)null);
                    void ClickPet(int slot, double time)
                    {
                        TestGame.Set(game, "_timeMs", time);
                        Call(game, "UpdateHudClick", 500 + 31 + slot * 108 + 10, 162 + 114 + 10);
                        Call(game, "SyncLayers", (object?)null);
                    }
                    var scene = Field<Scene>(game, "_uiScene");
                    Assert.AreEqual(pet, scene.TopAt(541, 286)!.Get<ItemTip>()!.Id());
                    ClickPet(0, 3000);
                    TestGame.Set(game, "_timeMs", 3100d);
                    Call(game, "UpdateHudClick", 500 + 200, 162 + 200);
                    Call(game, "SyncLayers", (object?)null);
                    ClickPet(0, 3200);
                    Assert.AreEqual(uids[0], PetEquipment.At(chara, 0)!.Uid, "a click elsewhere breaks the double click");
                    Assert.AreEqual("", (string)typeof(EquipWindow).GetField("_dmgNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!);
                    ClickPet(0, 5000);
                    ClickPet(0, 5100);
                    Assert.AreEqual(uids[0], PetEquipment.At(chara, 0)!.Uid);
                    Assert.AreEqual(MushTownGame.CashBagFullText, (string)typeof(EquipWindow).GetField("_dmgNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!);
                    Assert.IsTrue(equip.EscNotice());
                    Assert.IsTrue(Inventory.RemoveCashPiece(chara, chara.CashPieces!.First(p => p.ItemId == gear).Uid));
                    Call(game, "SyncLayers", (object?)null);
                    ClickPet(0, 6000);
                    ClickPet(0, 6100);
                    Assert.IsNull(PetEquipment.At(chara, 0));
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, uids[0]));
                    Assert.IsTrue(Shop.SellCashPiece(chara, uids[0], 100));
                    Assert.IsNull(PetEquipment.At(chara, 0));
                    Assert.AreEqual(uids[1], PetEquipment.At(chara, 1)!.Uid);
                    ClickPet(1, 7000);
                    ClickPet(1, 7100);
                    Assert.IsNull(PetEquipment.At(chara, 1));
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, uids[1]));
                    Call(game, "DropFromBag", chara, "cash", pet, 1, uids[1]);
                    Assert.IsNull(Inventory.FindCashPiece(chara, uids[1]));
                    Assert.IsNull(PetEquipment.At(chara, 1));
                }
                finally { game.ExitSession(); }
            }
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    Assert.IsNull(PetEquipment.At(chara, 0));
                    Assert.IsNull(PetEquipment.At(chara, 1));
                    Assert.AreEqual(uids[2], PetEquipment.At(chara, 2)!.Uid);
                    Assert.IsNull(Inventory.FindCashPiece(chara, uids[0]));
                    Assert.IsNull(Inventory.FindCashPiece(chara, uids[1]));
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, uids[3]));
                }
                finally { game.ExitSession(); }
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetGearWearsReplacesAndComesOffInThePetPage()
    {
        const int first = 5002197, second = 5002198, third = 5002199;
        const int fitsAll = 1802653, fitsFirstTwo = 1802771, fitsThird = 1802772;
        string dir = NewData();
        try
        {
            CharaSlot chara;
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    foreach (int id in new[] { first, second, third })
                    {
                        Assert.IsTrue(Inventory.Add(chara, "cash", id, 1));
                        Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                    }
                    Assert.IsTrue(Inventory.Add(chara, "cash", fitsAll, 1));
                    Assert.IsTrue(Inventory.Add(chara, "cash", fitsFirstTwo, 1));
                    Assert.IsTrue(Inventory.Add(chara, "cash", fitsThird, 1));
                    int allUid = chara.CashPieces!.First(p => p.ItemId == fitsAll).Uid;
                    int firstTwoUid = chara.CashPieces!.First(p => p.ItemId == fitsFirstTwo).Uid;
                    int thirdUid = chara.CashPieces!.First(p => p.ItemId == fitsThird).Uid;
                    TestGame.Set(game, "_showInv", true);
                    TestGame.Set(game, "_invTab", 4);
                    var equip = UiWindow.List.OfType<EquipWindow>().Last();
                    equip.Show = true;
                    equip.ShowPet();
                    equip.Pos = new Point(500, 162);
                    Call(game, "SyncLayers", (object?)null);
                    var scene = Field<Scene>(game, "_uiScene");
                    Point bag = Field<Point>(game, "_invPos");
                    void ClickBag(int uid, double time)
                    {
                        TestGame.Set(game, "_timeMs", time);
                        int cell = chara.CashPieces!.First(p => p.Uid == uid).Cell;
                        Call(game, "UpdateHudClick", bag.X + 28 + cell * 46 + 10, bag.Y + 101 + 10);
                        Call(game, "SyncLayers", (object?)null);
                    }
                    void ClickGear(int slot, double time)
                    {
                        TestGame.Set(game, "_timeMs", time);
                        Call(game, "UpdateHudClick", 500 + 77 + slot * 108 + 10, 162 + 114 + 10);
                        Call(game, "SyncLayers", (object?)null);
                    }

                    // The grab hand over a pet, an empty equipment box answers with the arrow.
                    Assert.IsTrue(scene.TopAt(541, 286)!.Get<Grab>()!.Can, "a pet shows the grab hand");
                    Assert.IsNull(scene.TopAt(587, 286)?.Get<Grab>(), "an empty equipment box has nothing to grab");

                    // Picked up in the bag, dropped on the pet: the piece goes on and leaves the grid.
                    ClickBag(allUid, 1000);
                    Assert.IsFalse(Field<CarryHand>(game, "_hand").Empty);
                    ClickGear(0, 2000);
                    Assert.AreEqual(allUid, PetEquipment.GearAt(chara, 0)!.Uid);
                    Assert.IsNull(Inventory.FindCashPiece(chara, allUid));
                    Assert.IsTrue(Field<CarryHand>(game, "_hand").Empty);
                    Assert.IsTrue(scene.TopAt(587, 286)!.Get<Grab>()!.Can, "the worn equipment shows the grab hand");

                    // A piece that does not fit that pet returns to its cell.
                    ClickBag(thirdUid, 3000);
                    ClickGear(0, 4000);
                    Assert.AreEqual(allUid, PetEquipment.GearAt(chara, 0)!.Uid, "a piece that does not fit stays in the bag");
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, thirdUid));
                    Field<CarryHand>(game, "_hand").Return(); // a refused drop leaves the piece in hand, like a wrong equip box does

                    // Another piece replaces it; the old one is back in the bag.
                    ClickBag(firstTwoUid, 5000);
                    ClickGear(0, 6000);
                    Assert.AreEqual(firstTwoUid, PetEquipment.GearAt(chara, 0)!.Uid);
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, allUid), "the replaced piece returns to the bag");

                    // A double click on the box takes it off.
                    ClickGear(0, 7000);
                    ClickGear(0, 7100);
                    Assert.IsNull(PetEquipment.GearAt(chara, 0));
                    Assert.IsNotNull(Inventory.FindCashPiece(chara, firstTwoUid));
                    Assert.IsNull(scene.TopAt(587, 286)?.Get<Grab>(), "the box is empty again");

                    // The save keeps the piece on its own pet.
                    ClickBag(allUid, 8000);
                    ClickGear(0, 9000);
                    Assert.AreEqual(allUid, PetEquipment.GearAt(chara, 0)!.Uid);
                    Call(game, "SaveChara");
                }
                finally { game.ExitSession(); }
            }
            var reloaded = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
            Assert.AreEqual(fitsAll, PetEquipment.GearAt(reloaded, 0)!.ItemId, "the worn piece is still on its pet after a restart");
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetGearStaysOnItsPetWhenTheCashBagIsFull()
    {
        const int pet = 5002197, gear = 1802771, filler = 1802653;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                int petUid = chara.CashPieces!.Single().Uid;
                Assert.IsTrue(PetEquipment.Wear(chara, petUid));
                Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
                int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                Call(game, "SyncLayers", (object?)null);
                void ClickGear(double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", 500 + 77 + 10, 162 + 114 + 10);
                    Call(game, "SyncLayers", (object?)null);
                }

                // A full CASH bag refuses the take-off and says so.
                Assert.IsTrue(Inventory.Add(chara, "cash", filler, Inventory.Capacity - Inventory.Used(chara, "cash")));
                ClickGear(1000);
                ClickGear(1100);
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid, "no room: the piece stays on the pet");
                Assert.AreEqual(MushTownGame.CashBagFullText, (string)typeof(EquipWindow).GetField("_dmgNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!);
                Assert.IsTrue(equip.EscNotice());

                // Even with the bag full a swap works: the piece put on frees the cell the piece taken off takes.
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 4);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                int fillerUid = chara.CashPieces!.First(p => p.ItemId == filler).Uid;
                TestGame.Set(game, "_timeMs", 2000);
                Call(game, "UpdateHudClick", bag.X + 28 + chara.CashPieces!.First(p => p.Uid == fillerUid).Cell * 46 + 10, bag.Y + 101 + 10);
                Call(game, "SyncLayers", (object?)null);
                ClickGear(2500);
                Assert.AreEqual(filler, PetEquipment.GearAt(chara, 0)!.ItemId);
                Assert.IsNotNull(Inventory.FindCashPiece(chara, gearUid), "the piece taken off is back in the bag");
                Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "cash"));

                // Taking the pet back gives it and the equipment it wears a cell each; the pet then leaves the bag alone.
                Assert.IsTrue(Inventory.RemoveCashPiece(chara, chara.CashPieces!.First(p => p.ItemId == filler).Uid));
                Assert.IsTrue(Inventory.RemoveCashPiece(chara, chara.CashPieces!.First(p => p.ItemId == filler).Uid));
                int wornUid = PetEquipment.GearAt(chara, 0)!.Uid;
                Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
                Assert.IsNotNull(Inventory.FindCashPiece(chara, wornUid), "the equipment has a cell of its own");
                Assert.IsNull(Inventory.FindCashPiece(chara, petUid)!.Gear, "a bagged pet carries no equipment");
                Call(game, "DropFromBag", chara, "cash", pet, 1, petUid);
                Assert.IsNull(Inventory.FindCashPiece(chara, petUid));
                Assert.IsNotNull(Inventory.FindCashPiece(chara, wornUid), "the equipment stays with the character");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetGearPicksUpAndDropsInTheChosenCell()
    {
        const int pet = 5002197, gear = 1802771, filler = 1802653;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Single().Uid));
                Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
                int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
                Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
                Assert.IsTrue(Inventory.Add(chara, "cash", filler, 1)); // an occupied cell to click later
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 4);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                void Click(int x, int y, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", x, y);
                    Call(game, "SyncLayers", (object?)null);
                }
                void ClickGear(double time) => Click(500 + 77 + 10, 162 + 114 + 10, time);
                void ClickCell(int cell, double time) => Click(
                    bag.X + 28 + cell % 4 * 46 + 10, bag.Y + 101 + cell / 4 * 46 + 10, time);

                // Pick up; a second click on the same box after the double-click window puts it back.
                TestGame.Set(game, "_timeMs", 1000d);
                Call(game, "UpdateHudClick", 500 + 77 + 10, 162 + 114 + 10);
                Assert.AreEqual(gearUid, game.HandGearUid, "the equipment box takes the piece into the hand");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid, "the box still holds it");
                Assert.IsTrue(equip.Dirty, "the Pet page is marked for a repaint");
                Call(game, "SyncLayers", (object?)null);
                ClickGear(1600);
                Assert.IsTrue(hand.Empty, "a later click on the same box puts it back");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid);

                // A taken CASH cell refuses: the piece stays in the hand and on the pet.
                ClickGear(2000);
                Assert.AreEqual(gearUid, game.HandGearUid);
                ClickCell(0, 2100);
                Assert.IsFalse(hand.Empty, "the taken cell leaves the piece in the hand");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid, "the pet still wears it");

                // The next empty cell takes it, and the save has it there.
                ClickCell(7, 2200);
                Assert.IsTrue(hand.Empty);
                Assert.AreEqual(gearUid, Inventory.CashPieceAt(chara, 7)!.Uid, "the equipment takes the clicked cell");
                Assert.IsNull(PetEquipment.GearAt(chara, 0), "the pet no longer wears it");
                Assert.AreEqual(gearUid, Inventory.CashPieceAt(SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!, 7)!.Uid,
                    "the drop is written to the save");

                // A full bag refuses the take-off: the hand keeps the piece and it stays on the pet.
                Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
                equip.Dirty = true;
                Call(game, "SyncLayers", (object?)null);
                ClickGear(3000);
                Assert.AreEqual(gearUid, game.HandGearUid);
                Assert.IsTrue(Inventory.Add(chara, "cash", filler, Inventory.Capacity - Inventory.Used(chara, "cash")));
                ClickCell(0, 3100);
                Assert.IsFalse(hand.Empty, "the full bag leaves the equipment in the hand");
                Assert.AreEqual(gearUid, game.HandGearUid);
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid, "the pet still wears it");
                Assert.AreEqual(MushTownGame.CashBagFullText, Field<string>(game, "_petNotice"), "the CASH bag shows the full-bag notice");
                Call(game, "ClosePetNotice");
                Call(game, "SyncLayers", (object?)null);

                // Esc, a right click, the window's X and a page switch each put the piece back.
                Frame(game, Keys.Escape);
                Assert.IsTrue(hand.Empty, "Esc puts the equipment back");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid);

                void RightClick(int x, int y)
                {
                    var pp = game.GraphicsDevice.PresentationParameters;
                    var (bx, by, width, height) = SceneMath.BlitRect(pp.BackBufferWidth, pp.BackBufferHeight, MushTownGame.GameWidth, MushTownGame.GameHeight);
                    int mx = bx + x * width / MushTownGame.GameWidth, my = by + y * height / MushTownGame.GameHeight;
                    game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)), () => new KeyboardState(),
                        () => new MouseState(mx, my, 0, ButtonState.Released, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Released));
                    Call(game, "SyncLayers", (object?)null);
                }
                ClickGear(4000);
                Assert.AreEqual(gearUid, game.HandGearUid);
                RightClick(1200, 700);
                Assert.IsTrue(hand.Empty, "a right click puts the equipment back");
                Assert.AreEqual(0, game.HandGearUid);
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid);

                ClickGear(5000);
                Assert.AreEqual(gearUid, game.HandGearUid);
                Click(500 + 343 + 5, 162 + 12 + 5, 5100); // the X of the window
                Assert.IsFalse(equip.Show, "the window closed");
                Assert.IsTrue(hand.Empty, "closing the window puts the equipment back");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid);
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                Call(game, "SyncLayers", (object?)null);

                ClickGear(6000);
                Assert.AreEqual(gearUid, game.HandGearUid);
                equip.ShowOutfits();
                Assert.IsTrue(hand.Empty, "a page switch puts the equipment back");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261213205906: a worn piece in the hand lands on the bag cell that is clicked (a taken cell refuses and keeps it in the hand); a full bag
    // shows the notice instead of swallowing the click, and the piece stays worn.
    [TestMethod]
    public void WornPieceDropsOnTheChosenBagCell_AndAFullBagShowsTheNotice()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                Assert.IsTrue(Inventory.AddPiece(chara, chara.NewPiece(1072968))); // a taken cell to click
                int taken = Enumerable.Range(0, Inventory.Capacity).First(i => Inventory.PieceAt(chara, i) != null);
                int target = Enumerable.Range(0, 16).Last(i => Inventory.PieceAt(chara, i) == null);
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 0);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                void ClickCell(int cell, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", bag.X + 28 + cell % 4 * 46 + 10, bag.Y + 101 + cell / 4 * 46 + 10);
                    Call(game, "SyncLayers", (object?)null);
                }
                GameObject? Box(GameObject o) => o.Get<ItemTip>() != null && o.Get<Button>() != null ? o : o.Children.Select(Box).FirstOrDefault(c => c != null);
                void PickWorn(double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Box(equip.Host)!.Get<Button>()!.Press();
                    Assert.IsTrue(game.WornHeld, "a worn piece is in the hand");
                }

                PickWorn(1000);
                int uid = game.WornHeldUid;
                int worn = chara.Gear!.Count;
                ClickCell(taken, 3000);
                Assert.IsTrue(game.WornHeld, "a taken cell keeps the piece in the hand");
                Assert.AreEqual(worn, chara.Gear!.Count, "and it stays worn");
                Assert.AreEqual("", Field<string>(game, "_petNotice"), "the bag has room: no notice");
                ClickCell(target, 3100);
                Assert.IsFalse(game.WornHeld);
                Assert.AreEqual(uid, Inventory.PieceAt(chara, target)!.Uid, "the piece took the clicked cell");
                Assert.AreEqual(worn - 1, chara.Gear!.Count);

                // A full bag: the notice shows (in the bag), the piece stays worn and goes back (the hand is empty, like the double click path).
                while (Inventory.AddPiece(chara, chara.NewPiece(1072968))) { }
                PickWorn(5000);
                worn = chara.Gear!.Count;
                ClickCell(target, 6000);
                Assert.AreEqual(MushTownGame.BagFullText, Field<string>(game, "_petNotice"));
                Assert.AreEqual(worn, chara.Gear!.Count, "still worn");
                Assert.IsFalse(game.WornHeld, "the hand is empty");
                // One click on Yes closes the notice (the real click path), and a click on a cell afterwards shows nothing again.
                TestGame.Set(game, "_timeMs", 6500d);
                Call(game, "UpdateHudClick", 683, 425);
                Call(game, "SyncLayers", (object?)null);
                Assert.AreEqual("", Field<string>(game, "_petNotice"), "one click closes the notice");
                ClickCell(target, 7000);
                Assert.AreEqual("", Field<string>(game, "_petNotice"), "no worn piece in hand: no second notice");
                Field<CarryHand>(game, "_hand").Return(); // that click picked up the bag piece on the cell

                // The double click on the worn box of the equipment window shows the notice in that window.
                TestGame.Set(game, "_showInv", false); // the bag window must not cover the box
                Call(game, "SyncLayers", (object?)null);
                TestGame.Get<Scene>(game, "_uiScene").Layout(); // the boxes get their screen rects
                var box = Box(equip.Host)!;
                var r = box.Get<Rect>()!.Screen;
                TestGame.Set(game, "_timeMs", 8000d);
                box.Get<Button>()!.Press();
                TestGame.Set(game, "_timeMs", 8200d);
                Assert.IsTrue(equip.TakeOffByDoubleClick(r.X + r.Width / 2, r.Y + r.Height / 2));
                Assert.AreEqual(MushTownGame.BagFullText, (string)typeof(EquipWindow).GetField("_dmgNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!);
                Assert.AreEqual(worn, chara.Gear!.Count);
                // One click on that notice's Yes closes it.
                Call(game, "SyncLayers", (object?)null);
                TestGame.Set(game, "_timeMs", 9000d);
                Call(game, "UpdateHudClick", 500 + 24 + 159, 162 + 142 + 115 + 10);
                Call(game, "SyncLayers", (object?)null);
                Assert.AreEqual("", (string)typeof(EquipWindow).GetField("_dmgNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!, "one click closes the equipment window notice");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261213205906: the chosen cell is the real bag cell under the click: with the bag scrolled down, and in the wide window (16 columns, no scroll).
    [TestMethod]
    public void WornPieceDrop_UsesTheRealCellWhenScrolledAndInTheWideBag()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                Assert.IsTrue(Inventory.PutPieceAt(chara, chara.NewPiece(1072968), 100)); // the bag has rows far below, so it can scroll
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 0);
                Call(game, "SyncLayers", (object?)null);
                GameObject? Box(GameObject o) => o.Get<ItemTip>() != null && o.Get<Button>() != null ? o : o.Children.Select(Box).FirstOrDefault(c => c != null);
                void DropOnScreenCell(int screenCell, int realCell, double time)
                {
                    Assert.IsNull(Inventory.PieceAt(chara, realCell), "the target cell is empty");
                    TestGame.Set(game, "_timeMs", time);
                    Box(equip.Host)!.Get<Button>()!.Press();
                    Assert.IsTrue(game.WornHeld);
                    int uid = game.WornHeldUid;
                    var grid = (Rectangle)Call(game, "InvGridScreenRect")!;
                    var cell = (Rectangle)Call(game, "InvCell", screenCell)!;
                    Call(game, "UpdateHudClick", grid.X + cell.X + 10, grid.Y + cell.Y + 10);
                    Call(game, "SyncLayers", (object?)null);
                    Assert.IsFalse(game.WornHeld);
                    Assert.AreEqual(uid, Inventory.PieceAt(chara, realCell)?.Uid, $"screen cell {screenCell} is bag cell {realCell}");
                }

                // Scrolled two rows down (4 columns): the first screen cell is bag cell 8.
                Field<int[]>(game, "_invScroll")[0] = 2;
                Call(game, "SyncLayers", (object?)null);
                Assert.AreEqual(2, Field<int[]>(game, "_invScroll")[0], "the bag really is scrolled");
                DropOnScreenCell(0, 8, 1000);

                // The wide bag: 16 columns in four pages, no scroll. Screen cell 21 (row 1, column 5, the second page) is bag cell 21.
                TestGame.Set(game, "_invWide", true);
                Call(game, "BuildInvScene");
                Call(game, "SyncLayers", (object?)null);
                Assert.AreEqual(16, (int)typeof(MushTownGame).GetProperty("InvCols", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!, "the bag is wide");
                DropOnScreenCell(21, 21, 3000);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261213205906: a worn fashion in the hand cannot come off into a full DEC bag: the notice shows, the fashion stays worn and in the hand.
    [TestMethod]
    public void WornFashionInHand_FullDecBag_ShowsTheNoticeAndStaysWorn()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowOutfits();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 5);
                Call(game, "SyncLayers", (object?)null);
                GameObject? Box(GameObject o) => o.Get<ItemTip>() != null && o.Get<Button>() != null ? o : o.Children.Select(Box).FirstOrDefault(c => c != null);
                TestGame.Set(game, "_timeMs", 1000d);
                Box(equip.Host)!.Get<Button>()!.Press();
                Assert.IsTrue(game.WornHeld, "a worn fashion is in the hand");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.AreEqual("worndec", hand.Kind);
                int id = hand.Id;
                for (int n = 0; Inventory.CanAdd(chara, "dec", 1700000 + n, 1); n++) Assert.IsTrue(Inventory.Add(chara, "dec", 1700000 + n, 1));
                int worn = chara.CashWorn!.Count;
                Point bag = Field<Point>(game, "_invPos");
                TestGame.Set(game, "_timeMs", 3000d);
                Call(game, "UpdateHudClick", bag.X + 28 + 10, bag.Y + 101 + 10);
                Assert.AreEqual(MushTownGame.BagFullText, Field<string>(game, "_petNotice"));
                Assert.AreEqual(worn, chara.CashWorn!.Count, "still worn");
                Assert.IsTrue(chara.CashWorn!.Contains(id));
                Assert.IsFalse(game.WornHeld, "and the hand is empty (the fashion went back)");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261213205906: a page change forgets the last click on a pet's equipment box, so coming back at once starts over.
    [TestMethod]
    public void PetGearBox_PageChangeClearsItsDoubleClickTimer()
    {
        const int pet = 5002197, gear = 1802771;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Single().Uid));
                Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
                int gearUid = chara.CashPieces!.Single().Uid;
                Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                Call(game, "SyncLayers", (object?)null);
                int PetGearUid() => (int)typeof(EquipWindow).GetField("_petGearUid", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!;
                void ClickGear(double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", 500 + 77 + 10, 162 + 114 + 10);
                    Call(game, "SyncLayers", (object?)null);
                }

                ClickGear(1000);
                Assert.AreEqual(gearUid, game.HandGearUid);
                Assert.AreEqual(gearUid, PetGearUid(), "the first click is remembered");
                equip.ShowOutfits();
                Assert.AreEqual(0, PetGearUid(), "a page change forgets it");
                equip.ShowPet();
                Call(game, "SyncLayers", (object?)null);
                ClickGear(1100);
                Assert.AreEqual(gearUid, game.HandGearUid, "coming back at once picks the piece up again");
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid, "and it is not taken off");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetWearingGearCannotBeDroppedIntoAFullBag()
    {
        const int pet = 5002197, gear = 1802771, filler = 1802653;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                int petUid = chara.CashPieces!.Single().Uid;
                Assert.IsTrue(PetEquipment.Wear(chara, petUid));
                Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
                int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
                Assert.IsTrue(PetEquipment.WearGear(chara, 0, gearUid, items));
                Assert.IsTrue(PetEquipment.TakeOff(chara, 0)); // the pair gets a cell each
                // An old save still carries the equipment on a pet in the bag: the drop takes it off first.
                Assert.IsTrue(Inventory.RemoveCashPiece(chara, gearUid));
                Inventory.FindCashPiece(chara, petUid)!.Gear = new CashPiece { Uid = gearUid, ItemId = gear, Cell = -1 };
                Assert.IsTrue(Inventory.Add(chara, "cash", filler, Inventory.Capacity - Inventory.Used(chara, "cash")));
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 4);
                Call(game, "SyncLayers", (object?)null);

                // Picked up in the CASH tab and dropped on the world: the full bag refuses and says so, nothing moves.
                var hand = Field<CarryHand>(game, "_hand");
                hand.Click(chara, "cash", pet, items, 0, 0, 1000, chara.CashPieces!.First(p => p.Uid == petUid).Cell);
                Assert.AreEqual(petUid, hand.Uid);
                Assert.IsTrue((bool)Call(game, "DropBagOnWorld")!);
                Assert.AreEqual(MushTownGame.CashBagFullText, Field<string>(game, "_petNotice"));
                Assert.IsTrue(hand.Empty, "the pet goes back to the bag");
                Assert.AreEqual(petUid, Inventory.FindCashPiece(chara, petUid)!.Uid, "the pet stays");
                Assert.AreEqual(gearUid, Inventory.FindCashPiece(chara, petUid)!.Gear!.Uid, "its equipment stays on it");
                Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "cash"), "no piece moved");
                Assert.IsTrue(Field<Scene>(game, "_uiScene").ModalOpen, "the notice is on screen");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetsMoveBetweenTheCashBagAndChosenBoxes()
    {
        const int pet = 5002197;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 2));
                int[] uids = chara.CashPieces!.Select(p => p.Uid).ToArray();
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 4);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                Point CellPoint(int cell) => new(bag.X + 28 + (cell % 4) * 46 + 10, bag.Y + 101 + (cell / 4) * 46 + 10);
                void Click(int x, int y, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", x, y);
                    Call(game, "SyncLayers", (object?)null);
                }
                void ClickBox(int slot, double time) => Click(500 + 31 + slot * 108 + 10, 162 + 114 + 10, time);
                void ClickCell(int cell, double time) => Click(CellPoint(cell).X, CellPoint(cell).Y, time);
                void Pick(int uid, double time) => hand.Click(chara, "cash", pet, items, 0, 0, time, chara.CashPieces!.First(p => p.Uid == uid).Cell);

                // A pet dragged from the bag onto the third box goes there and keeps its own Uid.
                Pick(uids[0], 1000);
                ClickBox(2, 1000);
                Assert.AreEqual(uids[0], PetEquipment.At(chara, 2)!.Uid);
                Assert.IsNull(PetEquipment.At(chara, 0), "the drop fills the box it landed on");
                Assert.IsTrue(hand.Empty);
                Assert.AreEqual(1, Inventory.Used(chara, "cash"), "the pet left its CASH cell");
                Assert.AreEqual(uids[0], SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!.PetSlots![2]!.Uid,
                    "the drop is written to the save");

                // A box that already holds a pet refuses; the refused pet stays in the hand and takes the next box.
                Pick(uids[1], 2000);
                ClickBox(2, 2000);
                Assert.AreEqual(uids[1], hand.Uid);
                Assert.AreEqual(uids[0], PetEquipment.At(chara, 2)!.Uid, "the taken box keeps its pet");
                ClickBox(0, 2100);
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid);
                Assert.IsTrue(hand.Empty);

                // A click on an equipped pet carries it, and its box keeps it until it lands, so putting it back loses nothing.
                ClickBox(0, 3000);
                Assert.AreEqual(uids[1], hand.PetUid, "the pet is in the hand");
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid, "its box still holds it");
                Call(game, "DropHand");
                Assert.IsTrue(hand.Empty);
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid, "a cancelled carry loses nothing");

                // Esc, a right click and the window's X each put the carried pet back: the box keeps it and the hand empties.
                void RightClick(int x, int y)
                {
                    var pp = game.GraphicsDevice.PresentationParameters;
                    var (bx, by, width, height) = SceneMath.BlitRect(pp.BackBufferWidth, pp.BackBufferHeight, MushTownGame.GameWidth, MushTownGame.GameHeight);
                    int mx = bx + x * width / MushTownGame.GameWidth, my = by + y * height / MushTownGame.GameHeight;
                    game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)), () => new KeyboardState(),
                        () => new MouseState(mx, my, 0, ButtonState.Released, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Released));
                    Call(game, "SyncLayers", (object?)null);
                }
                ClickBox(0, 3010);
                Assert.AreEqual(uids[1], hand.PetUid);
                Frame(game, Keys.Escape);
                Assert.IsTrue(hand.Empty, "Esc puts the pet back");
                Assert.AreEqual(0, game.HandPetUid);
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid, "Esc loses nothing");
                ClickBox(0, 3020);
                Assert.AreEqual(uids[1], hand.PetUid);
                RightClick(1200, 700);
                Assert.IsTrue(hand.Empty, "a right click puts the pet back");
                Assert.AreEqual(0, game.HandPetUid);
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid, "the right click loses nothing");
                ClickBox(0, 3030);
                Assert.AreEqual(uids[1], hand.PetUid);
                Click(500 + 343 + 5, 162 + 12 + 5, 3040); // the X of the window
                Assert.IsFalse(equip.Show, "the window closed");
                Assert.IsTrue(hand.Empty, "closing the window puts the pet back");
                Assert.AreEqual(0, game.HandPetUid);
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 0)!.Uid, "the box keeps the pet");
                equip.Show = true;
                equip.Pos = new Point(500, 162);
                Call(game, "SyncLayers", (object?)null);

                // The same pickup dropped on a CASH cell puts the pet in that exact cell, writes the save and repaints the
                // Pet page (the click is inlined so the repaint flag can be read before the layers sync).
                ClickBox(0, 4000);
                TestGame.Set(game, "_timeMs", 4000d);
                Call(game, "UpdateHudClick", CellPoint(7).X, CellPoint(7).Y);
                Assert.IsTrue(equip.Dirty, "the Pet page is marked for a repaint");
                Call(game, "SyncLayers", (object?)null);
                Assert.IsTrue(hand.Empty);
                Assert.IsNull(PetEquipment.At(chara, 0));
                Assert.AreEqual(uids[1], Inventory.CashPieceAt(chara, 7)!.Uid, "the pet takes the cell that was clicked");
                Assert.AreEqual(uids[1], Inventory.CashPieceAt(SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!, 7)!.Uid,
                    "the take-off is written to the save");

                // A cell that holds something refuses, and the pet stays in the hand for another try.
                ClickBox(2, 5000);
                ClickCell(7, 5000);
                Assert.AreEqual(uids[0], hand.PetUid, "the taken cell refuses");
                Assert.AreEqual(uids[0], PetEquipment.At(chara, 2)!.Uid, "the pet stays in its box");
                ClickCell(3, 5100);
                Assert.IsTrue(hand.Empty);
                Assert.AreEqual(uids[0], Inventory.CashPieceAt(chara, 3)!.Uid);

                // A full CASH bag refuses the cell drop too: every cell is taken, so the room is checked before the cell
                // is judged taken, and the bag window says why.
                Assert.IsTrue(PetEquipment.WearAt(chara, uids[1], 1));
                equip.Dirty = true;
                Call(game, "SyncLayers", (object?)null);
                Assert.IsTrue(Inventory.Add(chara, "cash", 1802653, Inventory.Capacity - Inventory.Used(chara, "cash")));
                ClickBox(1, 6000);
                Assert.AreEqual(uids[1], hand.PetUid);
                ClickCell(0, 6000);
                Assert.AreEqual(uids[1], hand.PetUid, "no room: the pet stays in the hand");
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 1)!.Uid, "no room: the pet stays in its box");
                Assert.AreEqual(MushTownGame.CashBagFullText,
                    (string)typeof(MushTownGame).GetField("_petNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void DoubleClickingABagPetWearsItOnThePage()
    {
        const int pet = 5002197;
        const double gap = CarryHand.DoubleMs - 100; // inside the double-click window
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 3));
                int[] uids = chara.CashPieces!.Select(p => p.Uid).ToArray();
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 4);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                void ClickCell(int cell, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", bag.X + 28 + (cell % 4) * 46 + 10, bag.Y + 101 + (cell / 4) * 46 + 10);
                    Call(game, "SyncLayers", (object?)null);
                }
                void DoubleClickCell(int cell, double time)
                {
                    ClickCell(cell, time);
                    ClickCell(cell, time + gap);
                }

                // A double click in the CASH bag wears the pet in the first empty box and empties its cell.
                DoubleClickCell(0, 1000);
                Assert.AreEqual(uids[0], PetEquipment.At(chara, 0)!.Uid, "the pet takes the first box");
                Assert.IsNull(Inventory.CashPieceAt(chara, 0), "its CASH cell is empty");
                Assert.IsTrue(hand.Empty);
                DoubleClickCell(1, 2000);
                Assert.AreEqual(uids[1], PetEquipment.At(chara, 1)!.Uid, "the next pet takes the next box");
                DoubleClickCell(2, 3000);
                Assert.AreEqual(uids[2], PetEquipment.At(chara, 2)!.Uid);
                Assert.AreEqual(0, Inventory.Used(chara, "cash"), "all three pets left the bag");

                // With all three boxes taken a double click refuses: the pet stays in the bag and the window says why.
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                int cell = chara.CashPieces!.Single().Cell;
                int spareUid = chara.CashPieces!.Single().Uid;
                DoubleClickCell(cell, 4000);
                Assert.AreEqual(spareUid, Inventory.CashPieceAt(chara, cell)!.Uid, "no room: the pet stays in the bag");
                Assert.IsTrue(hand.Empty);
                Assert.AreEqual("You can equip up to three pets.", Field<string>(game, "_petNotice"));
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetAndItsEquipmentEachTakeACashCellWhenTakenBack()
    {
        const int pet = 5002197, gear = 1802771, filler = 1802653;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                int petUid = chara.CashPieces!.Single().Uid;
                Assert.IsTrue(PetEquipment.WearAt(chara, petUid, 0));
                Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
                int gearUid = chara.CashPieces!.First(p => p.ItemId == gear).Uid;
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 4);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                void Click(int x, int y, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", x, y);
                    Call(game, "SyncLayers", (object?)null);
                }
                void ClickBox(int slot, double time) => Click(500 + 31 + slot * 108 + 10, 162 + 114 + 10, time);
                void ClickCell(int cell, double time) => Click(bag.X + 28 + (cell % 4) * 46 + 10, bag.Y + 101 + (cell / 4) * 46 + 10, time);

                // A double click on the piece in the bag puts it on the first pet that fits it.
                ClickCell(chara.CashPieces!.First(p => p.Uid == gearUid).Cell, 1000);
                ClickCell(chara.CashPieces!.First(p => p.Uid == gearUid).Cell, 1200);
                Assert.AreEqual(gearUid, PetEquipment.GearAt(chara, 0)!.Uid, "the double click puts it on the pet");
                Assert.IsNull(Inventory.FindCashPiece(chara, gearUid));
                Assert.AreEqual(gearUid, SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!.PetSlots![0]!.Gear!.Uid,
                    "the worn equipment is written to the save");

                // A double click on the pet sends it back with its equipment: the pair takes a cell each.
                ClickBox(0, 2000);
                Assert.AreEqual(petUid, hand.PetUid);
                ClickBox(0, 2100);
                Assert.IsNull(PetEquipment.At(chara, 0));
                Assert.IsTrue(hand.Empty, "the pet landed in the bag");
                Assert.IsNull(Inventory.FindCashPiece(chara, petUid)!.Gear, "a bagged pet carries no equipment");
                Assert.IsNotNull(Inventory.FindCashPiece(chara, gearUid), "the equipment has a cell of its own");
                Assert.AreEqual(2, Inventory.Used(chara, "cash"), "the pair takes two cells");

                // A full CASH bag refuses the take-off: the pet stays on the page and the window says why.
                Assert.IsTrue(PetEquipment.WearAt(chara, petUid, 0));
                equip.Dirty = true;
                Call(game, "SyncLayers", (object?)null);
                Assert.IsTrue(Inventory.Add(chara, "cash", filler, Inventory.Capacity - Inventory.Used(chara, "cash")));
                ClickBox(0, 3000);
                ClickBox(0, 3100);
                Assert.AreEqual(petUid, PetEquipment.At(chara, 0)!.Uid, "no room: the pet stays");
                Assert.AreEqual(MushTownGame.CashBagFullText, (string)typeof(EquipWindow).GetField("_dmgNotice", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(equip)!);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The pets in the world (T-20261212142742): a pet on the Pet page stands beside the player, walks after him and turns, rides on his
    // back while he is on a rope, is put back beside him by a 400 px gap and by a map change, and leaves no view when it is taken back.
    [TestMethod]
    public void PetsStandBesideThePlayerFollowHimAndRideOnHisBack()
    {
        const int first = 5002197, second = 5002561, third = 5002665, swapped = 5002562;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn"); // the saved start point is in the air: stand on the map's own spawn ground
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                Frame(game);
                Assert.AreEqual(0, pets.Count, "no pet on the page, no pet in the world");

                // The saved start point is 22 px from the right end of its slope: step back so both sides of the player have room, else the
                // spot on his right is past the edge and the pet is pulled back onto the edge itself.
                for (int i = 0; i < 20; i++) Frame(game, Keys.Left);

                foreach (int id in new[] { first, second, third })
                {
                    Assert.IsTrue(Inventory.Add(chara, "cash", id, 1));
                    Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                }
                Frame(game);
                Assert.AreEqual(3, pets.Count, "one view per equipped pet");
                var left = pets.Single(p => p.Slot == 0);
                var right = pets.Single(p => p.Slot == 1);
                var far = pets.Single(p => p.Slot == 2);
                Assert.AreEqual(game.PlayerX - PetFollow.SideGap, left.X, 0.01f, "the first pet stands on his left");
                Assert.AreEqual(game.PlayerX + PetFollow.SideGap, right.X, 0.01f, "the second on his right");
                Assert.AreEqual(game.PlayerX - PetFollow.SideGap - PetFollow.SideStep, far.X, 0.01f, "the third further out on the left");
                Assert.AreEqual("stand0", left.Action, "a pet that stands plays its standing loop, not the turn");
                Assert.IsNotNull(left.Ground, "a pet stands on the ground, not in the air");
                Assert.AreEqual(SceneMath.FootholdY(left.Ground!, (int)left.X), (int)left.Y, "its feet are on the ground");

                // A pet swapped into the same box is a new piece: the box shows the new one and the old view is gone.
                int wasUid = right.Uid;
                Assert.IsTrue(PetEquipment.TakeOff(chara, 1));
                Assert.IsTrue(Inventory.Add(chara, "cash", swapped, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                Assert.AreEqual(3, pets.Count, "the swap keeps one view per equipped pet");
                var inBox = pets.Single(p => p.Slot == 1);
                Assert.AreEqual(swapped, inBox.ItemId, "the box shows the pet that was swapped in");
                Assert.AreNotEqual(wasUid, inBox.Uid, "and it is a new view");

                float wasPlayer = game.PlayerX, wasPet = left.X;
                for (int i = 0; i < 30; i++) Frame(game, Keys.Left); // left of the spawn: the floor runs on there
                Assert.IsTrue(game.PlayerX < wasPlayer - 40, "the player walked left");
                Assert.IsTrue(left.X < wasPet - 30, "the pet walks after him");
                Assert.AreEqual("move", left.Action, "a pet on the move plays its move art");
                Assert.IsFalse(left.FacingRight, "it faces the way it walks");
                Assert.AreEqual(SceneMath.FootholdY(left.Ground!, (int)left.X), (int)left.Y, "its feet follow the ground");

                for (int i = 0; i < 30; i++) Frame(game);
                Assert.AreEqual("stand0", left.Action, "it catches up and stands again");
                Assert.AreEqual(game.PlayerX - PetFollow.SideGap, left.X, 0.01f);

                // The player turns round: the pet turns with the turn animation (stand1) and comes back to the standing loop. The mirror waits
                // for the third frame, whose art shows the back of the pet's head, so the flip itself is never seen.
                mover.FacingRight = true;
                Frame(game);
                Assert.AreEqual("stand1", left.Action, "the player turning round turns the pet");
                Assert.IsFalse(left.FacingRight, "and it keeps its way while the turn starts");
                for (int i = 0; i < 60 && left.Frame < 1; i++) Frame(game);
                Assert.IsFalse(left.FacingRight, "the mirror still waits: its face is to us");
                for (int i = 0; i < 60 && left.Frame < 3; i++) Frame(game);
                Assert.AreEqual(3, left.Frame, "the third frame of the turn: the back of its head");
                Assert.IsTrue(left.FacingRight, "the mirror swaps there, where the flip is not seen");
                for (int i = 0; i < 60 && left.Action != "stand0"; i++) Frame(game);
                Assert.AreEqual("stand0", left.Action, "the turn played through: back to the standing loop");

                // The player turns again while the pet's own turn is still playing: the way it looks is the one it was given when the
                // turn began, so the mirror still swaps once, on the back-of-the-head frame, and never on a frame where the face shows.
                mover.FacingRight = false;
                Frame(game);
                Assert.AreEqual("stand1", left.Action, "a second turn to the way he faces now");
                Assert.IsTrue(left.FacingRight, "it still looks the old way, its face to us");
                mover.FacingRight = true; // he changes his mind while the pet is mid-turn
                for (int i = 0; i < 60 && left.Frame < 1; i++) Frame(game);
                Assert.IsTrue(left.FacingRight, "the mirror does not follow his second turn");
                for (int i = 0; i < 60 && left.Frame < 3; i++) Frame(game);
                Assert.IsFalse(left.FacingRight, "on the third frame it looks the way he faced when this turn began");

                // A climbing player carries his pets: the start map's ladder (the mover is put on it as the real grab does).
                var ladder = game.GameMap.Ladders[0];
                mover.X = ladder.X;
                mover.Y = (ladder.Y1 + ladder.Y2) / 2f;
                mover.Climb = ladder;
                mover.Ground = null;
                mover.FacingRight = true; // he climbs facing right (the turn above did the same)
                Frame(game);
                Assert.IsTrue(pets.All(p => p.Action == "hang"), "a pet of a climbing player wears its hang art");
                Assert.IsNull(left.Ground, "on his back it is not on the ground");
                Assert.IsTrue(pets.All(p => p.OnBack), "on his back the scene draws it in front of him");
                // One pet at a time, so a change to any number shows here: the three sit on his own spot, x and y both, so they are one pile
                // and only the one drawn last shows (the user's call: no 8 px step).
                Assert.AreEqual(mover.X, left.X, 0.01f, "the first: on his own spot");
                Assert.AreEqual(mover.X, pets[1].X, 0.01f, "the second too");
                Assert.AreEqual(mover.X, pets[2].X, 0.01f, "and the third");
                Assert.AreEqual(mover.Y, left.Y, 0.01f, "the first: its feet are his feet");
                Assert.AreEqual(mover.Y, pets[1].Y, 0.01f, "the second: not 8 px higher");
                Assert.AreEqual(mover.Y, pets[2].Y, 0.01f, "the third: the same spot again");

                mover.FacingRight = false; // facing left: the pile does not move
                Frame(game);
                Assert.AreEqual(mover.X, left.X, 0.01f, "the way he faces does not move a pet off his spot");
                Assert.AreEqual(mover.X, pets[2].X, 0.01f, "nor the third");
                Assert.AreEqual(mover.Y, pets[1].Y, 0.01f, "nor move it off his spot");
                Assert.AreEqual(mover.Y, pets[2].Y, 0.01f);
                mover.FacingRight = true;
                Frame(game);

                // A pet taken back leaves the world at once.
                Assert.IsTrue(PetEquipment.TakeOff(chara, 1));
                Frame(game);
                Assert.AreEqual(2, pets.Count, "a pet taken back leaves no view behind");
                Assert.IsNull(pets.FirstOrDefault(p => p.Slot == 1));

                // Off the rope, a straight line just under 400 px is walked, and one over it puts the pet back beside him.
                mover.Climb = null;
                Frame(game);
                Assert.IsNotNull(left.Ground, "back on the ground it stands again");
                Assert.IsFalse(left.OnBack, "and the scene draws it behind him again");
                float home = mover.X;
                void BringTo(float x) // as far as only a Teleport would go: the feet on the ground under the new x
                {
                    mover.X = x;
                    mover.Ground = SceneMath.ArrivalGround(game.GameMap.Footholds, (int)mover.X, (int)mover.Y);
                    mover.Y = SceneMath.FootholdY(mover.Ground!, (int)mover.X);
                }
                BringTo(home - 420); // the pet stands 40 px out: a 380 px straight line
                Frame(game);
                Assert.AreEqual("move", left.Action, "under 400 px it walks");
                Assert.IsTrue(left.X > mover.X + PetFollow.SideGap + 20, "and it does not jump to him");
                BringTo(home - 480); // now 440 px
                Frame(game);
                Assert.AreEqual(mover.X - PetFollow.SideGap, left.X, 0.01f, "400 px or more: it is back beside him");
                Assert.AreEqual(SceneMath.FootholdY(left.Ground!, (int)left.X), (int)left.Y);
                for (int i = 0; i < 29; i++) Frame(game);
                Assert.IsFalse(left.Teleport.Playing, "the 400 px burst has played out");
                Call(game, "TravelTo", 1000000);
                Frame(game);
                Assert.AreEqual(2, pets.Count, "the new map shows the same pets");
                Assert.IsTrue(left.Teleport.Playing, "a new map puts it down with the teleport burst");
                Assert.AreEqual(mover.X - PetFollow.SideGap, left.X, 0.01f, "a new map: it stands beside him there");
                CollectionAssert.Contains(game.GameMap.Footholds, left.Ground, "on the new map's own ground");

                Call(game, "ToChars"); // back to the character list (the same path a relog takes): no pet is left behind
                Frame(game);
                Assert.AreEqual(0, pets.Count, "leaving the world leaves no pet behind");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // A pet that cannot walk to the player's platform crosses to it (T-20261212142949, T-20261214230020): up a 60 px step with a jump
    // (the player's own jump, diagonally), over the edge and down when he is lower, and up two steps by two jumps, the 155 floor between:
    // it does not wait when his platform is out of one jump's reach. The stairs of 1010000 are 60 px apart, so the real map drives it.
    // The feet are moved the way a Teleport's land moves them, with no RecoverPets: the pet has to walk back by itself after one, which
    // is what dropping the two calls in GameCast buys.
    [TestMethod]
    public void PetsJumpUpA60PxStep_DropBackDown_AndClimbTwoStepsByTrying()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                void StandOn(float x, float y) // the feet on the ground under that point: what a Teleport's Land does
                {
                    var g = SceneMath.GroundBelow(game.GameMap.Footholds, (int)x, (int)y)!;
                    mover.Land(x, SceneMath.FootholdY(g, (int)x), g);
                }
                StandOn(360, 215);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Call(game, "RecoverPets"); // beside him on the 215 floor
                for (int i = 0; i < 20; i++) Frame(game);
                Assert.AreEqual((int)mover.Y, (int)view.Y, "it stands on his own floor");
                Assert.IsNotNull(view.Ground, "the feet are on a line, not in an air step");

                // He goes up one step (60 px up, as a Teleport up does): the pet walks to the edge and jumps to his platform.
                StandOn(280, 155);
                bool jumped = false;
                for (int i = 0; i < 240 && !(jumped && view.Action == "stand0"); i++)
                {
                    Frame(game);
                    jumped |= view.Action == "jump";
                }
                Assert.IsTrue(jumped, "it jumped up there, it was not put there");
                Assert.AreEqual("stand0", view.Action, "landed, it stands beside him again");
                Assert.AreEqual(mover.Y, view.Y, 0.01f, "its feet are on his own step, not still on the floor below");
                Assert.AreEqual(155, SceneMath.FootholdY(view.Ground!, (int)view.X), "the ground under it is the step above, not the 215 floor");

                // He drops to the floor below: the pet follows over the edge and falls, it does not jump, and it comes down under the
                // edge it walked to instead of drifting off it toward its spot.
                StandOn(420, 215);
                float wasY = view.Y, fellAt = float.NaN;
                bool airborne = false, rose = false;
                for (int i = 0; i < 240 && !(airborne && view.Action == "stand0"); i++)
                {
                    Frame(game);
                    if (view.Action != "jump") continue;
                    airborne = true;
                    rose |= view.Y < wasY - 1;
                    if (float.IsNaN(fellAt)) fellAt = view.X;
                    else Assert.AreEqual(fellAt, view.X, 0.01f, "it falls straight down from the edge, it does not drift toward its spot");
                }
                Assert.IsTrue(airborne, "it went over the edge");
                Assert.IsFalse(rose, "it dropped: it never went up");
                Assert.AreEqual("stand0", view.Action, "landed, it stands again");
                Assert.AreEqual(215, SceneMath.FootholdY(view.Ground!, (int)view.X), "the ground under it is the 215 floor below");
                Assert.AreEqual(mover.Y, view.Y, 0.01f, "its feet are on his floor");

                // Two steps up (120 px) is over one jump's reach, so the pet climbs the 155 floor between with two jumps and reaches him
                // instead of waiting below: 215 -> 155 is an attempt, 155 -> 95 lands on his own floor.
                StandOn(280, 95);
                int jumps = 0;
                bool onGround = view.Ground != null;
                float takeoffX = 0f, landedAt95 = float.NaN;
                for (int i = 0; i < 240 && !(jumps >= 2 && view.Action == "stand0"); i++)
                {
                    Frame(game);
                    if (onGround && view.Ground == null)
                    {
                        jumps++;
                        if (jumps == 2) takeoffX = view.X;
                    }
                    if (!onGround && view.Ground != null && SceneMath.FootholdY(view.Ground, (int)view.X) == 95)
                        landedAt95 = view.X;
                    onGround = view.Ground != null;
                }
                Assert.IsTrue(jumps >= 2, "it climbed the 155 floor and then his 95 floor with two jumps");
                Assert.AreEqual("stand0", view.Action, "landed on the 95 floor, it stands beside him again");
                Assert.AreEqual(mover.Y, view.Y, 0.01f, "its feet are on his own floor, two steps up");
                Assert.AreEqual(95, SceneMath.FootholdY(view.Ground!, (int)view.X), "the ground under it is the 95 floor");
                Assert.AreEqual(240f, view.X, 0.01f, "it walked to its spot 40 px left of him");
                Assert.AreEqual(240f, takeoffX, 0.01f, "the second jump starts at its spot on the 155 floor");
                Assert.IsTrue(landedAt95 > 280f, $"it landed diagonally on the 95 floor, right of his 280: {landedAt95}");

                // A Teleport across the same floor does not put the pets beside him: they walk the 190 px over.
                StandOn(620, 215);
                for (int i = 0; i < 240 && view.X != 580; i++) Frame(game);
                Assert.AreEqual(580f, view.X, 0.01f, "beside him before the teleport");
                StandOn(430, 215); // the same floor, 190 px left
                Frame(game);
                Assert.IsTrue(view.X > 560, "it was left where it stood, not placed beside him");
                Assert.AreEqual("move", view.Action, "and it walks after him");
                for (int i = 0; i < 120 && view.X != 390; i++) Frame(game);
                Assert.AreEqual(390f, view.X, 0.01f, "it walks back to its spot on its own");
                Frame(game);
                Assert.AreEqual("stand0", view.Action, "and stands there again");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The user's rule (T-20261214230020): when the pet cannot walk or jump to the player's platform, and the player is under 400 px away, it
    // keeps trying. After every landing it walks back to its spot and jumps toward him again, without him moving; the three cases are the
    // 1010000 shapes of the ticket: a vertical step too high (95 -> -85, 180 px; the map has no 275 px pair), his platform not over the
    // pet's column (the -85 floor begins at 231, the pet at 191), and an intermediate 95 floor that catches it on the way. It never stops.
    [TestMethod]
    public void PetsKeepJumpingTowardThePlayersPlatform_AfterEveryLanding()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                void StandOn(float x, float y)
                {
                    var g = SceneMath.GroundBelow(game.GameMap.Footholds, (int)x, (int)y)!;
                    mover.Land(x, SceneMath.FootholdY(g, (int)x), g);
                }
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                void Reset(float x, float y)
                {
                    StandOn(x, y);
                    Call(game, "RecoverPets");
                    for (int i = 0; i < 20; i++) Frame(game);
                }

                // 1. He is on the -85 floor, 180 px above the pet's 95 floor: the pet's jump (75.1 px) cannot land on his floor. It jumps
                // from its spot, comes down on the 95 floor, walks back and jumps again; he does not move during the whole count.
                Reset(310, 95);
                StandOn(310, -85);
                int jumps = 0, landings = 0;
                var floors = new HashSet<int>();
                bool onGround = view.Ground != null;
                for (int i = 0; i < 240; i++)
                {
                    Frame(game);
                    if (onGround && view.Ground == null)
                    {
                        jumps++;
                        Assert.AreEqual("jump", view.Action, "the next attempt is a jump");
                    }
                    if (!onGround && view.Ground != null)
                    {
                        landings++;
                        floors.Add(SceneMath.FootholdY(view.Ground, (int)view.X));
                    }
                    onGround = view.Ground != null;
                }
                Assert.IsTrue(jumps >= 2, "it jumps again after landing, with him still 180 px above");
                Assert.IsTrue(landings >= 2, "every attempt comes back down");
                Assert.IsTrue(floors.Count == 1 && floors.Contains(95), "every landing is back on its own 95 floor, not on his -85 floor");
                Assert.AreEqual(310f, mover.X, 0.01f, "he did not move");
                Assert.AreEqual(-85, (int)mover.Y, "he did not move");

                // 2. His platform is not over the pet's column: the -85 floor starts at 231, the pet's spot is 191 on the 155 floor, 240 px
                // below the -85 floor. The first jump starts on its own column, not under his platform; the 95 floor between (60 px above
                // the 155 floor) catches it at about 258, so it climbs there and keeps jumping at that floor's edge (231). It never gets
                // to the 155 floor's old spot again, but it does not stop either.
                Reset(231, 155);
                StandOn(231, -85);
                jumps = 0;
                landings = 0;
                floors.Clear();
                var starts = new List<float>();
                onGround = view.Ground != null;
                for (int i = 0; i < 240; i++)
                {
                    Frame(game);
                    if (onGround && view.Ground == null)
                    {
                        jumps++;
                        starts.Add(view.X);
                        Assert.AreEqual("jump", view.Action, "the next attempt is a jump");
                    }
                    if (!onGround && view.Ground != null)
                    {
                        landings++;
                        floors.Add(SceneMath.FootholdY(view.Ground, (int)view.X));
                    }
                    onGround = view.Ground != null;
                }
                Assert.IsTrue(jumps >= 2, "it jumps again after landing, toward his platform");
                Assert.IsTrue(landings >= 2, "every attempt comes back down");
                Assert.IsTrue(starts.Count == jumps, "every take-off is counted");
                Assert.IsTrue(starts[0] < 231f, "the first try starts on its own column, not under his -85 platform");
                Assert.IsTrue(floors.Contains(95), "that try lands on the 95 floor between, not on his -85 floor");
                Assert.AreEqual(231f, mover.X, 0.01f, "he did not move");
                Assert.AreEqual(-85, (int)mover.Y, "he did not move");

                // 3. An intermediate platform: he is on the -85 floor, the pet climbs from the 155 floor onto the 95 floor (60 px up) with
                // its first jump, and from there it jumps toward him again; it falls to the 215 floor and keeps trying from there. It does
                // not land on the -85 floor.
                Reset(309, 155);
                StandOn(350, -85);
                jumps = 0;
                landings = 0;
                var landedOn = new HashSet<int>();
                bool jumpedFromMid = false;
                int groundLine = 155;
                onGround = view.Ground != null;
                for (int i = 0; i < 240; i++)
                {
                    Frame(game);
                    if (onGround && view.Ground == null)
                    {
                        jumps++;
                        if (groundLine == 95) jumpedFromMid = true;
                        Assert.AreEqual("jump", view.Action, "the next attempt is a jump");
                    }
                    if (!onGround && view.Ground != null)
                    {
                        landings++;
                        groundLine = SceneMath.FootholdY(view.Ground, (int)view.X);
                        landedOn.Add(groundLine);
                    }
                    onGround = view.Ground != null;
                }
                Assert.IsTrue(landedOn.Contains(95), "the intermediate 95 floor caught it");
                Assert.IsTrue(jumpedFromMid, "after landing on the 95 floor it jumped again toward his -85 platform");
                Assert.IsTrue(jumps >= 3, "it keeps trying below him, not once");
                Assert.IsTrue(landings >= 3, "every attempt comes back down");
                Assert.IsFalse(landedOn.Contains(-85), "it never lands on his -85 floor, so it keeps trying below");
                Assert.AreEqual(350f, mover.X, 0.01f, "he did not move");
                Assert.AreEqual(-85, (int)mover.Y, "he did not move");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The pet's teleport burst and the stops that do not use it (T-20261214104050). The 400 px recall, the rope (up and down) and a new map
    // are true teleports: the pet appears at its new spot and the five-frame burst (460 ms) plays at its feet, once. The player's own
    // Teleport is not: the pet walks to him on the same floor, and across floors it jumps and keeps trying, both without a burst.
    [TestMethod]
    public void PetTeleportEffect_PlaysOnThe400PxRecall_AndLasts460Ms()
    {
        const int pet = 5002197;
        string dir = NewData(1000000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                void StandOn(float x, float y)
                {
                    var g = SceneMath.GroundBelow(game.GameMap.Footholds, (int)x, (int)y)!;
                    mover.Land(x, SceneMath.FootholdY(g, (int)x), g);
                }
                StandOn(620, 274);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Assert.AreEqual(580f, view.X, 0.01f, "it stands beside him at 620");
                Assert.IsFalse(view.Teleport.Playing, "being equipped is not a teleport");
                StandOn(-130, 274); // 710 px away: over the 400 px recall
                Frame(game);
                Assert.AreEqual(-170f, view.X, 0.01f, "it is put at its new spot beside him");
                Assert.IsTrue(view.Teleport.Playing, "the burst starts at its feet");
                for (int i = 0; i < 28; i++) Frame(game);
                Assert.IsTrue(view.Teleport.Playing, "still on at 448 ms");
                Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "off at 464 ms");
                for (int i = 0; i < 10; i++) Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "it does not replay");
                Assert.AreEqual(-170f, view.X, 0.01f, "the recall put it down once; it does not move after");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // Going onto the rope's back is a true teleport: the burst starts once, stays while the player keeps climbing, and is gone after 460 ms.
    [TestMethod]
    public void PetTeleportEffect_PlaysGoingOntoARope_AndNotWhileStayingOnIt()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var rope = game.GameMap.Ladders.First(l => !l.Ladder);
                var ground = SceneMath.GroundBelow(game.GameMap.Footholds, (int)rope.X, 215)!;
                mover.Land(rope.X, SceneMath.FootholdY(ground, (int)rope.X), ground);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Assert.IsFalse(view.Teleport.Playing, "on the ground it is no burst");
                mover.X = rope.X;
                mover.Y = (rope.Y1 + rope.Y2) / 2;
                mover.Climb = rope;
                mover.Ground = null;
                mover.ClimbMoving = false;
                mover.FacingRight = true;
                Frame(game);
                Assert.IsTrue(view.OnBack, "the player took the rope: the pet rides on his back");
                Assert.IsTrue(view.Teleport.Playing, "going onto his back starts the burst at its feet");
                for (int i = 0; i < 28; i++) Frame(game);
                Assert.IsTrue(view.Teleport.Playing, "still on at 448 ms");
                Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "off at 464 ms");
                for (int i = 0; i < 10; i++) Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "climbing on does not start it again");
                Assert.IsTrue(view.OnBack, "still on his back");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The player hangs on a rope and the pet is equipped there for the first time: being equipped is not a teleport, so the pet goes straight
    // onto his back and plays hang with no burst (T-20261214104050).
    [TestMethod]
    public void PetEquippedOnARope_RidesOnHisBackWithoutABurst()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var rope = game.GameMap.Ladders.First(l => !l.Ladder);
                mover.X = rope.X;
                mover.Y = (rope.Y1 + rope.Y2) / 2;
                mover.Climb = rope;
                mover.Ground = null;
                mover.ClimbMoving = false;
                mover.FacingRight = true;
                Frame(game); // he hangs on the rope with no pet yet
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game); // the first pet step happens on the rope
                var view = pets.Single(p => p.Slot == 0);
                Assert.IsTrue(view.OnBack, "the new pet is put on his back");
                Assert.AreEqual("hang", view.Action, "and plays the hang art there");
                Assert.AreEqual(mover.X, view.X, 0.01f, "on his spot");
                Assert.AreEqual(mover.Y, view.Y, 0.01f, "on his spot");
                Assert.IsFalse(view.Teleport.Playing, "equipping is not a teleport");
                for (int i = 0; i < 10; i++) Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "no burst starts later while he hangs");
                Assert.IsTrue(view.OnBack, "still on his back");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // Coming off the rope is a true teleport to the ground: the pet is put beside the player and its burst starts there.
    [TestMethod]
    public void PetTeleportEffect_PlaysComingOffARope()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var rope = game.GameMap.Ladders.First(l => !l.Ladder);
                var ground = SceneMath.GroundBelow(game.GameMap.Footholds, (int)rope.X, 215)!;
                mover.Land(rope.X, SceneMath.FootholdY(ground, (int)rope.X), ground);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                mover.X = rope.X;
                mover.Y = (rope.Y1 + rope.Y2) / 2;
                mover.Climb = rope;
                mover.Ground = null;
                mover.ClimbMoving = false;
                mover.FacingRight = true;
                Frame(game);
                Assert.IsTrue(view.Teleport.Playing, "going onto the rope starts the burst");
                for (int i = 0; i < 29; i++) Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "the rope-up burst has played out");
                mover.Climb = null; // the player steps off the rope onto the same floor
                mover.Land(rope.X, SceneMath.FootholdY(ground, (int)rope.X), ground);
                Frame(game);
                Assert.IsFalse(view.OnBack, "off the rope it is put on the ground");
                Assert.IsNotNull(view.Ground, "on the player's floor");
                Assert.IsTrue(view.Teleport.Playing, "the burst starts when it is put down");
                Assert.AreEqual(mover.X - PetFollow.SideGap, view.X, 0.01f, "beside him on the floor");
                for (int i = 0; i < 28; i++) Frame(game);
                Assert.IsTrue(view.Teleport.Playing, "still on at 448 ms");
                Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "off at 464 ms");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // Casting Teleport while the player hangs on a rope is a true teleport, like stepping off it (T-20261214104050): the pet on his back
    // is put beside him on the landing ground and the burst starts once.
    [TestMethod]
    public void PetTeleportEffect_PlaysOnTeleportCastFromARope()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var rope = game.GameMap.Ladders.First(l => !l.Ladder);
                mover.X = rope.X;
                mover.Y = (rope.Y1 + rope.Y2) / 2;
                mover.Climb = rope;
                mover.Ground = null;
                mover.ClimbMoving = false;
                mover.FacingRight = true;
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Assert.IsTrue(view.OnBack, "the pet rides on his back on the rope");
                Assert.IsFalse(view.Teleport.Playing, "equipping on the rope is not a teleport");
                var teleport = Field<Dictionary<int, WzSkillData>>(game, "_wzSkills")[WzSkillData.Teleport];
                TestGame.Set(game, "_upNow", false);
                TestGame.Set(game, "_downNow", true);
                TestGame.Set(game, "_dirNow", 0);
                Call(game, "CastTeleport", teleport);
                Assert.IsNull(mover.Climb, "the cast left the rope");
                Frame(game);
                Assert.IsFalse(view.OnBack, "off the rope it is put on the landing ground");
                Assert.AreSame(mover.Ground, view.Ground, "on his landing ground");
                Assert.AreEqual(mover.X - PetFollow.SideGap, view.X, 0.01f, "beside him on the landing ground");
                Assert.IsTrue(view.Teleport.Playing, "the cast starts the burst");
                for (int i = 0; i < 28; i++) Frame(game);
                Assert.IsTrue(view.Teleport.Playing, "still on at 448 ms");
                Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "off at 464 ms");
                for (int i = 0; i < 10; i++) Frame(game);
                Assert.IsFalse(view.Teleport.Playing, "it plays once, not again");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // A respawn is a true teleport: the equipped pet is put on the map's spawn ground beside the player and its burst starts
    // (T-20261214104050).
    [TestMethod]
    public void PetTeleportEffect_PlaysOnRespawn()
    {
        const int pet = 5002197;
        string dir = NewData(1000000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var oldGround = SceneMath.GroundBelow(game.GameMap.Footholds, 700, 274)!;
                mover.Land(700, SceneMath.FootholdY(oldGround, 700), oldGround);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Assert.AreSame(oldGround, view.Ground, "it stood on his 700 spot");
                Call(game, "Die");
                Call(game, "Revive");
                Assert.AreEqual((float)game.GameMap.Info.SpawnX, mover.X, 0.01f, "the revive put him at the map's spawn");
                Assert.AreEqual(mover.X - PetFollow.SideGap, view.X, 0.01f, "the pet is beside him");
                Assert.IsNotNull(view.Ground, "on a ground");
                Assert.AreSame(mover.Ground, view.Ground, "on his new ground");
                Assert.AreNotSame(oldGround, view.Ground, "not the ground it stood on before");
                Assert.AreEqual(SceneMath.FootholdY(view.Ground!, (int)view.X), (int)view.Y, "its feet are on that ground");
                Assert.IsTrue(view.Teleport.Playing, "the respawn plays the burst");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The player's Teleport landing (T-20261214104050): a pet on his new floor is not put down; it walks to its spot with no burst.
    [TestMethod]
    public void PetAfterThePlayersTeleport_SameGround_WalksWithoutPlacingOrBurst()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var ground = SceneMath.GroundBelow(game.GameMap.Footholds, 500, 215)!;
                mover.Land(500, SceneMath.FootholdY(ground, 500), ground);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Assert.AreEqual(460f, view.X, 0.01f, "beside him on the 215 floor");
                Assert.IsFalse(view.Teleport.Playing, "no burst");
                var left = SceneMath.GroundBelow(game.GameMap.Footholds, 350, 215)!;
                mover.Land(350, SceneMath.FootholdY(left, 350), left); // his Teleport lands 150 px left on the same floor
                Frame(game);
                Assert.AreEqual("move", view.Action, "it walks toward him");
                Assert.IsTrue(view.X > 455f && view.X < 460f, "it starts walking from its old spot, not put at 310");
                Assert.IsFalse(view.Teleport.Playing, "no burst");
                for (int i = 0; i < 120 && view.X > mover.X - PetFollow.SideGap + 0.01f; i++)
                {
                    Frame(game);
                    Assert.IsFalse(view.Teleport.Playing, "no burst while it walks");
                }
                for (int i = 0; i < 10; i++) Frame(game);
                Assert.AreEqual(mover.X - PetFollow.SideGap, view.X, 0.01f, "it walked to its spot beside him");
                Assert.AreEqual("stand0", view.Action, "and stands again");
                Assert.IsFalse(view.Teleport.Playing, "nothing put it down");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The player's Teleport to another floor (T-20261214104050): the pet is not put beside him, wears no burst, and keeps jumping toward his
    // platform after every landing (T-20261214230020).
    [TestMethod]
    public void PetAfterThePlayersTeleport_AcrossGround_KeepsTryingWithoutPlacingOrBurst()
    {
        const int pet = 5002197;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var ground = SceneMath.GroundBelow(game.GameMap.Footholds, 231, 155)!;
                mover.Land(231, SceneMath.FootholdY(ground, 231), ground);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                Assert.AreEqual(191f, view.X, 0.01f, "beside him on the 155 floor");
                Assert.IsFalse(view.Teleport.Playing, "no burst");
                var upper = SceneMath.GroundBelow(game.GameMap.Footholds, 231, -85)!;
                mover.Land(231, SceneMath.FootholdY(upper, 231), upper); // his Teleport lands on the -85 floor
                int jumps = 0, landings = 0;
                bool onGround = view.Ground != null;
                for (int i = 0; i < 240; i++)
                {
                    Frame(game);
                    Assert.IsFalse(view.Teleport.Playing, "his Teleport does not play the pet's burst");
                    Assert.IsTrue(view.Y > -84f, "it is never put on his -85 floor");
                    if (i == 0) Assert.IsTrue(view.Y > 154f, "first frame after his Teleport: still at its 155 take-off");
                    if (onGround && view.Ground == null) jumps++;
                    if (!onGround && view.Ground != null) landings++;
                    onGround = view.Ground != null;
                }
                Assert.IsTrue(jumps >= 2, "it keeps jumping toward his platform");
                Assert.IsTrue(landings >= 2, "every attempt comes back down");
                Assert.AreEqual(231f, mover.X, 0.01f, "he did not move");
                Assert.AreEqual(-85, (int)mover.Y, "he did not move");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The pet on the player's right below the stairs (T-20261212142949 round 2, P0-1, T-20261214230020): 1010000's 155 floor ends at 309
    // on a cliff, so the second pet's spot (310) is one pixel past it. Its jump heads for his x, rises over the cliff's top and comes
    // down on the 155 floor; the old aim at its own spot made it come down on the 215 floor and hop there forever.
    [TestMethod]
    public void TheSecondPetClimbsTheStairsInsteadOfHoppingAtTheCliff()
    {
        const int first = 5002197, second = 5002561;
        string dir = NewData(1010000);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var mover = Field<PlayerMover>(game, "_mover");
                var pets = Field<List<PetView>>(game, "_pets");
                var start = SceneMath.GroundBelow(game.GameMap.Footholds, 360, 215)!;
                mover.Land(360, SceneMath.FootholdY(start, 360), start);
                foreach (int id in new[] { first, second })
                {
                    Assert.IsTrue(Inventory.Add(chara, "cash", id, 1));
                    Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                }
                Frame(game);
                var right = pets.Single(p => p.Index == 1);
                Call(game, "RecoverPets"); // beside him on the 215 floor: 400 for the second pet, 320 for the first
                for (int i = 0; i < 20; i++) Frame(game);
                Assert.AreEqual(400f, right.X, 0.01f, "the second pet starts on the 215 floor, 40 px to his right");
                Assert.AreEqual(215, SceneMath.FootholdY(right.Ground!, (int)right.X));

                // He goes up the stair (his feet move as a Teleport's land does) and stands at the end of the 155 floor.
                var up = SceneMath.GroundBelow(game.GameMap.Footholds, 270, 155)!;
                mover.Land(270, SceneMath.FootholdY(up, 270), up);
                bool jumped = false;
                for (int i = 0; i < 240 && !(jumped && right.Action == "stand0"); i++)
                {
                    Frame(game);
                    jumped |= right.Action == "jump";
                }
                Assert.IsTrue(jumped, "it jumped up to him, it was not put there");
                Assert.AreEqual("stand0", right.Action, "it is not hopping in place at the cliff");
                Assert.AreEqual(155, SceneMath.FootholdY(right.Ground!, (int)right.X), "it stands on the 155 floor, not on the 215 one");
                Assert.AreEqual(mover.Y, right.Y, 0.01f, "its feet are on his step");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // A standing pet turns on its own now and then (T-20261214104049, A3): the gap has to be counted by the pet itself, so the player
    // stands still and the pet is stepped 372 frames (6.2 s at 1/60 s). A gap that never runs out leaves no turn; a gap outside the
    // 2.5 to 6 s of PetFollow starts it on the wrong frame. The step is the pet's own Update(1f / 60), the same entry the world calls
    // every frame, so what is under test is the counting and the flip inside Stand, not the whole update loop; the rest of this file
    // steps the world with Frame, which is 16 ms a frame (372 of those would be 5.95 s and miss the 6 s end).
    [TestMethod]
    public void AStandingPetTurnsByItselfAfterTwoAndAHalfToSixSeconds()
    {
        const int pet = 5002197;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                Call(game, "Spawn");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var pets = Field<List<PetView>>(game, "_pets");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Frame(game);
                var view = pets.Single(p => p.Slot == 0);
                for (int i = 0; i < 20; i++) Frame(game); // it walks the last few px onto its spot
                Call(game, "RecoverPets"); // put beside him again with a whole gap to its turn, the way a new map puts a pet down
                Assert.AreEqual("stand0", view.Action, "it stands and waits for its turn");
                int turned = -1;
                for (int i = 0; i < 372; i++)
                {
                    view.Update(1f / 60);
                    if (turned < 0 && view.Action == "stand1") turned = i;
                }
                Assert.IsTrue(turned >= 149 && turned <= 360, $"the turn came on frame {turned}: 2.5 s to 6 s of standing is frame 149 to 360");
                for (int i = 0; i < 60 && view.Action == "stand1"; i++) view.Update(1f / 60);
                Assert.AreEqual("stand0", view.Action, "the turn played through: back to the standing loop");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetPotionsRegisterFromTheBagDrinkAndStopAtTheirOwnRules()
    {
        const int pet = 5002197;
        const int red = ItemData.RedPotion, blue = ItemData.BluePotion, elixir = ItemData.PowerElixir;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "use", elixir, 3));
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                int petUid = chara.CashPieces!.Last().Uid;
                Assert.IsTrue(PetEquipment.Wear(chara, petUid));
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                Call(game, "SyncLayers", (object?)null);
                void ClickBox(bool hp, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", 500 + (hp ? 236 : 295) + 10, 162 + 306 + 10);
                    Call(game, "SyncLayers", (object?)null);
                }
                long maxHp = (long)Call(game, "MaxHpNow")!, maxMp = (long)Call(game, "MaxMpNow")!;
                chara.PetHpThreshold = 50;
                chara.PetMpThreshold = 50;

                // A red potion dragged out of the USE bag onto the HP box registers there and costs no bottle.
                hand.Click(chara, "use", red, items, 0, 0, 1000, chara.UseOrder!.IndexOf(red));
                ClickBox(true, 1000);
                Assert.AreEqual(red, chara.PetHpPotion);
                Assert.AreEqual(0, chara.PetMpPotion, "the MP box stays empty");
                Assert.AreEqual(20, Inventory.Count(chara, "use", red), "registering costs no bottle");
                Assert.IsTrue(hand.Empty);

                // A blue potion on the HP box refuses and stays in hand; on the MP box it registers.
                hand.Click(chara, "use", blue, items, 0, 0, 2000, chara.UseOrder!.IndexOf(blue));
                ClickBox(true, 2000);
                Assert.AreEqual(red, chara.PetHpPotion, "a blue potion is no HP potion");
                Assert.AreEqual(blue, hand.Id, "the refused potion stays in hand");
                ClickBox(false, 2100);
                Assert.AreEqual(blue, chara.PetMpPotion);
                Assert.IsTrue(hand.Empty);

                // Below both thresholds: two different potions go in the same frame, each with its own bottle.
                chara.Hp = maxHp / 4;
                chara.Mp = maxMp / 4;
                TestGame.Set(game, "_timeMs", 10_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(maxHp / 4 + 50, chara.Hp);
                Assert.AreEqual(maxMp / 4 + 100, chara.Mp);
                Assert.AreEqual(19, Inventory.Count(chara, "use", red));
                Assert.AreEqual(9, Inventory.Count(chara, "use", blue));

                // Half a second later the potions keep their second: nothing is drunk.
                chara.Hp = maxHp / 4;
                chara.Mp = maxMp / 4;
                TestGame.Set(game, "_timeMs", 10_500d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(maxHp / 4, chara.Hp, "the red potion waits out its second");
                Assert.AreEqual(19, Inventory.Count(chara, "use", red));
                Assert.AreEqual(9, Inventory.Count(chara, "use", blue));

                // One second after the drink both go again: the two cooldowns are apart.
                TestGame.Set(game, "_timeMs", 11_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(18, Inventory.Count(chara, "use", red));
                Assert.AreEqual(8, Inventory.Count(chara, "use", blue));

                // Replacement through the real drop path: a Power Elixir dragged from the bag onto the HP box (which already holds the
                // red potion) registers there, costs no bottle and is not read as the second click of a double click.
                hand.Click(chara, "use", elixir, items, 0, 0, 12_000, chara.UseOrder!.IndexOf(elixir));
                ClickBox(true, 12_000);
                Assert.AreEqual(elixir, chara.PetHpPotion, "the elixir replaced the red potion on the HP box");
                Assert.AreEqual(3, Inventory.Count(chara, "use", elixir), "replacing costs no bottle");
                Assert.IsTrue(hand.Empty);

                // One Power Elixir in both boxes: a single bottle for the two pools (they share its second), and it raises both.
                Assert.IsTrue(PetPotion.Register(chara, false, items[elixir])); // the HP box took it through the drop above
                chara.Hp = maxHp / 4;
                chara.Mp = maxMp / 4;
                TestGame.Set(game, "_timeMs", 20_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(2, Inventory.Count(chara, "use", elixir), "one bottle for the two boxes");
                Assert.IsTrue(chara.Hp > maxHp / 4, "the elixir raised HP");
                Assert.IsTrue(chara.Mp > maxMp / 4, "the elixir raised MP");

                // Out of elixir: the tick clears both boxes, nothing is drunk and nothing switches to another potion.
                Assert.IsTrue(Inventory.Remove(chara, "use", elixir, Inventory.Count(chara, "use", elixir)));
                chara.Hp = maxHp / 4;
                TestGame.Set(game, "_timeMs", 30_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(0, chara.PetHpPotion, "the exhausted potion leaves the HP box");
                Assert.AreEqual(0, chara.PetMpPotion, "the exhausted potion leaves the MP box");
                Assert.AreEqual(maxHp / 4, chara.Hp, "nothing is drunk and nothing else is picked");
                // Putting a bottle back does not register it again.
                Assert.IsTrue(Inventory.Add(chara, "use", elixir, 1));
                TestGame.Set(game, "_timeMs", 31_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(0, chara.PetHpPotion, "a refilled bottle does not register again");
                Assert.AreEqual(0, chara.PetMpPotion);
                Assert.AreEqual(1, Inventory.Count(chara, "use", elixir), "the refilled bottle stays in the bag");

                // No pet out: nothing drinks, even with a potion registered and in the bag.
                Assert.IsTrue(PetPotion.Register(chara, true, items[red]));
                Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
                chara.Hp = maxHp / 4;
                TestGame.Set(game, "_timeMs", 40_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(maxHp / 4, chara.Hp);
                Assert.AreEqual(18, Inventory.Count(chara, "use", red), "no bottle is used");

                // A dead character drinks nothing; back alive the pet drinks again.
                Assert.IsTrue(PetEquipment.Wear(chara, petUid));
                var death = Field<CombatSession>(game, "_combat").Death;
                death.Die(0, 0);
                chara.Hp = maxHp / 4;
                TestGame.Set(game, "_timeMs", 50_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(maxHp / 4, chara.Hp, "a dead character drinks nothing");
                death.Revive();
                TestGame.Set(game, "_timeMs", 51_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(maxHp / 4 + 50, chara.Hp, "back alive the pet drinks again");

                // A blue potion on the MP box for the double click below.
                Assert.IsTrue(PetPotion.Register(chara, false, items[blue]));

                // A double click on the HP box clears it; the bag and the MP box keep their state.
                ClickBox(true, 60_000);
                ClickBox(true, 60_100);
                Assert.AreEqual(0, chara.PetHpPotion, "the double click cleared the HP box");
                Assert.AreEqual(blue, chara.PetMpPotion, "the MP box stays registered");
                Assert.AreEqual(17, Inventory.Count(chara, "use", red), "clearing costs no bottle");

                // The registrations and the thresholds survive a save and a reload.
                Assert.IsTrue(PetPotion.Register(chara, true, items[red]));
                Call(game, "SaveChara");
                var reloaded = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(red, reloaded.PetHpPotion);
                Assert.AreEqual(blue, reloaded.PetMpPotion);
                Assert.AreEqual(50, reloaded.PetHpThreshold, "the thresholds ride along");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetPotionDrinkingTheLastBottleClearsBothBoxes()
    {
        const int pet = 5002197, elixir = ItemData.PowerElixir;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                Assert.IsTrue(Inventory.Add(chara, "use", elixir, 1));
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Assert.IsTrue(PetPotion.Register(chara, true, items[elixir]));
                Assert.IsTrue(PetPotion.Register(chara, false, items[elixir]));
                chara.PetHpThreshold = 50;
                chara.PetMpThreshold = 50;
                chara.Hp = (long)Call(game, "MaxHpNow")! / 4;
                chara.Mp = (long)Call(game, "MaxMpNow")! / 4;
                TestGame.Set(game, "_timeMs", 10_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(0, Inventory.Count(chara, "use", elixir), "the pet drank the last bottle");
                Assert.AreEqual(0, chara.PetHpPotion, "the empty HP potion clears its box");
                Assert.AreEqual(0, chara.PetMpPotion, "the empty MP potion clears its box");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetPotionTickClearsAnExhaustedBoxWithoutPuttingDownTheHand()
    {
        const int pet = 5002197, red = ItemData.RedPotion, elixir = ItemData.PowerElixir;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "use", red, 1));
                Assert.IsTrue(Inventory.Add(chara, "use", elixir, 1));
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Assert.IsTrue(PetPotion.Register(chara, true, items[red]));
                Assert.IsTrue(Inventory.Remove(chara, "use", red, Inventory.Count(chara, "use", red)));
                hand.Click(chara, "use", elixir, items, 0, 0, 1000, chara.UseOrder!.IndexOf(elixir));
                Assert.AreEqual(elixir, hand.Id, "the elixir is in the hand");
                chara.Hp = (long)Call(game, "MaxHpNow")!;
                chara.Mp = (long)Call(game, "MaxMpNow")!;
                TestGame.Set(game, "_timeMs", 2_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(0, chara.PetHpPotion, "the empty potion box is cleared");
                Assert.AreEqual(elixir, hand.Id, "the save leaves the carried item in the hand");
                Assert.IsFalse(hand.Empty, "the hand still carries the elixir");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetPotionPickupPutsBackAndCancelsWithoutUsingABottle()
    {
        const int pet = 5002197, red = ItemData.RedPotion;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                var scene = Field<Scene>(game, "_uiScene");
                Assert.IsTrue(Inventory.Add(chara, "use", red, 10));
                int bottles = Inventory.Count(chara, "use", red);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Assert.IsTrue(PetPotion.Register(chara, true, items[red]));
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 1);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                void Click(int x, int y, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", x, y);
                    Call(game, "SyncLayers", (object?)null);
                }
                void ClickBox(double time) => Click(500 + 236 + 10, 162 + 306 + 10, time);
                void ClickCell(int cell, double time) => Click(bag.X + 28 + cell % 4 * 46 + 10, bag.Y + 101 + cell / 4 * 46 + 10, time);

                // The first click takes the registration into the hand; the box and the bottles stay.
                ClickBox(1000);
                Assert.AreEqual(1, hand.PetPotionBox, "the HP registration is in the hand");
                Assert.AreEqual(red, Call(game, "HeldItemId"), "the cursor draws the carried potion");
                Assert.AreEqual(red, chara.PetHpPotion, "the box keeps its registration");
                Assert.AreEqual(bottles, Inventory.Count(chara, "use", red), "picking up costs no bottle");

                // Esc returns it to the box and keeps the registration.
                Frame(game, Keys.Escape);
                Assert.IsTrue(hand.Empty, "Esc puts the potion back");
                Assert.AreEqual(red, chara.PetHpPotion, "Esc keeps the registration");
                Assert.AreEqual(bottles, Inventory.Count(chara, "use", red));

                // A later click takes it again; a click on a bag cell drops the registration, not a bottle.
                ClickBox(2000);
                Assert.AreEqual(1, hand.PetPotionBox);
                ClickCell(0, 2100);
                Assert.IsTrue(hand.Empty, "the bag accepts the carried potion");
                Assert.AreEqual(0, chara.PetHpPotion, "the bag drop clears the registration");
                Assert.AreEqual(bottles, Inventory.Count(chara, "use", red), "the bag drop costs no bottle");

                // Register again, take it, and drop it outside the window into the world.
                Assert.IsTrue(PetPotion.Register(chara, true, items[red]));
                equip.Dirty = true;
                Call(game, "SyncLayers", (object?)null);
                ClickBox(3000);
                Assert.AreEqual(1, hand.PetPotionBox);
                Assert.IsNull(scene.TopAt(400, 400), "the drop point is empty UI");
                Click(400, 400, 3100);
                Assert.IsTrue(hand.Empty, "a world drop returns the hand");
                Assert.AreEqual(0, chara.PetHpPotion, "a world drop clears the registration");
                Assert.AreEqual(bottles, Inventory.Count(chara, "use", red), "the world drop costs no bottle");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetPotionDroppedOnAnEmptyEtcTabClearsItsRegistration()
    {
        const int pet = 5002197, red = ItemData.RedPotion;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "use", red, 10));
                int bottles = Inventory.Count(chara, "use", red);
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Assert.IsTrue(PetPotion.Register(chara, true, items[red]));
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                TestGame.Set(game, "_showInv", true);
                TestGame.Set(game, "_invTab", 2);
                Call(game, "SyncLayers", (object?)null);
                Point bag = Field<Point>(game, "_invPos");
                TestGame.Set(game, "_timeMs", 1000d);
                Call(game, "UpdateHudClick", 500 + 236 + 10, 162 + 306 + 10);
                Assert.AreEqual(1, hand.PetPotionBox, "the HP registration is in the hand");
                TestGame.Set(game, "_timeMs", 1100d);
                Call(game, "UpdateHudClick", bag.X + 28 + 10, bag.Y + 101 + 10);
                Assert.IsTrue(hand.Empty, "the empty ETC cell accepts the carried potion");
                Assert.AreEqual(0, chara.PetHpPotion, "the ETC cell clears the registration");
                Assert.AreEqual(bottles, Inventory.Count(chara, "use", red), "the ETC cell costs no bottle");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetPotionRefusedDropsInARowKeepTheRegisteredPotion()
    {
        const int pet = 5002197, red = ItemData.RedPotion, blue = ItemData.BluePotion;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var hand = Field<CarryHand>(game, "_hand");
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                equip.Pos = new Point(500, 162);
                Call(game, "SyncLayers", (object?)null);
                void ClickBox(bool hp, double time)
                {
                    TestGame.Set(game, "_timeMs", time);
                    Call(game, "UpdateHudClick", 500 + (hp ? 236 : 295) + 10, 162 + 306 + 10);
                    Call(game, "SyncLayers", (object?)null);
                }

                hand.Click(chara, "use", red, items, 0, 0, 1000, chara.UseOrder!.IndexOf(red));
                ClickBox(true, 1000);
                Assert.AreEqual(red, chara.PetHpPotion);
                Assert.IsTrue(hand.Empty);

                // A blue potion dropped twice in a row on the HP box: both drops refuse, and neither may count as the first click of
                // a double click (then the second would read as one and clear the red potion).
                hand.Click(chara, "use", blue, items, 0, 0, 2000, chara.UseOrder!.IndexOf(blue));
                ClickBox(true, 2000);
                ClickBox(true, 2100);
                Assert.AreEqual(red, chara.PetHpPotion, "two refused drops leave the HP box alone");
                Assert.AreEqual(blue, hand.Id, "the refused potion stays in hand");
                Assert.AreEqual(20, Inventory.Count(chara, "use", red), "no bottle is used");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void APotionInBothBoxesDrinksOneBottlePerSecond()
    {
        const int pet = 5002197, both = 9900201;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                // A potion that restores a little of both pools, so one bottle leaves both still under their thresholds: a cooldown
                // per pool would drink a second bottle in the same frame.
                items[both] = new ItemData { ItemId = both, Name = "DEMO both potion", Image = items[ItemData.RedPotion].Image, Hp = 10, Mp = 10, Price = 1 };
                Assert.IsTrue(Inventory.Add(chara, "cash", pet, 1));
                Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
                Assert.IsTrue(Inventory.Add(chara, "use", both, 5));
                Assert.IsTrue(PetPotion.Register(chara, true, items[both]));
                Assert.IsTrue(PetPotion.Register(chara, false, items[both]));
                long maxHp = (long)Call(game, "MaxHpNow")!, maxMp = (long)Call(game, "MaxMpNow")!;
                chara.PetHpThreshold = 50;
                chara.PetMpThreshold = 50;
                chara.Hp = maxHp / 4;
                chara.Mp = maxMp / 4;
                TestGame.Set(game, "_timeMs", 10_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(4, Inventory.Count(chara, "use", both), "one bottle for the two boxes, not one each");
                Assert.AreEqual(maxHp / 4 + 10, chara.Hp);
                Assert.AreEqual(maxMp / 4 + 10, chara.Mp);
                Assert.IsTrue(PetPotion.Under(chara, true, maxHp, maxMp), "one bottle leaves HP under its threshold");
                Assert.IsTrue(PetPotion.Under(chara, false, maxHp, maxMp), "one bottle leaves MP under its threshold");

                // The two boxes share that bottle's second; one second later both drink again.
                TestGame.Set(game, "_timeMs", 10_500d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(4, Inventory.Count(chara, "use", both), "the shared second holds both boxes");
                TestGame.Set(game, "_timeMs", 11_000d);
                Call(game, "PetPotionTick");
                Assert.AreEqual(3, Inventory.Count(chara, "use", both));
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void TipScrollUsesCurrentHoveredRowAndReleasesTheWheel()
    {
        const int longId = 9900001, wideId = 9900002, shortId = 9900003, wideOnlyId = 9900004;
        string dir = NewData();
        var holds = (Dictionary<(int, int), List<string>>)typeof(WorldMapUi)
            .GetField("_holds", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var scene = Field<Scene>(game, "_uiScene");
                var npcs = Field<Dictionary<int, NpcData>>(game, "_npcs");
                var idle = Field<Dictionary<int, IdleArt>>(game, "_npcIdle");
                var source = npcs.Values.First(n => n.StandDelays.Count > 0);
                var normalArt = game.LifeIdle(0, source.NpcId);
                var resources = Field<TextureResources>(game, "_resources");
                var gfx = Field<UiGfx>(game, "_gfx");
                foreach (string image in normalArt.Images) game.LoadTexture(image);
                using var huge = new Texture2D(game.GraphicsDevice, 1500, 850);
                var pixels = new Color[1500 * 850];
                for (int y = 0; y < 850; y++)
                    for (int x = 0; x < 1500; x++)
                        pixels[y * 1500 + x] = new Color((byte)(x * 255 / 1499), (byte)(y * 255 / 849), 120);
                huge.SetData(pixels);
                resources.Textures["test/life-huge.png"] = huge;
                using var wideOnly = new Texture2D(game.GraphicsDevice, 1500, 700);
                wideOnly.SetData(Enumerable.Repeat(Color.Coral, 1500 * 700).ToArray());
                resources.Textures["test/life-wide.png"] = wideOnly;
                foreach (int id in new[] { longId, wideId, shortId, wideOnlyId })
                    npcs[id] = new NpcData { NpcId = id, Name = id == longId ? "DEMO: A very long name that must wrap in the life tooltip without losing any words" : "DEMO short" };
                idle[longId] = normalArt;
                idle[shortId] = normalArt;
                idle[wideId] = new IdleArt(["test/life-huge.png"], [100], [new Origin(0, 0)]);
                idle[wideOnlyId] = new IdleArt(["test/life-wide.png"], [100], [new Origin(0, 0)]);
                holds[(0, longId)] = Enumerable.Range(0, 100).Select(i => $"Map {i:D3} with a long name that wraps onto another line").ToList();
                holds[(0, wideId)] = ["Wide map"];
                holds[(0, shortId)] = ["Short map"];
                holds[(0, wideOnlyId)] = ["Short map"];
                var host = new GameObject { Z = 50000 };
                GameObject Row(int x, int id)
                {
                    var row = new GameObject();
                    row.Add(new Rect(new Rectangle(x, 100, 80, 30)));
                    row.Add(new LifeStand { Game = game, Kind = 0, Id = id });
                    row.Add(new LifeTip());
                    host.AddChild(row);
                    return row;
                }
                var longRow = Row(100, longId);
                Row(600, longId); // the same tip on a second row: another object, the very same text
                var wideRow = Row(200, wideId);
                Row(300, shortId);
                var wideOnlyRow = Row(400, wideOnlyId);
                scene.Add(host);
                int wheel = 0;
                void FrameAt(int x, int y, int change = 0, bool shift = false)
                {
                    wheel += change;
                    var pp = game.GraphicsDevice.PresentationParameters;
                    var (bx, by, width, height) = SceneMath.BlitRect(pp.BackBufferWidth, pp.BackBufferHeight, MushTownGame.GameWidth, MushTownGame.GameHeight);
                    int mx = bx + x * width / MushTownGame.GameWidth, my = by + y * height / MushTownGame.GameHeight;
                    game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)),
                        () => shift ? new KeyboardState(Keys.LeftShift) : new KeyboardState(),
                        () => new MouseState(mx, my, wheel, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
                }
                FrameAt(110, 110);
                var scroll = game.TipScroll;
                var longTip = longRow.Get<LifeTip>()!;
                var longLayout = longTip.Measure(gfx);
                Assert.IsTrue(longLayout.Titles.Count > 1);
                Assert.IsTrue(longLayout.Rows.Count > 100);
                Assert.IsTrue(longLayout.Height > MushTownGame.GameHeight);
                Shot("long-start", longTip);
                int originalWheel = game.Input.Wheel;
                for (int i = 0; i < 4; i++) FrameAt(110, 110, -30);
                Assert.AreEqual(70, scroll.Y, "four small vertical deltas equal one full notch");
                Assert.AreEqual(originalWheel, game.Input.Wheel);
                for (int i = 0; i < 4; i++) FrameAt(110, 110, 30);
                Assert.AreEqual(0, scroll.Y);
                FrameAt(110, 110, -1); // less than one pixel remains on this row
                Assert.AreEqual(0, scroll.Y);
                FrameAt(210, 110, -1); // a new row must not inherit that remainder
                Assert.AreEqual(0, scroll.Y);
                FrameAt(110, 110, -1);
                Assert.AreEqual(0, scroll.Y, "switching rows clears the fractional remainder");
                FrameAt(500, 500);
                FrameAt(110, 110, -1);
                Assert.AreEqual(0, scroll.Y, "leaving clears the fractional remainder");
                FrameAt(310, 110, -1);
                Assert.AreEqual(originalWheel - 1, game.Input.Wheel, "wheel reaches the next short tip immediately");
                FrameAt(110, 110);
                originalWheel = game.Input.Wheel;
                FrameAt(110, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                Assert.AreEqual(originalWheel, game.Input.Wheel, "other wheel readers must see no movement");
                FrameAt(110, 110, -120 * 10);
                Assert.IsTrue(scroll.Y > 70 && scroll.Y < longLayout.Height - scroll.ViewHeight(longLayout.Size));
                Shot("long-middle", longTip);
                FrameAt(110, 110, -120 * 1000);
                Assert.AreEqual(longLayout.Height - scroll.ViewHeight(longLayout.Size), scroll.Y);
                Shot("long-end", longTip);
                FrameAt(110, 110, 120 * 1000);
                Assert.AreEqual(0, scroll.Y);
                FrameAt(110, 110, -120, true);
                Assert.AreEqual(originalWheel - 120, game.Input.Wheel, "horizontal wheel passes through when only height overflows");
                FrameAt(210, 110);
                var wideTip = wideRow.Get<LifeTip>()!;
                var wideLayout = wideTip.Measure(gfx);
                Assert.AreEqual(0, scroll.Y);
                Assert.IsTrue(wideLayout.Width > MushTownGame.GameWidth);
                Shot("wide-start", wideTip);
                int before = game.Input.Wheel;
                for (int i = 0; i < 4; i++) FrameAt(210, 110, -30, true);
                Assert.AreEqual(70, scroll.X, "four small horizontal deltas equal one full notch");
                Assert.AreEqual(before, game.Input.Wheel);
                for (int i = 0; i < 4; i++) FrameAt(210, 110, 30, true);
                Assert.AreEqual(0, scroll.X);
                FrameAt(210, 110, -1, true);
                FrameAt(410, 110, -1, true);
                Assert.AreEqual(0, scroll.X, "switching rows clears the horizontal remainder");
                FrameAt(500, 500);
                FrameAt(210, 110, -1, true);
                Assert.AreEqual(0, scroll.X, "leaving clears the horizontal remainder");
                FrameAt(500, 500);
                FrameAt(210, 110);
                FrameAt(210, 110, -120, true);
                Assert.AreEqual(70, scroll.X);
                Assert.AreEqual(before, game.Input.Wheel);
                Shot("wide-middle", wideTip);
                FrameAt(210, 110, -120 * 100, true);
                Assert.AreEqual(wideLayout.Width - MushTownGame.GameWidth, scroll.X);
                Shot("wide-end", wideTip);
                FrameAt(210, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                holds[(0, wideId)].Add("Changed content");
                FrameAt(210, 110);
                Assert.AreEqual(0, scroll.X);
                Assert.AreEqual(0, scroll.Y);
                FrameAt(110, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                var modal = new GameObject { Modal = true, Z = 60000 };
                modal.Add(new Rect(new Rectangle(600, 100, 100, 100)));
                scene.Add(modal);
                FrameAt(110, 110);
                Assert.AreEqual(0, scroll.Y);
                modal.Enabled = false;
                FrameAt(110, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                host.Enabled = false;
                FrameAt(110, 110);
                Assert.AreEqual(0, scroll.Y);
                host.Enabled = true;
                FrameAt(310, 110);
                Shot("short", scene.TopAt(310, 110)!.Get<LifeTip>()!);
                before = game.Input.Wheel;
                FrameAt(310, 110, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel);
                FrameAt(410, 110);
                var wideOnlyTip = wideOnlyRow.Get<LifeTip>()!;
                var wideOnlyLayout = wideOnlyTip.Measure(gfx);
                Assert.IsTrue(wideOnlyLayout.Height > 734 && wideOnlyLayout.Height <= MushTownGame.GameHeight);
                Assert.AreEqual(MushTownGame.GameHeight, scroll.ViewHeight(wideOnlyLayout.Size));
                Shot("wide-near-screen-start", wideOnlyTip);
                before = game.Input.Wheel;
                FrameAt(410, 110, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel, "vertical wheel passes through when only width overflows");
                Assert.AreEqual(0, scroll.Y);
                FrameAt(410, 110, -120, true);
                Assert.AreEqual(70, scroll.X);
                Assert.AreEqual(before - 120, game.Input.Wheel);
                Shot("wide-near-screen-middle", wideOnlyTip);
                FrameAt(410, 110, -120 * 100, true);
                Assert.AreEqual(wideOnlyLayout.Width - MushTownGame.GameWidth, scroll.X);
                Shot("wide-near-screen-end", wideOnlyTip);

                // Put the near-screen-height row over the real chat log. A normal
                // wheel reaches chat; Shift + wheel belongs to the wide tip.
                wideOnlyRow.Get<Rect>()!.Offset = new Point(50, 620);
                var chat = Field<ChatWindow>(game, "_chatWindow");
                for (int i = 0; i < 30; i++) chat.AddSystem($"Test line {i}");
                var chatLog = (ChatLog)typeof(ChatWindow).GetField("_log", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chat)!;
                TestGame.Call(chatLog, "FillVisible");
                TestGame.Call(chatLog, "WrapRows", gfx, 6);
                Assert.IsTrue(chatLog.Scrollable);
                FrameAt(60, 630);
                Assert.AreEqual(1f, chatLog.ScrollPos());
                FrameAt(60, 630, 120, true);
                Assert.AreEqual(1f, chatLog.ScrollPos(), "chat does not move while the tip takes the wheel");
                FrameAt(60, 630, 120);
                Assert.IsTrue(chatLog.ScrollPos() < 1f, "chat gets the vertical wheel immediately");
                FrameAt(500, 500);
                Assert.AreEqual(0, scroll.X);
                Assert.AreEqual(0, scroll.Y);
                FrameAt(110, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                FrameAt(610, 110);
                Assert.AreEqual(0, scroll.Y, "the same text on another row starts at the top again");
                Assert.AreEqual(new Rectangle(0, 0, 2000, 1000), new TipAnchor().At(gfx, 2000, 1000));

                void Shot(string name, LifeTip tip)
                {
                    string? folder = Environment.GetEnvironmentVariable("MUSHTOWN_LIFETIP_SHOTS");
                    if (folder == null) return;
                    Directory.CreateDirectory(folder);
                    using var target = new RenderTarget2D(game.GraphicsDevice, MushTownGame.GameWidth, MushTownGame.GameHeight);
                    var old = game.GraphicsDevice.GetRenderTargets();
                    game.GraphicsDevice.SetRenderTarget(target);
                    game.GraphicsDevice.Clear(Color.CornflowerBlue);
                    gfx.Mouse = new Point(500, 250);
                    gfx.Sb.Begin(blendState: BlendState.NonPremultiplied);
                    tip.DrawAt(gfx, new TipAnchor(), scroll);
                    gfx.Sb.End();
                    game.GraphicsDevice.SetRenderTargets(old);
                    using var stream = File.Create(Path.Combine(folder, name + ".png"));
                    target.SaveAsPng(stream, target.Width, target.Height);
                }
            }
            finally { game.ExitSession(); }
        }
        finally
        {
            holds.Remove((0, longId)); holds.Remove((0, wideId)); holds.Remove((0, shortId)); holds.Remove((0, wideOnlyId));
            Directory.Delete(dir, true);
        }
    }

    [TestMethod]
    public void ItemTipScrollCoversGearSetSymbolAndPlainTips()
    {
        const int plainId = 9900101, wideId = 9900102, potionId = 2000005, symbolId = 1712001;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var scene = Field<Scene>(game, "_uiScene");
                var items = Field<Dictionary<int, ItemData>>(game, "_items");
                var gfx = Field<UiGfx>(game, "_gfx");
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var scroll = game.TipScroll;
                var tips = game.TipLayer;
                string Long() => string.Join(" ", Enumerable.Repeat("A long description that must stay readable in full through the tooltip scroll.", 40));
                // A long description on the worn hat: the gear tip grows past the screen, and the set pane keeps it three columns.
                var hat = items[1004230];
                string hatDesc = hat.Desc;
                string symbolDesc = items[symbolId].Desc;
                hat.Desc = Long();
                items[plainId] = new ItemData { ItemId = plainId, Name = "DEMO long description", Image = hat.Image, Desc = Long(), Price = 1 };
                items[wideId] = new ItemData { ItemId = wideId, Name = "DEMO " + string.Join(" ", Enumerable.Repeat("wide", 60)), Image = hat.Image, Price = 1 };
                var piece = chara.NewPiece(1004230, EquipDefaults.Defaults(hat, new Random(7))); // a second hat in the bag: the worn one is its second frame
                var symbol = new ArcaneSymbolSlot { ItemId = symbolId, Level = 5, Exp = 3 };
                var host = new GameObject { Z = 50000 };
                void Cell(int x, Component tip)
                {
                    var cell = new GameObject();
                    cell.Add(new Rect(new Rectangle(x, 100, 40, 40)));
                    cell.Add(tip);
                    host.AddChild(cell);
                }
                Cell(100, new ItemTip(() => 1004230, () => piece));
                Cell(200, new ItemTip(() => plainId));
                Cell(300, new ItemTip(() => wideId));
                Cell(400, new SymbolTip(symbol));
                Cell(500, new ItemTip(() => potionId));
                scene.Add(host);
                int wheel = 0;
                void FrameAt(int x, int y, int change = 0, bool shift = false, Keys key = Keys.None)
                {
                    wheel += change;
                    var pp = game.GraphicsDevice.PresentationParameters;
                    var (bx, by, width, height) = SceneMath.BlitRect(pp.BackBufferWidth, pp.BackBufferHeight, MushTownGame.GameWidth, MushTownGame.GameHeight);
                    int mx = bx + x * width / MushTownGame.GameWidth, my = by + y * height / MushTownGame.GameHeight;
                    game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)),
                        () => key != Keys.None ? new KeyboardState(key) : shift ? new KeyboardState(Keys.LeftShift) : new KeyboardState(),
                        () => new MouseState(mx, my, wheel, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
                }
                TipSize SizeAt(int x, int y) => tips.SizeOf(gfx, scene.TopAt(x, y)!.Get<ItemTip>()!)!.Value;
                void Shot(string name, int x, int y) => SaveTipShot(game, scene, gfx, tips, name, x, y);

                // The gear tip: three columns (the piece, the worn hat, the set), taller than the screen. They scroll as one row.
                FrameAt(120, 120);
                var gear = SizeAt(120, 120);
                Assert.IsTrue(gear.Height > MushTownGame.GameHeight);
                Assert.AreEqual(MushTownGame.GameHeight - 34, scroll.ViewHeight(gear));
                Assert.IsTrue(gear.Width > 900 && gear.Width < MushTownGame.GameWidth, "three columns fit the width");
                Shot("gear3-start", 120, 120);
                int before = game.Input.Wheel;
                for (int i = 0; i < 4; i++) FrameAt(120, 120, -30);
                Assert.AreEqual(70, scroll.Y, "four small vertical deltas equal one full notch");
                Assert.AreEqual(before, game.Input.Wheel, "the world and the panels see no wheel while the tip takes it");
                FrameAt(120, 120, -120 * 3);
                Assert.IsTrue(scroll.Y > 70 && scroll.Y < gear.Height - scroll.ViewHeight(gear));
                Shot("gear3-middle", 120, 120);
                FrameAt(120, 120, -120 * 1000);
                Assert.AreEqual(gear.Height - scroll.ViewHeight(gear), scroll.Y, "the last line is reachable");
                Shot("gear3-end", 120, 120);
                before = game.Input.Wheel;
                FrameAt(120, 120, -120, true);
                Assert.AreEqual(before - 120, game.Input.Wheel, "a three column tip fits the width: Shift + wheel passes through");
                Assert.AreEqual(0, scroll.X);
                FrameAt(120, 120, 120 * 1000);
                Assert.AreEqual(0, scroll.Y);

                // The plain item: a long description makes it tall; switching cells starts again at the top.
                FrameAt(220, 120);
                Assert.AreEqual(0, scroll.Y, "another cell starts at the top");
                var plain = SizeAt(220, 120);
                Assert.IsTrue(plain.Height > MushTownGame.GameHeight);
                FrameAt(220, 120, -120);
                Assert.AreEqual(70, scroll.Y);
                FrameAt(220, 120, -120 * 1000);
                Assert.AreEqual(plain.Height - scroll.ViewHeight(plain), scroll.Y);
                Shot("plain-end", 220, 120);
                FrameAt(220, 120, 120 * 1000);
                Shot("plain-start", 220, 120);

                // A long name makes a plain item wider than the screen: only Shift + wheel moves it, the vertical wheel passes.
                FrameAt(320, 120);
                Assert.AreEqual(0, scroll.Y);
                var wide = SizeAt(320, 120);
                Assert.IsTrue(wide.Width > MushTownGame.GameWidth);
                Assert.IsTrue(wide.Height <= MushTownGame.GameHeight);
                before = game.Input.Wheel;
                FrameAt(320, 120, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel, "the vertical wheel passes when only the width overflows");
                Assert.AreEqual(0, scroll.Y);
                Shot("wide-start", 320, 120);
                FrameAt(320, 120, -120, true);
                Assert.AreEqual(70, scroll.X);
                Shot("wide-middle", 320, 120);
                FrameAt(320, 120, -120 * 1000, true);
                Assert.AreEqual(wide.Width - MushTownGame.GameWidth, scroll.X, "the last column of text is reachable");
                Shot("wide-end", 320, 120);
                FrameAt(320, 120, 120 * 1000, true);
                Assert.AreEqual(0, scroll.X);

                // The Arcane Symbol: the real description fits, so its wheel passes; a longer one scrolls the same way.
                FrameAt(420, 120);
                Assert.AreEqual(0, scroll.Y);
                before = game.Input.Wheel;
                FrameAt(420, 120, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel, "a short rune tip leaves the wheel to the world");
                Assert.AreEqual(0, scroll.Y);
                Shot("symbol-short", 420, 120);
                items[symbolId].Desc = Long();
                FrameAt(420, 120, -120);
                Assert.AreEqual(70, scroll.Y, "a long rune tip scrolls");
                Shot("symbol-tall", 420, 120);
                var rune = tips.Owner!.Get<EquipTip>()!.MeasureSymbol(gfx, items[symbolId], symbol).Size;
                FrameAt(420, 120, -120 * 1000);
                Assert.AreEqual(rune.Height - scroll.ViewHeight(rune), scroll.Y, "the last line of the rune description is reachable");
                Shot("symbol-end", 420, 120);
                items[symbolId].Desc = symbolDesc;

                // A short item tip is unchanged: no box, and the wheel reaches the world.
                FrameAt(520, 120);
                Assert.AreEqual(0, scroll.Y);
                before = game.Input.Wheel;
                FrameAt(520, 120, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel, "a short item tip leaves the wheel to the world");
                Assert.AreEqual(0, scroll.Y);
                Shot("plain-short", 520, 120);

                // Nothing under the mouse: both offsets go back to the start.
                FrameAt(120, 120, -120);
                Assert.AreEqual(70, scroll.Y);
                FrameAt(700, 400);
                Assert.AreEqual(0, scroll.X);
                Assert.AreEqual(0, scroll.Y);

                // Esc closes one layer: the offset goes back to the start with it, so the next tip of that layer opens at the top.
                FrameAt(120, 120, -120);
                Assert.AreEqual(70, scroll.Y);
                FrameAt(120, 120, 0, false, Keys.Escape);
                Assert.AreEqual(0, scroll.Y, "closing the layer starts the tip at the top again");

                hat.Desc = hatDesc;
                items.Remove(plainId);
                items.Remove(wideId);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void SkillAndNodeTipScrollCoversLongTextLockedAndUsableNodes()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var scene = Field<Scene>(game, "_uiScene");
                var gfx = Field<UiGfx>(game, "_gfx");
                var icon = Field<Dictionary<int, WzSkillData>>(game, "_wzSkills").Values.First(w => w.Icon != "").Icon;
                foreach (string art in new[] { icon, "ui/skill_tip_iconbg.png", "ui/skill_tip_dotw.png", "ui/skill_tip_dotc.png", "ui/skill_tip_dote.png" }) game.LoadTexture(art);
                var scroll = game.TipScroll;
                var tips = game.TipLayer;
                var anchor = tips.Owner!.Get<TipAnchor>()!;
                string Long(int times) => string.Join(" ", Enumerable.Repeat("A long sentence that must stay readable in full through the tooltip scroll.", times));
                // A skill with a long title, a long description, a milestone row wider than the screen and many effect rows.
                var longView = new SkillView("Skill " + string.Join(" ", Enumerable.Repeat("title", 40)), icon, 30, 15, new[] { Long(30) },
                    Enumerable.Range(1, 25).Select(i => $"Effect {i}: " + Long(2)).ToList(), 1, false)
                {
                    Milestones = new[] { "Lv. 5 - " + Long(3), "Lv. 10 - Max Targets: +1" },
                };
                var shortView = new SkillView("Short skill", icon, 30, 15, new[] { "A short text." }, new[] { "MP Cost: 10." }, 2, false);
                var titleView = shortView with { Name = "Title " + string.Join(" ", Enumerable.Repeat("only", 80)) }; // only the title is long
                string next = "Next Rank: 2 V Points";
                var lockedNode = new VNode { Name = "Locked node", Desc = "never shown", LockedDesc = Long(60) };
                var plainNode = new VNode { Name = "Plain node " + string.Join(" ", Enumerable.Repeat("name", 50)), Desc = Long(60) };
                var skillNode = new VNode { Name = "Skill node" };
                var host = new GameObject { Z = 50000 };
                void Cell(int x, params Component[] tip)
                {
                    var cell = new GameObject();
                    cell.Add(new Rect(new Rectangle(x, 100, 40, 40)));
                    foreach (var one in tip) cell.Add(one);
                    host.AddChild(cell);
                }
                Cell(100, new SkillTip(() => longView));
                Cell(200, new SkillTip(() => shortView));
                Cell(300, new SkillTip(() => longView)); // another cell, the very same text
                Cell(400, new SkillTip(() => titleView));
                Cell(500, new NodeTip(skillNode, () => next, () => false, () => longView with { Effect = longView.Effect.Take(20).ToList() })); // a usable skill node
                Cell(600, new NodeTip(lockedNode, () => next, () => true, () => longView)); // a locked node never shows the skill
                Cell(700, new NodeTip(plainNode, () => next, () => false, () => null)); // a node with no skill effect
                Cell(800, new NodeTip(new VNode { Name = "Short node", Desc = "A short text." }, () => next, () => false, () => null));
                Cell(900, new ItemTip(() => 0), new SkillTip(() => longView)); // a quick slot cell: an empty item tip and a skill tip
                scene.Add(host);
                int wheel = 0;
                void FrameAt(int x, int y, int change = 0, bool shift = false)
                {
                    wheel += change;
                    var pp = game.GraphicsDevice.PresentationParameters;
                    var (bx, by, width, height) = SceneMath.BlitRect(pp.BackBufferWidth, pp.BackBufferHeight, MushTownGame.GameWidth, MushTownGame.GameHeight);
                    int mx = bx + x * width / MushTownGame.GameWidth, my = by + y * height / MushTownGame.GameHeight;
                    game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)),
                        () => shift ? new KeyboardState(Keys.LeftShift) : new KeyboardState(),
                        () => new MouseState(mx, my, wheel, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
                }
                TipSize SizeAt(int x)
                {
                    var hit = scene.TopAt(x + 10, 110)!;
                    return hit.Get<SkillTip>() is { } skill ? skill.Layout(gfx)!.Size : hit.Get<NodeTip>()!.Layout(gfx).Size;
                }
                void Shot(string name, int x) => SaveTipShot(game, scene, gfx, tips, name, x + 10, 110);
                int before;

                // A long skill tip is taller and wider than the screen: both wheels move it, and nothing under it sees the wheel.
                FrameAt(110, 110);
                var tall = SizeAt(100);
                Assert.IsTrue(tall.Height > MushTownGame.GameHeight, $"height {tall.Height}");
                Assert.IsTrue(tall.Width > MushTownGame.GameWidth, $"width {tall.Width}");
                Shot("skill-start", 100);
                before = game.Input.Wheel;
                for (int i = 0; i < 4; i++) FrameAt(110, 110, -30);
                Assert.AreEqual(70, scroll.Y, "four small vertical deltas equal one full notch");
                Assert.AreEqual(before, game.Input.Wheel, "the world and the panels see no wheel while the tip takes it");
                for (int i = 0; i < 4; i++) FrameAt(110, 110, -30, true);
                Assert.AreEqual(70, scroll.X, "four small horizontal deltas equal one full notch");
                Assert.AreEqual(70, scroll.Y, "Shift + wheel does not move the other axis");
                Assert.AreEqual(before, game.Input.Wheel);
                Shot("skill-middle", 100);
                FrameAt(110, 110, -120 * 1000);
                FrameAt(110, 110, -120 * 1000, true);
                Assert.AreEqual(tall.Height - scroll.ViewHeight(tall), scroll.Y, "the last row is reachable");
                Assert.AreEqual(tall.Width - MushTownGame.GameWidth, scroll.X, "the last column is reachable");
                Assert.AreEqual(MushTownGame.GameWidth, scroll.Box(gfx, anchor, tall).Right, "the right edge of the box reaches the screen edge: no text is lost");
                Assert.AreEqual(scroll.ViewHeight(tall), scroll.Box(gfx, anchor, tall).Bottom);
                Shot("skill-end", 100);
                FrameAt(110, 110, 120 * 1000);
                Assert.AreEqual(0, scroll.Y);
                Shot("skill-right", 100); // the top right: the end of the milestone row and the title

                // A changed content or another cell starts at the top left again, even with the same text.
                longView = longView with { Level = 16, Effect = longView.Effect.Append("Effect 26: one more row").ToList() };
                FrameAt(110, 110);
                Assert.AreEqual(0, scroll.X, "the content changed: the offset starts again");
                Assert.AreEqual(0, scroll.Y);
                FrameAt(110, 110, -120);
                FrameAt(110, 110, -120, true);
                Assert.AreEqual(70, scroll.Y);
                Assert.AreEqual(70, scroll.X);
                FrameAt(310, 110);
                Assert.AreEqual(0, scroll.X, "another cell with the same text starts again");
                Assert.AreEqual(0, scroll.Y);
                FrameAt(310, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                FrameAt(700, 600); // nothing under the mouse
                Assert.AreEqual(0, scroll.Y);

                // A short skill tip keeps the wheel for the world.
                FrameAt(210, 110);
                before = game.Input.Wheel;
                FrameAt(210, 110, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel);
                Assert.AreEqual(0, scroll.Y);
                var small = SizeAt(200);
                Assert.IsTrue(small.Width < MushTownGame.GameWidth && small.Height < MushTownGame.GameHeight);
                Shot("skill-short", 200);

                // A long title alone makes the tip wider than the screen, not taller: only Shift + wheel moves it.
                FrameAt(410, 110);
                var title = SizeAt(400);
                Assert.IsTrue(title.Width > MushTownGame.GameWidth && title.Height <= MushTownGame.GameHeight);
                before = game.Input.Wheel;
                FrameAt(410, 110, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel);
                FrameAt(410, 110, -120 * 1000, true);
                Assert.AreEqual(title.Width - MushTownGame.GameWidth, scroll.X);
                Assert.AreEqual(MushTownGame.GameWidth, scroll.Box(gfx, anchor, title).Right, "the whole title is reachable");
                Shot("skill-title-end", 400);

                // A usable node shows the skill tip with the next rank as its last row; a change of the rank starts the scroll again.
                FrameAt(510, 110);
                var usable = SizeAt(500);
                Assert.IsTrue(usable.Height > MushTownGame.GameHeight);
                FrameAt(510, 110, -120 * 1000);
                Assert.AreEqual(usable.Height - scroll.ViewHeight(usable), scroll.Y);
                Shot("node-usable-end", 500);
                next = "Next Rank: 3 V Points";
                FrameAt(510, 110);
                Assert.AreEqual(0, scroll.Y, "the node's rank changed: the offset starts again");
                Shot("node-usable-start", 500);
                FrameAt(510, 110, -120);
                Assert.AreEqual(70, scroll.Y);
                Shot("node-usable-middle", 500);

                // A locked node shows its desc_disabled text and no skill, however long.
                FrameAt(610, 110);
                Assert.AreEqual(0, scroll.Y);
                var locked = SizeAt(600);
                Assert.IsTrue(locked.Height > MushTownGame.GameHeight);
                FrameAt(610, 110, -120 * 1000);
                Assert.AreEqual(locked.Height - scroll.ViewHeight(locked), scroll.Y);
                Shot("node-locked-end", 600);
                FrameAt(610, 110, 120 * 1000);
                Shot("node-locked-start", 600);

                // A node with no skill effect: a long name makes it wider, its description taller.
                FrameAt(710, 110);
                var plain = SizeAt(700);
                Assert.IsTrue(plain.Width > MushTownGame.GameWidth && plain.Height > MushTownGame.GameHeight);
                FrameAt(710, 110, -120 * 1000);
                FrameAt(710, 110, -120 * 1000, true);
                Assert.AreEqual(plain.Width - MushTownGame.GameWidth, scroll.X);
                Assert.AreEqual(plain.Height - scroll.ViewHeight(plain), scroll.Y);
                Shot("node-plain-corner", 700); // the bottom right: only the end of the description's column is there, the text is on the left
                FrameAt(710, 110, 120 * 1000);
                Shot("node-plain-right", 700); // the top right: the end of the long name
                FrameAt(710, 110, 120 * 1000, true);
                Assert.AreEqual(0, scroll.X);
                FrameAt(710, 110, -120 * 1000);
                Assert.AreEqual(plain.Height - scroll.ViewHeight(plain), scroll.Y);
                Shot("node-plain-end", 700); // the bottom left: the end of the description and the Next Rank row

                // A short node tip keeps the wheel for the world and looks as before.
                FrameAt(810, 110);
                before = game.Input.Wheel;
                FrameAt(810, 110, -120);
                Assert.AreEqual(before - 120, game.Input.Wheel);
                Assert.AreEqual(0, scroll.Y);
                Shot("node-short", 800);

                // A quick slot cell carries an empty item tip and a skill tip: the item tip shows nothing, so the long skill tip takes the wheel.
                FrameAt(910, 110);
                Assert.AreEqual(0, scroll.Y);
                before = game.Input.Wheel;
                FrameAt(910, 110, -120);
                Assert.AreEqual(70, scroll.Y, "the skill tip scrolls although the cell also carries an item tip");
                Assert.AreEqual(before, game.Input.Wheel, "the wheel is taken");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // Draws the tip layer for the object at (x, y) into MUSHTOWN_TIP_SHOTS/<name>.png (nothing when the variable is not set).
    private static void SaveTipShot(MushTownGame game, Scene scene, UiGfx gfx, Tips tips, string name, int x, int y)
    {
        string? folder = Environment.GetEnvironmentVariable("MUSHTOWN_TIP_SHOTS");
        if (folder == null) return;
        Directory.CreateDirectory(folder);
        using var target = new RenderTarget2D(game.GraphicsDevice, MushTownGame.GameWidth, MushTownGame.GameHeight);
        var old = game.GraphicsDevice.GetRenderTargets();
        game.GraphicsDevice.SetRenderTarget(target);
        game.GraphicsDevice.Clear(Color.CornflowerBlue);
        gfx.Mouse = new Point(500, 250);
        gfx.Hovered = scene.TopAt(x, y);
        gfx.Sb.Begin(blendState: BlendState.NonPremultiplied);
        tips.Draw(gfx);
        gfx.Sb.End();
        game.GraphicsDevice.SetRenderTargets(old);
        using var stream = File.Create(Path.Combine(folder, name + ".png"));
        target.SaveAsPng(stream, target.Width, target.Height);
    }

    private sealed class LiveGame : MushTownGame
    {
        public LiveGame(string dataDir, bool host = false, ShotOptions? shot = null)
            : base(shot ?? new ShotOptions(), host, null, false, false, 0, dataDir) { }
        protected override void Update(GameTime gameTime) { }
        protected override void Draw(GameTime gameTime) { }
    }

    private static object? Call(MushTownGame game, string name, params object?[] args) =>
        typeof(MushTownGame).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(game, args);

    private static T Field<T>(MushTownGame game, string name) =>
        (T)typeof(MushTownGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(game)!;

    private static string Screen(MushTownGame game) => Field<object>(game, "_screen").ToString()!;

    private static string NewData(int map = SaveStore.StartMap, int x = 10, int y = 20)
    {
        string dir = Path.Combine(Path.GetTempPath(), "mushtown-live-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "TestMage", StatTables.FirePoisonMage);
        chara.Map = map;
        chara.X = x;
        chara.Y = y;
        store.Save(Path.Combine(dir, "saves.json"));
        GameSettings.Save(Path.Combine(dir, "settings.json"), settings => { settings.Bgm = 31; settings.Sfx = 43; });
        return dir;
    }

    private static LiveGame Open(string dataDir, bool host = false, ShotOptions? shot = null)
    {
        UiWindow.List.Clear();
        var game = new LiveGame(dataDir, host, shot);
        game.RunOneFrame();
        return game;
    }

    private static void Frame(LiveGame game, params Keys[] keys) =>
        game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)), () => new KeyboardState(keys), () => new MouseState());

    private static void FinishLoading(LiveGame game, bool firstEntry = true)
    {
        var resources = Field<TextureResources>(game, "_resources");
        var loader = resources.Loader!;
        if (firstEntry)
        {
            Assert.IsTrue(loader.BatchTotal > 0);
            Assert.AreEqual(0, loader.BatchDone);
        }
        Call(game, "UpdateLoading", 399f);
        Assert.AreEqual("Loading", Screen(game));
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (loader.BatchDone < loader.BatchTotal && timeout.Elapsed < TimeSpan.FromMinutes(3))
        {
            Call(game, "PerfPump");
            Thread.Yield();
        }
        Assert.AreEqual(loader.BatchTotal, loader.BatchDone, "entry textures did not upload");
        Assert.AreEqual("Loading", Screen(game));
        Call(game, "UpdateLoading", 1f);
        Assert.AreEqual("Game", Screen(game));
    }

    [TestMethod]
    public void PetShopCheckoutSavesSeparateCopiesAndReportsFailures()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                chara.Mesos = 3_000_000_000;
                var window = UiWindow.List.OfType<CashShopWindow>().Last();
                var catalog = Field<CashShopCatalog>(game, "_cashShop");
                var pet = catalog.Items.Single(i => i.Id == 5002197);
                var equip = catalog.Items.Single(i => i.Id == 1802771);
                void Buy(CashShopItem item)
                {
                    TestGame.Call(window, "OpenCheckout", item);
                    TestGame.Call(window, "BuySingle");
                }
                string Notice() => (string)typeof(CashShopWindow).GetField("_noticeText", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
                Buy(pet);
                Buy(pet);
                Buy(equip);
                var saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(950_000_000L, saved.Mesos);
                Assert.AreEqual(3, saved.CashPieces!.Count);
                Assert.AreEqual(3, saved.CashPieces.Select(p => p.Uid).Distinct().Count());
                Buy(pet);
                Assert.AreEqual("You don't have enough mesos.", Notice());
                Assert.AreEqual(950_000_000L, chara.Mesos);
                while (Inventory.CanAdd(chara, "cash", equip.Id, 1)) Assert.IsTrue(Inventory.Add(chara, "cash", equip.Id, 1));
                int count = chara.CashPieces!.Count;
                Buy(equip);
                Assert.AreEqual("Your bag is full.", Notice());
                Assert.AreEqual(950_000_000L, chara.Mesos);
                Assert.AreEqual(count, chara.CashPieces.Count);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetShopPurchasesKeepSeparateCellsAfterReopeningSession()
    {
        string dir = NewData();
        try
        {
            (int Uid, int ItemId, int Cell)[] purchased;
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    chara.Mesos = 3_000_000_000;
                    var window = UiWindow.List.OfType<CashShopWindow>().Last();
                    var catalog = Field<CashShopCatalog>(game, "_cashShop");
                    foreach (int id in new[] { 5002197, 5002197, 1802771, 1802771 })
                    {
                        TestGame.Call(window, "OpenCheckout", catalog.Items.Single(i => i.Id == id));
                        TestGame.Call(window, "BuySingle");
                    }
                    Assert.AreEqual(900_000_000L, chara.Mesos);
                    purchased = chara.CashPieces!.Select(p => (p.Uid, p.ItemId, p.Cell)).OrderBy(p => p.Uid).ToArray();
                    Assert.AreEqual(4, purchased.Length);
                    Assert.AreEqual(4, purchased.Select(p => p.Uid).Distinct().Count());
                    Assert.AreEqual(4, purchased.Select(p => p.Cell).Distinct().Count());
                }
                finally { game.ExitSession(); }
            }
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    Assert.AreEqual(900_000_000L, chara.Mesos);
                    var reopened = chara.CashPieces!.Select(p => (p.Uid, p.ItemId, p.Cell)).OrderBy(p => p.Uid).ToArray();
                    CollectionAssert.AreEqual(purchased, reopened);
                    foreach (var piece in reopened)
                        Assert.AreEqual(piece.Uid, Inventory.CashPieceAt(chara, piece.Cell)!.Uid);
                }
                finally { game.ExitSession(); }
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261213205906: the shop previews pet equipment on the previewed pet. No pet: a notice and nothing changes. A generic piece goes on any pet it
    // fits; a specific piece only on its own set; the Pet page is never touched; the piece follows a pet swap only when it fits the new pet.
    [TestMethod]
    public void PetGearPreview_NeedsAPet_FitsBySet_AndNeverTouchesThePetPage()
    {
        const int dusk = 5002197, mazurka = 5002561, generic = 1802653, mazurkaOwn = 1802969;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                var window = UiWindow.List.OfType<CashShopWindow>().Last();
                TestGame.Call(window, "ResetPreview");
                T Get<T>(string name) => (T)typeof(CashShopWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
                List<int> Cart() => Get<List<int>>("_cart");
                PetView? View() => Get<PetView?>("_previewPet");
                void Double(int id)
                {
                    TestGame.Call(window, "OnCardClick", id);
                    TestGame.Call(window, "OnCardClick", id);
                }

                Double(generic); // no pet in preview
                Assert.AreEqual("Preview a pet first.", Get<string>("_noticeText"));
                Assert.AreEqual(0, Get<int>("_previewGear"));
                Assert.AreEqual(0, Cart().Count, "nothing enters the cart");

                Double(dusk);
                Double(generic); // a generic piece goes on any pet
                Assert.AreEqual(generic, View()!.GearId);
                Assert.IsNotNull(View()!.Gear, "its art is on the pet");
                CollectionAssert.AreEqual(new[] { dusk, generic }, Cart());

                Double(mazurkaOwn); // it fits another set, not Dusk
                Assert.AreEqual("This equipment does not fit the pet in preview.", Get<string>("_noticeText"));
                Assert.AreEqual(generic, View()!.GearId, "the old piece stays");
                CollectionAssert.AreEqual(new[] { dusk, generic }, Cart());

                Double(mazurka); // the generic piece fits the new pet too and stays on it
                Assert.AreEqual(mazurka, View()!.ItemId);
                Assert.AreEqual(generic, View()!.GearId);
                Assert.IsNotNull(View()!.Gear);
                Double(mazurkaOwn); // its own set: it takes the old piece's place
                Assert.AreEqual(mazurkaOwn, View()!.GearId);
                CollectionAssert.AreEqual(new[] { mazurka, mazurkaOwn }, Cart());

                Double(dusk); // Dusk does not fit it: the piece leaves the preview and the cart
                Assert.AreEqual(dusk, View()!.ItemId);
                Assert.AreEqual(0, View()!.GearId);
                Assert.IsNull(View()!.Gear);
                Assert.AreEqual(0, Get<int>("_previewGear"));
                CollectionAssert.AreEqual(new[] { dusk }, Cart());

                Double(generic);
                Double(generic); // the same piece again takes it off
                Assert.AreEqual(0, View()!.GearId);
                CollectionAssert.AreEqual(new[] { dusk }, Cart());

                Double(generic);
                Double(dusk); // the pet leaves: its piece goes too
                Assert.IsNull(View());
                Assert.AreEqual(0, Get<int>("_previewGear"));
                CollectionAssert.AreEqual(Array.Empty<int>(), Cart());

                Double(dusk);
                Double(generic);
                CollectionAssert.AreEqual(new[] { dusk, generic }, Cart());
                TestGame.Call(window, "ClearPreview"); // Revert / Remove All
                Assert.AreEqual(0, Get<int>("_previewGear"));
                Assert.IsNull(View());
                CollectionAssert.AreEqual(Array.Empty<int>(), Cart());

                Assert.IsTrue(chara.PetSlots?.All(p => p == null) ?? true, "the Pet page wears nothing: the preview never touches it");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212200505: one previewed pet at a time beside the preview actor, a mixed cart of a pet and fashion, the single and the
    // whole purchase, Remove All, the failures that change nothing, and the bought pet and weapon after the session is opened again.
    [TestMethod]
    public void PetPreviewCartAndMixedPurchaseSurviveReopening()
    {
        const int fan = 1701000, dusk = 5002197, mazurka = 5002561, gear = 1802771;
        string dir = NewData();
        try
        {
            int duskUid;
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    chara.Mesos = 3_000_000_000;
                    var window = UiWindow.List.OfType<CashShopWindow>().Last();
                    var catalog = Field<CashShopCatalog>(game, "_cashShop");
                    TestGame.Call(window, "ResetPreview");
                    T Get<T>(string name) => (T)typeof(CashShopWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
                    List<int> Cart() => Get<List<int>>("_cart");
                    int? Pet() => typeof(CashShopWindow).GetField("_previewPet", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window) is { } v
                        ? (int)v.GetType().GetField("ItemId")!.GetValue(v)! : null;
                    void Double(int id)
                    {
                        TestGame.Call(window, "OnCardClick", id);
                        TestGame.Call(window, "OnCardClick", id);
                    }
                    void BuyAll()
                    {
                        TestGame.Call(window, "OpenBuyAll");
                        TestGame.Call(window, "BuyAll");
                    }

                    Double(fan);
                    Double(dusk);
                    CollectionAssert.AreEqual(new[] { fan, dusk }, Cart());
                    Assert.AreEqual(dusk, Pet());
                    Double(mazurka); // another pet takes the old one's place in the preview and the cart
                    CollectionAssert.AreEqual(new[] { fan, mazurka }, Cart());
                    Assert.AreEqual(mazurka, Pet());
                    CollectionAssert.AreEqual(new[] { fan }, Get<List<int>>("_previewFashion"));
                    Double(mazurka); // the same pet again: out of the preview and the cart
                    CollectionAssert.AreEqual(new[] { fan }, Cart());
                    Assert.IsNull(Pet());
                    Double(dusk);

                    TestGame.Call(window, "OpenCheckout", catalog.Items.Single(i => i.Id == dusk));
                    TestGame.Call(window, "BuySingle");
                    CollectionAssert.AreEqual(new[] { fan }, Cart());
                    Assert.AreEqual(dusk, Pet()); // a bought pet stays in the preview
                    Assert.AreEqual(dusk, chara.CashPieces!.Single().ItemId);
                    Assert.AreEqual(2_000_000_000L, chara.Mesos);
                    duskUid = chara.CashPieces!.Single().Uid;
                    Double(dusk); // only the preview is left of the bought pet: the same pet again ends the preview, the cart stays
                    CollectionAssert.AreEqual(new[] { fan }, Cart());
                    Assert.IsNull(Pet());

                    Double(mazurka); // the old pet is no longer in the cart: the new one takes a new row
                    CollectionAssert.AreEqual(new[] { fan, mazurka }, Cart());
                    chara.Mesos = 1_000_000_299;
                    BuyAll();
                    Assert.AreEqual("You don't have enough mesos.", Get<string>("_noticeText"));
                    Assert.AreEqual(1_000_000_299L, chara.Mesos);
                    Assert.AreEqual(1, chara.CashPieces!.Count);
                    Assert.IsFalse(chara.DecBag?.ContainsKey(fan) ?? false);
                    chara.Mesos = 2_000_000_000;
                    while (Inventory.CanAdd(chara, "cash", gear, 1)) Assert.IsTrue(Inventory.Add(chara, "cash", gear, 1));
                    BuyAll();
                    Assert.AreEqual("Your bag is full.", Get<string>("_noticeText"));
                    Assert.AreEqual(2_000_000_000L, chara.Mesos);
                    Assert.IsFalse(chara.DecBag?.ContainsKey(fan) ?? false);
                    CollectionAssert.AreEqual(new[] { fan, mazurka }, Cart());
                    foreach (var piece in chara.CashPieces.Where(p => p.ItemId == gear).ToList()) Assert.IsTrue(Inventory.RemoveCashPiece(chara, piece.Uid));
                    BuyAll();
                    Assert.AreEqual(0, Cart().Count);
                    Assert.AreEqual(mazurka, Pet()); // Buy All keeps the preview
                    CollectionAssert.AreEqual(new[] { fan }, Get<List<int>>("_previewFashion"));
                    Assert.AreEqual(999_999_700L, chara.Mesos);
                    Assert.AreEqual(1, chara.DecBag![fan]);
                    Assert.IsTrue(chara.CashPieces.Any(p => p.ItemId == mazurka));

                    Double(dusk);
                    TestGame.Call(window, "ClearPreview"); // Remove All
                    Assert.AreEqual(0, Cart().Count);
                    Assert.IsNull(Pet());
                    Assert.AreEqual(0, Get<List<int>>("_previewFashion").Count);

                    // a full cart with no pet row: a new pet is refused with the notice, no preview and no row
                    var fashion = catalog.Items.Where(i => i.Group == "Fashion").Select(i => i.Id).ToList();
                    for (int n = 0; n < 6; n++) Cart().Add(fashion[n % fashion.Count]);
                    var full = Cart().ToList();
                    Double(dusk);
                    Assert.AreEqual("The cart is full.", Get<string>("_noticeText"));
                    Assert.IsNull(Pet());
                    CollectionAssert.AreEqual(full, Cart());
                }
                finally { game.ExitSession(); }
            }
            using (var game = Open(dir))
            {
                try
                {
                    Call(game, "PickSave", 0);
                    Call(game, "StartGame", "host");
                    FinishLoading(game);
                    var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                    Assert.AreEqual(999_999_700L, chara.Mesos);
                    Assert.AreEqual(1, chara.DecBag![fan]);
                    CollectionAssert.AreEquivalent(new[] { dusk, mazurka }, chara.CashPieces!.Select(p => p.ItemId).ToArray());
                    Assert.IsTrue(chara.CashPieces!.Any(p => p.Uid == duskUid));
                }
                finally { game.ExitSession(); }
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void MenuEntryLoadsAndReturnAndExitSaveRealPosition()
    {
        // The character starts on the flat platform in the neighbouring map, not the default town.
        const int savedMap = 450001010;
        const int savedX = -255, savedY = 47;
        string dir = NewData(savedMap, savedX, savedY);
        try
        {
            using var game = Open(dir);
            bool exited = false;
            try
            {
                Assert.AreEqual("Saves", Screen(game));
                Assert.AreEqual(31, Field<BgmPlayer>(game, "_bgm").Volume);
                Assert.AreEqual(43, Field<int>(game, "_sfxVol"));
                Call(game, "PickSave", 0);
                var loaded = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                Assert.AreEqual(savedMap, loaded.Map);
                Assert.AreEqual(savedX, loaded.X);
                Assert.AreEqual(savedY, loaded.Y);
                Call(game, "StartGame", "host");
                Assert.AreEqual("Loading", Screen(game));
                Assert.AreEqual(savedMap, Field<MapSession>(game, "_mapSession").Id);
                var mover = Field<PlayerMover>(game, "_mover");
                Assert.AreEqual((float)savedX, mover.X);
                Assert.AreEqual((float)savedY, mover.Y);
                FinishLoading(game);
                Assert.AreEqual(savedMap, Field<MapSession>(game, "_mapSession").Id);
                Assert.AreEqual((float)savedX, mover.X);
                Assert.AreEqual((float)savedY, mover.Y);
                using (var peer = new MushTown.Server.NetClient(_ => { }))
                {
                    peer.Connect("127.0.0.1");
                    Frame(game);
                    RemoteEvent state = default;
                    int playerId = Field<NetworkSession>(game, "_network").Client!.PlayerId;
                    Assert.IsTrue(SpinWait.SpinUntil(() => peer.TryTake(out state) && !state.Gone && state.Id == playerId, 5000));
                    Assert.AreEqual(savedMap, state.Map);
                    Assert.AreEqual(mover.X, state.X);
                    Assert.AreEqual(mover.Y, state.Y);
                }
                mover.X = -220;
                mover.Y = 47;
                Call(game, "ToChars");
                Assert.AreEqual("Chars", Screen(game));
                var saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(savedMap, saved.Map);
                Assert.AreEqual(-220, saved.X);
                Assert.AreEqual(47, saved.Y);
                Call(game, "StartGame", "host");
                Assert.AreEqual(savedMap, Field<MapSession>(game, "_mapSession").Id);
                Assert.AreEqual(-220f, mover.X);
                Assert.AreEqual(47f, mover.Y);
                FinishLoading(game, firstEntry: false);
                mover.X = -200;
                mover.Y = 47;
                game.ExitSession();
                exited = true;
                saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(savedMap, saved.Map);
                Assert.AreEqual(-200, saved.X);
                Assert.AreEqual(47, saved.Y);
                Assert.IsTrue(SpinWait.SpinUntil(() => !Field<NetworkSession>(game, "_network").Client!.Connected, 5000));
            }
            finally { if (!exited) game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void PetThresholds_SaveOnButtonAndDragInLiveSession()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var scene = Field<Scene>(game, "_uiScene");
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Scene = scene;
                equip.Pos = new Point(500, 162);
                equip.Show = true;
                equip.ShowPet();
                scene.Move(equip.Host, 10000);
                equip.Host.Enabled = true;
                equip.Sync();
                scene.Layout();
                scene.Click(500 + 268, 162 + 398); // HP +: saves immediately
                var saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(1, saved.PetHpThreshold);
                Assert.AreEqual(0, saved.PetMpThreshold);
                scene.Click(500 + 294, 162 + 419);
                equip.DragPart(false, 500 + 600, 0); // MP to 100: saves on release
                saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(1, saved.PetHpThreshold);
                Assert.AreEqual(100, saved.PetMpThreshold);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void CashPieceSaleAndBuyback_SaveSelectedCopyInLiveSession()
    {
        const int pet = 5002197;
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var chara = Field<CharaSession>(game, "_session").Save!.Slots[0]!;
                Inventory.Add(chara, "cash", pet, 3);
                int selected = Inventory.CashPieceAt(chara, 1)!.Uid;
                Field<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true, Price = 100 };
                TestGame.Set(game, "_shopStock", new List<int>());
                Call(game, "SellCashPieceToShop", selected);
                var saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(2, Inventory.Count(saved, "cash", pet));
                Assert.IsNull(Inventory.FindCashPiece(saved, selected));
                var list = (ShopBuybackList)Call(game, "ShopBuyback")!;
                Call(game, "BuyBackCashPieceFromShop", list.Rows.Single().cashPiece!);
                saved = SaveStore.Load(Path.Combine(dir, "saves.json")).Saves[0]!.Slots[0]!;
                Assert.AreEqual(3, Inventory.Count(saved, "cash", pet));
                Assert.IsNotNull(Inventory.FindCashPiece(saved, selected));
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void OccupiedPortLeavesCharsWithErrorAndEnterCanRetry()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "EnterChars", (object?)null);
                var listener = new TcpListener(IPAddress.Any, Net.Port) { ExclusiveAddressUse = true };
                listener.Start();
                try
                {
                    Frame(game);
                    Frame(game, Keys.Enter);
                    Assert.AreEqual("Chars", Screen(game));
                    string error = Field<string>(game, "_error");
                    StringAssert.Contains(error, "cannot host");
                    var menu = Field<Scene>(game, "_menuScene");
                    Assert.AreSame(menu, Field<SceneManager>(game, "_scenes").Current);
                    var roots = (List<GameObject>)typeof(Scene).GetField("_roots", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(menu)!;
                    var textField = typeof(CenterText).GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    Assert.IsTrue(roots.SelectMany(root => root.Components).OfType<CenterText>()
                        .Any(text => ((Func<string>)textField.GetValue(text)!)() == error));
                    var network = Field<NetworkSession>(game, "_network");
                    Assert.IsNull(network.Client);
                    Assert.IsNull(network.Server);
                }
                finally { listener.Stop(); }
                Frame(game);
                Frame(game, Keys.Enter);
                Assert.AreEqual("Loading", Screen(game));
                FinishLoading(game);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void CliPortFailureAndMissingMapKeepTheirOriginalErrors()
    {
        string dir = NewData();
        try
        {
            var listener = new TcpListener(IPAddress.Any, Net.Port) { ExclusiveAddressUse = true };
            listener.Start();
            try
            {
                UiWindow.List.Clear();
                using var cli = new LiveGame(dir, host: true);
                var error = Assert.ThrowsException<IOException>(() => cli.RunOneFrame());
                StringAssert.Contains(error.Message, "cannot host");
            }
            finally { listener.Stop(); }

            using var menu = Open(dir);
            try
            {
                Call(menu, "PickSave", 0);
                Call(menu, "EnterChars", (object?)null);
                Field<CharaSession>(menu, "_session").Save!.Slots[0]!.Map = int.MaxValue;
                Frame(menu);
                Assert.ThrowsException<FileNotFoundException>(() => Frame(menu, Keys.Enter));
            }
            finally { menu.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void CliHostEntersWithoutSaveAndShotNeverWritesSave()
    {
        string dir = NewData();
        try
        {
            string path = Path.Combine(dir, "saves.json");
            byte[] before = File.ReadAllBytes(path);
            using (var game = Open(dir, host: true))
            {
                Assert.AreEqual("Game", Screen(game));
                Assert.IsTrue(Field<NetworkSession>(game, "_network").Client!.Connected);
                Assert.IsNull(Field<CharaSession>(game, "_session").Save);
                Frame(game);
                Assert.AreEqual(0, Field<List<PetView>>(game, "_pets").Count, "no save, no Pet page: no pet in the world");
                var equip = UiWindow.List.OfType<EquipWindow>().Last();
                equip.Show = true;
                equip.ShowPet();
                Call(game, "SyncLayers", (object?)null);
                Assert.IsTrue(equip.Show);
                game.ExitSession();
            }
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
            using (var shot = Open(dir, shot: new ShotOptions { Path = Path.Combine(dir, "hud.png"), Screen = "hud" }))
            {
                Call(shot, "SaveChara");
                shot.ExitSession();
            }
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212103420: the map and the local world live in MapSession; these cases run the real frames of a live host session on the portals and the world map.
    private static GameObject? FindButton(GameObject o, string id) =>
        o.Get<Button>()?.LegacyId == id ? o : o.Children.Select(c => FindButton(c, id)).FirstOrDefault(c => c != null);

    private static void StandAt(MushTownGame game, int x, int y)
    {
        var map = Field<MapSession>(game, "_mapSession").Map;
        var ground = SceneMath.ArrivalGround(map.Footholds, x, y)!;
        Field<PlayerMover>(game, "_mover").Land(x, SceneMath.FootholdY(ground, x), ground);
    }

    // One frame with the mouse at a game pixel: the back buffer maps it the way MouseGamePos undoes it.
    private static void MouseFrame(LiveGame game, int gx, int gy, bool down)
    {
        var device = game.GraphicsDevice.PresentationParameters;
        var (bx, by, w, h) = SceneMath.BlitRect(device.BackBufferWidth, device.BackBufferHeight, MushTownGame.GameWidth, MushTownGame.GameHeight);
        int sx = bx + (int)Math.Ceiling(gx * (double)w / MushTownGame.GameWidth), sy = by + (int)Math.Ceiling(gy * (double)h / MushTownGame.GameHeight);
        game.UpdateFrame(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)), () => new KeyboardState(), () => new MouseState(sx, sy, 0, down ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
    }

    // The player stands at a place no earlier frame used, one frame runs, and the peer waits for that State. The network keeps the order,
    // so every State sent before it has arrived and is dropped: what the peer takes next comes from a later frame.
    private static void MarkStates(MushTown.Server.NetClient peer, int playerId, MushTownGame game, Action frame, int x, int y)
    {
        StandAt(game, x, y);
        frame();
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            while (peer.TryTake(out var e))
                if (!e.Gone && e.Id == playerId && e.X == x) return true;
            return false;
        }, 5000), "the marker State did not arrive");
    }

    // The first State of the player that reaches the peer after MarkStates: with one frame run in between, it is the State of that frame.
    private static RemoteEvent FirstState(MushTown.Server.NetClient peer, int playerId)
    {
        RemoteEvent first = default;
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            while (peer.TryTake(out var e))
                if (!e.Gone && e.Id == playerId) { first = e; return true; }
            return false;
        }, 5000), "the frame sent no State");
        return first;
    }

    [TestMethod]
    public void PortalsInAFixedSession_SameMapKeepsTheMap_CrossMapSwapsItAndTheBeat_AndTheStateLeavesTheSameFrame()
    {
        const int town = 450001010, other = 450001000;
        string dir = NewData(town, -255, 47);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                using var peer = new MushTown.Server.NetClient(_ => { });
                peer.Connect("127.0.0.1");
                Frame(game);
                int playerId = Field<NetworkSession>(game, "_network").Client!.PlayerId;
                var maps = Field<MapSession>(game, "_mapSession");
                var mover = Field<PlayerMover>(game, "_mover");
                var world = Field<GameObject>(game, "_world");
                Assert.AreEqual(town, maps.Id);
                Assert.AreSame(maps.Map, mover.Map);
                Assert.AreEqual(0, Field<int>(game, "_loadBeat"));

                // A portal to the same map: the map, its furniture and the beat stay; the player lands on the named portal.
                var oldMap = maps.Map;
                var oldFurniture = maps.Furniture;
                var from = oldMap.Portals.First(p => p.Pn == "PH00");
                var to = oldMap.Portals.First(p => p.Pn == "PH01");
                StandAt(game, from.X, from.Y);
                Frame(game); // no keys: standing in the portal travels nothing
                Assert.AreEqual(from.X, mover.X);
                MarkStates(peer, playerId, game, () => Frame(game), from.X - 7, from.Y);
                StandAt(game, from.X, from.Y);
                Frame(game, Keys.Up);
                var state = FirstState(peer, playerId); // the State of the landing frame itself
                Assert.AreEqual(town, state.Map);
                Assert.AreEqual(to.X, state.X, "the first State after the trigger already names the landing place");
                Assert.AreEqual(town, maps.Id);
                Assert.AreSame(oldMap, maps.Map);
                Assert.AreSame(oldFurniture, maps.Furniture);
                Assert.AreEqual(0, Field<int>(game, "_loadBeat"), "same map: no black beat");
                Assert.AreEqual((float)to.X, mover.X);
                Assert.AreEqual(mover.Y, state.Y, "the State of the landing frame carries the landing place");

                // A portal to another map: the data swaps under the beat, and the State that frame already names the new map.
                var back = oldMap.Portals.First(p => p.Pn == "PV00");
                StandAt(game, back.X, back.Y);
                for (int i = 0; i < 40; i++) Frame(game); // the travel cool-down (about half a second) runs out, standing in the portal
                MarkStates(peer, playerId, game, () => Frame(game), back.X - 7, back.Y);
                StandAt(game, back.X, back.Y);
                Frame(game, Keys.Up);
                state = FirstState(peer, playerId);
                Assert.AreEqual(other, state.Map, "the first State after the trigger already names the new map");
                Assert.AreEqual(other, maps.Id);
                Assert.AreNotSame(oldMap, maps.Map);
                Assert.AreSame(maps.Map, mover.Map, "the feet read the new map");
                Assert.AreNotSame(oldFurniture, maps.Furniture);
                Assert.IsFalse(world.Children.Contains(oldFurniture), "the old furniture left");
                Assert.IsTrue(world.Children.Contains(maps.Furniture));
                Assert.AreEqual(maps.Map.Portals.Count + maps.Map.Npcs.Count, maps.Furniture.Children.Count);
                Assert.AreEqual(maps.Map.Portals.Count, maps.Portals.Count);
                Assert.AreEqual(maps.Map.Npcs.Count, maps.NpcArts.Count);
                Assert.AreEqual(10, Field<int>(game, "_loadBeat"), "the portal sits after the HUD step: the first draw reads the whole beat");
                var land = maps.Map.Portals.First(p => p.Pn == "PV02");
                Assert.AreEqual((float)land.X, mover.X);
                Assert.AreEqual(land.X, state.X);
                Assert.AreEqual(mover.Y, state.Y);

                // The next frame spends one beat; an Esc frame ends early and spends none.
                Frame(game);
                Assert.AreEqual(9, Field<int>(game, "_loadBeat"));
                Frame(game, Keys.Escape);
                Assert.AreEqual(9, Field<int>(game, "_loadBeat"), "Esc ends the frame before the HUD step");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void WorldMapTravelInAFixedSession_LandsOnTheSpawnAndTheBeatIsSpentOnceThatFrame()
    {
        const int town = 450001010, other = 450001000;
        string dir = NewData(town, -255, 47);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                using var peer = new MushTown.Server.NetClient(_ => { });
                peer.Connect("127.0.0.1");
                Frame(game);
                int playerId = Field<NetworkSession>(game, "_network").Client!.PlayerId;
                var maps = Field<MapSession>(game, "_mapSession");
                var mover = Field<PlayerMover>(game, "_mover");
                Call(game, "ShowWindow", HotkeyAction.WorldMap);
                var window = Field<WorldMapWindow>(game, "_worldMapWindow");
                window.OpenConfirm();
                typeof(WorldMapWindow).GetField("_confirmMapId", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, other);
                window.Dirty = true;
                Call(game, "SyncLayers", (object?)null);
                Field<Scene>(game, "_uiScene").Layout();
                var yes = FindButton(window.Host, "ui/wm_pop_yes")!.Get<Rect>()!.Screen;
                int gx = yes.X + yes.Width / 2, gy = yes.Y + yes.Height / 2;
                var oldMap = maps.Map;
                MouseFrame(game, gx, gy, false);
                Assert.AreEqual(town, maps.Id, "the dialog is open: nothing travelled");
                MarkStates(peer, playerId, game, () => MouseFrame(game, gx, gy, false), -220, 47);
                MouseFrame(game, gx, gy, true); // the click edge: the HUD step runs the world map's Yes
                var state = FirstState(peer, playerId); // the State of the click frame itself
                Assert.AreEqual(other, state.Map, "the first State after the click already names the new map");
                Assert.AreEqual(other, maps.Id);
                Assert.AreNotSame(oldMap, maps.Map);
                Assert.AreSame(maps.Map, mover.Map);
                Assert.AreEqual(9, Field<int>(game, "_loadBeat"), "the click is in the HUD step: the same frame spends one beat");
                Assert.AreEqual((float)maps.Map.Info.SpawnX, mover.X, "the spawn of the new map");
                Assert.AreEqual(maps.Map.Info.SpawnX, state.X);
                Assert.AreEqual(mover.Y, state.Y);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void ABadMapKeepsTheOldMapAndTheBeat_AndTheLocalWorldRelistsTheNewOne()
    {
        const int town = 450001010, other = 450001000;
        string dir = NewData(town, -255, 47);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var maps = Field<MapSession>(game, "_mapSession");
                var mover = Field<PlayerMover>(game, "_mover");
                var world = Field<GameObject>(game, "_world");
                var oldMap = maps.Map;
                var oldFurniture = maps.Furniture;
                var oldPortals = maps.Portals;
                var oldNpcs = maps.NpcArts;
                var ex = Assert.ThrowsException<TargetInvocationException>(() => Call(game, "TravelTo", 987654321));
                Assert.IsInstanceOfType(ex.InnerException, typeof(FileNotFoundException));
                Assert.AreEqual(town, maps.Id);
                Assert.AreSame(oldMap, maps.Map);
                Assert.AreSame(oldMap, mover.Map);
                Assert.AreSame(oldFurniture, maps.Furniture);
                Assert.AreSame(oldPortals, maps.Portals);
                Assert.AreSame(oldNpcs, maps.NpcArts);
                Assert.IsTrue(world.Children.Contains(oldFurniture));
                Assert.AreEqual(0, Field<int>(game, "_loadBeat"), "a failed change never starts the beat");

                // No server in the way: the local world takes over and lists the map it is on.
                Assert.IsNull(maps.Local);
                Call(game, "StartLocalWorld");
                Assert.IsNotNull(maps.Local);
                var mobs = Field<Dictionary<int, MobArt>>(game, "_mobs");
                int townMobs = maps.Local.MobsOn(town).Count;
                Assert.IsTrue(townMobs > 0, "the start map has mobs");
                Assert.AreEqual(townMobs, mobs.Count, "the views list what the local world holds on this map");
                Call(game, "TravelTo", other);
                Assert.AreEqual(other, maps.Id);
                Assert.AreEqual(10, Field<int>(game, "_loadBeat"), "one counter: the same 10 that a portal sets");
                Assert.AreEqual(maps.Map.Info.SpawnX, mover.X);
                Assert.IsNotNull(maps.Local, "the world map keeps the local world");
                Assert.AreEqual(0, maps.Local.MobsOn(other).Count);
                Assert.AreEqual(0, mobs.Count, "the old map's mobs are gone from the views");
                Call(game, "TravelTo", town);
                Assert.AreEqual(townMobs, maps.Local.MobsOn(town).Count, "coming back keeps the bodies");
                Assert.AreEqual(townMobs, mobs.Count, "and the views list them again");
                Call(game, "ToChars");
                Assert.IsNull(maps.Local, "leaving the session puts the local world away");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212103421: the fight clocks and the basic attack of a live session, in fixed 16 ms frames.
    [TestMethod]
    public void FixedFrames_ClocksTickOncePerFrame_AndOneAttackKeyLocksTheSwingOnce()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var combat = Field<CombatSession>(game, "_combat");
                Frame(game);
                combat.Fighter.AttackLock = 1000;
                combat.Fighter.Cooldowns[7] = 500;
                combat.Hurt.Dodge();
                int hurtLeft = combat.Hurt.LeftFrames;
                Frame(game);
                Assert.AreEqual(984f, combat.Fighter.AttackLock, "one 16 ms frame: the lock clock ran once");
                Assert.AreEqual(484f, combat.Fighter.Cooldowns[7]);
                Assert.AreEqual(hurtLeft - 1, combat.Hurt.LeftFrames);

                // One press of the attack key: one swing and one lock; the held key does not start a second one while the lock runs.
                combat.Fighter.AttackLock = 0;
                combat.Script.Start(new[] { new ActionStep { Action = "old", Frame = 0, DelayMs = 500 } }); // the script of an earlier cast
                Frame(game, Keys.LeftControl);
                Assert.IsFalse(combat.Script.Active, "the new swing rolled: the old script is over");
                float locked = combat.Fighter.AttackLock;
                Assert.IsTrue(locked > 0, "the attack key locked the swing");
                Assert.IsTrue(combat.Swing.Pool.Contains(combat.Swing.Current));
                Frame(game, Keys.LeftControl);
                Assert.AreEqual(locked - 16f, combat.Fighter.AttackLock, "the second frame only ticked the lock: no second swing");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212103422: this proves only the order inside StepAfterTree: the Rope Lift rise runs first, so the action it sets covers the cast pose in the same step.
    // (The order of the steps around it is not tested here; the State test below covers the pose and the move before the State.)
    [TestMethod]
    public void StepAfterTree_TheRopeRiseRunsBeforeTheCastPoseIsChecked()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var combat = Field<CombatSession>(game, "_combat");
                var mover = Field<PlayerMover>(game, "_mover");
                Frame(game);
                combat.StartCastPose(new[] { new ActionStep { Action = "pose", Frame = 3, DelayMs = 5000 } });
                mover.Action = "pose"; // the feet show the pose, so a check alone would keep it
                typeof(MushTownGame).GetField("_ropeLift", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, true);
                typeof(MushTownGame).GetField("_ropeGround", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, mover.Ground);
                typeof(MushTownGame).GetField("_ropeFx", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, Call(game, "TakeRope", mover.X, mover.Y, mover.Y - 200f));
                Call(game, "StepAfterTree", 0.016f);
                Assert.AreEqual("alert", mover.Action, "the rise's action");
                Assert.IsFalse(combat.CastPose.Active, "the rise covered the pose in the same step");
                Call(game, "CancelRopeLift");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212103422: the State of a frame is sent after the feet moved and the pose frame was chosen: the first State after the trigger carries that frame's final action, frame and place.
    [TestMethod]
    public void TheStateOfAFrame_CarriesTheMovedPlaceAndTheFinalPose()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                using var peer = new MushTown.Server.NetClient(_ => { });
                peer.Connect("127.0.0.1");
                Frame(game);
                int playerId = Field<NetworkSession>(game, "_network").Client!.PlayerId;
                var combat = Field<CombatSession>(game, "_combat");
                var mover = Field<PlayerMover>(game, "_mover");
                int x = (int)mover.X - 40;

                // The pose: a hit shows the alert pose in the place of the stand, chosen after the feet stepped.
                MarkStates(peer, playerId, game, () => Frame(game), x, (int)mover.Y);
                Assert.AreEqual("stand1", mover.Action);
                combat.Hurt.Apply(new CharaSlot { Hp = 100 }, 1);
                Frame(game);
                var state = FirstState(peer, playerId);
                Assert.AreEqual("alert", mover.Action);
                Assert.AreEqual(Net.ActionCode("alert"), state.Action, "the State names the pose of the end of the frame");
                Assert.AreEqual((byte)combat.Frame, state.Frame, "and its frame");
                Assert.AreNotEqual(Net.ActionCode("stand1"), state.Action);

                // The move: Right held for one frame; the State already has the new place.
                combat.Hurt.Clear();
                MarkStates(peer, playerId, game, () => Frame(game), x + 1, (int)mover.Y); // a new X: the marker of the first part cannot be taken for this one
                Frame(game, Keys.Right);
                state = FirstState(peer, playerId);
                Assert.IsTrue(mover.X > x, "the feet moved");
                Assert.AreEqual(mover.X, state.X, "the State carries the moved place");
                Assert.AreEqual(Net.ActionCode(mover.Action), state.Action);
                Assert.AreEqual((byte)combat.Frame, state.Frame, "and the frame of the end of the frame");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212103423: the HUD input step of a live host session, in fixed 16 ms frames. A frame that runs the HUD and the world sets _timeMs from the clock it is given; an Esc frame ends before the poll, the HUD, the world and the net.
    private static void TimedFrame(LiveGame game, int totalMs, params Keys[] keys) =>
        game.UpdateFrame(new GameTime(TimeSpan.FromMilliseconds(totalMs), TimeSpan.FromMilliseconds(16)), () => new KeyboardState(keys), () => new MouseState());

    [TestMethod]
    public void Esc_WithALayerOrWithout_EndsTheFrameBeforeThePollTheHudAndTheWorld()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var mover = Field<PlayerMover>(game, "_mover");
                double Time() => Field<double>(game, "_timeMs");
                void AssertEscFrame(int totalMs, double timeBefore, float xBefore, string what)
                {
                    TimedFrame(game, totalMs, Keys.Escape, Keys.Right);
                    Assert.AreEqual(timeBefore, Time(), what + ": the HUD step did not run");
                    Assert.AreEqual(xBefore, mover.X, what + ": the world step did not run (Right is held)");
                    Assert.IsFalse(game.Input.Fresh(Keys.Escape), what + ": the keys were not polled");
                }

                float x = mover.X;
                TimedFrame(game, 100, Keys.Right); // an ordinary frame: the poll, the HUD and the world run
                Assert.AreEqual(100.0, Time());
                Assert.IsTrue(mover.X > x, "the world walked");

                // A layer is open: Esc closes it and the frame ends there.
                Call(game, "OpenFeature", Feature.Inventory);
                Assert.IsTrue(Field<bool>(game, "_showInv"));
                x = mover.X;
                AssertEscFrame(116, 100.0, x, "layer");
                Assert.IsFalse(Field<bool>(game, "_showInv"), "Esc closed the layer");

                TimedFrame(game, 132, Keys.Right); // the Esc is up: the next frame is ordinary again
                Assert.AreEqual(132.0, Time());
                Assert.IsTrue(mover.X > x);

                // Nothing is open: Esc rests, and the frame still ends there.
                x = mover.X;
                AssertEscFrame(148, 132.0, x, "no layer");
                Assert.IsFalse(Field<bool>(game, "_showInv"));
                TimedFrame(game, 164, Keys.Right);
                Assert.AreEqual(164.0, Time());
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The cash shop is closed by Esc: the close callback (LeaveCashShop) sends the State of the place the player left at, and the frame ends right there (no frame of the world ran, so no other State can be the one the peer gets).
    [TestMethod]
    public void EscClosingTheCashShop_SendsTheStateFromTheCallback_AndEndsTheFrame()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                using var peer = new MushTown.Server.NetClient(_ => { });
                peer.Connect("127.0.0.1");
                Frame(game);
                int playerId = Field<NetworkSession>(game, "_network").Client!.PlayerId;
                var mover = Field<PlayerMover>(game, "_mover");
                var shop = Field<CashShopWindow>(game, "_cashShopWindow");
                MarkStates(peer, playerId, game, () => TimedFrame(game, 100), 77, (int)mover.Y); // the queue is empty of States from here on

                Call(game, "ShowWindow", HotkeyAction.CashShop);
                Assert.IsTrue(shop.Show);
                Assert.IsTrue(Field<bool>(game, "_cashShopScene"));
                StandAt(game, 55, (int)mover.Y); // a place no frame used: only the leave callback can send it
                TimedFrame(game, 116, Keys.Escape);
                Assert.IsFalse(shop.Show, "Esc closed the shop");
                Assert.IsFalse(Field<bool>(game, "_cashShopScene"));
                Assert.AreEqual(100.0, Field<double>(game, "_timeMs"), "the frame ended before the HUD step");
                var state = FirstState(peer, playerId);
                Assert.AreEqual(55, state.X, "the callback sent the place the player left at");
                Assert.AreEqual(Net.ActStand, state.Action);
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // A key the key window saved waits for the next frame and is installed before the poll: that frame already reads the new key.
    [TestMethod]
    public void ASavedKey_IsInstalledBeforeThePollOfTheNextFrame()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                TimedFrame(game, 100, Keys.F);
                TimedFrame(game, 108);
                Assert.IsFalse(Field<bool>(game, "_showInv"), "F has nothing yet");
                Assert.IsNull(game.Input.TargetOf(Keys.F));
                game.BindLive(Keys.F, BindTarget.Ui(HotkeyAction.Inventory));
                Assert.IsTrue(Field<bool>(game, "_keysDirty"));
                Assert.IsNull(game.Input.TargetOf(Keys.F), "the table is replaced at the next frame, not now");
                TimedFrame(game, 116, Keys.F); // the first press after the save
                Assert.IsFalse(Field<bool>(game, "_keysDirty"));
                Assert.AreEqual(BindTarget.Ui(HotkeyAction.Inventory), game.Input.TargetOf(Keys.F));
                Assert.IsTrue(game.Input.Fire(HotkeyAction.Inventory), "Poll worked out the Fire of the new key: the table was installed before the poll");
                Assert.IsTrue(Field<bool>(game, "_showInv"), "and the HUD step of that same frame fired it");
                Call(game, "HidePanel", 0);
                TimedFrame(game, 132);
                TimedFrame(game, 148, Keys.I);
                Assert.IsFalse(Field<bool>(game, "_showInv"), "I no longer opens the inventory");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // The MENU window is modal for the character: while it is open the keys do not walk the feet; closed, the same key walks.
    [TestMethod]
    public void AnOpenMenu_StopsTheFeet_AndTheSameKeyWalksOnceItIsClosed()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var mover = Field<PlayerMover>(game, "_mover");
                var menu = Field<MenuWindow>(game, "_menuWindow");
                TimedFrame(game, 100);
                float x = mover.X;
                Call(game, "ShowWindow", HotkeyAction.Menu);
                Assert.IsTrue(menu.Show);
                TimedFrame(game, 116, Keys.Right);
                TimedFrame(game, 132, Keys.Right);
                Assert.AreEqual(x, mover.X, "the menu holds the keys");
                menu.Close();
                TimedFrame(game, 148, Keys.Right);
                Assert.IsTrue(mover.X > x, "the same key walks");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // Space opens the talk of the NPC in reach (the page does not turn on the frame that opens it); walking out of reach closes a talk the key opened.
    [TestMethod]
    public void TalkOpenedBySpace_KeepsItsFirstPage_AndClosesWhenThePlayerWalksAway()
    {
        const int map = 450001000, npcId = 9010022;
        string dir = NewData(map, 1229, 60);
        try
        {
            using var game = Open(dir);
            try
            {
                Call(game, "PickSave", 0);
                Call(game, "StartGame", "host");
                FinishLoading(game);
                var npc = Field<MapSession>(game, "_mapSession").NpcArts.First(a => a.Spawn.NpcId == npcId).Spawn;
                var mover = Field<PlayerMover>(game, "_mover");
                StandAt(game, npc.X, npc.Cy);
                TimedFrame(game, 100);
                Assert.AreEqual(0, Field<int>(game, "_talkNpc"));
                TimedFrame(game, 116, Keys.Space);
                Assert.AreEqual(npcId, Field<int>(game, "_talkNpc"), "the Talk key opened the dialog");
                Assert.AreEqual(0, Field<int>(game, "_talkPage"));
                TimedFrame(game, 132, Keys.Space);
                Assert.AreEqual(0, Field<int>(game, "_talkPage"), "the held key does not turn the page at once");
                StandAt(game, npc.X + 600, npc.Cy);
                TimedFrame(game, 148);
                Assert.AreEqual(0, Field<int>(game, "_talkNpc"), "out of reach: the dialog closed");
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    // T-20261212103424: the presenter saves the game image by the extension of the file, 1366x768 whatever the back buffer is, and the live mouse conversion is its ToGame at the back buffer.
    [TestMethod]
    public void ThePresenter_SavesPngAndJpegByExtension_AndMouseGamePosIsItsConversion()
    {
        string dir = NewData();
        try
        {
            using var game = Open(dir);
            try
            {
                var presenter = Field<ScenePresenter>(game, "_presenter");
                var batch = Field<SpriteBatch>(game, "_spriteBatch");
                foreach (var (name, magic) in new[] { ("a.png", new byte[] { 0x89, 0x50, 0x4E, 0x47 }), ("a.jpg", new byte[] { 0xFF, 0xD8, 0xFF }), ("a.jpeg", new byte[] { 0xFF, 0xD8, 0xFF }) })
                {
                    string path = Path.Combine(dir, "shots", name); // the folder does not exist yet: Save makes it
                    presenter.ShotDone = false;
                    presenter.Shoot(game.GraphicsDevice, batch, path);
                    Assert.IsTrue(presenter.ShotDone, name);
                    byte[] bytes = File.ReadAllBytes(path);
                    CollectionAssert.AreEqual(magic, bytes.Take(magic.Length).ToArray(), name + " has the wrong format");
                    using var fs = File.OpenRead(path);
                    using var image = Texture2D.FromStream(game.GraphicsDevice, fs);
                    Assert.AreEqual((MushTownGame.GameWidth, MushTownGame.GameHeight), (image.Width, image.Height), name);
                }
                var device = game.GraphicsDevice.PresentationParameters;
                Assert.AreEqual(ScenePresenter.ToGame(321, 123, device.BackBufferWidth, device.BackBufferHeight), game.MouseGamePos(new MouseState(321, 123, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released)));
            }
            finally { game.ExitSession(); }
        }
        finally { Directory.Delete(dir, true); }
    }
}
