using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CashShopSetsBatch2Tests
{
    private static readonly (int Id, long Price, string Tab)[] Expected =
    {
        // 6. Master Stellar Set (723)
        (1005209, 35_000_000L, "Hats"),
        (1005210, 35_000_000L, "Hats"),
        (1050497, 45_000_000L, "Outfits"),
        (1051565, 45_000_000L, "Outfits"),
        (1070100, 30_000_000L, "Shoes"),
        (1071117, 30_000_000L, "Shoes"),
        (1103126, 50_000_000L, "Cape"),
        (1103127, 50_000_000L, "Cape"),
        (1702856, 50_000_000L, "Weapons"),
        // 7. Master Shadow Set (758)
        (1005356, 35_000_000L, "Hats"),
        (1050520, 45_000_000L, "Outfits"),
        (1051589, 45_000_000L, "Outfits"),
        (1070111, 30_000_000L, "Shoes"),
        (1071127, 30_000_000L, "Shoes"),
        (1103187, 50_000_000L, "Cape"),
        (1702919, 50_000_000L, "Weapons"),
        // 8. Master Star Messenger Set (784)
        (1005495, 35_000_000L, "Hats"),
        (1050542, 45_000_000L, "Outfits"),
        (1051613, 45_000_000L, "Outfits"),
        (1073425, 30_000_000L, "Shoes"),
        (1103241, 50_000_000L, "Cape"),
        (1702976, 50_000_000L, "Weapons"),
        // 9. Master Maze Set (815)
        (1005619, 35_000_000L, "Hats"),
        (1050566, 45_000_000L, "Outfits"),
        (1051638, 45_000_000L, "Outfits"),
        (1073484, 30_000_000L, "Shoes"),
        (1103301, 50_000_000L, "Cape"),
        (1703043, 50_000_000L, "Weapons"),
        // 10. Master Destiny Set (845)
        (1005835, 35_000_000L, "Hats"),
        (1050594, 45_000_000L, "Outfits"),
        (1051668, 45_000_000L, "Outfits"),
        (1070120, 30_000_000L, "Shoes"),
        (1071136, 30_000_000L, "Shoes"),
        (1103357, 50_000_000L, "Cape"),
        (1703115, 50_000_000L, "Weapons"),
        // 11. Master Nightmare Set (898)
        (1006027, 35_000_000L, "Hats"),
        (1006011, 35_000_000L, "Hats"),
        (1050640, 45_000_000L, "Outfits"),
        (1051713, 45_000_000L, "Outfits"),
        (1070144, 30_000_000L, "Shoes"),
        (1071160, 30_000_000L, "Shoes"),
        (1103459, 50_000_000L, "Cape"),
        (1703217, 50_000_000L, "Weapons"),
    };

    [TestMethod]
    public void Sets6To11_CatalogPricesTabsAndDollPartsAllValid()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("sets-6-11-test.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());

        foreach (var (id, price, tab) in Expected)
        {
            var entry = game.CashShop.Items.Single(x => x.Id == id);
            Assert.AreEqual("Fashion", entry.Group, $"group {id}");
            Assert.AreEqual(tab, entry.Tab, $"tab {id}");
            Assert.AreEqual(price, entry.Price, $"price {id}");
            var def = game.Items[id];
            Assert.IsTrue(def.Cash, $"cash {id}");
            Assert.IsTrue(def.HasArt, $"hasArt {id}");
            string img = id.ToString("D8");
            foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
            {
                var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), new List<int> { id }, chara.Hair, chara.Face)!;
                Assert.IsTrue(parts.Any(p => p.Img == img), $"{id} missing parts in {action}");
            }
        }
    }

    [TestMethod]
    public void Sets6To11_BuyWearAndSyncToPeer()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 500_000_000;
        using var game = TestGame.Loaded("sets-6-11-wear.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());

        int[] destinyM = { 1005835, 1050594, 1070120, 1103357, 1703115 };
        foreach (int id in destinyM)
        {
            var entry = game.CashShop.Items.Single(x => x.Id == id);
            Assert.IsTrue(CashShop.Buy(chara, id, entry.Price, game.Items[id], 1, decorative: true), $"buy {id}");
            Assert.IsTrue(Progression.WearCash(chara, id, game.Items), $"wear {id}");
        }

        var localParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
        var peer = new AppearanceEvent(2, 0, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;

        foreach (int id in destinyM)
        {
            string img = id.ToString("D8");
            Assert.IsTrue(localParts.Any(p => p.Img == img), $"local {id}");
            Assert.IsTrue(peerParts.Any(p => p.Img == img), $"peer {id}");
        }
    }
}
