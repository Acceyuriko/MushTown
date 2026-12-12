using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class LiveSessionTests
{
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
                Assert.AreEqual(savedMap, Field<int>(game, "_mapId"));
                var mover = Field<PlayerMover>(game, "_mover");
                Assert.AreEqual((float)savedX, mover.X);
                Assert.AreEqual((float)savedY, mover.Y);
                FinishLoading(game);
                Assert.AreEqual(savedMap, Field<int>(game, "_mapId"));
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
                Assert.AreEqual(savedMap, Field<int>(game, "_mapId"));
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
}
