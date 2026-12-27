using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class CashShopRoyalSgaTests
{
    private static FieldInfo Field(string name) =>
        typeof(CashShopWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    [TestMethod]
    public void RoyalSga_CountsPricingItemEffAnd1022366AfSlot()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("royal-sga.png", chara);
        TestGame.Call(game, "LoadCashShop");

        var shoes = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Shoes").ToList();
        var gloves = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Gloves").ToList();
        var accs = game.CashShop.Items.Where(i => i.Group == "Fashion" && i.Tab == "Accessories").ToList();

        Assert.AreEqual(119, shoes.Count);
        Assert.AreEqual(102, gloves.Count);
        Assert.AreEqual(98, accs.Count);

        // 5 pure 1x1 placeholder accessories without ItemEff stay deferred.
        foreach (int id in new[] { 1012901, 1012900, 1022340, 1022396, 1022395 })
            Assert.IsFalse(accs.Any(x => x.Id == id), $"deferred 1x1 accessory {id}");

        // Pricing rule: curPriceNx > oldPriceNx > uniform (Shoes/Gloves 30M, Accessories 35M).
        var expectedPrices = new Dictionary<int, long>
        {
            [1073572] = 18_000_000L, // cur=1800
            [1071251] = 30_000_000L, // uniform
            [1082971] = 20_000_000L, // cur=2000
            [1082827] = 15_000_000L, // cur=1500
            [1082758] = 12_000_000L, // cur=1200
            [1082757] = 12_000_000L, // cur=1200
            [1082751] = 22_000_000L, // cur=2200
            [1082741] = 12_000_000L, // cur=1200 overrides old=3400
            [1082624] = 40_000_000L, // old=4000
            [1082623] = 40_000_000L, // old=4000
            [1082520] = 35_000_000L, // old=3500
            [1082588] = 36_000_000L, // old=3600 (move effect)
            [1082581] = 30_000_000L, // uniform (move effect)
            [1032327] = 15_000_000L, // cur=1500 (ItemEff)
            [1032322] = 25_000_000L, // cur=2500
            [1032315] = 25_000_000L, // cur=2500
            [1032264] = 22_500_000L, // cur=2250 overrides old=3000
            [1032324] = 35_000_000L, // uniform (move effect)
            [1022366] = 35_000_000L, // uniform (Af trap)
        };
        foreach (var (id, price) in expectedPrices)
            Assert.AreEqual(price, game.CashShop.Items.Single(x => x.Id == id).Price, $"price {id}");

        // 1022366 (Cutie Young Fighter Glasses) uses WZ islot=Af (face), NOT Ay (eye).
        Assert.AreEqual("Af", game.Items[1022366].Slot);
        Assert.IsTrue(game.Items[1022366].Cash && game.Items[1022366].HasArt);

        // Transparent originals remain untouched.
        Assert.AreEqual(35_000_000L, game.CashShop.Items.Single(x => x.Id == 1072153).Price);
        Assert.AreEqual(35_000_000L, game.CashShop.Items.Single(x => x.Id == 1082102).Price);
        Assert.AreEqual(35_000_000L, game.CashShop.Items.Single(x => x.Id == 1012057).Price);
        Assert.AreEqual(35_000_000L, game.CashShop.Items.Single(x => x.Id == 1022048).Price);
        Assert.AreEqual(35_000_000L, game.CashShop.Items.Single(x => x.Id == 1032024).Price);

        // Verify all 295 newly added items have valid Cash/HasArt and unique rendered art across 18 actions.
        var newIds = shoes.TakeLast(100).Concat(gloves.TakeLast(100)).Concat(accs.TakeLast(95)).Select(x => x.Id).ToList();
        Assert.AreEqual(295, newIds.Distinct().Count());
        TestGame.Call(game, "LoadDollAssets", newIds);
        var gearArt = TestGame.Get<Dictionary<(string, string), CharaData>>(game, "_gear");
        string root = TestGame.Get<string>(game, "_assetsDir");

        // 4 animated accessories recover real (>1x1) ItemEff frames; butterfly eyes keep accessoryEye layer ahead of bare body.
        foreach (int id in new[] { 1012910, 1022380, 1022379, 1032327 })
        {
            string img = id.ToString("D8");
            var stand = gearArt[(img, "stand1")].Frames[0].Parts;
            Assert.IsTrue(stand.Any(p => p.Image.EndsWith("_effect.png", StringComparison.Ordinal)), $"accessory {id} should use ItemEff");
        }
        var bodyStandZ = TestGame.Get<Dictionary<(int, string), CharaData>>(game, "_charas")[(0, "stand1")].Frames[0].Parts.Max(p => p.Z);
        foreach (int id in new[] { 1022380, 1022379 })
        {
            string img = id.ToString("D8");
            var z = gearArt[(img, "stand1")].Frames[0].Parts[0].Z;
            Assert.IsTrue(z < bodyStandZ, $"eye butterfly {id} Z={z} should render in front of body max Z={bodyStandZ}");
        }

        // SHA-256 visual uniqueness check across all 18 actions for the 295 new items.
        var seenSignatures = new Dictionary<string, int>();
        var fileHashes = new Dictionary<string, string>();
        using var sha = SHA256.Create();
        foreach (int id in newIds)
        {
            var def = game.Items[id];
            Assert.IsTrue(def.Cash && def.HasArt, $"flags {id}");
            string img = id.ToString("D8");
            var sb = new StringBuilder();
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
            string sig = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
            if (seenSignatures.TryGetValue(sig, out int dup))
                Assert.Fail($"duplicate rendered gear art: {id} == {dup}");
            seenSignatures[sig] = id;
        }
    }

    [TestMethod]
    public void RoyalSga_FlowLastSearchPreviewBuyWear1022366CoverStatsAndPeer()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 200_000_000;
        var initialCashWorn = chara.CashWorn?.ToArray() ?? Array.Empty<int>();
        using var game = TestGame.Loaded("royal-sga-flow.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        TestGame.Call(game, "RefreshStats");
        var sets = TestGame.Get<Dictionary<int, SetData>>(game, "_sets");
        var modsBefore = WornGear.Modifiers(chara.Gear ?? new List<EquipPiece>(), game.Items, sets).ToArray();
        var statsBefore = TestGame.Get<StatSnapshot>(game, "_stats");

        // Shop scroll to bottom, clear preview, search last item, and click to verify preview switches.
        var window = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        foreach (var (tabIdx, tabName) in new[] { (6, "Shoes"), (7, "Gloves"), (8, "Accessories") })
        {
            var last = game.CashShop.Items.Last(i => i.Group == "Fashion" && i.Tab == tabName);
            window.PoseFashionTab(tabIdx);
            window.PoseFashionBottom();
            window.Build();
            var cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
            Assert.IsTrue(cards.Any(c => c.Get<ItemTip>()?.Id() == last.Id), $"last {tabName} {last.Id} visible");

            window.ClearPreview();
            Assert.IsFalse(((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn?.Contains(last.Id) == true, $"preview cleared before search {tabName}");

            Field("_search").SetValue(window, game.Items[last.Id].Name);
            TestGame.Call(window, "ApplyFilter");
            window.Build();
            cards = ((GameObject)Field("_cards").GetValue(window)!).Children;
            var targetCard = cards.Single(c => c.Get<ItemTip>()?.Id() == last.Id);
            var previewBtn = targetCard.Get<Button>()!;
            previewBtn.Press();
            previewBtn.Press();
            window.Build();
            Assert.IsTrue(((CharaSlot)Field("_previewChara").GetValue(window)!).CashWorn!.Contains(last.Id), $"double-click search result previews {tabName} {last.Id}");
            Field("_search").SetValue(window, "");
        }

        // 1022366 covers Af (face), not Ay (eye).
        var equipsWithFaceEye = chara.WornIds().Concat(new[] { 1012478, 1022231 }).ToList();
        Assert.IsTrue(CashShop.Buy(chara, 1022366, 35_000_000L, game.Items[1022366], 1, decorative: true));
        Assert.IsTrue(Progression.WearCash(chara, 1022366, game.Items));
        var parts = (List<CharaPart>)TestGame.Call(game, "MergeParts", "stand1", 0, chara.Skin, equipsWithFaceEye, chara.CashWorn!, chara.Hair, chara.Face)!;
        Assert.IsTrue(parts.Any(p => p.Img == "01022366"), "1022366 drawn");
        Assert.IsFalse(parts.Any(p => p.Img == "01012478"), "1022366 hides Af face accessory");
        Assert.IsTrue(parts.Any(p => p.Img == "01022231"), "1022366 keeps Ay eye accessory");

        // Wear 1074344 (Shoes), 1082752 (Gloves), 1032324 (Ae move effect): stats unchanged & peer roundtrip.
        foreach (int id in new[] { 1074344, 1082752, 1032324 })
        {
            long price = game.CashShop.Items.Single(x => x.Id == id).Price;
            Assert.IsTrue(CashShop.Buy(chara, id, price, game.Items[id], 1, decorative: true));
            Assert.IsTrue(Progression.WearCash(chara, id, game.Items));
        }
        TestGame.Call(game, "RefreshStats");
        var modsAfter = WornGear.Modifiers(chara.Gear ?? new List<EquipPiece>(), game.Items, sets).ToArray();
        CollectionAssert.AreEqual(modsBefore, modsAfter, "worn gear modifiers unchanged");
        var statsAfter = TestGame.Get<StatSnapshot>(game, "_stats");
        foreach (StatKey key in Enum.GetValues<StatKey>())
            Assert.AreEqual(statsBefore.Value(key), statsAfter.Value(key), $"stat {key} unchanged");

        var peer = new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn!.ToArray(), chara.WornIds().ToArray());
        foreach (string action in new[] { "stand1", "walk1", "jump", "swingO1" })
        {
            var localParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, chara.Skin, chara.WornIds(), chara.CashWorn!, chara.Hair, chara.Face)!;
            var peerParts = (List<CharaPart>)TestGame.Call(game, "MergeParts", action, 0, peer.Skin, peer.Equips.ToList(), peer.CashWorn.ToList(), peer.Hair, peer.Face)!;
            CollectionAssert.AreEqual(localParts.Select(p => p.Image).ToArray(), peerParts.Select(p => p.Image).ToArray(), $"peer mismatch {action}");
            Assert.IsTrue(localParts.Any(p => p.Img == "01074344"), $"shoe in {action}");
            Assert.IsTrue(localParts.Any(p => p.Img == "01082752"), $"glove in {action}");
            Assert.IsTrue(localParts.Any(p => p.Img == "01032324"), $"earring in {action}");
        }

        // Take off restores slots (only the initial starter items, if any, remain).
        foreach (int id in new[] { 1022366, 1074344, 1082752, 1032324 })
            Assert.IsTrue(Progression.TakeOffCashFashion(chara, id, game.Items));
        CollectionAssert.AreEquivalent(initialCashWorn, chara.CashWorn!.ToArray(), $"remaining: {string.Join(",", chara.CashWorn)}");
    }
}
