using System.Reflection;
using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class GolluxAcceptFixesClientTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MushTown.sln")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "repo root not found");
        return dir.FullName;
    }

    [TestMethod]
    public void ReadMoveKeys_ReverseFlipsUpDownAndLeftRight_AndFreshUpFollowsDownKey()
    {
        // Normal: Up triggers Up/FreshUp, Down triggers Down, Right = +1, Left = -1.
        var normalUp = MushTownGame.ReadMoveKeys(false, false, false, false, upDown: true, downDown: false, upFresh: true, downFresh: false);
        Assert.AreEqual((true, true, false, 0), normalUp);
        var normalMove = MushTownGame.ReadMoveKeys(false, false, false, rightDown: true, false, false, false, false);
        Assert.AreEqual(1, normalMove.Dir);

        // Reversed: Down key triggers Up/FreshUp (enters portals), Up key triggers Down, Left/Right swap.
        var revPortal = MushTownGame.ReadMoveKeys(false, true, false, false, upDown: false, downDown: true, upFresh: false, downFresh: true);
        Assert.AreEqual((true, true, false, 0), revPortal);
        var revDown = MushTownGame.ReadMoveKeys(false, true, false, false, upDown: true, downDown: false, upFresh: true, downFresh: false);
        Assert.AreEqual((false, false, true, 0), revDown);
        var revRight = MushTownGame.ReadMoveKeys(false, true, false, rightDown: true, false, false, false, false);
        Assert.AreEqual(-1, revRight.Dir);
        var revLeft = MushTownGame.ReadMoveKeys(false, true, leftDown: true, false, false, false, false, false);
        Assert.AreEqual(1, revLeft.Dir);

        // Stunned: ignores all input regardless of Reverse.
        Assert.AreEqual((false, false, false, 0), MushTownGame.ReadMoveKeys(true, true, true, false, true, true, true, true));
    }

    [TestMethod]
    public void Lucia_UsesShopCoin_WithoutChangingInventoryAndMesoIcons()
    {
        using var game = TestGame.Loaded("lucia-shop.png", new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage });
        TestGame.Call(game, "LoadShops");
        var shops = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops");
        TestGame.Set(game, "_shopStock", shops[GolluxData.LuciaNpc].Stock);
        var icon = (string)TestGame.Call(game, "ShopCurrencyIcon")!;
        Assert.AreEqual("item/4310288_shop.png", icon);
        Assert.IsTrue(File.Exists(Path.Combine(RepoRoot(), "assets", icon)));
        Assert.AreEqual("item/4310288.png", TestGame.Get<Dictionary<int, ItemData>>(game, "_items")[ItemData.GolluxCoin].Image);
        TestGame.Set(game, "_shopStock", shops[3003100].Stock);
        Assert.AreEqual("ui/shop_meso.png", TestGame.Call(game, "ShopCurrencyIcon"));
    }

    [TestMethod]
    public void NonSpineBoss_ScreenBoxAndHead_UseRealBox_NotCanvasOriginY()
    {
        string mobDir = Path.Combine(RepoRoot(), "assets", "mob");
        foreach (var (mobId, expectedTopY) in new[]
        {
            (GolluxData.P1JawMob, -266f),
            (GolluxData.P2EyesMob, -397f),
            (GolluxData.P3JewelMob, -637f),
        })
        {
            var data = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(mobDir, $"{mobId}.json")))!;
            var art = new MobArt { Data = data, Mob = mobId, X = GolluxData.BossX, Y = GolluxData.BossY, FacingRight = false };
            art.SetAction("stand");
            Assert.IsNotNull(art.ScreenBox, $"boss {mobId} should expose ScreenBox");
            Assert.AreEqual(expectedTopY, art.Head.Y, 2f, $"boss {mobId} Head.Y should match stand/0 box top, not canvas OriginY");
        }

        // Ordinary non-boss mob keeps ScreenBox == null (unchanged anchor rule).
        var snail = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(mobDir, "100000.json")))!;
        var snailArt = new MobArt { Data = snail, Mob = 100000, X = 0, Y = 0, FacingRight = false };
        snailArt.SetAction(snail.Idle);
        Assert.IsNull(snailArt.ScreenBox);
    }

    [TestMethod]
    public void GolluxPreload_QueuesAllPhasesWarningsEffectsAndStatus_ExcludesAttackHits()
    {
        using var game = TestGame.Loaded("gollux-preload", new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage });
        TestGame.Call(game, "EnterMap", GolluxData.HeadMap);

        var preload = (BossSpinePreloader)typeof(MushTownGame).GetField("_bossPreload", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        Assert.IsTrue(preload.Active);
        var seenLabels = new List<string>();
        while (preload.Active)
        {
            if (preload.Step()) seenLabels.Add(preload.LastLabel);
        }
        Assert.IsFalse(preload.Active);
        CollectionAssert.Contains(seenLabels, "mob 9390600");
        CollectionAssert.Contains(seenLabels, "mob 9390601");
        CollectionAssert.Contains(seenLabels, "warnings 9390601");
        CollectionAssert.Contains(seenLabels, "effects 9390601");
        CollectionAssert.Contains(seenLabels, "mob 9390602");
        CollectionAssert.Contains(seenLabels, "mob 9390620");
        CollectionAssert.Contains(seenLabels, "mob 9390621");
        CollectionAssert.Contains(seenLabels, "mob 9390622");
        CollectionAssert.Contains(seenLabels, "mob 9390623");
        CollectionAssert.Contains(seenLabels, "mob 9601462");
        CollectionAssert.Contains(seenLabels, "gollux effect sheets");
        Assert.IsFalse(seenLabels.Any(l => l.Contains("hit", StringComparison.OrdinalIgnoreCase)), "unused AttackHits must not be preloaded");

        // All combat & reward mob definitions are loaded and validated by the preloader steps (in --shot TestGame mode, TextureResources.Load skips GPU upload).
        var mobData = (Dictionary<int, MobData>)typeof(MushTownGame).GetField("_mobData", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        foreach (int id in new[] { GolluxData.P1JawMob, GolluxData.P2EyesMob, GolluxData.P3JewelMob, 9390620, 9390621, 9390622, GolluxData.VeilstoneHardMob, GolluxData.RewardHeartMob })
            Assert.IsTrue(mobData.ContainsKey(id), $"mob {id} should be cached");
        var textures = typeof(MushTownGame).GetProperty("_textures", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        var contains = textures.GetType().GetMethod("ContainsKey")!;
        foreach (var hit in mobData[GolluxData.P2EyesMob].AttackHits ?? new())
            Assert.IsFalse((bool)contains.Invoke(textures, new object[] { hit.Frames[0].Image })!, "unused AttackHits must not enter texture cache");
    }
}
