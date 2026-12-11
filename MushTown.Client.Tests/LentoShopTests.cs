using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207172102: Lento (3003100, the Vanishing Journey shop) sells the starter pieces at their WZ price (now all 14 of ItemData.StarterEquips) (shops/3003100.json:
// ids only, the price is the item def's). Bought through the shop's own BuyFromShop: the price comes off the purse, one new piece
// lands in the bag with the default Epic potential and the flame lines its slot takes.
// T-20261208115323 adds the five starter pieces no boss drops to the same shelf, so a destroyed one can be replaced.
// T-20261211092222 adds the three Red Beryl totems (free: the WZ price is 0), the last of the 14 starter pieces; EveryStarterEquip_IsOnTheShelf keeps the shelf and the kit together.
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
        (ItemData.StarterTotem1, 0, "To", 0, 100), // the three Red Beryl totems (T-20261211092222): the WZ price is 0, so they are free
        (ItemData.StarterTotem2, 0, "To", 0, 100),
        (ItemData.StarterTotem3, 0, "To", 0, 100),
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
            if (id == ItemData.StarterMedal || EquipSlots.IsTotem(id)) // a medal and a totem take no potential (enhance_rules.json): a plain piece
            {
                Assert.IsNull(piece.Enhance, $"{id}: no enhancement");
                continue;
            }
            Assert.AreEqual(PotentialGrade.Epic, piece.Enhance?.Grade, $"{id}: Epic potential");
            Assert.AreEqual(EquipEnhance.PotentialLines, piece.Enhance?.Potential.Count ?? 0, $"{id}: three potential lines");
            Assert.AreEqual(flames, piece.Enhance!.Flame.Count, $"{id}: flame lines");
        }
    }

    // Every piece a new character starts with can be bought here, so a destroyed one can be replaced (a new default piece must be put on the shelf).
    [TestMethod]
    public void EveryStarterEquip_IsOnTheShelf()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "shops", "3003100.json");
        var stock = System.Text.Json.JsonSerializer.Deserialize<ShopData>(File.ReadAllText(file))!.Stock;
        foreach (int id in ItemData.StarterEquips) Assert.IsTrue(stock.Contains(id), $"starter equip {id} is on Lento's shelf");
    }

    // A bought totem goes on like any other: into the first free totem box.
    [TestMethod]
    public void ABoughtTotem_Wears()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1 };
        using var game = Game(chara);
        Buy(game, ItemData.StarterTotem1);
        var piece = chara.GearBag!.Single(p => p?.ItemId == ItemData.StarterTotem1)!;
        Assert.IsTrue(Progression.WearPiece(chara, piece.Uid, game.Items));
        Assert.AreEqual(1, chara.Gear!.Single().TotemBox);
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
