using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CashShopRoyalCapeTests
{
    private static FieldInfo Field(string name) =>
        typeof(CashShopWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    [TestMethod]
    public void RoyalCapes_All99ExportedPricedValidAndUnique()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("royal-capes.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());

        var capes = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Cape").ToList();
        Assert.AreEqual(111, capes.Count);
        var royal = capes.TakeLast(99).ToList();
        Assert.AreEqual(99, royal.Select(x => x.Id).Distinct().Count());
        Assert.IsFalse(royal.Any(x => x.Id == 1103966), "1103966 deferred with no art");

        foreach (var entry in royal)
        {
            Assert.AreEqual(50_000_000L, entry.Price, $"price {entry.Id}");
            var def = game.Items[entry.Id];
            Assert.AreEqual("Sr", def.Slot, $"slot {entry.Id}");
            Assert.IsTrue(def.Cash && def.HasArt, $"flags {entry.Id}");
            string img = entry.Id.ToString("D8");
            foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
            {
                var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, 0, chara.WornIds(), new List<int> { entry.Id }, chara.Hair, chara.Face)!;
                Assert.IsTrue(parts.Any(p => p.Img == img), $"cape {entry.Id} missing parts in {action}");
            }
        }

        // Front-layer ItemEff capes (z=1 or z=2) map to Z=-10; negative ItemEff z maps behind body (Z > 0).
        foreach (int id in new[] { 1104049, 1103920, 1103748 })
        {
            var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), new List<int> { id }, chara.Hair, chara.Face)!;
            Assert.IsTrue(parts.Any(p => p.Img == id.ToString("D8") && p.Z < 0), $"front cape {id} should have Z < 0");
        }
        foreach (int id in new[] { 1104016, 1103942, 1103860 })
        {
            var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), new List<int> { id }, chara.Hair, chara.Face)!;
            Assert.IsTrue(parts.Any(p => p.Img == id.ToString("D8") && p.Z > 0), $"rear cape {id} should have Z > 0");
        }
        // EffPos=1 capes anchor to brow, so stand1[0] stays above feet (Y < 0).
        foreach (int id in new[] { 1104049, 1103402, 1103670 })
        {
            var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, 0, chara.WornIds(), new List<int> { id }, chara.Hair, chara.Face)!;
            var cape = parts.Single(p => p.Img == id.ToString("D8"));
            Assert.IsTrue(cape.Y < 0, $"pos=1 cape {id} should have Y < 0 (was {cape.Y})");
        }
    }

    [TestMethod]
    public void RoyalCapes_StatsUnchangedPeerRoundtripAndShopLastSearchPreview()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 200_000_000;
        using var game = TestGame.Loaded("royal-cape-flow.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        TestGame.Call(game, "RefreshStats");
        var statsBefore = TestGame.Get<StatSnapshot>(game, "_stats");

        int capeId = 1104016; // Blue Flame Jaguar (ItemEff)
        Assert.IsTrue(CashShop.Buy(chara, capeId, 50_000_000L, game.Items[capeId], 1, decorative: true));
        Assert.IsTrue(Progression.WearCash(chara, capeId, game.Items));
        TestGame.Call(game, "RefreshStats");
        var statsAfter = TestGame.Get<StatSnapshot>(game, "_stats");
        Assert.AreEqual(statsBefore.Value(StatKey.INT), statsAfter.Value(StatKey.INT));
        Assert.AreEqual(statsBefore.Value(StatKey.MATT), statsAfter.Value(StatKey.MATT));

        // Peer sync roundtrip keeps royal cape visible and hides starter cape.
        var peer = new AppearanceEvent(2, 0, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
        Assert.IsTrue(peerParts.Any(p => p.Img == capeId.ToString("D8")));
        Assert.IsFalse(peerParts.Any(p => p.Img == ItemData.StarterCape.ToString("D8")));

        // Shop scroll to last, search, preview.
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        var last = game.CashShop.Items.Last(i => i.Group == "Fashion" && i.Tab == "Cape");
        window.PoseFashionTab(5);
        window.PoseFashionBottom();
        window.Build();
        var cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
        Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"last cape {last.Id} visible");

        Field("_search").SetValue(window, game.Items[last.Id].Name);
        TestGame.Call(window, "ApplyFilter");
        window.Build();
        cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
        Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"search finds {last.Id}");
        Assert.IsTrue(((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn!.Contains(last.Id));
    }
}
