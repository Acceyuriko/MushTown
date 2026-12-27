using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CosmeticLazyLoadTests
{
    private const int CielHair = 45000;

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
    public void Startup_LoadsNoHairOrFaceJson_AndMenuCharsLoadsOnlyStand1AndWalk1()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        var hairs = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_hairs");
        var faces = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_faces");
        var hairDirs = TestGame.Get<HashSet<string>>(game, "_hairDirs");
        var faceDirs = TestGame.Get<HashSet<string>>(game, "_faceDirs");

        Assert.AreEqual(0, hairs.Count);
        Assert.AreEqual(0, faces.Count);
        Assert.AreEqual(0, game.HairDiskLoads);
        Assert.AreEqual(0, game.FaceDiskLoads);
        Assert.IsTrue(hairDirs.Count > 0);
        Assert.IsTrue(faceDirs.Count > 0);

        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = store.Saves[0];
        session.Slot = 0;

        TestGame.Call(game, "LoadMenuAvatarTextures");
        string hairImg = chara.Hair.ToString("D8");
        string faceImg = chara.Face.ToString("D8");
        Assert.IsTrue(hairs.ContainsKey((hairImg, "stand1")));
        Assert.IsTrue(hairs.ContainsKey((hairImg, "walk1")));
        Assert.IsFalse(hairs.ContainsKey((hairImg, "jump")));
        Assert.IsTrue(faces.ContainsKey((faceImg, "stand1")));
        Assert.IsTrue(faces.ContainsKey((faceImg, "walk1")));
        Assert.IsFalse(faces.ContainsKey((faceImg, "jump")));
        Assert.AreEqual(2, game.HairDiskLoads);
        Assert.AreEqual(2, game.FaceDiskLoads);

        // Repeat hits cache with zero extra disk reads.
        TestGame.Call(game, "LoadMenuAvatarTextures");
        Assert.AreEqual(2, game.HairDiskLoads);
        Assert.AreEqual(2, game.FaceDiskLoads);
    }

    [TestMethod]
    public void PeerAppearance_AndExtraJumpFrames_LoadOnDemandOnce()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        Assert.AreEqual(0, game.HairDiskLoads);
        Assert.AreEqual(0, game.FaceDiskLoads);
        var appearances = TestGame.Get<Dictionary<int, AppearanceEvent>>(game, "_appearances");
        var peer = new AppearanceEvent(2, 0, CielHair, ItemData.DefaultFace, Array.Empty<int>(), Array.Empty<int>());
        appearances[2] = peer;

        // PeerFrameAllowed loads Ciel's jump art on demand so frame 3 passes validation.
        var state = new RemoteEvent(false, 2, 10000, 0, 0, Net.ActionCode("jump"), 3, true);
        Assert.IsTrue((bool)TestGame.Call(game, "PeerFrameAllowed", state)!);
        Assert.AreEqual(1, game.HairDiskLoads);
        Assert.AreEqual(4, game.Delays("jump", 0, CielHair).Count);
        Assert.AreEqual(4, (int)TestGame.Call(game, "FrameCount", "jump")!);

        // Full peer look loads all hair/face actions once ("sit" reuses cached stand1, so 1 fewer disk load).
        TestGame.Call(game, "SubmitPeerLook", peer);
        int expectedLoads = Net.Actions.Length - 1;
        Assert.AreEqual(expectedLoads, game.HairDiskLoads);
        Assert.AreEqual(expectedLoads, game.FaceDiskLoads);

        TestGame.Call(game, "SubmitPeerLook", peer);
        Assert.AreEqual(expectedLoads, game.HairDiskLoads);
        Assert.AreEqual(expectedLoads, game.FaceDiskLoads);
    }

    [TestMethod]
    public void BeautyPage_FirstScreenLoads12Stand1_SearchAndPreviewLoadOnce()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        using var game = TestGame.Loaded("cosmetic-lazy-shop.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        Assert.AreEqual(0, game.HairDiskLoads);
        Assert.AreEqual(0, game.FaceDiskLoads);

        window.PoseBeauty();
        window.Build();
        Assert.AreEqual(12, game.HairDiskLoads, "first hair page should load only 12 stand1 JSONs");
        Assert.AreEqual(0, game.FaceDiskLoads);

        // Faces first screen loads only 12 stand1 JSONs before any preview loads the doll's full face actions.
        window.PoseFace();
        window.Build();
        Assert.AreEqual(12, game.FaceDiskLoads, "first face page should load only 12 stand1 JSONs");

        // Search last hair and preview it: loads its remaining 17 actions once, toggling hits cache.
        window.PoseBeauty();
        window.Build();
        var lastHair = game.CashShop.Hairs.Last();
        typeof(CashShopWindow).GetField("_search", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, lastHair.Name);
        TestGame.Call(window, "ApplyFilter");
        window.Build();
        int beforePreview = game.HairDiskLoads;
        var cards = ((GameObject)typeof(CashShopWindow).GetField("_cards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Children;
        var btn = cards[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        int afterPreview = game.HairDiskLoads;
        Assert.IsTrue(afterPreview > beforePreview);
        Assert.IsTrue(TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_hairs").ContainsKey((lastHair.Cosmetic.ToString("D8"), "walk1")));

        // Toggle off loads the character's own hair once; toggling on and off again hits the cache.
        btn = ((GameObject)typeof(CashShopWindow).GetField("_cards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Children[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        int afterRestore = game.HairDiskLoads;
        btn = ((GameObject)typeof(CashShopWindow).GetField("_cards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Children[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        btn = ((GameObject)typeof(CashShopWindow).GetField("_cards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Children[0].Get<Button>()!;
        btn.Press();
        btn.Press();
        window.Build();
        Assert.AreEqual(afterRestore, game.HairDiskLoads);
    }

    [TestMethod]
    public void UnknownCosmeticReturnsNull_KnownMissingOrBadJsonFailsLoud()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = TestGame.Loaded("cosmetic-lazy-errors.png", chara);
        TestGame.Call(game, "LoadDollAssets", new List<int>());

        Assert.IsNull(TestGame.Call(game, "GetHairArt", 999999, "stand1"));
        Assert.IsNull(TestGame.Call(game, "GetFaceArt", 999999, "stand1"));
        Assert.AreEqual(0, game.HairDiskLoads);
        Assert.AreEqual(0, game.FaceDiskLoads);

        string oldAssets = TestGame.Get<string>(game, "_assetsDir");
        string temp = Path.Combine(Path.GetTempPath(), $"cosmetic-lazy-{Guid.NewGuid():N}");
        try
        {
            string hairDir = Path.Combine(temp, "chara", "hair", "00039999");
            string faceDir = Path.Combine(temp, "chara", "face", "00029999");
            Directory.CreateDirectory(hairDir);
            Directory.CreateDirectory(faceDir);
            // hair walk1 has 0 frames; face stand1 has 2 frames (body stand1 has 3); hair alert and face walk1 are missing.
            File.WriteAllText(Path.Combine(hairDir, "walk1.json"), """{"Frames":[]}""");
            File.WriteAllText(Path.Combine(hairDir, "jump.json"), """{"Frames":[{"Delay":100,"Parts":[]}]}""");
            File.WriteAllText(Path.Combine(faceDir, "stand1.json"), """{"Frames":[{"Delay":100,"Parts":[]},{"Delay":100,"Parts":[]},{"Delay":100,"Parts":[]},{"Delay":100,"Parts":[]}]}""");

            TestGame.Set(game, "_assetsDir", temp);
            var hairDirs = TestGame.Get<HashSet<string>>(game, "_hairDirs");
            var faceDirs = TestGame.Get<HashSet<string>>(game, "_faceDirs");
            TestGame.Call(game, "ScanAvatarPartDirs", "hair", hairDirs);
            TestGame.Call(game, "ScanAvatarPartDirs", "face", faceDirs);

            var missingHair = Assert.ThrowsException<TargetInvocationException>(() =>
                TestGame.Call(game, "GetHairArt", 39999, "alert"));
            Assert.IsInstanceOfType(missingHair.InnerException, typeof(FileNotFoundException));

            var missingFace = Assert.ThrowsException<TargetInvocationException>(() =>
                TestGame.Call(game, "GetFaceArt", 29999, "walk1"));
            Assert.IsInstanceOfType(missingFace.InnerException, typeof(FileNotFoundException));

            var emptyFrames = Assert.ThrowsException<TargetInvocationException>(() =>
                TestGame.Call(game, "GetHairArt", 39999, "walk1"));
            Assert.IsInstanceOfType(emptyFrames.InnerException, typeof(InvalidDataException));

            var badFaceCount = Assert.ThrowsException<TargetInvocationException>(() =>
                TestGame.Call(game, "GetFaceArt", 29999, "stand1"));
            Assert.IsInstanceOfType(badFaceCount.InnerException, typeof(InvalidDataException));

            // Hair with 1 frame on jump (matching body) succeeds.
            Assert.IsNotNull(TestGame.Call(game, "GetHairArt", 39999, "jump"));
        }
        finally
        {
            TestGame.Set(game, "_assetsDir", oldAssets);
            if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
        }
    }
}
