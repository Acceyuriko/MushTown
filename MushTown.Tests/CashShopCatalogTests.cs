using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CashShopCatalogTests
{
    [TestMethod]
    public void TabIndex_UsesTheOfficialSubTabOrder()
    {
        Assert.AreEqual(2, CashShopCatalog.TabIndex("Utility", "Convenience"));
        Assert.AreEqual(0, CashShopCatalog.TabIndex("Fashion", "Weapons"));
        Assert.AreEqual(2, CashShopCatalog.TabIndex("Fashion", "Outfits"));
        Assert.AreEqual(1, CashShopCatalog.TabIndex("Fashion", "Hats"));
        Assert.AreEqual(-1, CashShopCatalog.TabIndex("Fashion", "Unknown"));
    }

    [TestMethod]
    public void Validate_RejectsBadPriceCountGroupAndTab()
    {
        var items = new Dictionary<int, ItemData> { [1] = new ItemData { ItemId = 1, Name = "x" } };
        var catalog = new CashShopCatalog
        {
            Items =
            {
                new CashShopItem { Id = 1, Price = 1, Count = 1, Group = "Utility", Tab = "Convenience" },
            },
        };
        Assert.IsTrue(catalog.Validate(items, out _));

        catalog.Items[0].Price = 0;
        Assert.IsFalse(catalog.Validate(items, out _));
        catalog.Items[0].Price = 1;
        catalog.Items[0].Count = 0;
        Assert.IsFalse(catalog.Validate(items, out _));
        catalog.Items[0].Count = 1;
        catalog.Items[0].Group = "Beauty";
        Assert.IsFalse(catalog.Validate(items, out _));
        catalog.Items[0].Group = "Utility";
        catalog.Items[0].Tab = "Unknown";
        Assert.IsFalse(catalog.Validate(items, out _));
    }

    [TestMethod]
    public void Validate_RejectsMissingItemData()
    {
        var catalog = new CashShopCatalog
        {
            Items =
            {
                new CashShopItem { Id = 7, Price = 1, Count = 1, Group = "Fashion", Tab = "Weapons" },
            },
        };
        Assert.IsFalse(catalog.Validate(new Dictionary<int, ItemData>(), out string error));
        StringAssert.Contains(error, "7");
    }

    [TestMethod]
    public void Validate_RejectsNonCashFashionItem()
    {
        var items = new Dictionary<int, ItemData> { [1] = new ItemData { ItemId = 1, Name = "x", Slot = "Wp" } };
        var catalog = new CashShopCatalog
        {
            Items =
            {
                new CashShopItem { Id = 1, Price = 1, Count = 1, Group = "Fashion", Tab = "Weapons" },
            },
        };
        Assert.IsFalse(catalog.Validate(items, out string error));
        StringAssert.Contains(error, "not a cash item");

        items[1].Cash = true;
        items[1].Slot = null;
        Assert.IsTrue(catalog.Validate(items, out error), error);
    }

    [TestMethod]
    public void Validate_RequiresOneDefaultPerLookList_AndFreeDefaultHair()
    {
        var items = new Dictionary<int, ItemData>
        {
            [1] = new ItemData { ItemId = 1, Name = "hair" },
            [2] = new ItemData { ItemId = 2, Name = "face" },
            [3] = new ItemData { ItemId = 3, Name = "spare hair" },
            [4] = new ItemData { ItemId = 4, Name = "extra hair" },
        };
        var catalog = new CashShopCatalog
        {
            Hairs =
            {
                new CashShopLook { ItemId = 1, Cosmetic = 30020, Name = "Messy Hair", Price = 0, Default = true },
                new CashShopLook { ItemId = 2, Cosmetic = 65370, Name = "Dark Lyrk Hair", Price = 1800 },
                new CashShopLook { ItemId = 3, Cosmetic = 33390, Name = "Messy Hair", Price = 0 },
            },
            Faces =
            {
                new CashShopLook { ItemId = 2, Cosmetic = 20000, Name = "Defiant Face", Price = 0, Default = true },
            },
        };
        Assert.IsTrue(catalog.Validate(items, out string error), error);

        catalog.Hairs.Add(new CashShopLook { ItemId = 4, Cosmetic = 36680, Name = "Spade Hair", Price = 0 });
        Assert.IsFalse(catalog.Validate(items, out _));
        catalog.Hairs.RemoveAt(3);

        catalog.Hairs[0].Default = false;
        Assert.IsFalse(catalog.Validate(items, out _));
        catalog.Hairs[0].Default = true;
        catalog.Hairs[0].Price = 1;
        Assert.IsFalse(catalog.Validate(items, out _));
    }

    [TestMethod]
    public void ShippedCashShopList_HasEverySellableHair()
    {
        var catalog = ShippedCatalog();
        if (catalog == null) { Assert.Inconclusive("no cashshop list above the test output: this check needs the repo"); return; }

        Assert.AreEqual(1, catalog.Hairs.Count(hair => hair.Default));
        Assert.AreEqual(445, catalog.Hairs.Count(hair => hair.Price == 33_000_000));
        CollectionAssert.AreEquivalent(new[] { ItemData.DefaultHair, ItemData.AltHair },
            catalog.Hairs.Where(h => h.Price == 0).Select(h => h.Cosmetic).ToArray());
        Assert.AreEqual(447, catalog.Hairs.Select(h => h.Cosmetic).Distinct().Count());
        Assert.AreEqual(447, catalog.Hairs.Select(h => h.ItemId).Distinct().Count());
        Assert.IsTrue(catalog.Hairs.All(h => Progression.CouponSlot(h.ItemId) == "hair"));
        foreach (int id in new[] { 5150040, 5150209, 5150212, 5150218, 5150221 })
            Assert.IsNull(Progression.CouponSlot(id));
        foreach (var (id, hair) in new[] { (5150210, 60880), (5150211, 64310), (5150219, 63140), (5150220, 64640) })
            Assert.AreEqual(hair, catalog.Hairs.Single(h => h.ItemId == id).Cosmetic);
        foreach (int id in new[] { 5157092, 5157099, 5157329, 5157404, 5157436 })
            Assert.IsFalse(catalog.Hairs.Any(h => h.ItemId == id));
        Assert.IsTrue(catalog.ValidateShape(out string error), error);
    }

    [TestMethod]
    public void ShippedCashShopList_HasEverySellableFace()
    {
        var catalog = ShippedCatalog();
        if (catalog == null) { Assert.Inconclusive("no cashshop list above the test output: this check needs the repo"); return; }

        var sellable = catalog.Faces.Where(face => face.Price > 0).ToList();
        Assert.AreEqual(1, catalog.Faces.Count(face => face.Default));
        Assert.AreEqual(262, sellable.Count);
        Assert.AreEqual(262, sellable.Select(face => face.Cosmetic).Distinct().Count());
        Assert.IsTrue(sellable.All(face => face.Price == 33_000_000));
        Assert.IsFalse(catalog.Faces.Any(face => face.Cosmetic == 21048));

        var defaultFace = catalog.Faces.Single(face => face.ItemId == 5158151);
        Assert.IsTrue(defaultFace.Default);
        Assert.AreEqual(33_000_000, defaultFace.Price);
        var spareFace = catalog.Faces.Single(face => face.ItemId == 5158152);
        Assert.IsFalse(spareFace.Default);
        Assert.AreEqual(33_000_000, spareFace.Price);

        Assert.IsTrue(catalog.ValidateShape(out string error), error);
    }

    // The prices and ids of plans/2026-12-23-cashshop-popular-cosmetics.md.
    [TestMethod]
    public void ShippedCashShopList_SellsThePopularCosmeticsAtThePlannedPrices()
    {
        var catalog = ShippedCatalog();
        if (catalog == null) { Assert.Inconclusive("no cashshop list above the test output: this check needs the repo"); return; }

        int[] hairs = { 35660, 37520, 38460, 45000, 47270, 48730, 60200, 61190, 60590, 60900, 63340, 65160, 65380, 67420 };
        int[] faces = { 20040, 21038, 21052, 20050, 24013, 24086, 24083, 50037, 53094, 23087, 51051 };
        CollectionAssert.IsSubsetOf(hairs, catalog.Hairs.Where(l => l.Price == 33_000_000).Select(l => l.Cosmetic).ToArray());
        CollectionAssert.IsSubsetOf(faces, catalog.Faces.Where(l => l.Price == 33_000_000).Select(l => l.Cosmetic).ToArray());

        var coupons = catalog.Items.Where(i => i.Id / 10000 is 243 or 263).ToDictionary(i => i.Id, i => i.Price);
        foreach (int id in new[] { 2632815, 2634267, 2631892, 2632348, 2633305, 2633994, 2632123 })
            Assert.AreEqual(50_000_000, coupons[id], $"unit skin coupon {id}");
        foreach (int id in new[] { 2435516, 2438170, 2438258 })
            Assert.AreEqual(35_000_000, coupons[id], $"classic skin coupon {id}");
    }

    [TestMethod]
    public void ShippedCashShopList_UsesConvertedMesoPrices()
    {
        var catalog = ShippedCatalog();
        if (catalog == null) { Assert.Inconclusive("cashshop list needs the repo"); return; }
        Assert.IsTrue(catalog.Hairs.Where(h => h.Price > 0).All(h => h.Price == 33_000_000));
        var prices = catalog.Items.ToDictionary(item => item.Id, item => item.Price);
        foreach (var (id, millions) in new[] {
            (5400000, 150), (2438864, 35), (2439523, 35), (2632268, 50), (2740115, 35),
            (1701000, 45), (1702153, 50), (1702172, 48), (1702522, 50),
            (1040001, 37), (1040027, 21), (1040045, 31), (1040051, 27) })
            Assert.AreEqual(millions * 1_000_000L, prices[id], $"price {id}");
        foreach (int id in new[] { 1802771, 1802772, 1802969, 1802970, 1802971, 1803035 })
            Assert.AreEqual(129_000_000L, prices[id], $"pet equipment {id}");
    }

    [TestMethod]
    public void ShippedCashShopList_HasFirstBatchTopsAndBottoms()
    {
        var catalog = ShippedCatalog();
        if (catalog == null) { Assert.Inconclusive("cashshop list needs the repo"); return; }

        var tops = catalog.Items.Where(i => i.Group == "Fashion" && i.Tab == "Tops").ToList();
        var bottoms = catalog.Items.Where(i => i.Group == "Fashion" && i.Tab == "Bottoms").ToList();
        Assert.AreEqual(189, tops.Count);
        Assert.AreEqual(169, bottoms.Count);
        Assert.AreEqual(189, tops.Select(i => i.Id).Distinct().Count());
        Assert.AreEqual(169, bottoms.Select(i => i.Id).Distinct().Count());
        Assert.AreEqual(1040054, tops[0].Id);
        Assert.AreEqual(10_000_000L, tops[0].Price);
        Assert.AreEqual(1042185, tops[^1].Id);
        Assert.AreEqual(27_000_000L, tops[^1].Price);
        Assert.AreEqual(1060001, bottoms[0].Id);
        Assert.AreEqual(21_000_000L, bottoms[0].Price);
        Assert.AreEqual(1062086, bottoms[^1].Id);
        Assert.AreEqual(30_000_000L, bottoms[^1].Price);
        Assert.IsTrue(tops.Concat(bottoms).All(i => i.Count == 1 && i.Price > 0 && i.Price % 10_000 == 0));

        // Original coats stay on Outfits alongside the expanded royal/new releases; movement-effect excluded rows stay out.
        var outfits = catalog.Items.Where(i => i.Group == "Fashion" && i.Tab == "Outfits").Select(i => i.Id).ToArray();
        Assert.AreEqual(126, outfits.Length);
        foreach (int starterOutfit in new[] { 1040001, 1040027, 1040045, 1040051 })
            CollectionAssert.Contains(outfits, starterOutfit);
        foreach (int excluded in new[] { 1060115, 1061125 })
            Assert.IsFalse(catalog.Items.Any(i => i.Id == excluded), $"excluded {excluded}");

        // Historical promotion selections and regular-over-expired rows keep their chosen NX * 10,000 prices.
        var prices = catalog.Items.ToDictionary(i => i.Id, i => i.Price);
        Assert.AreEqual(10_000_000L, prices[1040054]);
        Assert.AreEqual(34_000_000L, prices[1040127]);
        Assert.AreEqual(37_000_000L, prices[1041001]);
        Assert.AreEqual(8_000_000L, prices[1060048]);
        Assert.AreEqual(21_000_000L, prices[1061001]);
        Assert.AreEqual(23_000_000L, prices[1062055]);
        Assert.IsTrue(catalog.ValidateShape(out string error), error);
    }

    private static CashShopCatalog? ShippedCatalog()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string path = Path.Combine(d.FullName, "MushTown.Exporter", "Export", "lists", "cashshop.json");
            if (File.Exists(path))
                return System.Text.Json.JsonSerializer.Deserialize<CashShopCatalog>(File.ReadAllText(path));
        }
        return null;
    }
}
