using System.Diagnostics;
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
    private static readonly (int Gear, int Cash, string Tab, int Millions)[] Transparent =
    {
        (ItemData.StarterHat, 1002186, "Hats", 40),
        (1012478, 1012057, "Accessories", 35),
        (1022231, 1022048, "Accessories", 35),
        (1032020, 1032024, "Accessories", 35),
        (ItemData.StarterGloves, 1082102, "Gloves", 35),
        (ItemData.StarterShoes, 1072153, "Shoes", 35),
        (ItemData.DemoCape, 1102039, "Cape", 40),
        (ItemData.DemoShield, 1092067, "Weapons", 40),
    };

    [TestMethod]
    public void TransparentFashion_PreviewCancelBuyWearAndRestore()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 295_000_000 };
        chara.Gear = Transparent.Select(row => chara.NewPlainPiece(row.Gear)).ToList();
        using var game = TestGame.Loaded("cash-transparent.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        var sets = TestGame.Get<Dictionary<int, SetData>>(game, "_sets");
        var pieces = chara.Gear.ToArray();
        var stats = WornGear.Modifiers(pieces, items, sets).ToArray();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseFashion();
        window.Build();
        foreach (var (gear, id, tab, millions) in Transparent)
        {
            var row = game.CashShop.Items.Single(i => i.Id == id);
            Assert.AreEqual(("Fashion", tab, 1), (row.Group, row.Tab, row.Count));
            Assert.AreEqual(millions * 1_000_000L, row.Price);
            Assert.AreEqual(items[gear].Slot, items[id].Slot);
            TestGame.Call(window, "SetTab", CashShopCatalog.TabIndex(row.Group, tab));
            window.Build();
            GameObject Card() => Cells(window).Single(c => c.Get<ItemTip>()!.Id() == id);
            for (int click = 0; click < 2; click++)
            {
                var button = Card().Get<Button>()!;
                button.Press();
                button.Press();
                window.Build();
                var preview = (CharaSlot)Field("_previewChara").GetValue(window)!;
                Assert.AreEqual(click == 0, preview.CashWorn!.Contains(id));
                Assert.IsFalse(chara.CashWorn?.Contains(id) == true);
            }
            Card().Children.Single(c => c.Get<Button>() != null).Get<Button>()!.Press();
            window.Build();
            TestGame.Call(window, "BuySingle");
            Assert.IsTrue(Progression.WearCash(chara, id, items), id.ToString());
            window.Build();
        }
        Assert.AreEqual(0L, chara.Mesos);
        CollectionAssert.AreEqual(Transparent.Select(row => row.Cash).ToArray(), chara.CashWorn);
        CollectionAssert.AreEqual(pieces, chara.Gear);
        CollectionAssert.AreEqual(stats, WornGear.Modifiers(chara.Gear, items, sets).ToArray());
        foreach (var row in Transparent)
            Assert.IsTrue(Progression.TakeOffCashFashion(chara, row.Cash, items));
        Assert.AreEqual(0, chara.CashWorn!.Count);
        CollectionAssert.AreEqual(pieces, chara.Gear);
    }

    [TestMethod]
    public void TransparentFashion_HidesOnlyItsSlotAcrossAllActions()
    {
        using var game = TestGame.Loaded("cash-layers.png", new CharaSlot { Name = "hero" });
        string root = AssetsDir();
        var gear = Transparent.Select(row => row.Gear).ToList();
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        TestGame.Call(game, "LoadDollAssets", gear.Append(1032001).ToList());
        var art = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        foreach (string action in Net.Actions.Where(a => a != "sit")) // sit reuses stand1 art
        {
            List<CharaPart> Merge(List<int> worn, List<int>? cash = null, int frame = 0) =>
                (List<CharaPart>)TestGame.Call(game, "MergeParts", action, frame, 0, worn, cash, 30170, ItemData.DefaultFace)!;
            foreach (int id in new[] { 1012478, 1022231, 1032020, 1032001 })
            {
                Assert.IsTrue(items[id].HasArt);
                string img = id.ToString("D8");
                var frames = art[(img, action)].Frames;
                for (int frame = 0; frame < frames.Count; frame++)
                {
                    foreach (var part in frames[frame].Parts)
                        Assert.IsTrue(File.Exists(Path.Combine(root, part.Image)), part.Image);
                    bool hidden = action is "ladder" or "rope" && id is 1012478 or 1022231;
                    Assert.AreEqual(!hidden, Merge(new() { id }, null, frame).Any(p => p.Img == img), $"{action} {id} {frame}");
                }
            }
            foreach (var row in Transparent)
            {
                var without = Merge(gear.Where(id => id != row.Gear).ToList());
                var covered = Merge(gear, new() { row.Cash });
                CollectionAssert.AreEqual(without.Select(p => p.Image).ToArray(), covered.Select(p => p.Image).ToArray(), $"{action} {row.Cash}");
                if (action == "stand1")
                    Assert.IsTrue(Merge(gear).Any(p => p.Img == row.Gear.ToString("D8")), row.Gear.ToString());
            }
        }
    }

    private static readonly int[] UnitSkins = { 286, 307, 276, 280, 294, 301, 277 };
    private static readonly int[] PlainSkins = { 115, 11, 129 };

    // TestGame.Get reads the game's fields only: the window has its own.
    private static FieldInfo Field(string name) => typeof(CashShopWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static IReadOnlyList<GameObject> Cells(CashShopWindow window) =>
        ((GameObject)Field("_cards").GetValue(window)!).Children;

    private static string Caption(GameObject node)
    {
        var text = node.Components.Single(c => c.GetType().Name == "CenterText");
        return ((Func<string>)text.GetType().GetField("_text", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(text)!)();
    }

    private static string[] Shown(CashShopWindow window) =>
        Cells(window).Select(c => Caption(c.Children[1])).ToArray();

    [TestMethod]
    public void SubTabs_CompactClicksUseCatalogIdsEvenAfterEmptySearchAndCatalogChanges()
    {
        using var game = TestGame.Loaded("cash-tabs.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.Host.Enabled = true;
        window.Scene = new Scene();
        window.Scene.Add(window.Host);
        window.Sync();
        int Current() => (int)Field("_tab").GetValue(window)!;
        void Click(int x, int y, int expected)
        {
            window.Scene.Click(x, y);
            window.Sync();
            Assert.AreEqual(expected, Current());
        }

        Assert.AreEqual(2, Current());
        Click(188, 686, 3); // second visible Utility tab is Pets
        Assert.AreEqual(5002197, Cells(window)[0].Get<ItemTip>()!.Id());
        Search(window, "no such item");
        Assert.AreEqual(0, Cells(window).Count);
        Click(278, 686, 4); // Pet Equip stays clickable
        Assert.AreEqual(0, Cells(window).Count);
        Search(window, "");
        Assert.IsTrue(Cells(window).Count > 0);

        Click(800, 740, 0); // Fashion
        Click(310, 686, 3); // Tops follows Outfits
        Assert.AreEqual(1040054, Cells(window)[0].Get<ItemTip>()!.Id());
        Click(390, 686, 4); // Bottoms follows Tops
        Assert.AreEqual(1060001, Cells(window)[0].Get<ItemTip>()!.Id());
        Click(476, 686, 5); // Cape follows Bottoms
        Assert.AreEqual(1102039, Cells(window)[0].Get<ItemTip>()!.Id());
        Assert.AreEqual(18, Cells(window).Count);
        Assert.AreEqual(111, game.CashShop.Items.Count(i => i.Group == "Fashion" && i.Tab == "Cape"));
        Click(738, 686, 8); // Accessories (expanded to 98 items; first page shows 6x3 = 18 cells)
        Assert.AreEqual(18, Cells(window).Count);
        Assert.AreEqual(98, game.CashShop.Items.Count(i => i.Group == "Fashion" && i.Tab == "Accessories"));

        var items = game.CashShop.Items;
        items.RemoveAll(i => i.Group == "Fashion");
        window.Build();
        Assert.AreEqual(-1, Current());
        Assert.AreEqual(0, Cells(window).Count);
        items.Add(new CashShopItem { Group = "Fashion", Tab = "Tops", Id = 1040001, Count = 1, Price = 1 });
        window.Build();
        Assert.AreEqual(3, Current());
        Assert.AreEqual(1040001, Cells(window).Single().Get<ItemTip>()!.Id());

        game.CashShop.Hairs.RemoveAll(h => h.Price > 0);
        Click(920, 740, 1); // Faces first when only free default hair remains
        Assert.AreEqual(game.CashShop.Faces[0].Name, Shown(window)[0]);
        game.CashShop.Faces.Clear();
        window.Build();
        Assert.AreEqual(4, Current());
        Assert.AreEqual("Default Skin", Shown(window)[0]);
    }

    // Exercise the stage boundaries with the real frame loop but a silent game and an in-memory perf log.
    [TestMethod]
    public void Perf_RecordsEachEntryOnceAfterDrawAndNextInput()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        using var log = new MemoryStream();
        TestGame.Set(game, "_perf", true);
        TestGame.Set(game, "_perfLog", new StreamWriter(log) { AutoFlush = true });
        string ReadLog() => System.Text.Encoding.UTF8.GetString(log.ToArray());
        game.RunOneFrame();
        StringAssert.Contains(ReadLog(), "# startup first_draw_ms=");
        TestGame.Set(game, "_screen", Enum.Parse(TestGame.Get<object>(game, "_screen").GetType(), "Game"));
        TestGame.Call(game, "BuildGameScene");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        for (int visit = 1; visit <= 2; visit++)
        {
            TestGame.Call(game, "PerfInputPoll");
            game.ShowWindow(HotkeyAction.CashShop);
            game.RunOneFrame();
            Assert.IsFalse(ReadLog().Contains($"# cashshop visit={visit} "));
            game.RunOneFrame();
            game.RunOneFrame();
            var line = ReadLog().Split('\n').Single(s => s.StartsWith($"# cashshop visit={visit} "));
            foreach (string key in new[] { "shown_ms", "music_ms", "built_ms", "draw_ms", "input_ms", "sync_misses" })
                StringAssert.Contains(line, key + "=");
            window.Close();
        }
        Assert.AreEqual(2, ReadLog().Split('\n').Count(line => line.StartsWith("# cashshop ")));
    }

    // Headless Build timings are not click-to-input measurements. Use the live cache without opening a window or playing sound.
    [TestMethod]
    public void BeautyList_ThreePassesReuseTheSameTextures()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var resources = TestGame.Get<TextureResources>(game, "_resources");
        var cache = (System.Collections.IDictionary)typeof(TextureCache).GetField("_loaded", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(resources.Textures)!;
        void Build(string page)
        {
            int before = resources.SyncLoads;
            long start = Stopwatch.GetTimestamp();
            window.Build();
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Console.WriteLine($"Build {page} ms={ms:F2} misses={resources.SyncLoads - before} cards={Cells(window).Count}");
        }
        for (int i = 0; i < 4; i++) Build($"Utility{i + 1}");
        string[] Stand(CashShopLook look) =>
            ((CharaData)TestGame.Call(game, "GetFaceArt", look.Cosmetic, "stand1")!).Frames
                .SelectMany(f => f.Parts).Select(p => p.Image).ToArray();
        var hidden = game.CashShop.Faces.Skip(12).SelectMany(Stand).Where(path => !cache.Contains(path)).ToArray();
        Assert.IsTrue(hidden.Length > 0);
        window.PoseFace();
        Build("Faces");
        Assert.AreEqual(12, Cells(window).Count);
        Assert.IsTrue(game.CashShop.Faces.Take(12).SelectMany(Stand).All(resources.Textures.ContainsKey));
        Assert.IsFalse(hidden.Any(resources.Textures.ContainsKey));
        int wheel = 0;
        int max = (int)Field("_maxRow").GetValue(window)!;
        int paths = 0;
        using var process = Process.GetCurrentProcess();
        for (int pass = 1; pass <= 3; pass++)
        {
            long allocated = GC.GetTotalAllocatedBytes();
            for (int i = 0; i < max; i++) window.UpdateWheel(wheel -= 120);
            Assert.AreEqual(game.CashShop.Faces[^1].Name, Shown(window)[^1]);
            for (int i = 0; i < max; i++) window.UpdateWheel(wheel += 120);
            Assert.AreEqual(game.CashShop.Faces[0].Name, Shown(window)[0]);
            process.Refresh();
            Console.WriteLine($"Pass {pass} paths={cache.Count} allocated={GC.GetTotalAllocatedBytes() - allocated} private={process.PrivateMemorySize64}");
            if (pass == 1) paths = cache.Count;
            else Assert.AreEqual(paths, cache.Count);
        }
    }

    // Live play draws only what Build loaded (a shot loads on first read and would hide a missing load).
    [TestMethod]
    public void Build_LoadsOnlyCurrentPageAndDialogArt_IncludingHoverAndPress()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        bool Loaded(string name) => textures.ContainsKey($"ui/cashshop_{name}.png");
        void CheckTabs(int group, params string[] expected)
        {
            int Layout(string key) => (int)TestGame.Call(window, "L", key)!;
            var tabs = (List<(int Id, string Name)>)TestGame.Call(window, "VisibleTabs")!;
            CollectionAssert.AreEqual(expected, tabs.Select(t => t.Name).ToArray());
            foreach (var (id, name) in tabs)
            {
                int width = Layout($"sub{group}W{id}");
                int font = Layout("subFont");
                var normal = game.Ui.GetSized(name, font);
                var selected = game.Ui.GetSized(name, font, true);
                Assert.AreNotSame(normal, selected);
                Assert.IsTrue(Math.Max(normal.Width, selected.Width) <= width, name);
            }
        }
        void States(string stem)
        {
            foreach (string suffix in new[] { "n", "h", "p" }) Assert.IsTrue(Loaded($"{stem}_{suffix}"), $"{stem}_{suffix}");
        }
        window.Build();
        CheckTabs(500, "Convenience", "Pets", "Pet Equip");
        Assert.IsTrue(Loaded("menu_500"));
        Assert.IsFalse(Loaded("sub_500_2_sel"));
        States("item_price");
        States("takeoffavatar");
        foreach (string other in new[] { "sub_600_0_sel", "menu_700", "beauty_bg", "beauty_scroll_base", "checkout_single", "checkout_multi", "buyavatar_h" })
            Assert.IsFalse(Loaded(other), other);

        window.PoseBeauty();
        window.Build();
        CheckTabs(700, "Hair Styles", "Faces", "Skin Tones");
        Assert.IsTrue(Loaded("menu_700"));
        Assert.IsFalse(Loaded("sub_700_0_sel"));
        foreach (string f in new[] { "base", "thumb0", "thumb1", "thumb2" })
            Assert.IsTrue(Loaded("beauty_scroll_" + f), f);

        window.PoseCheckout();
        window.Build();
        Assert.IsTrue(Loaded("checkout_single") && Loaded("checkout_entity"));
        Assert.IsFalse(Loaded("checkout_multi"));
        States("checkout_buy");
        States("checkout_cancel");
        States("checkout_gift");
        window.PoseBuyAll();
        window.Build();
        CheckTabs(600, "Weapons", "Hats", "Outfits", "Tops", "Bottoms", "Cape", "Shoes", "Gloves", "Accessories");
        Assert.IsTrue(Loaded("checkout_multi") && Loaded("menu_600"));
        States("buyavatar");
        States("defaultavatar");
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
        chat.ApplyMinimised(false); // chat starts minimised by default; expand it so Build mounts _log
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
                foreach (string action in Net.Actions.Where(a => a != "sit")) // sit reuses stand1 art
                    Assert.IsTrue(File.Exists(Path.Combine(AssetsDir(), "chara", kind, look.Cosmetic.ToString("D8"), $"{action}.json")),
                        $"{look.Name} {action} is not exported");
            }
        }
    }

    [TestMethod]
    public void HairCatalog_AllFramesUseTheRightHairLayersWithAndWithoutAHat()
    {
        using var game = TestGame.Loaded("cash-hair-hat.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        var hat = new List<int> { ItemData.StarterHat };
        TestGame.Call(game, "LoadDollAssets", hat);
        string root = AssetsDir();
        foreach (var look in game.CashShop.Hairs)
        {
            string img = look.Cosmetic.ToString("D8");
            foreach (string action in Net.Actions)
            {
                var frames = ((CharaData)TestGame.Call(game, "GetHairArt", look.Cosmetic, action)!).Frames;
                for (int i = 0; i < frames.Count; i++)
                {
                    var parts = frames[i].Parts;
                    foreach (var part in parts)
                        Assert.IsTrue(File.Exists(Path.Combine(root, part.Image)), part.Image);

                    string[] Hair(List<int>? gear)
                    {
                        var merged = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, i, 0, gear, null, look.Cosmetic, ItemData.DefaultFace)!;
                        if (gear != null) Assert.IsTrue(merged.Any(p => p.Img == ItemData.StarterHat.ToString("D8")), action);
                        return merged.Where(p => p.Img == img).Select(p => p.Image).ToArray();
                    }

                    var bare = Hair(null);
                    var covered = Hair(hat);
                    Assert.IsTrue(bare.Length > 0, $"{img} {action} {i}");
                    Assert.IsTrue(covered.Length > 0, $"{img} {action} {i} hat");
                    if (look.Cosmetic == 30170 && parts.Count == 1)
                        CollectionAssert.AreEqual(covered, bare);
                    else
                        Assert.IsFalse(bare.Any(path => path.EndsWith("_hair.png") || path.EndsWith("_backHairBelowCap.png")));
                    if (look.Cosmetic == 61520 && action is "ladder" or "rope")
                    {
                        StringAssert.EndsWith(bare.Single(), "_backHair.png");
                        StringAssert.EndsWith(covered.Single(), "_backHairBelowCap.png");
                    }
                    Assert.IsFalse(covered.Any(path => path.EndsWith("_hairOverHead.png") || path.EndsWith("_backHairOverCape.png") || path.EndsWith("_backHair.png")));
                    CollectionAssert.AreEquivalent(parts.Select(p => p.Image).ToArray(), bare.Union(covered).ToArray());
                }
            }
        }
    }

    [TestMethod]
    public void HairCatalog_FirstAndLastCanBeFoundTriedAndBought()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 66_000_000 };
        using var game = TestGame.Loaded("cash-hair-ends.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseBeauty();
        window.Build();
        foreach (var (query, id, hair) in new[] { ("waxed", 5157000, 33580), ("Night LEAH", 5157453, 71540) })
        {
            Search(window, query);
            var card = Cells(window).Single(c => c.Get<ItemTip>()!.Id() == id);
            card.Get<Button>()!.Press();
            card.Get<Button>()!.Press();
            window.Build();
            Assert.AreEqual(hair, ((CharaSlot)Field("_previewChara").GetValue(window)!).Hair);
            var price = Cells(window).Single(c => c.Get<ItemTip>()!.Id() == id).Children.Single(c => c.Get<Button>() != null);
            Assert.AreEqual(id, price.Get<ItemTip>()!.Id());
            price.Get<Button>()!.Press();
            window.Build();
            TestGame.Call(window, "BuySingle");
            Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
            window.Build();
        }
        Assert.AreEqual(0L, chara.Mesos);
    }

    [TestMethod]
    public void HairCatalog_SpecialCouponsSurviveReloadAndSwapWithAnExistingHair()
    {
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        using var game = TestGame.Loaded("cash-hair-reload.png", chara);
        const int old = 5157014;
        Assert.IsTrue(CashShop.BuyHair(chara, old, 33_000_000));
        Assert.IsTrue(Progression.WearCash(chara, old, game.Items));
        string path = Path.GetTempFileName();
        try
        {
            foreach (var (id, hair) in new[] { (5150210, 60880), (5150211, 64310), (5150219, 63140), (5150220, 64640), (5157453, 71540) })
            {
                Assert.IsTrue(CashShop.BuyHair(chara, id, 33_000_000));
                Assert.IsTrue(Progression.WearCash(chara, id, game.Items));
                store.Save(path);
                store = SaveStore.Load(path);
                chara = store.Saves[0]!.Slots[0]!;
                Assert.AreEqual(hair, chara.Hair);
                CollectionAssert.Contains(chara.CashWorn!, id);
                Assert.AreEqual(1, Inventory.Count(chara, "dec", old));
                Assert.IsTrue(Progression.TakeOffCashFashion(chara, id, game.Items));
                Assert.AreEqual(ItemData.DefaultHair, chara.Hair);
                Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
                Assert.IsTrue(Progression.WearCash(chara, old, game.Items));
                Assert.AreEqual(45000, chara.Hair);
            }
        }
        finally { File.Delete(path); }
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
        chara.Gear = new() { chara.NewPlainPiece(ItemData.StarterHat) };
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
        try
        {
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
        catch { game.Dispose(); throw; }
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

    // Test-only names and unique IDs. The on-disk catalog and definitions stay unchanged.
    private static CashShopItem[] AddItems(MushTownGame game, int count, bool fashion)
    {
        var defs = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        var rows = new List<CashShopItem>();
        for (int i = 1; i <= count; i++)
        {
            int id = (fashion ? 1708000 : 5900000) + i;
            defs.Add(id, new ItemData { Name = $"Test {i:D4}", Cash = true });
            rows.Add(new CashShopItem
            {
                Id = id,
                Count = 1,
                Price = i * 10000,
                Group = fashion ? "Fashion" : "Utility",
                Tab = fashion ? "Weapons" : "Convenience"
            });
        }
        game.CashShop.Items.AddRange(rows);
        return rows.ToArray();
    }

    [TestMethod]
    public void Search_TypedCaseKeepsIdsOrderAndOriginalNamesBeyondTheFirstScreen()
    {
        using var game = TestGame.Loaded("cash-case.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.Host.Enabled = true;
        window.Scene = new Scene();
        window.Scene.Add(window.Host);
        int wheel = 0;

        void Check(string term, (int Id, string Name)[] expected)
        {
            Assert.IsTrue(expected.Length > 18);
            foreach (string query in new[] { term.ToLowerInvariant(), term.ToUpperInvariant(), term })
            {
                window.Build();
                var box = ((Rectangle)Field("_searchBox").GetValue(window)!).Center;
                window.Scene.Click(box.X, box.Y);
                Assert.IsTrue(window.SearchFocused);
                void Type(KeyboardState keys)
                {
                    window.UpdateKeys(keys, 16);
                    window.UpdateKeys(default, 16);
                }
                var field = (TextField)Field("_searchField").GetValue(window)!;
                for (int i = field.Text.Length; i > 0; i--) Type(new KeyboardState(Keys.Back));
                foreach (char c in query)
                {
                    var key = (Keys)((int)Keys.A + char.ToUpperInvariant(c) - 'A');
                    Type(char.IsUpper(c) ? new KeyboardState(Keys.LeftShift, key) : new KeyboardState(key));
                }
                Assert.AreEqual(query, field.Text);
                int rows = (int)Field("_maxRow").GetValue(window)!;
                var found = new List<(int, string)>();
                for (int n = 0; n <= rows; n++)
                {
                    if (n > 0) window.UpdateWheel(wheel -= 120);
                    var cards = Cells(window);
                    foreach (var card in n == rows ? cards : cards.Take(6))
                        found.Add((card.Get<ItemTip>()!.Id(), Caption(card.Children[1])));
                }
                CollectionAssert.AreEqual(expected, found, query);
                Assert.IsTrue(window.SearchFocused);
            }
        }

        foreach (bool fashion in new[] { false, true })
        {
            var items = AddItems(game, 25, fashion);
            TestGame.Call(window, "SetGroup", fashion ? 600 : 500);
            Check("TeSt", items.Select(i => (i.Id, game.Items[i.Id].Name)).ToArray());
        }
        window.PoseBeauty();
        Check("HaIr", game.CashShop.Hairs.Where(h => h.Price > 0 && h.Name.Contains("hair", StringComparison.OrdinalIgnoreCase))
            .Select(h => (h.ItemId, h.Name)).ToArray());
        window.PoseFace();
        Check("FaCe", game.CashShop.Faces.Where(f => f.Price > 0 && f.Name.Contains("face", StringComparison.OrdinalIgnoreCase))
            .Select(f => (f.ItemId, f.Name)).ToArray());
    }

    [TestMethod]
    public void ItemList_OpeningAndReopeningIgnoreEarlierWheelMovement()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Set(game, "_screen", Enum.Parse(TestGame.Get<object>(game, "_screen").GetType(), "Game"));
        TestGame.Call(game, "BuildGameScene");
        game.CashShop.Items.Clear();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        int[] ids = AddItems(game, 19, false).Select(item => item.Id).ToArray();
        int[] Visible() => Cells(window).Select(card => card.Get<ItemTip>()!.Id()).ToArray();

        void Enter()
        {
            game.ShowWindow(HotkeyAction.CashShop);
            window.Build();
            window.UpdateWheel(game.Input.Wheel);
            CollectionAssert.AreEqual(ids[..18], Visible());
        }

        var mouse = new Point(100, 200);
        game.Input.Poll(default, mouse, false, false, -120);
        Enter();
        game.Input.Poll(default, mouse, false, false, -240);
        window.UpdateWheel(game.Input.Wheel);
        CollectionAssert.AreEqual(ids[6..], Visible());
        window.Close();
        Enter();
    }

    [TestMethod]
    public void ItemList_FiltersBeforePagingAndReachesTheLastPartialRow()
    {
        using var game = TestGame.Loaded("cash-list.png", new CharaSlot { Name = "hero" });
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        int[] Visible() => Cells(window).Select(c => c.Get<ItemTip>()!.Id()).ToArray();
        int wheel = 0;
        foreach (bool fashion in new[] { false, true })
        {
            TestGame.Call(window, "SetGroup", fashion ? 600 : 500);
            var rows = AddItems(game, 1003, fashion);
            foreach (int count in new[] { 0, 18, 19, 1003 })
            {
                game.CashShop.Items = rows.Take(count).ToList();
                var ids = game.CashShop.Items.Select(r => r.Id).ToArray();
                window.Build();
                CollectionAssert.AreEqual(ids.Take(18).ToArray(), Visible());
                window.UpdateWheel(wheel -= 120);
                if (count <= 18)
                {
                    CollectionAssert.AreEqual(ids, Visible());
                    Assert.IsNull(Field("_listBar").GetValue(window));
                    continue;
                }
                CollectionAssert.AreEqual(ids.Skip(6).Take(18).ToArray(), Visible());
                var bar = (ScrollBar)Field("_listBar").GetValue(window)!;
                var track = bar.Owner.Get<Rect>()!;
                track.Screen = new Rectangle(track.Offset, track.Size);
                bar.Grab(track.Screen.Y);
                window.DragScroll(true, track.Screen.Center.Y);
                window.DragScroll(false, track.Screen.Bottom);
                CollectionAssert.AreEqual(ids[^13..], Visible());
                window.UpdateWheel(wheel -= 120);
                CollectionAssert.AreEqual(ids[^13..], Visible());
                Search(window, "TEST 0019");
                CollectionAssert.AreEqual(new[] { ids[18] }, Visible());
                Assert.IsFalse(bar.Owner.Enabled);
                Search(window, $"test {count:D4}");
                CollectionAssert.AreEqual(new[] { ids[^1] }, Visible());
                Search(window, "absent");
                Assert.AreEqual(0, Cells(window).Count);
                Assert.IsTrue(((GameObject)Field("_noResult").GetValue(window)!).Enabled);
                Search(window, "");
                CollectionAssert.AreEqual(ids.Take(18).ToArray(), Visible());
                Assert.IsTrue(bar.Owner.Enabled);
            }
        }
    }

    [TestMethod]
    public void ItemList_TypingFromTheBottomResetsTheRowAndBuysTheFilteredUtilityItem()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1_000_000 };
        using var game = TestGame.Loaded("cash-utility.png", chara);
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var rows = AddItems(game, 79, false);
        AddItems(game, 79, true); // same names in another group
        window.Build();
        var field = (TextField)Field("_searchField").GetValue(window)!;
        field.Focus(default);
        for (int i = 1; i <= 11; i++) window.UpdateWheel(-120 * i);
        Assert.AreEqual(rows[^1].Id, Cells(window)[^1].Get<ItemTip>()!.Id());
        window.UpdateKeys(new KeyboardState(Keys.T), 16);
        Assert.AreEqual(rows[0].Id, Cells(window)[0].Get<ItemTip>()!.Id());
        foreach (Keys key in new[] { Keys.Space, Keys.D0, Keys.D0, Keys.D1, Keys.D9 })
        {
            window.UpdateKeys(new KeyboardState(key), 16);
            window.UpdateKeys(default, 16);
        }
        Assert.IsTrue(window.SearchFocused);
        var item = rows[18];
        var card = Cells(window).Single();
        Assert.AreEqual(item.Id, card.Get<ItemTip>()!.Id());
        var price = card.Children.Single(c => c.Get<Button>() != null);
        Assert.AreEqual(item.Id, price.Get<ItemTip>()!.Id());
        Assert.AreEqual(item.Price.ToString("#,##0"), Caption(price));
        price.Get<Button>()!.Press();
        window.Build();
        TestGame.Call(window, "BuySingle");
        Assert.AreEqual(1, Inventory.Count(chara, "cash", item.Id));
        Assert.AreEqual(1_000_000 - item.Price, chara.Mesos);
    }

    [TestMethod]
    public void ItemList_ScrolledFashionPricePreviewAndPurchaseUseTheSameId()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 500_000_000 };
        using var game = TestGame.Loaded("cash-item.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var weapon = game.CashShop.Items.Single(i => i.Id == 1701000);
        game.CashShop.Items.Remove(weapon);
        int existingWeapons = game.CashShop.Items.Count(i => i.Group == "Fashion" && i.Tab == "Weapons");
        if (existingWeapons < 23) AddItems(game, 23 - existingWeapons, true);
        game.CashShop.Items.Add(weapon);
        TestGame.Call(window, "SetGroup", 600);
        window.Build();
        int maxRow = (int)Field("_maxRow").GetValue(window)!;
        int wheel = (int)Field("_lastWheel").GetValue(window)!;
        for (int i = 0; i < maxRow; i++) window.UpdateWheel(wheel -= 120);
        var card = Cells(window)[^1];
        Assert.AreEqual(weapon.Id, card.Get<ItemTip>()!.Id());
        card.Get<Button>()!.Press();
        card.Get<Button>()!.Press();
        window.Build();
        CollectionAssert.Contains((List<int>)Field("_previewFashion").GetValue(window)!, weapon.Id);
        CollectionAssert.Contains((List<int>)Field("_cart").GetValue(window)!, weapon.Id);
        TestGame.Call(window, "SetTab", 2);
        window.Build();
        Assert.IsFalse(Cells(window).Any(c => c.Get<ItemTip>()!.Id() == weapon.Id));
        TestGame.Call(window, "SetTab", 0);
        window.Build();
        Assert.IsFalse(Cells(window).Any(c => c.Get<ItemTip>()!.Id() == weapon.Id));
        Search(window, game.Items[weapon.Id].Name.ToLowerInvariant());
        var price = Cells(window)[^1].Children.Single(c => c.Get<Button>() != null);
        Assert.AreEqual(weapon.Id, price.Get<ItemTip>()!.Id());
        Assert.AreEqual(weapon.Price.ToString("#,##0"), Caption(price));
        price.Get<Button>()!.Press();
        window.Build();
        Assert.AreEqual(weapon.Id, Field("_checkoutId").GetValue(window));
        TestGame.Call(window, "BuySingle");
        Assert.AreEqual(1, Inventory.Count(chara, "dec", weapon.Id));
        Assert.AreEqual(500_000_000 - weapon.Price, chara.Mesos);
    }

    [TestMethod]
    public void ItemList_CartCheckoutAndNoticeTakeInputBeforeTheCatalog()
    {
        using var game = TestGame.Loaded("cash-wheel.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        AddItems(game, 30, false);
        window.Build();
        int top = Cells(window)[0].Get<ItemTip>()!.Id();
        game.Input.Poll(default, new Point(900, 540), false, false, -120);
        window.UpdateWheel(-120);
        Assert.AreEqual(top, Cells(window)[0].Get<ItemTip>()!.Id());
        game.Input.Poll(default, new Point(100, 200), false, false, -240);
        var bar = (ScrollBar)Field("_listBar").GetValue(window)!;
        var track = bar.Owner.Get<Rect>()!;
        track.Screen = new Rectangle(track.Offset, track.Size);
        bar.Grab(track.Screen.Y);
        TestGame.Call(window, "OpenCheckout", game.CashShop.Items[0]);
        window.DragScroll(false, track.Screen.Bottom);
        window.UpdateWheel(-240);
        Assert.AreEqual(top, Cells(window)[0].Get<ItemTip>()!.Id());
        var cart = (List<int>)Field("_cart").GetValue(window)!;
        cart.AddRange(game.CashShop.Items.Take(5).Select(i => i.Id));
        TestGame.Call(window, "OpenBuyAll");
        window.Build();
        window.UpdateWheel(-360);
        Assert.AreEqual(1, Field("_checkoutScroll").GetValue(window));
        Field("_noticeText").SetValue(window, "notice");
        window.UpdateWheel(-480);
        Assert.AreEqual(1, Field("_checkoutScroll").GetValue(window));
        Assert.AreEqual(top, Cells(window)[0].Get<ItemTip>()!.Id());
    }

    [TestMethod]
    public void SkinItems_DecDoubleClickSwapsBackForFreeAndFullBagKeepsTheWornItem()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        using var game = TestGame.Loaded("skin-items.png", chara);
        var items = game.Items;
        int id = ItemData.SkinItem(4);
        long money = chara.Mesos;
        Assert.IsFalse(chara.DecBag!.Keys.Any(ItemData.IsSkinItem));
        Assert.IsTrue(Inventory.Add(chara, "dec", id, 1));
        for (int i = 0; Inventory.Used(chara, "dec") < Inventory.Capacity; i++)
            Assert.IsTrue(Inventory.Add(chara, "dec", 5157000 + i, 1));

        foreach (int next in new[] { id, ItemData.DefaultSkinItem, id })
        {
            int old = ItemData.SkinItem(chara.Skin);
            Assert.IsFalse(Progression.TakeOffCashFashion(chara, old, items));
            Assert.IsTrue(chara.CashWorn!.Contains(old));
            var hand = new CarryHand();
            int index = chara.DecOrder!.IndexOf(next);
            Assert.AreEqual(HandAct.Moved, hand.Click(chara, "dec", next, items, 0, 0, 0, index));
            Assert.AreEqual(HandAct.Wore, hand.Click(chara, "dec", next, items, 0, 0, 100, index));
            Assert.IsFalse(Progression.WearCash(chara, next, items));
            Assert.AreEqual(1, Inventory.Count(chara, "dec", old));
            Assert.AreEqual(0, Inventory.Count(chara, "dec", next));
            Assert.AreEqual(next == id ? 4 : 0, chara.Skin);
            CollectionAssert.Contains(EquipSlots.Cash(chara, items), ("skin", next));
            Assert.AreEqual((money, ItemData.DefaultHair, ItemData.DefaultFace), (chara.Mesos, chara.Hair, chara.Face));
        }
        Assert.IsTrue(Inventory.Remove(chara, "dec", 5157000, 1));
        Assert.IsTrue(Progression.TakeOffCashFashion(chara, id, items));
        Assert.IsFalse(Progression.TakeOffCashFashion(chara, id, items));
        Assert.AreEqual(0, chara.Skin);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
        Assert.AreEqual(1, Inventory.Count(chara, "dec", ItemData.DefaultSkinItem));
    }

    [TestMethod]
    public void SkinTones_CardsMatchHeadAndBodyAndPreviewDoesNotBuyOrChangeThePlayer()
    {
        var chara = new CharaSlot { Name = "hero", Skin = 4, Hair = ItemData.DefaultHair, Face = ItemData.DefaultFace, Mesos = 100_000_000 };
        Inventory.GiveCashDefaults(chara);
        var worn = chara.CashWorn!.ToArray();
        using var game = TestGame.Loaded("cash-tones.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.Host.Enabled = true;
        window.Scene = new Scene();
        window.Scene.Add(window.Host);
        window.PoseBeauty();
        window.Sync();
        window.Scene.Click(275, 686); // Skin Tones, after Faces
        window.Sync();
        Assert.AreEqual(12, Cells(window).Count);
        CollectionAssert.AreEqual(new[] { "Default Skin", "Skin 1", "Skin 2", "Skin 3", "Skin 4", "Skin 5" }, Shown(window).Take(6).ToArray());

        var cart = (List<int>)Field("_cart").GetValue(window)!;
        void CheckTitle()
        {
            var labels = window.Host.Children.Single().Children.SelectMany(o => o.Components)
                .Where(c => c.GetType().Name == "LeftText")
                .Select(c => ((Func<string>)c.GetType().GetField("_text", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(c)!)());
            CollectionAssert.Contains(labels.ToList(), "Skin Tones");
        }
        CheckTitle();
        int[] bodies = { 2000, 2001, 2002, 2003, 2011, 2012 };
        for (int skin = 0; skin < bodies.Length; skin++)
        {
            int id = ItemData.SkinItem(skin);
            Assert.AreEqual("skin", EquipSlots.CashBox(id, game.Items));
            Assert.AreEqual(id, game.CouponBust(id));
            var bust = (List<CharaPart>)TestGame.Call(game, "LookBustParts", id)!;
            Assert.AreEqual(bodies[skin].ToString("D8"), bust.Single(p => p.Image.EndsWith("_body.png")).Img);
            Assert.AreEqual((bodies[skin] + 10000).ToString("D8"), bust.Single(p => p.Image.EndsWith("_head.png")).Img);
            var card = Cells(window)[skin];
            var price = card.Children[^1];
            Assert.AreEqual(skin == 0 ? "Free" : "27,000,000", Caption(price));
            window.Scene.Layout();
            var point = card.Get<Rect>()!.Screen.Center;
            window.Scene.Click(point.X, point.Y);
            window.Scene.Click(point.X, point.Y);
            window.Sync();
            CheckTitle();
            var preview = (CharaSlot)Field("_previewChara").GetValue(window)!;
            Assert.AreEqual(skin, preview.Skin);
            var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, preview.Skin, null, null, preview.Hair, preview.Face)!;
            Assert.AreEqual(bodies[skin].ToString("D8"), parts.Single(p => p.Image.EndsWith("_body.png")).Img);
            Assert.AreEqual((bodies[skin] + 10000).ToString("D8"), parts.Single(p => p.Image.EndsWith("_head.png")).Img);
            Assert.AreEqual("None", Field("_dialog").GetValue(window)!.ToString());
            CollectionAssert.AreEqual(skin is 0 or 4 ? Array.Empty<int>() : new[] { id }, cart);
            CollectionAssert.AreEqual(worn, chara.CashWorn);
            Assert.AreEqual(4, chara.Skin);
            Assert.AreEqual(100_000_000L, chara.Mesos);
        }

        Search(window, "nothing");
        Assert.AreEqual(0, Cells(window).Count);
        Assert.IsTrue(((GameObject)Field("_noResult").GetValue(window)!).Enabled);
        Search(window, "SKIN 1");
        Assert.AreEqual(11, Cells(window).Count); // Skin 1 and Skin 10..19
        Assert.AreEqual("Skin 1", Shown(window)[0]);
        Cells(window)[0].Get<Button>()!.Press();
        Cells(window)[0].Get<Button>()!.Press();
        window.Sync();
        Assert.AreEqual(1, ((CharaSlot)Field("_previewChara").GetValue(window)!).Skin);
        window.Scene.Click(900, 448); // Revert is available for a skin alone
        window.Sync();
        Assert.AreEqual(4, ((CharaSlot)Field("_previewChara").GetValue(window)!).Skin);
    }

    [TestMethod]
    public void SkinExpansion_All43ActionsUnique_AndLastSkinPreviewBuyRestoreReloadAndPeer()
    {
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        chara.Mesos = 27_000_000;
        using var game = TestGame.Loaded("cash-skins-43.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var items = game.Items;
        var charas = TestGame.Get<Dictionary<(int, string), CharaData>>(game, "_charas");
        string root = AssetsDir();

        // All 43 skins cover all 18 actions with existing PNGs, matching body/head ids, and unique visual signatures.
        var seen = new Dictionary<string, int>();
        var fileHashes = new Dictionary<string, string>();
        using var sha = System.Security.Cryptography.SHA256.Create();
        for (int skin = 0; skin < CharaSlot.SkinCount; skin++)
        {
            string bodyImg = CharaSlot.BodyId(skin).ToString("D8");
            string headImg = CharaSlot.HeadId(skin).ToString("D8");
            var sb = new System.Text.StringBuilder();
            foreach (string action in Net.Actions)
            {
                var data = charas[(skin, action)];
                Assert.AreEqual(charas[(0, action)].Frames.Count, data.Frames.Count, $"skin {skin} {action} frame count");
                sb.Append(action).Append(':');
                foreach (var frame in data.Frames)
                {
                    Assert.IsTrue(frame.Parts.Any(p => p.Img == bodyImg), $"skin {skin} {action} missing body {bodyImg}");
                    Assert.IsTrue(frame.Parts.Any(p => p.Img == headImg), $"skin {skin} {action} missing head {headImg}");
                    foreach (var part in frame.Parts.Where(p => p.Img == bodyImg || p.Img == headImg))
                    {
                        if (!fileHashes.TryGetValue(part.Image, out string? hash))
                        {
                            string path = Path.Combine(root, part.Image);
                            Assert.IsTrue(File.Exists(path), path);
                            hash = Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path)));
                            fileHashes[part.Image] = hash;
                        }
                        sb.Append(part.X).Append(',').Append(part.Y).Append(',').Append(part.Z).Append(',').Append(hash).Append(';');
                    }
                }
            }
            string sig = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
            if (seen.TryGetValue(sig, out int dup))
                Assert.Fail($"duplicate skin art: {skin} ({bodyImg}) == {dup} ({CharaSlot.BodyId(dup)})");
            seen[sig] = skin;
        }
        Assert.AreEqual(43, seen.Count);

        // Scroll to the last skin (42 / body 2052), preview/cancel, buy permanently, and reject duplicate buy.
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseBeauty();
        window.PoseSkin(null);
        window.Build();
        int maxRow = (int)Field("_maxRow").GetValue(window)!;
        Assert.AreEqual(6, maxRow);
        int wheel = (int)Field("_lastWheel").GetValue(window)!;
        for (int i = 0; i < maxRow; i++) window.UpdateWheel(wheel -= 120);
        Assert.AreEqual(7, Cells(window).Count);
        int last = CharaSlot.SkinCount - 1;
        int lastId = ItemData.SkinItem(last);
        var card = Cells(window)[^1];
        Assert.AreEqual(lastId, card.Get<ItemTip>()!.Id());
        Assert.AreEqual($"Skin {last}", Shown(window)[^1]);
        for (int click = 0; click < 2; click++)
        {
            var btn = card.Get<Button>()!;
            btn.Press();
            btn.Press();
            window.Build();
            Assert.AreEqual(click == 0 ? last : 0, ((CharaSlot)Field("_previewChara").GetValue(window)!).Skin);
            Assert.AreEqual(0, chara.Skin);
            Assert.AreEqual(27_000_000L, chara.Mesos);
        }

        card = Cells(window)[^1];
        card.Children[^1].Get<Button>()!.Press();
        window.Build();
        Assert.AreEqual(lastId, Field("_checkoutId").GetValue(window));
        TestGame.Call(window, "BuySingle");
        Assert.AreEqual(0L, chara.Mesos);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", lastId));
        Assert.IsFalse(CashShop.CanBuySkin(chara, lastId));

        // Wear, verify local & peer merge across all 18 actions, save/reload, restore default, and re-wear for free.
        Assert.IsTrue(Progression.WearCash(chara, lastId, items));
        Assert.AreEqual(last, chara.Skin);
        var peer = new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        foreach (string action in Net.Actions)
        {
            var localParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, chara.Skin, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
            var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
            CollectionAssert.AreEqual(localParts.Select(p => p.Image).ToArray(), peerParts.Select(p => p.Image).ToArray(), action);
        }

        string savePath = Path.Combine(Path.GetTempPath(), $"saves-skin42-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(savePath);
            var reloaded = SaveStore.Load(savePath).Saves[0]!.Slots[0]!;
            Assert.AreEqual(last, reloaded.Skin);
            CollectionAssert.Contains(reloaded.CashWorn, lastId);
        }
        finally { File.Delete(savePath); }

        Assert.IsTrue(Progression.TakeOffCashFashion(chara, lastId, items));
        Assert.AreEqual(0, chara.Skin);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", lastId));
        Assert.IsTrue(Progression.WearCash(chara, lastId, items));
        Assert.AreEqual(last, chara.Skin);
        Assert.AreEqual(0L, chara.Mesos);
    }

    [TestMethod]
    public void SkinTones_FilteredPriceAndCartChargeOnceAndKeepTheCurrentSkin()
    {
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        chara.Mesos = 100_000_000;
        using var game = TestGame.Loaded("skin-checkout.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.Host.Enabled = true;
        window.Scene = new Scene();
        window.Scene.Add(window.Host);
        window.PoseBeauty();
        window.PoseSkin(null);
        window.Sync();
        void Click(int x, int y)
        {
            window.Scene.Click(x, y);
            window.Sync();
        }
        int id = ItemData.SkinItem(5);
        Click(90, 440); // Free only previews the starter tone
        Assert.AreEqual("None", Field("_dialog").GetValue(window)!.ToString());
        Assert.AreEqual(0, Inventory.Count(chara, "dec", ItemData.DefaultSkinItem));
        Search(window, "skin 5");
        Click(90, 440);
        Assert.AreEqual(id, Field("_checkoutId").GetValue(window));
        Click(850, 609); // checkout Cancel
        Assert.AreEqual(100_000_000L, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "dec", id));
        Click(90, 440);
        Click(510, 610); // confirm
        TestGame.Call(window, "BuySingle"); // a repeated event after close
        Assert.AreEqual(73_000_000L, chara.Mesos);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
        Assert.AreEqual(0, chara.Skin);
        window.Scene.Click(90, 440);
        Assert.AreEqual("You already own this skin.", Field("_noticeText").GetValue(window));
        Assert.IsTrue(window.EscLayer());
        window.Sync();
        Assert.IsTrue(Progression.WearCash(chara, id, game.Items));
        window.Scene.Click(90, 440);
        Assert.AreEqual("You already own this skin.", Field("_noticeText").GetValue(window));
        Assert.IsTrue(window.EscLayer());
        window.Sync();
        Assert.AreEqual(73_000_000L, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "dec", id));
        Search(window, "");
        Click(222, 350);
        Click(222, 350);
        Click(1200, 630); // Buy All
        Click(510, 715);
        Assert.AreEqual(46_000_000L, chara.Mesos);
        Assert.AreEqual(1, Inventory.Count(chara, "dec", ItemData.SkinItem(1)));
        Assert.AreEqual(5, chara.Skin);

        string path = Path.GetTempFileName();
        try
        {
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(46_000_000L, loaded.Mesos);
            Assert.AreEqual(5, loaded.Skin);
            CollectionAssert.Contains(loaded.CashWorn!, id);
            Assert.AreEqual(1, Inventory.Count(loaded, "dec", ItemData.SkinItem(1)));
            Assert.IsTrue(Progression.WearCash(loaded, ItemData.DefaultSkinItem, game.Items));
            Assert.AreEqual(0, loaded.Skin);
            Assert.AreEqual(1, Inventory.Count(loaded, "dec", id));
            Assert.AreEqual(46_000_000L, loaded.Mesos);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void SkinTones_OldCancelIsGoneAndRevertOrLeavingRestoresAll()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = new SaveData();
        session.Slot = 0;
        var chara = new CharaSlot { Name = "hero", Skin = 2, Hair = ItemData.DefaultHair, Face = ItemData.DefaultFace, Mesos = 42 };
        session.Save.Slots[0] = chara;
        TestGame.Set(game, "_screen", Enum.Parse(TestGame.Get<object>(game, "_screen").GetType(), "Game"));
        TestGame.Call(game, "BuildGameScene");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        CharaSlot Preview() => (CharaSlot)Field("_previewChara").GetValue(window)!;
        var cart = (List<int>)Field("_cart").GetValue(window)!;
        game.ShowWindow(HotkeyAction.CashShop);
        window.Host.Enabled = true;
        window.PoseFaceGear();
        window.Sync();
        var face = game.CashShop.Faces.First(f => f.Cosmetic != chara.Face);
        TestGame.Call(window, "PreviewBeauty", face, true);
        window.Sync();
        void Click(int x, int y)
        {
            window.Scene.Click(x, y);
            window.Sync();
        }
        Click(275, 686);
        Click(90, 350);
        Click(90, 350); // preview default over a non-default player
        Assert.AreEqual(0, Preview().Skin);
        Click(70, 686); // hair
        Assert.AreEqual(0, Preview().Skin);
        Click(275, 686);
        Click(419, 576); // the former Cancel area cannot change the preview
        Assert.AreEqual(0, Preview().Skin);
        Assert.AreEqual(33580, Preview().Hair);
        Assert.AreEqual(face.Cosmetic, Preview().Face);
        CollectionAssert.Contains(Preview().CashWorn!, 1701000);
        CollectionAssert.AreEqual(new[] { 1701000, 5157000, face.ItemId }, cart);

        Click(221, 350);
        Assert.AreEqual(0, Preview().Skin); // one click only selects
        Click(221, 350);
        Assert.AreEqual(1, Preview().Skin);
        CollectionAssert.Contains(cart, ItemData.SkinItem(1));
        Click(221, 350);
        Click(221, 350);
        Assert.AreEqual(2, Preview().Skin);
        CollectionAssert.DoesNotContain(cart, ItemData.SkinItem(1));
        Click(900, 448); // Revert
        Assert.AreEqual(chara.Skin, Preview().Skin);
        Assert.AreEqual(chara.Hair, Preview().Hair);
        Assert.AreEqual(chara.Face, Preview().Face);
        Assert.AreEqual(0, Preview().CashWorn!.Count);
        Assert.AreEqual(0, cart.Count);

        Click(745, 350);
        Click(745, 350);
        Assert.AreEqual(5, Preview().Skin);
        window.Close();
        game.ShowWindow(HotkeyAction.CashShop);
        Assert.AreEqual(2, Preview().Skin);
        Assert.AreEqual(2, chara.Skin);
        Assert.AreEqual(42L, chara.Mesos);
        Assert.AreEqual(0, cart.Count);
    }

    [TestMethod]
    public void BeautySearch_KeepsFocusAndUsesTheFilteredCouponForTipPreviewAndCheckout()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 33_000_000 };
        using var game = TestGame.Loaded("cash-filter.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseFace();
        window.Build();
        var field = (TextField)Field("_searchField").GetValue(window)!;
        field.Focus(default);
        window.UpdateWheel(-120);
        foreach (Keys key in new[] { Keys.M, Keys.E, Keys.L, Keys.I, Keys.N })
            window.UpdateKeys(new KeyboardState(key), 16);
        Assert.AreSame(field, Field("_searchField").GetValue(window));
        Assert.IsTrue(window.SearchFocused);
        Assert.AreEqual("Dark Melin Face", Shown(window)[^1]);
        var last = game.CashShop.Faces[^1];
        var card = Cells(window)[^1];
        Assert.AreEqual(last.ItemId, card.Get<ItemTip>()!.Id());
        card.Get<Button>()!.Press();
        card.Get<Button>()!.Press();
        window.Build();
        Assert.AreEqual(last.Cosmetic, ((CharaSlot)Field("_previewChara").GetValue(window)!).Face);
        var price = Cells(window)[^1].Children.Single(c => c.Get<Button>() != null);
        Assert.AreEqual(last.ItemId, price.Get<ItemTip>()!.Id());
        price.Get<Button>()!.Press();
        window.Build();
        Assert.AreEqual(last.ItemId, Field("_checkoutId").GetValue(window));
        TestGame.Call(window, "BuySingle");
        Assert.AreEqual(1, Inventory.Count(chara, "dec", last.ItemId));
        Assert.AreEqual(0L, chara.Mesos);
        Search(window, "zzz-no-results");
        Assert.AreEqual(0, Cells(window).Count);
        Assert.IsTrue(((GameObject)Field("_noResult").GetValue(window)!).Enabled);
    }

    [TestMethod]
    public void BeautyList_ScrollsByWheelBarAndSearchToEveryLook()
    {
        using var game = TestGame.Loaded("cash-beauty-test.png", new CharaSlot { Name = "hero" });
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseBeauty();
        window.Build();

        var hairs = game.CashShop.Hairs.Where(h => h.Price > 0).ToList();
        Assert.AreEqual(445, hairs.Count);
        Assert.AreEqual(12, Cells(window).Count);
        Assert.AreEqual("Waxed Hair", Shown(window)[0]);
        Point first = Cells(window)[0].Get<Rect>()!.Offset;

        // 445 looks are 75 rows. Seven cards fit on the last two, even after another notch.
        int wheel = 0;
        for (int i = 0; i < 74; i++) window.UpdateWheel(wheel -= 120);
        CollectionAssert.AreEqual(hairs.TakeLast(7).Select(h => h.Name).ToArray(), Shown(window));
        Assert.AreEqual("Night Leah Hair (F)", Shown(window)[^1]);
        Assert.AreEqual(first, Cells(window)[0].Get<Rect>()!.Offset);

        // A drag to the top of the track brings the first row back.
        var bar = (ScrollBar)Field("_listBar").GetValue(window)!;
        bar.Owner.Get<Rect>()!.Screen = new Rectangle(822, 290, 3, 331);
        bar.Grab(621);
        window.DragScroll(false, 290);
        Assert.AreEqual("Waxed Hair", Shown(window)[0]);
        Assert.AreEqual(12, Shown(window).Length);

        // A search fills the list from the top, whatever the scroll position was.
        window.UpdateWheel(wheel - 120);
        Search(window, "Angel");
        CollectionAssert.AreEqual(hairs.Where(h => h.Name.Contains("Angel")).Select(h => h.Name).ToArray(), Shown(window));
        Assert.AreEqual(first, Cells(window)[0].Get<Rect>()!.Offset);

        window.PoseFace();
        window.Build();
        Search(window, "");
        Assert.AreEqual(262, game.CashShop.Faces.Count);
        Assert.AreEqual(12, Cells(window).Count);
        window.PoseBeautyBottom();
        window.Build();
        Assert.AreEqual("Dark Melin Face", Shown(window)[^1]);
        Assert.AreEqual(10, Shown(window).Length);
        Assert.AreEqual(22062, ((CharaSlot)Field("_previewChara").GetValue(window)!).Face);
    }

    [TestMethod]
    public void TopsAndBottoms_SearchLastPreviewBuyFullBagWearAndAllActions()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 57_000_000 };
        chara.Gear = new List<EquipPiece> { chara.NewPlainPiece(ItemData.StarterOverall), chara.NewPlainPiece(ItemData.StarterShoes) };
        using var game = TestGame.Loaded("cash-tops-bottoms.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        var sets = TestGame.Get<Dictionary<int, SetData>>(game, "_sets");
        var tops = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Tops").ToList();
        var bottoms = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Bottoms").ToList();
        Assert.AreEqual(189, tops.Count);
        Assert.AreEqual(169, bottoms.Count);
        // Existing 89 old tops and 69 old bottoms remain intact ahead of the 200 newly appended items (T-20261225233936).
        Assert.AreEqual(1042232, tops[88].Id);
        Assert.AreEqual(32_000_000L, tops[88].Price);
        Assert.AreEqual(1062145, bottoms[68].Id);
        Assert.AreEqual(18_000_000L, bottoms[68].Price);
        Assert.AreEqual(1042185, tops[^1].Id);
        Assert.AreEqual(27_000_000L, tops[^1].Price);
        Assert.AreEqual(1062086, bottoms[^1].Id);
        Assert.AreEqual(30_000_000L, bottoms[^1].Price);

        var statsBefore = WornGear.Modifiers(chara.Gear, items, sets).ToArray();
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        window.PoseFashionTab(3);
        window.Build();

        void FillDec(List<int> added)
        {
            for (int i = 0; Inventory.Used(chara, "dec") < Inventory.Capacity; i++)
            {
                int filler = 5157000 + i;
                Assert.IsTrue(Inventory.Add(chara, "dec", filler, 1));
                added.Add(filler);
            }
        }
        void ClearDec(List<int> added)
        {
            foreach (int filler in added) Assert.IsTrue(Inventory.Remove(chara, "dec", filler, 1));
            added.Clear();
        }
        var fillers = new List<int>();

        // Scroll and search to the last top and bottom, preview/cancel twice, and buy both.
        foreach (var (tab, list, query, expectedId) in new[]
        {
            (3, tops, "JM's Street Gear", 1042185),
            (4, bottoms, "Dark Master Sergeant Skirt for Transformation", 1062086),
        })
        {
            TestGame.Call(window, "SetTab", tab);
            window.Build();
            int wheel = (int)Field("_lastWheel").GetValue(window)!;
            int maxRow = (int)Field("_maxRow").GetValue(window)!;
            for (int i = 0; i < maxRow; i++) window.UpdateWheel(wheel -= 120);
            Assert.AreEqual(expectedId, Cells(window)[^1].Get<ItemTip>()!.Id());

            Search(window, query);
            Assert.AreEqual(1, Cells(window).Count);
            var card = Cells(window)[0];
            Assert.AreEqual(expectedId, card.Get<ItemTip>()!.Id());
            for (int click = 0; click < 2; click++)
            {
                var btn = card.Get<Button>()!;
                btn.Press();
                btn.Press();
                window.Build();
                var preview = (CharaSlot)Field("_previewChara").GetValue(window)!;
                Assert.AreEqual(click == 0, preview.CashWorn!.Contains(expectedId));
                Assert.IsFalse(chara.CashWorn?.Contains(expectedId) == true);
            }

            // Bag full rejects purchase without taking mesos and shows the notice.
            FillDec(fillers);
            card.Children.Single(c => c.Get<Button>() != null).Get<Button>()!.Press();
            window.Build();
            Assert.AreEqual(expectedId, Field("_checkoutId").GetValue(window));
            long mesosBefore = chara.Mesos;
            TestGame.Call(window, "BuySingle");
            Assert.AreEqual(mesosBefore, chara.Mesos);
            Assert.AreEqual(0, Inventory.Count(chara, "dec", expectedId));
            Assert.AreEqual("Your bag is full.", Field("_noticeText").GetValue(window));
            Assert.IsTrue(window.EscLayer());
            window.Build();
            Assert.AreEqual("", Field("_noticeText").GetValue(window));
            ClearDec(fillers);

            // Purchase succeeds once space is available.
            card = Cells(window)[0];
            Assert.AreEqual(expectedId, card.Get<ItemTip>()!.Id());
            card.Children.Single(c => c.Get<Button>() != null).Get<Button>()!.Press();
            window.Build();
            TestGame.Call(window, "BuySingle");
            Assert.AreEqual(1, Inventory.Count(chara, "dec", expectedId));
            Assert.AreEqual(mesosBefore - list[^1].Price, chara.Mesos);
            Search(window, "");
        }

        Assert.AreEqual(0L, chara.Mesos);

        // Wear both over starter overall: stats stay identical, overall is covered, take-off fails when DEC is full.
        Assert.IsTrue(Progression.WearCash(chara, 1042185, items));
        Assert.IsTrue(Progression.WearCash(chara, 1062086, items));
        CollectionAssert.AreEquivalent(new[] { 1042185, 1062086 }, chara.CashWorn);
        CollectionAssert.AreEqual(statsBefore, WornGear.Modifiers(chara.Gear, items, sets).ToArray());

        FillDec(fillers);
        Assert.IsFalse(Progression.TakeOffCashFashion(chara, 1042185, items));
        Assert.IsFalse(Progression.TakeOffCashFashion(chara, 1062086, items));
        ClearDec(fillers);

        // Verify all 358 items + 4 existing coats have valid frames/files across all 18 actions and no exact visual duplicates.
        var allCoatsPants = tops.Concat(bottoms).Select(i => i.Id).Concat(new[] { 1040001, 1040027, 1040045, 1040051 }).Distinct().OrderBy(id => id).ToList();
        TestGame.Call(game, "LoadDollAssets", allCoatsPants.Append(ItemData.StarterOverall).Append(ItemData.StarterShoes).ToList());
        var gearArt = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        string root = AssetsDir();
        var seenSignatures = new Dictionary<string, int>();
        var fileHashes = new Dictionary<string, string>();
        using var sha = System.Security.Cryptography.SHA256.Create();
        foreach (int id in allCoatsPants)
        {
            string img = id.ToString("D8");
            var sb = new System.Text.StringBuilder();
            foreach (string action in Net.Actions.Where(a => a != "sit")) // sit reuses stand1 art
            {
                var data = gearArt[(img, action)];
                sb.Append(action).Append(':');
                foreach (var frame in data.Frames)
                {
                    sb.Append(frame.Delay).Append('[');
                    foreach (var part in frame.Parts)
                    {
                        if (!fileHashes.TryGetValue(part.Image, out string? hash))
                        {
                            string path = Path.Combine(root, part.Image);
                            Assert.IsTrue(File.Exists(path), path);
                            hash = Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path)));
                            fileHashes[part.Image] = hash;
                        }
                        sb.Append(part.X).Append(',').Append(part.Y).Append(',').Append(part.Z).Append(',').Append(hash).Append(';');
                    }
                    sb.Append(']');
                }
            }
            string sig = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
            if (seenSignatures.TryGetValue(sig, out int dup))
                Assert.Fail($"duplicate rendered gear art: {id} == {dup}");
            seenSignatures[sig] = id;
        }

        // Verify walk, jump, attack and all 18 actions render cash top + bottom and cover starter overall (also matches remote peer look).
        var peer = new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        string overallImg = ItemData.StarterOverall.ToString("D8");
        foreach (string action in Net.Actions)
        {
            var localParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, chara.Skin, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
            var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
            bool ghost = action == "ghoststand";
            Assert.AreEqual(!ghost, localParts.Any(p => p.Img == "01042185"), $"top in {action}");
            Assert.AreEqual(!ghost, localParts.Any(p => p.Img == "01062086"), $"bottom in {action}");
            Assert.IsFalse(localParts.Any(p => p.Img == overallImg), $"overall not covered in {action}");
            CollectionAssert.AreEqual(localParts.Select(p => p.Image).ToArray(), peerParts.Select(p => p.Image).ToArray(), $"peer mismatch in {action}");
        }

        Assert.IsTrue(Progression.TakeOffCashFashion(chara, 1042185, items));
        Assert.IsTrue(Progression.TakeOffCashFashion(chara, 1062086, items));
        Assert.AreEqual(0, chara.CashWorn!.Count);
        CollectionAssert.AreEqual(statsBefore, WornGear.Modifiers(chara.Gear, items, sets).ToArray());
    }
}
