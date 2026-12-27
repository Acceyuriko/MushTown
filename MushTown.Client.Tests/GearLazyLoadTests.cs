using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class GearLazyLoadTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string path = Path.Combine(d.FullName, "assets", "manifest.json");
            if (File.Exists(path)) return Path.Combine(d.FullName, "assets");
        }
        Assert.Inconclusive("no exported assets/ above the test output: this check needs the repo");
        throw new InvalidOperationException("unreachable");
    }

    [TestMethod]
    public void Startup_LoadsNoGearJson_AndMenuCharsLoadsOnlyStand1AndWalk1()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        var gear = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        Assert.AreEqual(0, gear.Count);
        Assert.AreEqual(0, game.GearDiskLoads);

        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        chara.CashWorn!.Add(1042232);
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = store.Saves[0];
        session.Slot = 0;

        TestGame.Call(game, "LoadMenuAvatarTextures");
        Assert.IsTrue(gear.ContainsKey(("01042232", "stand1")));
        Assert.IsTrue(gear.ContainsKey(("01042232", "walk1")));
        Assert.IsFalse(gear.ContainsKey(("01042232", "jump")));
        Assert.IsFalse(gear.ContainsKey(("01062145", "stand1")));
        int afterMenu = game.GearDiskLoads;

        // Calling again hits cache with zero extra disk loads.
        TestGame.Call(game, "LoadMenuAvatarTextures");
        Assert.AreEqual(afterMenu, game.GearDiskLoads);
    }

    [TestMethod]
    public void EntryTextures_AndPeerAppearance_LoadOnlyNeededGearOnce()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = store.Saves[0];
        session.Slot = 0;

        var gear = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        Assert.AreEqual(0, gear.Count);
        Assert.AreEqual(0, game.GearDiskLoads);

        var entry = (List<string>)TestGame.Call(game, "EntryTextures")!;
        Assert.IsTrue(entry.Count > 0);
        // "sit" reuses cached stand1 art with no separate gear json disk load (same as CosmeticLazyLoadTests).
        int expectedWorn = chara.WornIds().Where(id => game.Items[id].HasArt)
            .Sum(id => Net.Actions.Count(a => a != "sit" && (bool)TestGame.Call(game, "GearDrawnInAction", id, a)!));
        Assert.AreEqual(expectedWorn, game.GearDiskLoads);
        Assert.IsFalse(gear.ContainsKey(("01062145", "stand1")));

        // Remote peer wearing a cash bottom loads only the actions that draw it (ghoststand skipped, sit reuses stand1).
        int beforePeer = game.GearDiskLoads;
        var peer = new AppearanceEvent(2, 0, ItemData.DefaultHair, ItemData.DefaultFace, new[] { 1062145 }, new[] { ItemData.StarterOverall });
        TestGame.Call(game, "SubmitPeerLook", peer);
        int expectedPeer = Net.Actions.Count(a => a != "sit" && (bool)TestGame.Call(game, "GearDrawnInAction", 1062145, a)!);
        Assert.AreEqual(Net.Actions.Length - 2, expectedPeer);
        Assert.AreEqual(beforePeer + expectedPeer, game.GearDiskLoads);
        Assert.IsTrue(gear.ContainsKey(("01062145", "walk1")));
        Assert.IsTrue(gear.ContainsKey(("01062145", "jump")));
        Assert.IsTrue(gear.ContainsKey(("01062145", "swingO1")));
        Assert.IsFalse(gear.ContainsKey(("01062145", "ghoststand")));

        // Repeated access and MergeParts hit the cache.
        TestGame.Call(game, "SubmitPeerLook", peer);
        Assert.AreEqual(beforePeer + expectedPeer, game.GearDiskLoads);
        var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
        Assert.IsTrue(parts.Any(p => p.Img == "01062145"));
        Assert.AreEqual(beforePeer + expectedPeer, game.GearDiskLoads);
    }

    [TestMethod]
    public void MissingGear_FailsLoudForRegularActions_AndCachesAlertGhostFallback()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = TestGame.Loaded("gear-lazy-missing.png", chara);
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        var missingCache = TestGame.Get<HashSet<(string, string)>>(game, "_gearMissing");

        // Unknown id and transparent (HasArt == false) return null with no exception or disk read.
        Assert.IsNull(TestGame.Call(game, "GetGearArt", 999999, "stand1"));
        Assert.IsNull(TestGame.Call(game, "GetGearArt", 1002186, "stand1"));
        Assert.AreEqual(0, game.GearDiskLoads);

        // Missing regular action for a HasArt item fails loud with FileNotFoundException.
        const int fakeId = 1049999;
        items[fakeId] = new ItemData { ItemId = fakeId, Name = "fake", Slot = "Ma", HasArt = true };
        var ex = Assert.ThrowsException<System.Reflection.TargetInvocationException>(() =>
            TestGame.Call(game, "GetGearArt", fakeId, "stand1"));
        Assert.IsInstanceOfType(ex.InnerException, typeof(FileNotFoundException));
        StringAssert.Contains(ex.InnerException!.Message, "01049999");
        StringAssert.Contains(ex.InnerException.Message, "stand1");

        // Missing alert/ghoststand records negative cache and returns null.
        Assert.IsNull(TestGame.Call(game, "GetGearArt", fakeId, "alert"));
        Assert.IsTrue(missingCache.Contains(("01049999", "alert")));
        Assert.IsNull(TestGame.Call(game, "GetGearArt", fakeId, "ghoststand"));
        Assert.IsTrue(missingCache.Contains(("01049999", "ghoststand")));
        Assert.AreEqual(0, game.GearDiskLoads);

        // EachLookImage skips non-head slots on ghoststand and Af/Ay on ladder/rope.
        var gear = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        var added = new List<string>();
        TestGame.Call(game, "EachLookImage", 0, new List<int> { 1012478, 1022231 }, new List<int> { 1042232 },
            ItemData.DefaultHair, ItemData.DefaultFace, new[] { "ghoststand", "ladder", "rope" }, new Action<string>(added.Add));
        Assert.IsFalse(gear.ContainsKey(("01042232", "ghoststand")));
        Assert.IsFalse(gear.ContainsKey(("01012478", "ladder")));
        Assert.IsFalse(gear.ContainsKey(("01022231", "rope")));
        Assert.IsTrue(gear.ContainsKey(("01012478", "ghoststand")));
        Assert.IsTrue(gear.ContainsKey(("01042232", "ladder")));
        Assert.IsTrue(gear.ContainsKey(("01042232", "rope")));

        // Temp assets folder: fallback reads stand1 once and caches missing alert/ghoststand; bad frames/empty frame fail loud.
        string oldAssets = TestGame.Get<string>(game, "_assetsDir");
        string temp = Path.Combine(Path.GetTempPath(), $"gear-lazy-{Guid.NewGuid():N}");
        try
        {
            const int hatId = 1009998;
            string dir = Path.Combine(temp, "chara", "gear", "01009998");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "stand1.json"),
                """{"Frames":[{"Delay":100,"Parts":[{"Img":"01009998","Image":"chara/gear/01009998/stand1/0.png","X":0,"Y":0,"Z":1}]},{"Delay":100,"Parts":[{"Img":"01009998","Image":"chara/gear/01009998/stand1/1.png","X":0,"Y":0,"Z":1}]},{"Delay":100,"Parts":[{"Img":"01009998","Image":"chara/gear/01009998/stand1/2.png","X":0,"Y":0,"Z":1}]}]}""");
            File.WriteAllText(Path.Combine(dir, "walk1.json"),
                """{"Frames":[{"Delay":100,"Parts":[{"Img":"01009998","Image":"chara/gear/01009998/walk1/0.png","X":0,"Y":0,"Z":1}]},{"Delay":100,"Parts":[{"Img":"01009998","Image":"chara/gear/01009998/walk1/1.png","X":0,"Y":0,"Z":1}]}]}""");
            File.WriteAllText(Path.Combine(dir, "jump.json"),
                """{"Frames":[{"Delay":100,"Parts":[]}]}""");
            items[hatId] = new ItemData { ItemId = hatId, Name = "temp hat", Slot = "Cp", HasArt = true };
            var charas = TestGame.Get<Dictionary<(int, string), CharaData>>(game, "_charas");
            charas[(0, "walk1")] = new CharaData { Frames = { new CharaFrame { Delay = 100 } } };
            TestGame.Set(game, "_assetsDir", temp);

            int loadsBefore = game.GearDiskLoads;
            var fallbackParts = new List<CharaPart>();
            TestGame.Call(game, "AppendGear", fallbackParts, hatId, "alert", 0);
            Assert.AreEqual(1, fallbackParts.Count);
            Assert.AreEqual("chara/gear/01009998/stand1/0.png", fallbackParts[0].Image);
            Assert.IsTrue(missingCache.Contains(("01009998", "alert")));
            Assert.AreEqual(loadsBefore + 1, game.GearDiskLoads);

            fallbackParts.Clear();
            TestGame.Call(game, "AppendGear", fallbackParts, hatId, "ghoststand", 0);
            Assert.AreEqual(1, fallbackParts.Count);
            Assert.IsTrue(missingCache.Contains(("01009998", "ghoststand")));
            Assert.AreEqual(loadsBefore + 1, game.GearDiskLoads);

            // Second alert/ghoststand lookup hits negative cache and stand1 cache with zero disk loads.
            fallbackParts.Clear();
            TestGame.Call(game, "AppendGear", fallbackParts, hatId, "alert", 0);
            TestGame.Call(game, "AppendGear", fallbackParts, hatId, "ghoststand", 0);
            Assert.AreEqual(loadsBefore + 1, game.GearDiskLoads);

            var badCount = Assert.ThrowsException<System.Reflection.TargetInvocationException>(() =>
                TestGame.Call(game, "GetGearArt", hatId, "walk1"));
            Assert.IsInstanceOfType(badCount.InnerException, typeof(InvalidDataException));

            var emptyFrame = Assert.ThrowsException<System.Reflection.TargetInvocationException>(() =>
                TestGame.Call(game, "GetGearArt", hatId, "jump"));
            Assert.IsInstanceOfType(emptyFrame.InnerException, typeof(InvalidDataException));
        }
        finally
        {
            TestGame.Set(game, "_assetsDir", oldAssets);
            if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
        }
    }

    [TestMethod]
    public void CashShop_ScrollAndSearchLoadNoGear_PreviewLoadsOnce()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        using var game = TestGame.Loaded("gear-lazy-shop.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var gear = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        Assert.AreEqual(0, game.GearDiskLoads);

        window.PoseFashionTab(3);
        window.Build();
        var field = typeof(CashShopWindow).GetField("_maxRow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var wheelField = typeof(CashShopWindow).GetField("_lastWheel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        int maxRow = (int)field.GetValue(window)!;
        int wheel = (int)wheelField.GetValue(window)!;
        for (int i = 0; i < maxRow; i++) window.UpdateWheel(wheel -= 120);
        typeof(CashShopWindow).GetField("_search", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(window, "Bat Costume Sweater");
        TestGame.Call(window, "ApplyFilter");

        // Scrolling and searching draw icons only: no gear JSON loaded yet.
        Assert.IsFalse(gear.ContainsKey(("01042232", "stand1")));
        Assert.AreEqual(0, game.GearDiskLoads);

        // Preview loads the item's 18 actions once; toggling off and on hits the cache.
        var cards = ((GameObject)typeof(CashShopWindow).GetField("_cards", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!).Children;
        var btn = cards[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        Assert.IsTrue(gear.ContainsKey(("01042232", "stand1")));
        int afterPreview = game.GearDiskLoads;
        btn = ((GameObject)typeof(CashShopWindow).GetField("_cards", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!).Children[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        btn = ((GameObject)typeof(CashShopWindow).GetField("_cards", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!).Children[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        Assert.AreEqual(afterPreview, game.GearDiskLoads);
    }
}
