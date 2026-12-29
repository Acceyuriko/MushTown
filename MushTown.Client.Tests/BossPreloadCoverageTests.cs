using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class BossPreloadCoverageTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return d.FullName;
        Assert.Inconclusive("repo root not found");
        return "";
    }

    [TestMethod]
    public void Catalog_CoversAllImplementedBossesAndSubMaps_AndAllAssetsExist()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        CollectionAssert.AreEquivalent(
            new[] { "zakum", "gollux", "pierre", "vonbon", "queen", "vellum", "cygnus", "pno", "cpb", "cpap" },
            BossPreloadCatalog.All.Select(m => m.Key).ToArray());

        // Every ImplementedBoss battle map must map to a manifest.
        var implementedField = typeof(MushTownGame).GetField("ImplementedBoss", BindingFlags.NonPublic | BindingFlags.Static)!;
        var implemented = ((ValueTuple<int, int, int>[])implementedField.GetValue(null)!);
        foreach (var (_, _, battleMap) in implemented)
            if (battleMap != PrincessNoData.WaitingMap)
                Assert.IsNotNull(BossPreloadCatalog.ForMap(battleMap), $"ImplementedBoss map {battleMap} missing BossPreloadManifest");
        Assert.IsNotNull(BossPreloadCatalog.ForMap(PrincessNoData.BattleMap));
        Assert.IsNull(BossPreloadCatalog.ForMap(PrincessNoData.WaitingMap), "waiting room must not trigger battle preload");

        // Dual-map Bosses must share the exact same manifest instance.
        Assert.AreSame(BossPreloadCatalog.ForMap(GolluxData.HeartMap), BossPreloadCatalog.ForMap(GolluxData.HeadMap));
        Assert.AreSame(BossPreloadCatalog.ForMap(CraData.VonBonMap), BossPreloadCatalog.ForMap(CraData.VonBonRealmMap));
        Assert.AreSame(BossPreloadCatalog.ForMap(CygnusData.BattleMap), BossPreloadCatalog.ForMap(CygnusData.BanishMap));
        Assert.AreSame(BossPreloadCatalog.ForMap(PinkBeanData.BattleMap), BossPreloadCatalog.ForMap(PinkBeanData.BanishMap));
        Assert.IsNull(BossPreloadCatalog.ForMap(GolluxData.RewardMap), "reward map must not register a battle preload manifest");

        // Mob coverage invariants.
        var craMobs = new[] { BossPreloadCatalog.Pierre, BossPreloadCatalog.VonBon, BossPreloadCatalog.Queen, BossPreloadCatalog.Vellum }
            .SelectMany(m => m.MobIds).ToHashSet();
        CollectionAssert.IsSubsetOf(CraData.MobIds, craMobs.ToArray());
        CollectionAssert.IsSubsetOf(CygnusData.MobIds, BossPreloadCatalog.Cygnus.MobIds);
        CollectionAssert.IsSubsetOf(PrincessNoData.MobIds, BossPreloadCatalog.PrincessNo.MobIds);
        CollectionAssert.IsSubsetOf(PinkBeanData.MobIds, BossPreloadCatalog.ChaosPinkBean.MobIds);
        CollectionAssert.IsSubsetOf(PapulatusData.MobIds, BossPreloadCatalog.ChaosPapulatus.MobIds);
        CollectionAssert.IsSubsetOf(
            new[] { 9390600, 9390601, 9390602, 9390620, 9390621, 9390622, 9390623, 9601462 },
            BossPreloadCatalog.Gollux.MobIds);

        // Every referenced asset file must exist on disk.
        foreach (var m in BossPreloadCatalog.All)
        {
            foreach (int id in m.MobIds)
                Assert.IsTrue(File.Exists(Path.Combine(assets, "mob", $"{id}.json")), $"{m.Key}: missing mob/{id}.json");
            foreach (string key in m.EffectSheets.Concat(m.DebuffEffects).Concat(m.AtomEffects))
            {
                if (key == PrincessNoData.GoldfishBallArt)
                {
                    CollectionAssert.Contains(m.MobIds, PrincessNoData.GoldfishMob);
                    continue; // attack ball frames live in mob JSON
                }
                string path = key.Contains('/') ? Path.Combine(assets, $"{key}.json") : Path.Combine(assets, "effect", $"{key}.json");
                Assert.IsTrue(File.Exists(path), $"{m.Key}: missing {path}");
            }
        }
    }

    [TestMethod]
    public void EnterMap_HasNoPerBossPreloadSpecialCases_AndUsesSingleEffectCache()
    {
        string gamePath = Path.Combine(RepoRoot(), "MushTown.Client", "Game", "MushTownGame.cs");
        string source = File.ReadAllText(gamePath);
        int start = source.IndexOf("private void EnterMap(int mapId)", StringComparison.Ordinal);
        int end = source.IndexOf("private void SnapCamera()", start, StringComparison.Ordinal);
        Assert.IsTrue(start >= 0 && end > start, "could not locate EnterMap body");
        string enterMap = source[start..end];

        Assert.IsTrue(enterMap.Contains("BossPreloadCatalog.ForMap(mapId)", StringComparison.Ordinal));
        Assert.IsTrue(enterMap.Contains("BeginBossPreload(manifest)", StringComparison.Ordinal));
        Assert.IsFalse(enterMap.Contains("PreloadCygnusEffects", StringComparison.Ordinal));
        Assert.IsFalse(enterMap.Contains("BeginGolluxPreload", StringComparison.Ordinal));
        Assert.IsFalse(enterMap.Contains("BeginBossSpinePreload", StringComparison.Ordinal));
        Assert.IsFalse(enterMap.Contains("!CraData.IsCraMap", StringComparison.Ordinal));
        Assert.IsFalse(enterMap.Contains("!CygnusData.IsCygnusMap", StringComparison.Ordinal));

        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        Assert.IsNotNull(typeof(MushTownGame).GetField("_effectSheetCache", flags), "unified _effectSheetCache must exist");
        Assert.IsNull(typeof(MushTownGame).GetField("_effectFrames", flags), "old _effectFrames cache must be removed");
        Assert.IsNull(typeof(MushTownGame).GetField("_craStatusArt", flags), "old _craStatusArt cache must be removed");
    }

    [TestMethod]
    public void EffectCache_SharesSingleEntry_ForGolluxReflect()
    {
        using var game = TestGame.Loaded("single-cache.png", new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage });
        var cache = TestGame.Get<Dictionary<string, (UiFramesData Raw, List<MobFrame> Frames)>>(game, "_effectSheetCache");
        int before = cache.Count;
        var frames = (List<MobFrame>)TestGame.Call(game, "EffectFrames", "gollux_reflect")!;
        var raw = (UiFramesData)TestGame.Call(game, "LoadCraStatusArt", "gollux_reflect")!;
        Assert.AreEqual(before + 1, cache.Count, "EffectFrames and LoadCraStatusArt must share one cache entry");
        Assert.AreSame(frames, cache["gollux_reflect"].Frames);
        Assert.AreSame(raw, cache["gollux_reflect"].Raw);
    }

    [TestMethod]
    public void AllBossMaps_PreloadOnEntry_BlockBossReady_AndSubMapsSkipSecondLoad()
    {
        _ = RepoRoot();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");

        // Von Bon (dual-map: 105200510 -> 105200520)
        TestGame.Call(game, "EnterMap", CraData.VonBonMap);
        Assert.IsTrue(preload.Active, "Von Bon battle map must start preload");
        TestGame.Set(game, "_mapFrameDrawn", true);
        TestGame.Set(game, "_loadBeat", 0);
        TestGame.Call(game, "SendBossReadyIfDue");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_bossReadySentMap"), "BossReady must wait until preload finishes");
        while (preload.Active) preload.Step();
        TestGame.Call(game, "SendBossReadyIfDue");
        Assert.AreEqual(CraData.VonBonMap, TestGame.Get<int>(game, "_bossReadySentMap"));
        TestGame.Call(game, "EnterMap", CraData.VonBonRealmMap);
        Assert.IsFalse(preload.Active, "Von Bon realm sub-map must reuse preloaded manifest");

        // Cygnus (dual-map: 271040100 -> 271040300)
        TestGame.Call(game, "EnterMap", CygnusData.BattleMap);
        Assert.IsTrue(preload.Active, "Cygnus battle map must start preload");
        while (preload.Active) preload.Step();
        TestGame.Call(game, "EnterMap", CygnusData.BanishMap);
        Assert.IsFalse(preload.Active, "Cygnus banish sub-map must reuse preloaded manifest");

        // Single-map CRA bosses & Princess No 5th floor
        foreach (int mapId in new[] { CraData.PierreMap, CraData.QueenMap, CraData.VellumMap, PrincessNoData.BattleMap })
        {
            TestGame.Call(game, "EnterMap", mapId);
            Assert.IsTrue(preload.Active, $"CRA map {mapId} must start preload");
            while (preload.Active) preload.Step();
        }
    }

    [TestMethod]
    public void Update_DuringBossPreload_AdvancesAtMostOneStepPerDraw()
    {
        _ = RepoRoot();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var screenEnum = typeof(MushTownGame).GetNestedType("Screen", BindingFlags.NonPublic)!;
        TestGame.Set(game, "_screen", Enum.Parse(screenEnum, "Game"));
        TestGame.Call(game, "TravelTo", CraData.PierreMap);

        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        Assert.IsTrue(preload.Active);
        Assert.AreEqual(0, preload.Done);

        var gt = new Microsoft.Xna.Framework.GameTime(TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16));
        for (int i = 0; i < 5; i++) TestGame.Call(game, "Update", gt);
        Assert.AreEqual(1, preload.Done, "5 catch-up Update ticks without Draw must advance only 1 preload step");

        TestGame.Call(game, "DrawBossLoading");
        Assert.IsFalse(TestGame.Get<bool>(game, "_preloadSteppedThisDraw"), "DrawBossLoading must unlock next preload step");
        TestGame.Call(game, "Update", gt);
        Assert.AreEqual(2, preload.Done, "next Update after Draw advances step 2");
    }

    [TestMethod]
    public void BattleImages_ColdEntryHotReturnCancellationAndMissingTexture()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var screen = typeof(MushTownGame).GetNestedType("Screen", BindingFlags.NonPublic)!;
        TestGame.Set(game, "_screen", Enum.Parse(screen, "Game"));
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = new SaveData();
        session.Save.Slots[0] = new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage };
        session.Slot = 0;
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "BuildGameScene");
        TestGame.Call(game, "EnterMap", PapulatusData.LobbyMap);
        TestGame.Set(game, "_loadBeat", 0);
        TestGame.Call(game, "Draw", new Microsoft.Xna.Framework.GameTime()); // warm shared HUD and lobby minimap mark
        var resources = TestGame.Get<TextureResources>(game, "_resources");
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        var cache = TestGame.Get<Dictionary<string, (UiFramesData Raw, List<MobFrame> Frames)>>(game, "_effectSheetCache");
        void Enter(int map) => TestGame.Call(game, "EnterMap", map);
        void Finish() { while (preload.Active) preload.Step(); }
        void CheckMissingFrame(int map, string path)
        {
            Assert.IsTrue(resources.Textures.Remove(path, out var removed));
            removed.Dispose();
            int reads = resources.SyncLoads;
            Enter(map);
            Assert.IsTrue(preload.Active, path);
            Finish();
            Assert.IsTrue(resources.Textures.ContainsKey(path), path);
            Assert.AreEqual(1, resources.SyncLoads - reads, path);
        }
        void Measure(string label, Action action)
        {
            int reads = resources.SyncLoads;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            action();
            Console.WriteLine($"{label}: {sw.Elapsed.TotalMilliseconds:F1} ms, sync reads={resources.SyncLoads - reads}");
        }

        foreach (var m in new[] { BossPreloadCatalog.ChaosPapulatus, BossPreloadCatalog.PrincessNo })
        {
            int map = m.Maps[0];
            Measure($"{m.Key} enter", () => Enter(map));
            Assert.IsTrue(preload.Active);
            var paths = m.BattleImages!(game);
            Assert.IsTrue(paths.Length > 16);
            Assert.IsFalse(paths.Any(resources.Textures.ContainsKey));
            Measure($"{m.Key} preload", () =>
            {
                while (preload.Active && preload.Done < preload.Total && preload.LastLabel != $"{m.Key} battle images")
                    preload.Step();
                Assert.IsTrue(preload.Active);
                Assert.IsTrue(paths.Count(resources.Textures.ContainsKey) < paths.Length);
                Finish();
            });
            Assert.IsTrue(paths.All(resources.Textures.ContainsKey));
            Console.WriteLine($"{m.Key} battle images={paths.Length}");
            TestGame.Set(game, "_loadBeat", 0);
            TestGame.Call(game, "SendBossReadyIfDue");
            Assert.AreEqual(0, TestGame.Get<int>(game, "_bossReadySentMap"));
            if (map == PapulatusData.BattleMap) TestGame.Call(game, "PosePapulatusP2Shot", "cpap3-laser");
            int reads = resources.SyncLoads;
            Measure($"{m.Key} first draw", () => TestGame.Call(game, "Draw", new Microsoft.Xna.Framework.GameTime()));
            Assert.AreEqual(reads, resources.SyncLoads);
            TestGame.Call(game, "SendBossReadyIfDue");
            Assert.AreEqual(map, TestGame.Get<int>(game, "_bossReadySentMap"));
            if (map == PapulatusData.BattleMap)
            {
                var room = game.PapulatusRoomState!.Value with { LaserPair = -1, RouletteLeftMs = 45000, RouletteMinutes = 150, RoulettePcts = [1, 10, 100, 0, 10, 1] };
                foreach (var state in new[] { room, room with { RouletteSealedMask = 2 }, room with { RouletteLeftMs = 0, AlarmLeftMs = 24000 } })
                {
                    TestGame.Call(game, "ApplyPapulatusRoom", state);
                    TestGame.Call(game, "Draw", new Microsoft.Xna.Framework.GameTime());
                    Assert.AreEqual(reads, resources.SyncLoads);
                }
            }

            Enter(PrincessNoData.WaitingMap);
            reads = resources.SyncLoads;
            Measure($"{m.Key} return", () => Enter(map));
            Assert.AreEqual(reads, resources.SyncLoads);
            Assert.IsFalse(preload.Active);
            CheckMissingFrame(map, paths[^1]);
            if (map == PapulatusData.BattleMap)
            {
                CheckMissingFrame(map, "effect/atom_60/start/0.png");
                CheckMissingFrame(map, "papulatus/heal/hand/hour.png");
                CheckMissingFrame(map, "papulatus/alarm/num/4.png");
                CheckMissingFrame(map, "papulatus/gate_1/15.png");
                foreach (string frame in new[] { "8500021/skill3/21", "8500021/skill4/11", "8500022/skill5/21", "8500022/skill6/11", "8500003/stand/0", "8500004/stand/0" })
                    CheckMissingFrame(map, $"mob/{frame}.png");
                var body = TestGame.Get<Dictionary<int, MobData>>(game, "_mobData")[PapulatusData.Phase1Mob];
                CheckMissingFrame(map, body.Actions[0].Frames[0].Image);
            }
        }

        foreach (var m in new[] { BossPreloadCatalog.ChaosPapulatus, BossPreloadCatalog.PrincessNo })
        {
            var paths = m.BattleImages!(game);
            foreach (string path in paths.Take(17))
            {
                Assert.IsTrue(resources.Textures.Remove(path, out var removed));
                removed.Dispose();
            }
            Enter(m.Maps[0]);
            while (preload.Active && !resources.Textures.ContainsKey(paths[0])) preload.Step();
            Assert.IsTrue(preload.Active);
            Assert.IsFalse(resources.Textures.ContainsKey(paths[16]));
            Enter(m == BossPreloadCatalog.PrincessNo ? PapulatusData.BattleMap : PrincessNoData.BattleMap);
            Assert.IsFalse(preload.Active);
            Assert.IsFalse(resources.Textures.ContainsKey(paths[16]));
            Enter(m.Maps[0]);
            Finish();
            Assert.IsTrue(paths.All(resources.Textures.ContainsKey));
        }

        Assert.IsTrue(cache.Remove(PrincessNoData.GoldfishBallArt));
        Enter(PrincessNoData.BattleMap);
        Assert.IsTrue(preload.Active);
        Finish();
        Assert.IsTrue(cache[PrincessNoData.GoldfishBallArt].Frames.All(f => resources.Textures.ContainsKey(f.Image)));
        CheckMissingFrame(PrincessNoData.BattleMap, cache[PrincessNoData.GoldfishBallArt].Frames[0].Image);

        Enter(CraData.PierreMap);
        Finish();
        var hat = TestGame.Get<Dictionary<string, DebuffEffectData>>(game, "_debuffArt")["debuff_cap"];
        CheckMissingFrame(CraData.PierreMap, hat.Start.Frames[0].Image);
    }
}
