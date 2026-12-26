using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CashShopRoyalWeaponsTests
{
    private static FieldInfo Field(string name) =>
        typeof(CashShopWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    [TestMethod]
    public void RoyalWeapons_All100ExportedPricedValidAndUnique()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("royal-weapons.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());

        var weapons = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Weapons").ToList();
        Assert.AreEqual(116, weapons.Count);
        var royal = weapons.TakeLast(99).ToList();
        Assert.AreEqual(99, royal.Select(x => x.Id).Distinct().Count());
        Assert.IsFalse(royal.Any(x => x.Id == 1703339), "1703339 deferred for WZ self-looping icon");

        // 1702405 has OldCommodity price 3500 NX -> 35M; the remaining 98 are 50M.
        Assert.AreEqual(35_000_000L, royal.Single(x => x.Id == 1702405).Price);
        Assert.AreEqual(98, royal.Count(x => x.Id != 1702405 && x.Price == 50_000_000L));

        foreach (var entry in royal)
        {
            var def = game.Items[entry.Id];
            Assert.AreEqual("Wp", def.Slot, $"slot {entry.Id}");
            Assert.IsTrue(def.Cash && def.HasArt, $"flags {entry.Id}");
            string img = entry.Id.ToString("D8");
            foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
            {
                var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), new List<int> { entry.Id }, chara.Hair, chara.Face)!;
                Assert.IsTrue(parts.Any(p => p.Img == img), $"weapon {entry.Id} missing parts in {action}");
            }
        }

        // 1703646 Eternal Lash resolves ItemEff art in stand1 and frame-level effect in swingO1.
        var lashStand = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), new List<int> { 1703646 }, chara.Hair, chara.Face)!;
        Assert.IsTrue(lashStand.Any(p => p.Img == "01703646" && p.Image.EndsWith("_effect.png", StringComparison.Ordinal)));
        var lashSwing = (List<CharaPart>)TestGame.Call(game, "MergeParts", "swingO1", 1, 0, chara.WornIds(), new List<int> { 1703646 }, chara.Hair, chara.Face)!;
        Assert.IsTrue(lashSwing.Any(p => p.Img == "01703646" && p.Image.EndsWith("_effect.png", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void RoyalWeapons_StatsUnchangedPeerRoundtripAndShopLastSearchPreview()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 200_000_000;
        using var game = TestGame.Loaded("royal-wp-flow.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        TestGame.Call(game, "RefreshStats");
        var statsBefore = TestGame.Get<StatSnapshot>(game, "_stats");

        int weaponId = 1703904; // The Queen (frame effect)
        Assert.IsTrue(CashShop.Buy(chara, weaponId, 50_000_000L, game.Items[weaponId], 1, decorative: true));
        Assert.IsTrue(Progression.WearCash(chara, weaponId, game.Items));
        TestGame.Call(game, "RefreshStats");
        var statsAfter = TestGame.Get<StatSnapshot>(game, "_stats");
        Assert.AreEqual(statsBefore.Value(StatKey.MATT), statsAfter.Value(StatKey.MATT));
        Assert.AreEqual(statsBefore.Value(StatKey.INT), statsAfter.Value(StatKey.INT));

        // Peer sync roundtrip keeps weapon visible and hides starter wand.
        var peer = new AppearanceEvent(2, 0, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "swingO1", 1, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
        Assert.IsTrue(peerParts.Any(p => p.Img == weaponId.ToString("D8")));
        Assert.IsFalse(peerParts.Any(p => p.Img == ItemData.StarterWand.ToString("D8")));

        // Shop scroll to last, search, preview toggle.
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var last = game.CashShop.Items.Last(i => i.Group == "Fashion" && i.Tab == "Weapons");
        window.PoseFashionTab(0);
        window.PoseFashionBottom();
        window.Build();
        var cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
        Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"last weapon {last.Id} visible");

        Field("_search").SetValue(window, game.Items[last.Id].Name);
        TestGame.Call(window, "ApplyFilter");
        window.Build();
        cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
        Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"search finds {last.Id}");
        Assert.IsTrue(((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn!.Contains(last.Id));
    }
}
