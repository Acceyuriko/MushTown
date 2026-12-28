using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class MedalWindowTests
{
    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "MushTown.MedalWinTest." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static MushTownGame MakeGame(string dataDir, ShotOptions? shot = null)
    {
        UiWindow.List.Clear();
        var game = new MushTownGame(shot ?? new ShotOptions(), false, null, false, false, 0, dataDir, quiet: true);
        TestGame.EmptyInput(game);
        TestGame.Call(game, "LoadSettings");
        return game;
    }

    [TestMethod]
    public void MedalsWindow_ToggleAndPersistsPositionAcrossReopen()
    {
        string dir = TempDir();
        try
        {
            string path = Path.Combine(dir, "settings.json");
            GameSettings.Save(path, s =>
            {
                s.PanelPositions = new Dictionary<string, int[]>
                {
                    ["Medals"] = new[] { 312, 148 },
                };
            });

            using var game = MakeGame(dir);
            var win = TestGame.Get<List<UiWindow>>(game, "_windows").Single(w => w.Action == HotkeyAction.Medals);
            Assert.IsInstanceOfType<MedalWindow>(win);
            Assert.IsTrue(MushTownGame.IsDraggableWindow(win));

            game.ApplySavedPanelStatesAndPositions();
            Assert.AreEqual(new Point(312, 148), win.Pos);

            // Toggle open -> OnShown must keep persisted Pos; toggle close -> Show is false.
            game.ToggleWindow(HotkeyAction.Medals);
            Assert.IsTrue(win.Show);
            Assert.AreEqual(new Point(312, 148), win.Pos);
            game.ToggleWindow(HotkeyAction.Medals);
            Assert.IsFalse(win.Show);

            // Reopen, drag, and release -> writes updated position to settings.json.
            game.ToggleWindow(HotkeyAction.Medals);
            win.Drag = new Point(10, 10);
            TestGame.Call(game, "DragWindows", true, 410, 210);
            Assert.AreEqual(new Point(400, 200), win.Pos);
            TestGame.Call(game, "DragWindows", false, 410, 210);
            CollectionAssert.AreEqual(new[] { 400, 200 }, GameSettings.Load(path).PanelPositions!["Medals"]);

            // Reopen again -> keeps dragged Pos.
            game.ToggleWindow(HotkeyAction.Medals);
            game.ToggleWindow(HotkeyAction.Medals);
            Assert.AreEqual(new Point(400, 200), win.Pos);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void ReissueSelected_MarksInventoryDirtyForOpenBag()
    {
        string dir = TempDir();
        try
        {
            using var game = MakeGame(dir, new ShotOptions { Path = "medal-reissue-test.png" });
            var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200 };
            Inventory.Ensure(chara);
            chara.CollectedMedals = new List<int> { 1142922 };
            var session = TestGame.Get<CharaSession>(game, "_session");
            var save = new SaveData();
            save.Slots[0] = chara;
            session.Save = save;
            session.Slot = 0;
            TestGame.Get<Dictionary<int, ItemData>>(game, "_items")[1142922] = new ItemData
            {
                ItemId = 1142922,
                Name = "Seven Day Monster Parker",
                Slot = "Me",
                MedalTag = 727,
            };
            TestGame.Set(game, "_invBuilt", true);

            var win = (MedalWindow)TestGame.Get<List<UiWindow>>(game, "_windows").Single(w => w.Action == HotkeyAction.Medals);
            win.SelectForShot(1142922);
            win.ReissueSelected();

            Assert.IsTrue(MedalCollection.IsInBag(chara, 1142922));
            Assert.IsFalse(TestGame.Get<bool>(game, "_invBuilt"), "reissue must invalidate Inventory build cache so an open EQUIP bag refreshes");
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void SellingMedalToShop_DoesNotEnterBuybackList()
    {
        string dir = TempDir();
        try
        {
            using var game = MakeGame(dir, new ShotOptions { Path = "medal-shop-test.png" });
            TestGame.Set(game, "_shopStock", new List<int>());
            var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200 };
            Inventory.Ensure(chara);
            var medal = chara.NewPlainPiece(1142922);
            var hat = chara.NewPlainPiece(1003798);
            Inventory.AddPiece(chara, medal);
            Inventory.AddPiece(chara, hat);
            var session = TestGame.Get<CharaSession>(game, "_session");
            var save = new SaveData();
            save.Slots[0] = chara;
            session.Save = save;
            session.Slot = 0;
            var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
            items[1142922] = new ItemData { ItemId = 1142922, Name = "Seven Day Monster Parker", Slot = "Me", Price = 100 };
            items[1003798] = new ItemData { ItemId = 1003798, Name = "Royal Dunwitch Hat", Slot = "Cp", Price = 100 };

            TestGame.Call(game, "SellPieceToShop", medal.Uid);
            TestGame.Call(game, "SellPieceToShop", hat.Uid);

            Assert.IsFalse(MedalCollection.IsInBag(chara, 1142922));
            var buyback = TestGame.Call(game, "ShopBuyback") as ShopBuybackList;
            Assert.IsNotNull(buyback);
            Assert.IsFalse(buyback.Rows.Any(r => r.id == 1142922), "sold medal must not enter buyback (prevents sell->reissue->buyback duplication)");
            Assert.IsTrue(buyback.Rows.Any(r => r.id == 1003798), "ordinary non-medal equip still enters buyback");
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void Medal_DiscardAutoRecordsAndDestroysWithoutGroundDrop_ThenReissues_AndServerBlocksDrop()
    {
        string dir = TempDir();
        try
        {
            using var game = MakeGame(dir, new ShotOptions { Path = "medal-dupe-test.png" });
            var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
            mapSession.StandUp(10000);
            var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200 };
            Inventory.Ensure(chara);
            var medal = chara.NewPlainPiece(1142922);
            Inventory.AddPiece(chara, medal);
            // Simulate an old save / unopened Medal book whose CollectedMedals lacks this medal.
            chara.CollectedMedals = null;
            Assert.IsFalse(chara.CollectedMedals?.Contains(1142922) == true);
            var session = TestGame.Get<CharaSession>(game, "_session");
            var save = new SaveData();
            save.Slots[0] = chara;
            session.Save = save;
            session.Slot = 0;
            var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
            items[1142922] = new ItemData { ItemId = 1142922, Name = "Seven Day Monster Parker", Slot = "Me" };

            // CanTakeDrop must still reject a duplicate medal when one copy is already owned.
            var drop = new DropArt { Kind = DropKind.Item, Tab = "equip", Id = 1142922, Count = 1, Amount = 0 };
            Assert.IsFalse((bool)TestGame.Call(game, "CanTakeDrop", drop, chara)!, "duplicate medal pickup must be blocked");

            // DropFromBag auto-records medal, destroys it locally without spawning a ground drop, and marks MedalWindow dirty.
            var medalWin = UiWindow.List.OfType<MedalWindow>().FirstOrDefault();
            if (medalWin != null) medalWin.Dirty = false;
            TestGame.Call(game, "DropFromBag", chara, "equip", 1142922, 1, medal.Uid, 0L);
            Assert.IsTrue(chara.CollectedMedals?.Contains(1142922) == true, "discarding an unrecorded medal must auto-record it before removal");
            Assert.IsFalse(MedalCollection.IsInBag(chara, 1142922), "discarded medal must leave the EQUIP bag");
            Assert.AreEqual(0, TestGame.Get<Dictionary<int, DropArt>>(game, "_drops").Count, "discarded medal must not drop onto the ground");
            if (medalWin != null) Assert.IsTrue(medalWin.Dirty, "MedalWindow must refresh after discarding a medal");

            // Because it was auto-recorded and no copy remains, the Medal window can reissue it immediately.
            Assert.IsTrue(MedalCollection.TryReissue(chara, 1142922, items, out string err), err);
            Assert.IsTrue(MedalCollection.IsInBag(chara, 1142922));

            // Defensive server guard: GameServerDrops.OnDropItem ignores sacrifice medal drops without spawning a ground drop.
            string? repoAssets = null;
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "assets", "maps"))) { repoAssets = Path.Combine(d.FullName, "assets"); break; }
            if (repoAssets != null)
            {
                using var server = new MushTown.Server.GameServer(_ => { }, repoAssets, port: 0);
                server.Start();
                using var client = new MushTown.Server.NetClient(_ => { });
                client.Connect("127.0.0.1", server.Port);
                var deadline = Environment.TickCount64 + 3000;
                while ((!client.Connected || client.PlayerId <= 0) && Environment.TickCount64 < deadline) Thread.Sleep(10);
                Assert.IsTrue(client.Connected && client.PlayerId > 0);
                client.SendState(10000, 100f, 100f, Net.ActStand, 0, true);
                Thread.Sleep(50);
                Assert.IsTrue(client.SendDropItem(1142922, 1, "equip", null, sacrifice: true));
                Thread.Sleep(100);
                var serverWorld = (MushTown.Server.MobWorld)typeof(MushTown.Server.GameServer)
                    .GetField("_mobs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(server)!;
                Assert.AreEqual(0, serverWorld.DropsOn(10000).Count(d => d.Id == 1142922), "server OnDropItem must not spawn a medal ground drop");
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
