using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207172102: Lento (3003100, the Vanishing Journey shop) sells the six level 140 pieces of the 8th Magician set at their WZ price (shops/3003100.json: ids only,
// the price is the item def's). Bought through the shop's own BuyFromShop: the price comes off the purse and one new piece lands in the bag.
[TestClass]
public class LentoShopTests
{
    private const int Lento = 3003100;
    private static readonly (int Id, int Price)[] Gear =
    {
        (1004230, 23_000), (1052800, 47_000), (1082609, 45_000), (1072968, 36_000), (1102719, 40_000), (1372207, 64_000),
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
    public void TheShopStocksTheSixLevel140Pieces_AtTheirWzPrice()
    {
        using var game = Game(new CharaSlot { Name = "hero", Mesos = 1 });
        var stock = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops")[Lento].Stock;
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        foreach (var (id, price) in Gear)
        {
            Assert.IsTrue(stock.Contains(id), $"{id} is on the shelf");
            Assert.AreEqual(140, items[id].ReqLevel);
            Assert.AreEqual(price, items[id].Price, $"{items[id].Name}: the WZ price");
        }
        Assert.AreEqual(5, stock.Count(i => !Gear.Any(g => g.Id == i)), "the five potions are still there");
    }

    [TestMethod]
    public void BuyingEachPiece_TakesItsPrice_AndPutsOnePieceInTheBag()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1_000_000 };
        using var game = Game(chara);
        long mesos = chara.Mesos;
        var stock = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops")[Lento].Stock;
        foreach (var (id, price) in Gear)
        {
            Assert.IsTrue(stock.Contains(id), $"{id} is on Lento's shelf");
            int before = Inventory.Count(chara, "equip", id);
            Buy(game, id);
            mesos -= price;
            Assert.AreEqual(mesos, chara.Mesos, $"{id}: the price is taken");
            Assert.AreEqual(before + 1, Inventory.Count(chara, "equip", id), $"{id}: one piece arrived");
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
