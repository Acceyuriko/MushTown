using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261223102901: the popular damage skins, hairs and faces. The Beauty list holds more looks than its 2 x 6 cards, so it
// scrolls by rows.
[TestClass]
public sealed class CashShopCosmeticsTests
{
    private static readonly int[] UnitSkins = { 286, 307, 276, 280, 294, 301, 277 };
    private static readonly int[] PlainSkins = { 115, 11, 129 };

    // TestGame.Get reads the game's fields only: the window has its own.
    private static FieldInfo Field(string name) => typeof(CashShopWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static List<(GameObject Cell, string Name)> Cells(CashShopWindow window) =>
        (List<(GameObject Cell, string Name)>)Field("_cells").GetValue(window)!;

    private static string[] Shown(CashShopWindow window) =>
        Cells(window).Where(c => c.Cell.Enabled).Select(c => c.Name).ToArray();

    // Live play draws only what Build loaded (a shot loads on first read and would hide a missing load).
    [TestMethod]
    public void BeautyList_Build_LoadsTheScrollArt()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseBeauty();
        window.Build();

        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        foreach (string f in new[] { "base", "thumb0", "thumb1", "thumb2" })
            Assert.IsTrue(textures.ContainsKey($"ui/cashshop_beauty_scroll_{f}.png"), $"scroll art not loaded by Build: {f}");
    }

    // The log of the chat lies under the Beauty cards: a wheel notch there must not move the hidden log.
    [TestMethod]
    public void Wheel_OverTheChatUnderTheShop_LeavesTheChatWhereItWas()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var chat = TestGame.Get<ChatWindow>(game, "_chatWindow");
        for (int i = 0; i < 30; i++) chat.AddSystem($"line {i}");
        chat.Build();
        var log = (ChatLog)typeof(ChatWindow).GetField("_log", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(chat)!;
        var gfx = TestGame.Get<UiGfx>(game, "_gfx");
        gfx.Sb.Begin();
        log.Draw(gfx); // the rows the log scrolls over are made by a draw
        gfx.Sb.End();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseBeauty();
        window.Build();

        // Inside the log of the chat and inside the second row of Beauty cards.
        var spot = new Point(100, 610);
        void WheelAt(int wheel)
        {
            game.Input.Poll(new KeyboardState(), spot, false, false, wheel);
            chat.UpdateFrame();
        }

        window.Show = true;
        WheelAt(120);
        Assert.AreEqual(1f, log.ScrollPos(), "the shop is open");

        window.Show = false;
        WheelAt(120);
        Assert.AreEqual(1f, log.ScrollPos(), "the notch turned in the shop does not come back");
        WheelAt(240);
        Assert.IsTrue(log.ScrollPos() < 1f, "without the shop the same spot scrolls the log");
    }

    // What typing in the search box does.
    private static void Search(CashShopWindow window, string text)
    {
        Field("_search").SetValue(window, text);
        TestGame.Call(window, "ApplyFilter");
    }

