using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CashShopSetsBatch1Tests
{
    private static readonly (int Id, long Price, string Tab)[] Expected =
    {
        (ItemData.TransparentWeapon, 100_000_000L, "Weapons"),
        // 1. Master Fairy Set (311)
        (1003955, 35_000_000L, "Hats"),
        (1050299, 45_000_000L, "Outfits"),
        (1051366, 45_000_000L, "Outfits"),
        (1072860, 30_000_000L, "Shoes"),
        (1082555, 30_000_000L, "Gloves"),
        (1702456, 50_000_000L, "Weapons"),
        // 2. Maid & Butler Set (319)
        (1003971, 35_000_000L, "Hats"),
        (1003972, 35_000_000L, "Hats"),
        (1050302, 45_000_000L, "Outfits"),
        (1051369, 45_000_000L, "Outfits"),
        (1072868, 30_000_000L, "Shoes"),
        (1102621, 50_000_000L, "Cape"),
        (1702464, 50_000_000L, "Weapons"),
        // 3. Timemaster Set (572)
        (1004591, 35_000_000L, "Hats"),
        (1004592, 35_000_000L, "Hats"),
        (1050385, 45_000_000L, "Outfits"),
        (1051455, 45_000_000L, "Outfits"),
        (1070071, 30_000_000L, "Shoes"),
        (1071088, 30_000_000L, "Shoes"),
        (1102858, 50_000_000L, "Cape"),
        (1702624, 50_000_000L, "Weapons"),
        // 4. Master Flora Set (602)
        (1004777, 35_000_000L, "Hats"),
        (1050427, 45_000_000L, "Outfits"),
        (1051495, 45_000_000L, "Outfits"),
        (1070080, 30_000_000L, "Shoes"),
        (1071097, 30_000_000L, "Shoes"),
        (1102932, 50_000_000L, "Cape"),
        (1702689, 50_000_000L, "Weapons"),
        // 5. Master Crimson Set (680)
        (1005037, 35_000_000L, "Hats"),
        (1005038, 35_000_000L, "Hats"),
        (1050472, 45_000_000L, "Outfits"),
        (1051539, 45_000_000L, "Outfits"),
        (1070091, 30_000_000L, "Shoes"),
        (1071108, 30_000_000L, "Shoes"),
        (1103053, 50_000_000L, "Cape"),
        (1702786, 50_000_000L, "Weapons"),
    };

    [TestMethod]
    public void TransparentWeapon_HidesWeaponKeepsShieldAndStats_AndSyncsToPeer()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Gear!.RemoveAll(p => p.ItemId == ItemData.StarterSecondary);
        chara.Gear.Add(chara.NewPlainPiece(ItemData.DemoShield));
        chara.Mesos = 200_000_000;

        using var game = TestGame.Loaded("trans-weapon-test.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        var def = game.Items[ItemData.TransparentWeapon];
        Assert.AreEqual("Wp", def.Slot);
        Assert.IsFalse(def.HasArt);
        Assert.IsTrue(def.Cash);
        var entry = game.CashShop.Items.Single(x => x.Id == ItemData.TransparentWeapon);
        Assert.AreEqual(100_000_000L, entry.Price);
        Assert.AreEqual("Fashion", entry.Group);
        Assert.AreEqual("Weapons", entry.Tab);

        TestGame.Call(game, "RefreshStats");
        var statsBefore = TestGame.Get<StatSnapshot>(game, "_stats");

        string weaponImg = ItemData.StarterWand.ToString("D8");
        string shieldImg = ItemData.DemoShield.ToString("D8");
        foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
        {
            var before = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
            Assert.IsTrue(before.Any(p => p.Img == weaponImg), $"weapon visible before in {action}");
            Assert.IsTrue(before.Any(p => p.Img == shieldImg), $"shield visible before in {action}");
        }

        Assert.IsTrue(CashShop.Buy(chara, ItemData.TransparentWeapon, entry.Price, def, 1, decorative: true));
        Assert.IsTrue(Progression.WearCash(chara, ItemData.TransparentWeapon, game.Items));
        TestGame.Call(game, "RefreshStats");
        var statsAfter = TestGame.Get<StatSnapshot>(game, "_stats");
        Assert.AreEqual(statsBefore.Value(StatKey.MATT), statsAfter.Value(StatKey.MATT));
        Assert.AreEqual(statsBefore.Value(StatKey.INT), statsAfter.Value(StatKey.INT));

        foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
        {
            var after = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
            Assert.IsFalse(after.Any(p => p.Img == weaponImg), $"weapon hidden after in {action}");
            Assert.IsFalse(after.Any(p => p.Img == ItemData.TransparentWeapon.ToString("D8")), $"transparent weapon draws no layer in {action}");
            Assert.IsTrue(after.Any(p => p.Img == shieldImg), $"shield remains visible in {action}");
        }

        // Peer sync with AppearanceEvent mirrors the same hidden weapon + visible shield.
        var peer = new AppearanceEvent(2, 0, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
        Assert.IsFalse(peerParts.Any(p => p.Img == weaponImg));
        Assert.IsTrue(peerParts.Any(p => p.Img == shieldImg));

        // Taking off restores starter weapon art.
        Assert.IsTrue(Progression.TakeOffCashFashion(chara, ItemData.TransparentWeapon, game.Items));
        var restored = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
        Assert.IsTrue(restored.Any(p => p.Img == weaponImg));
        Assert.IsTrue(restored.Any(p => p.Img == shieldImg));
    }

    [TestMethod]
    public void Sets1To5_CatalogPricesTabsAndDollPartsAllValid()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("sets-1-5-test.png", chara);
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
            if (id == ItemData.TransparentWeapon) continue;
            Assert.IsTrue(def.HasArt, $"hasArt {id}");
            string img = id.ToString("D8");
            foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
            {
                var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), new List<int> { id }, chara.Hair, chara.Face)!;
                Assert.IsTrue(parts.Any(p => p.Img == img), $"{id} missing parts in {action}");
            }
        }
    }
}
