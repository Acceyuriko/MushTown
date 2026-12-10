using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207172102: Lento (3003100, the Vanishing Journey shop) sells the eleven starter pieces at their WZ price (shops/3003100.json:
// ids only, the price is the item def's). Bought through the shop's own BuyFromShop: the price comes off the purse, one new piece
// lands in the bag with the default Epic potential and the flame lines its slot takes.
// T-20261208115323 adds the five starter pieces no boss drops to the same shelf, so a destroyed one can be replaced.
[TestClass]
public class LentoShopTests
{
    private const int Lento = 3003100;
    private static readonly (int Id, int Price, string Slot, int Flames, int ReqLevel)[] Starter =
    {
        (ItemData.StarterHat, 23_000, "Cp", Flame.MaxLines, 140),
        (ItemData.StarterOverall, 47_000, "MaPn", Flame.MaxLines, 140),
        (ItemData.StarterGloves, 45_000, "Gv", Flame.MaxLines, 140),
        (ItemData.StarterShoes, 36_000, "So", Flame.MaxLines, 140),
        (ItemData.StarterCape, 40_000, "Sr", Flame.MaxLines, 140),
        (ItemData.StarterWand, 64_000, "Wp", Flame.MaxLines, 140),
        (ItemData.StarterEmblem, 1, "Em", 0, 100),
        (ItemData.StarterMedal, 0, "Me", 0, 0),
        (ItemData.StarterSecondary, 38_000, "Si", 0, 130),
        (ItemData.StarterHeart, 1, "Hc", 0, 100),
        (ItemData.StarterBadge, 1, "Ba", 0, 200),
    };

    private static MushTownGame Game(CharaSlot chara)
    {
        var game = TestGame.Loaded("lento-shop.png", chara);
        TestGame.Call(game, "LoadShops");
        var shops = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops");
        TestGame.Set(game, "_shopStock", shops[Lento].Stock);
        return game;
    }

    private static void Buy(MushTownGame game, int id) =>
        typeof(MushTownGame).GetMethod("BuyFromShop", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, new object[] { id, 1 });

    [TestMethod]
    public void TheShopStocksTheStarterKit_AtItsWzPrice()
    {
        using var game = Game(new CharaSlot { Name = "hero", Mesos = 1 });
        var stock = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops")[Lento].Stock;
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        foreach (var (id, price, slot, _, reqLevel) in Starter)
        {
            Assert.IsTrue(stock.Contains(id), $"{id} is on the shelf");
            Assert.AreEqual(reqLevel, items[id].ReqLevel);
            Assert.AreEqual(slot, items[id].Slot, $"{id}: the exported slot");
            Assert.AreEqual(price, items[id].Price, $"{items[id].Name}: the WZ price");
        }
        Assert.AreEqual(5, stock.Count(i => !Starter.Any(g => g.Id == i)), "the five potions are still there");
    }

    [TestMethod]
    public void BuyingEachStarterPiece_TakesItsPrice_AndPutsOnePieceInTheBag()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1_000_000 };
        using var game = Game(chara);
        long mesos = chara.Mesos;
        var stock = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops")[Lento].Stock;
        foreach (var (id, price, _, flames, _) in Starter)
        {
            Assert.IsTrue(stock.Contains(id), $"{id} is on Lento's shelf");
            int before = Inventory.Count(chara, "equip", id);
            Buy(game, id);
            mesos -= price;
            Assert.AreEqual(mesos, chara.Mesos, $"{id}: the price is taken");
            Assert.AreEqual(before + 1, Inventory.Count(chara, "equip", id), $"{id}: one piece arrived");
            var piece = chara.GearBag!.Last(p => p?.ItemId == id)!;
            if (id == ItemData.StarterMedal) // a medal takes no potential (enhance_rules.json): a plain piece
            {
                Assert.IsNull(piece.Enhance, $"{id}: no enhancement");
                continue;
            }
            Assert.AreEqual(PotentialGrade.Epic, piece.Enhance?.Grade, $"{id}: Epic potential");
            Assert.AreEqual(EquipEnhance.PotentialLines, piece.Enhance?.Potential.Count ?? 0, $"{id}: three potential lines");
            Assert.AreEqual(flames, piece.Enhance!.Flame.Count, $"{id}: flame lines");
        }
    }

    [TestMethod]
    public void NotEnoughMesos_BuysNothing()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 63_999 };
        using var game = Game(chara);
        Buy(game, 1372207);
        Assert.AreEqual(63_999, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "equip", 1372207));
    }
}