    [TestMethod]
    public void EveryNewDamageSkin_IsBoughtUsedAndLoaded()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1_000_000_000 };
        using var game = TestGame.Loaded("cash-skins-test.png", chara);
        TestGame.Call(game, "LoadCashShop");
        game.RunOneFrame();
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;

        foreach (int skin in UnitSkins.Concat(PlainSkins))
        {
            var coupon = items.Values.Single(d => d.DamageSkin == skin);
            var row = game.CashShop.Items.Single(i => i.Id == coupon.ItemId);
            Assert.IsTrue(CashShop.Buy(chara, row.Id, row.Price, coupon, row.Count, false), $"buy skin {skin}");
            Assert.IsTrue(Progression.UseDamageSkinCoupon(chara, coupon), $"use skin {skin}");
            Assert.AreEqual(skin, chara.DamageSkin);

            var data = (DmgData)TestGame.Call(game, "LoadDmg", skin)!;
            Assert.AreEqual(UnitSkins.Contains(skin), data.Unit != null, $"unit letters of skin {skin}");
            if (skin != 115) continue;
            // The invisible skin draws nothing: every digit is a transparent picture.
            foreach (var digit in data.Digits.Concat(data.Red1).Concat(data.Cri0).Concat(data.Cri1))
            {
                var texture = textures[digit.Image];
                var pixels = new Color[texture.Width * texture.Height];
                texture.GetData(pixels);
                Assert.IsTrue(pixels.All(c => c.A == 0), digit.Image);
            }
        }
    }

    [TestMethod]
    public void EverySellableLook_IsBoughtWornAndHasEveryAction()
    {
        using var game = TestGame.Loaded("cash-looks-test.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        foreach (var (kind, list) in new[] { ("hair", game.CashShop.Hairs), ("face", game.CashShop.Faces) })
        {
            foreach (var look in list.Where(l => l.Price > 0))
            {
                var chara = new CharaSlot { Mesos = look.Price };
                Assert.IsTrue(kind == "hair" ? CashShop.BuyHair(chara, look.ItemId, look.Price)
                    : CashShop.BuyFace(chara, look.ItemId, look.Price), $"buy {look.Name}");
                Assert.IsTrue(Progression.WearCash(chara, look.ItemId, items), $"wear {look.Name}");
                Assert.AreEqual(look.Cosmetic, kind == "hair" ? chara.Hair : chara.Face, look.Name);
                foreach (string action in Net.Actions)
                    Assert.IsTrue(File.Exists(Path.Combine(AssetsDir(), "chara", kind, look.Cosmetic.ToString("D8"), $"{action}.json")),
                        $"{look.Name} {action} is not exported");
            }
        }
    }

    [TestMethod]
    public void DelistedConfusedLook_StillDisplaysUnequipsSwapsAndReequips()
    {
        const int old = 5158006, replacement = 5158004;
        var chara = new CharaSlot { Name = "hero", Face = 21048, CashWorn = new() { old } };
        using var game = TestGame.Loaded("cash-old-face.png", chara);
        TestGame.Call(game, "LoadCashShop");
        Assert.AreEqual(262, game.CashShop.Faces.Count);
        Assert.IsFalse(game.CashShop.Faces.Any(f => f.ItemId == old));
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        Assert.AreEqual(21048, items[old].Cosmetic);
        Assert.IsTrue(File.Exists(Path.Combine(AssetsDir(), items[old].Image)));
        Assert.IsTrue(File.Exists(Path.Combine(AssetsDir(), "chara", "face", "00021048", "stand1.json")));

        Assert.IsTrue(Progression.TakeOffCashFashion(chara, old, items));
        Assert.AreEqual(1, Inventory.Count(chara, "dec", old));
        Assert.IsTrue(Progression.WearCash(chara, old, items));
        Inventory.Add(chara, "dec", replacement, 1);
        Assert.IsTrue(Progression.WearCash(chara, replacement, items));
        Assert.AreEqual(20050, chara.Face);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", old));
        Assert.IsTrue(Progression.WearCash(chara, old, items));
        Assert.AreEqual(21048, chara.Face);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", replacement));
        CollectionAssert.AreEqual(new[] { old }, chara.CashWorn);
    }

    [TestMethod]
    public void RemoveAll_HidesGearAndKeepsCart_RevertRestoresOutfitAndClearsCart()
    {
        var chara = new CharaSlot { Name = "hero", CashWorn = new() { 1040027 } };
        chara.Gear = new() { chara.NewPiece(ItemData.StarterHat) };
        using var game = TestGame.Loaded("cash-preview-test.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        CharaSlot Preview() => (CharaSlot)Field("_previewChara").GetValue(window)!;
        var cart = (List<int>)Field("_cart").GetValue(window)!;
        window.PoseCart();
        window.RemoveAll();
        Assert.IsNull(Preview().Gear);
        Assert.AreEqual(0, Preview().CashWorn!.Count);
        CollectionAssert.AreEqual(new[] { 1701000, 1040001 }, cart);
        TestGame.Call(window, "TogglePreview", 1040001);
        CollectionAssert.AreEqual(new[] { 1040001 }, Preview().CashWorn!);
        Assert.AreEqual(2, cart.Count);
        window.ClearPreview();
        Assert.AreEqual(0, cart.Count);
        Assert.AreEqual(ItemData.StarterHat, Preview().Gear!.Single().ItemId);
        CollectionAssert.AreEqual(new[] { 1040027 }, Preview().CashWorn!);
        CollectionAssert.AreEqual(new[] { 1040027 }, chara.CashWorn);
    }

    private const float FrameMs = 1000f / 60;
    private const int Ciel = 45000;

    // A character with this hair on flat ground, the world stepped as the game steps it.
    private static MushTownGame OnFlatGround(string shot, int hair)
    {
        var game = TestGame.Loaded(shot, new CharaSlot { Name = "hero", Hair = hair, Hp = 30000 });
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -1000, VrTop = -1000, VrRight = 1000, VrBottom = 500 },
            Footholds = { new FootholdItem { X1 = -900, Y1 = 0, X2 = 900, Y2 = 0 } },
        };
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000, map);
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        TestGame.Call(game, "StartLocalWorld");
        TestGame.Call(game, "RefreshStats");
        game.Input.Install(KeyDefaults.Table());
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Map = map;
        mover.X = 0;
        mover.Y = 0;
        mover.Ground = map.Footholds[0];
        return game;
    }

    // One world frame with these keys held: the action and the frame the doll is drawn with.
    private static (string Action, int Frame) Step(MushTownGame game, params Keys[] held)
    {
        game.Input.Poll(new KeyboardState(held), Point.Zero, false, false, 0);
        TestGame.Call(game, "UpdateWorld", FrameMs / 1000, FrameMs, new KeyboardState(held), false);
        return (TestGame.Get<PlayerMover>(game, "_mover").Action, TestGame.Get<CombatSession>(game, "_combat").Frame);
    }

    // The frames of two jumps in a row, Alt held: each starts at the take-off.
    private static List<List<int>> TwoJumps(MushTownGame game)
    {
        var jumps = new List<List<int>>();
        List<int>? air = null;
        for (int i = 0; i < 100 && jumps.Count < 2; i++)
        {
            var (action, frame) = Step(game, Keys.LeftAlt);
            if (action == "jump") (air ??= new()).Add(frame);
            else if (air != null)
            {
                jumps.Add(air);
                air = null;
            }
        }
        return jumps;
    }

    [TestMethod]
    public void CielHair_OneFlatJump_ShowsItsFourFramesInOrderFromTheTakeOff()
    {
        using var game = OnFlatGround("cash-ciel-jump.png", Ciel);
        var jumps = TwoJumps(game);
        Assert.AreEqual(2, jumps.Count);
        foreach (var jump in jumps)
        {
            // In the air for 34 steps, the last of which lands: 33 frames of the jump pose, 142 ms for each hair frame.
            Assert.AreEqual(34 * FrameMs, PlayerMover.FlatJumpMs, 0.01f);
            Assert.AreEqual(33, jump.Count);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, jump.Distinct().ToArray());
            CollectionAssert.AreEqual(jump.OrderBy(f => f).ToList(), jump, "no frame comes back within the jump");
            CollectionAssert.AreEqual(new[] { 8, 9, 8, 8 }, jump.GroupBy(f => f).Select(g => g.Count()).ToArray());
        }
    }

    [TestMethod]
    public void OtherHair_Jumps_WithItsOneFrame()
    {
        using var game = OnFlatGround("cash-plain-jump.png", ItemData.DefaultHair);
        var jumps = TwoJumps(game);
        Assert.AreEqual(2, jumps.Count);
        Assert.IsTrue(jumps.SelectMany(j => j).All(f => f == 0));
    }

    // Another player's State carries the frame: the doll draws that hair frame over the one body frame.
    [TestMethod]
    public void CielHairJump_OfAnotherPlayer_DrawsTheFrameItSends()
    {
        using var game = OnFlatGround("cash-peer-jump.png", ItemData.DefaultHair);
        var drawn = new List<string>();
        for (int frame = 0; frame < 4; frame++)
        {
            var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "jump", frame, 0, null, null, Ciel, ItemData.DefaultFace)!;
            var hair = parts.Where(p => p.Img == Ciel.ToString("D8")).Select(p => p.Image).ToList();
            Assert.IsTrue(hair.Count > 0 && hair.All(image => image.Contains($"/jump/{frame}_")), $"hair of frame {frame}");
            drawn.Add(parts.Single(p => p.Image.EndsWith("_body.png")).Image);
        }
        Assert.AreEqual(1, drawn.Distinct().Count(), "one body frame");

        // The States of those frames are taken in; a frame no doll has is not.
        for (int frame = 0; frame <= 4; frame++)
            Assert.AreEqual(frame < 4, frame < (int)TestGame.Call(game, "FrameCount", "jump")!);
        Assert.AreEqual(1, TestGame.Get<Dictionary<(int, string), CharaData>>(game, "_charas")[(0, "jump")].Frames.Count);
    }

    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "manifest.json"))) return Path.Combine(d.FullName, "assets");
        }
    }

    [TestMethod]
    public void BeautyList_ScrollsByWheelBarAndSearchToEveryLook()
    {
        using var game = TestGame.Loaded("cash-beauty-test.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseBeauty();
        window.Build();

        Assert.AreEqual(23, Cells(window).Count);
        Assert.AreEqual(12, Shown(window).Length);
        Assert.AreEqual("Waxed Hair", Shown(window)[0]);
        Point first = Cells(window)[0].Cell.Get<Rect>()!.Offset;

        // 23 looks are 4 rows: two notches reach the bottom, more notches stay there.
        for (int i = 1; i <= 3; i++) window.UpdateWheel(-120 * i);
        CollectionAssert.AreEqual(Cells(window).Skip(12).Select(c => c.Name).ToArray(), Shown(window));
        Assert.AreEqual("Angela Hair", Shown(window)[^1]);
        Assert.AreEqual(first, Cells(window)[12].Cell.Get<Rect>()!.Offset);

        // A drag to the top of the track brings the first row back.
        var bar = (ScrollBar)Field("_beautyBar").GetValue(window)!;
        bar.Owner.Get<Rect>()!.Screen = new Rectangle(822, 290, 3, 331);
        bar.Grab(621);
        window.DragScroll(false, 290);
        Assert.AreEqual("Waxed Hair", Shown(window)[0]);
        Assert.AreEqual(12, Shown(window).Length);

        // A search fills the list from the top, whatever the scroll position was.
        window.UpdateWheel(-120 * 4);
        Search(window, "Angel");
        CollectionAssert.AreEqual(new[] { "Angelo Hair", "Angela Hair" }, Shown(window));
        Assert.AreEqual(first, Cells(window).First(c => c.Cell.Enabled).Cell.Get<Rect>()!.Offset);

        window.PoseFace();
        window.Build();
        Search(window, "");
        Assert.AreEqual(262, Cells(window).Count);
        Assert.AreEqual(12, Shown(window).Length);
        window.PoseBeautyBottom();
        window.Build();
        Assert.AreEqual("Dark Melin Face", Shown(window)[^1]);
        Assert.AreEqual(10, Shown(window).Length);
        Assert.AreEqual(22062, ((CharaSlot)Field("_previewChara").GetValue(window)!).Face);
    }
}
