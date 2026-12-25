using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CashShopRoyalHatsOutfitsTests
{
    private static readonly int[] Animated1x1Hats = { 1006736, 1006293, 1006247, 1006146, 1006145, 1005729 };

    [TestMethod]
    public void RoyalHatsAndOutfits_All200ExportedPricedValidAndUnique()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("royal-hats-outfits.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());

        var hats = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Hats").ToList();
        var outfits = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Outfits").ToList();
        Assert.AreEqual(117, hats.Count);
        Assert.AreEqual(126, outfits.Count);

        var royalHats = hats.TakeLast(100).ToList();
        var royalOutfits = outfits.TakeLast(100).ToList();
        Assert.AreEqual(100, royalHats.Select(x => x.Id).Distinct().Count());
        Assert.AreEqual(100, royalOutfits.Select(x => x.Id).Distinct().Count());

        foreach (var entry in royalHats)
        {
            Assert.AreEqual(35_000_000L, entry.Price, $"hat price {entry.Id}");
            var def = game.Items[entry.Id];
            Assert.AreEqual("Cp", def.Slot, $"hat slot {entry.Id}");
            Assert.IsTrue(def.Cash && def.HasArt, $"hat flags {entry.Id}");
            string img = entry.Id.ToString("D8");
            foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
            {
                var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), new List<int> { entry.Id }, chara.Hair, chara.Face)!;
                Assert.IsTrue(parts.Any(p => p.Img == img), $"hat {entry.Id} missing parts in {action}");
            }
        }
        foreach (var entry in royalOutfits)
        {
            Assert.AreEqual(45_000_000L, entry.Price, $"outfit price {entry.Id}");
            var def = game.Items[entry.Id];
            Assert.AreEqual("MaPn", def.Slot, $"outfit slot {entry.Id}");
            Assert.IsTrue(def.Cash && def.HasArt, $"outfit flags {entry.Id}");
            string img = entry.Id.ToString("D8");
            foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
            {
                var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), new List<int> { entry.Id }, chara.Hair, chara.Face)!;
                Assert.IsTrue(parts.Any(p => p.Img == img), $"outfit {entry.Id} missing parts in {action}");
            }
        }

        // Animated 1x1 hats resolve real art from Effect/ItemEff.img.
        foreach (int id in Animated1x1Hats)
        {
            var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), new List<int> { id }, chara.Hair, chara.Face)!;
            Assert.IsTrue(parts.Any(p => p.Img == id.ToString("D8") && p.Image.EndsWith("_effect.png", StringComparison.Ordinal)),
                $"1x1 hat {id} should export ItemEff frame");
        }
    }

    [TestMethod]
    public void RoyalHatAndOutfit_HairCoverOutfitOverrideStatsFullBagAndPeerSync()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 200_000_000;
        using var game = TestGame.Loaded("royal-wear-test.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        TestGame.Call(game, "RefreshStats");
        var statsBefore = TestGame.Get<StatSnapshot>(game, "_stats");

        int hatId = 1007211;
        int outfitId = 1054735;
        string starterOverallImg = ItemData.StarterOverall.ToString("D8");
        string starterHatImg = ItemData.StarterHat.ToString("D8");

        Assert.IsTrue(CashShop.Buy(chara, hatId, 35_000_000L, game.Items[hatId], 1, decorative: true));
        Assert.IsTrue(CashShop.Buy(chara, outfitId, 45_000_000L, game.Items[outfitId], 1, decorative: true));
        Assert.IsTrue(Progression.WearCash(chara, hatId, game.Items));
        Assert.IsTrue(Progression.WearCash(chara, outfitId, game.Items));

        // Stats unchanged.
        TestGame.Call(game, "RefreshStats");
        var statsAfter = TestGame.Get<StatSnapshot>(game, "_stats");
        Assert.AreEqual(statsBefore.Value(StatKey.INT), statsAfter.Value(StatKey.INT));
        Assert.AreEqual(statsBefore.Value(StatKey.MATT), statsAfter.Value(StatKey.MATT));

        // Cash hat replaces starter hat; cash outfit replaces starter overall/tops/bottoms.
        var wornParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), chara.CashWorn, chara.Hair, chara.Face)!;
        Assert.IsTrue(wornParts.Any(p => p.Img == hatId.ToString("D8")));
        Assert.IsFalse(wornParts.Any(p => p.Img == starterHatImg));
        Assert.IsTrue(wornParts.Any(p => p.Img == outfitId.ToString("D8")));
        Assert.IsFalse(wornParts.Any(p => p.Img == starterOverallImg));

        // Hat hairCover rule: normal hat keeps hair-under-cap parts; removing all hats keeps hair-over-head parts.
        var noHatChara = new SaveStore().CreateChara(0, 0, "nohat", StatTables.FirePoisonMage);
        noHatChara.Gear!.RemoveAll(p => game.Items[p.ItemId].Slot == "Cp");
        var openHairParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, noHatChara.WornIds(), new List<int>(), chara.Hair, chara.Face)!;
        var cappedHairParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, noHatChara.WornIds(), new List<int> { hatId }, chara.Hair, chara.Face)!;
        Assert.IsTrue(openHairParts.Any(p => p.Image.Contains("hairOverHead", StringComparison.Ordinal)));
        Assert.IsFalse(cappedHairParts.Any(p => p.Image.Contains("hairOverHead", StringComparison.Ordinal)));

        // Peer sync roundtrip.
        var peer = new AppearanceEvent(2, 0, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
        Assert.IsTrue(peerParts.Any(p => p.Img == hatId.ToString("D8")));
        Assert.IsTrue(peerParts.Any(p => p.Img == outfitId.ToString("D8")));

        // Full DEC bag rejects purchase and unequip.
        for (int i = 0; Inventory.Used(chara, "dec") < Inventory.Capacity; i++)
            Assert.IsTrue(Inventory.Add(chara, "dec", 5157000 + i, 1));
        Assert.IsFalse(CashShop.Buy(chara, 1007210, 35_000_000L, game.Items[1007210], 1, decorative: true));
        Assert.IsFalse(Progression.TakeOffCashFashion(chara, hatId, game.Items));
    }

    private static FieldInfo Field(string name) =>
        typeof(CashShopWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    [TestMethod]
    public void RoyalHatsAndOutfits_ShopSearchLastAndPreview()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 200_000_000;
        using var game = TestGame.Loaded("royal-shop-ui.png", chara);
        TestGame.Call(game, "LoadCashShop");
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var hatsLast = game.CashShop.Items.Last(i => i.Group == "Fashion" && i.Tab == "Hats");
        var outfitsLast = game.CashShop.Items.Last(i => i.Group == "Fashion" && i.Tab == "Outfits");

        foreach (var (tabIdx, last) in new[] { (1, hatsLast), (2, outfitsLast) })
        {
            window.PoseFashionTab(tabIdx);
            window.PoseFashionBottom();
            window.Build();
            var cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
            Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"last item {last.Id} visible after scroll");

            Field("_search").SetValue(window, game.Items[last.Id].Name);
            TestGame.Call(window, "ApplyFilter");
            window.Build();
            cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
            Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"search finds {last.Id}");

            // Preview toggle off then back on via card button (PoseFashionBottom pre-selected the last item).
            var previewBefore = ((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn!.Contains(last.Id);
            Assert.IsTrue(previewBefore, $"PoseFashionBottom previews {last.Id}");
            var btn = cards.First(c => c.Get<ItemTip>()?.Id() == last.Id).Get<Button>()!;
            btn.Press();
            btn.Press();
            window.Build();
            Assert.IsFalse(((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn!.Contains(last.Id), $"first toggle removes {last.Id}");
            btn = ((GameObject)Field("_cards").GetValue(window)!).Children.First(c => c.Get<ItemTip>()?.Id() == last.Id).Get<Button>()!;
            btn.Press();
            btn.Press();
            window.Build();
            Assert.IsTrue(((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn!.Contains(last.Id), $"second toggle restores {last.Id}");

            Field("_search").SetValue(window, "");
            TestGame.Call(window, "ApplyFilter");
        }
    }
}
