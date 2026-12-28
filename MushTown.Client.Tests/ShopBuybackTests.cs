using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// One keeper's buy-back rows: the same id sold from two bags stays two rows.
[TestClass]
public class ShopBuybackTests
{
    [TestMethod]
    public void Add_SameIdAndTab_MergesIntoOneRow()
    {
        var list = new ShopBuybackList();
        list.Add(100, 2, "cash");
        list.Add(100, 3, "cash");
        Assert.AreEqual(1, list.Count);
        Assert.AreEqual(5, list.Rows[0].count);
    }

    [TestMethod]
    public void Add_SameIdDifferentTabs_KeepsTwoRows()
    {
        var list = new ShopBuybackList();
        list.Add(100, 2, "cash");
        list.Add(100, 1, "dec");
        Assert.AreEqual(2, list.Count);
        Assert.AreEqual("cash", list.Rows[0].tab);
        Assert.AreEqual("dec", list.Rows[1].tab);
    }

    [TestMethod]
    public void Take_OnlyDecrementsItsOwnTab()
    {
        var list = new ShopBuybackList();
        list.Add(100, 2, "cash");
        list.Add(100, 1, "dec");
        list.Take(100, "cash");
        Assert.AreEqual(1, list.Rows[0].count);
        Assert.AreEqual(1, list.Rows[1].count);
    }

    [TestMethod]
    public void Take_SeveralCopies_SubtractsThem()
    {
        var list = new ShopBuybackList();
        list.Add(100, 5, "cash");
        list.Take(100, "cash", 3);
        Assert.AreEqual(2, list.Rows[0].count);
        list.Take(100, "cash", 2);
        Assert.AreEqual(0, list.Count);
    }

    [TestMethod]
    public void Take_LastCopy_RemovesTheRow()
    {
        var list = new ShopBuybackList();
        list.Add(100, 1, "cash");
        list.Take(100, "cash");
        Assert.AreEqual(0, list.Count);
    }

    [TestMethod]
    public void EquipPieces_AreOneRowEach_AndKeepTheirPiece()
    {
        var plain = new EquipPiece { Uid = 1, ItemId = 100 };
        var strong = new EquipPiece { Uid = 2, ItemId = 100, Enhance = new EquipEnhance { Stars = 5 } };
        var list = new ShopBuybackList();
        list.AddPiece(plain);
        list.AddPiece(strong);
        list.Add(100, 2, "use"); // a stacking row of the same item id stays apart from the pieces

        Assert.AreEqual(3, list.Count);
        Assert.AreSame(plain, list.Rows[0].piece);
        Assert.AreSame(strong, list.Rows[1].piece);
        Assert.AreEqual(1, list.Rows[1].count);
        Assert.AreEqual("equip", list.Rows[1].tab);

        list.Take(plain);

        Assert.AreEqual(2, list.Count);
        Assert.AreSame(strong, list.Rows[0].piece);
        Assert.AreEqual(2, list.Rows[1].count);
    }

    [TestMethod]
    public void SellThenBuyBack_AnEnhancedPiece_ComesBackWithItsUidAndStars()
    {
        var chara = new CharaSlot { Mesos = 1000 };
        Inventory.AddPiece(chara, chara.NewPlainPiece(100));
        Inventory.AddPiece(chara, chara.NewPlainPiece(100));
        var plain = Inventory.PieceAt(chara, 0)!;
        var strong = Inventory.PieceAt(chara, 1)!;
        strong.Enhance = new EquipEnhance { Stars = 17 };
        var list = new ShopBuybackList();

        Assert.IsTrue(Shop.SellPiece(chara, strong.Uid, 100)); // the sell row's path
        list.AddPiece(strong);
        Assert.IsNull(Inventory.FindBagPiece(chara, strong.Uid));

        var row = list.Rows.Single(); // the buy-back row's path
        Assert.IsTrue(Shop.BuyBack(chara, row.piece!, 100));
        list.Take(row.piece!);

        Assert.AreEqual(0, list.Count);
        var back = Inventory.FindBagPiece(chara, strong.Uid)!;
        Assert.AreSame(strong, back);
        Assert.AreEqual(17, back.Enhance!.Stars);
        Assert.IsNull(Inventory.FindBagPiece(chara, plain.Uid)!.Enhance);
    }

    // The enhancement window's destroy is CharaSlot.DestroyPiece: the piece leaves the worn list, or the bag when it is not worn.
    [TestMethod]
    public void Destroy_ByUid_RemovesOnlyThatPiece_WornOrBagged()
    {
        var chara = new CharaSlot();
        chara.Gear = new List<EquipPiece> { chara.NewPlainPiece(100) };
        Inventory.AddPiece(chara, chara.NewPlainPiece(100));
        var worn = chara.Gear[0];
        var bagged = Inventory.PieceAt(chara, 0)!;
        worn.Enhance = new EquipEnhance { Stars = 5 };
        bagged.Enhance = new EquipEnhance { Stars = 9 };

        Assert.IsTrue(chara.DestroyPiece(worn.Uid)); // the worn one
        Assert.AreEqual(0, chara.Gear.Count);
        Assert.AreSame(bagged, Inventory.FindBagPiece(chara, bagged.Uid));
        Assert.AreEqual(9, bagged.Enhance.Stars);

        Assert.IsTrue(chara.DestroyPiece(bagged.Uid)); // the bagged one
        Assert.IsFalse(chara.DestroyPiece(bagged.Uid)); // already gone
        Assert.IsNull(chara.FindPiece(bagged.Uid));
        Assert.IsNull(chara.FindPiece(worn.Uid));
    }

    [TestMethod]
    public void Destroy_OneOfTwoBaggedPieces_LeavesTheOtherWithItsStars()
    {
        var chara = new CharaSlot();
        Inventory.AddPiece(chara, chara.NewPlainPiece(100));
        Inventory.AddPiece(chara, chara.NewPlainPiece(100));
        var first = Inventory.PieceAt(chara, 0)!;
        var second = Inventory.PieceAt(chara, 1)!;
        second.Enhance = new EquipEnhance { Stars = 12 };

        Assert.IsTrue(chara.DestroyPiece(first.Uid));

        Assert.IsNull(chara.FindPiece(first.Uid));
        Assert.AreSame(second, chara.FindPiece(second.Uid));
        Assert.AreEqual(12, second.Enhance!.Stars);
        Assert.AreEqual(2, Inventory.Used(chara, "equip"), "the other piece and the trace of the destroyed one");
        Assert.AreEqual(100, chara.GearBag!.Single(p => p != null && p.IsTrace)!.TraceOf);
    }
    [TestMethod]
    public void CashPiece_SellAndBuyback_KeepSelectedUidAndRespectFullBag()
    {
        const int pet = 5002197;
        var chara = new CharaSlot { Name = "hero", Mesos = 1000 };
        Inventory.Add(chara, "cash", pet, 3);
        int first = Inventory.CashPieceAt(chara, 0)!.Uid;
        var selected = Inventory.CashPieceAt(chara, 1)!;
        using var game = TestGame.Loaded("cash-buyback-test.png", chara);
        TestGame.Get<Dictionary<int, ItemData>>(game, "_items")[pet] = new ItemData { ItemId = pet, Name = "Pet", Cash = true, Price = 100 };
        TestGame.Set(game, "_shopStock", new List<int>());
        var rows = (List<(int id, int count, int uid, long price, int cell)>)TestGame.Call(game, "ShopBagRows", 4)!;
        Assert.AreEqual(3, rows.Count(r => r.id == pet));
        TestGame.Get<Dictionary<int, NpcData>>(game, "_npcs")[0] = new NpcData { StandDelays = new() { 100 }, StandOrigins = new() { new Origin(0, 0) } };
        TestGame.Set(game, "_shopInvTab", 4);
        TestGame.Call(game, "BuildShopScene");
        static IEnumerable<GameObject> Nodes(GameObject root) => new[] { root }.Concat(root.Children.SelectMany(Nodes));
        var shopHost = TestGame.Get<GameObject>(game, "_shopHost");
        var secondRow = Nodes(shopHost).Select(o => o.Get<Button>()).Single(b => b?.LegacyId == "shopinvsell1")!;
        secondRow.Press(); // select the second copy
        Assert.IsNotNull(Inventory.FindCashPiece(chara, selected.Uid));
        secondRow.Press(); // double-click sells exactly that copy
        Assert.IsNull(Inventory.FindCashPiece(chara, selected.Uid));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, first));
        var buyback = (ShopBuybackList)TestGame.Call(game, "ShopBuyback")!;
        Assert.AreSame(selected, buyback.Rows.Single().cashPiece);
        Inventory.Add(chara, "cash", pet, Inventory.Capacity - Inventory.Used(chara, "cash"));
        TestGame.Call(game, "BuyBackCashPieceFromShop", selected);
        Assert.AreEqual(1, buyback.Count);
        Assert.IsNull(Inventory.FindCashPiece(chara, selected.Uid));
        Inventory.RemoveCashPiece(chara, chara.CashPieces!.Last().Uid);
        TestGame.Call(game, "BuyBackCashPieceFromShop", selected);
        Assert.AreEqual(0, buyback.Count);
        Assert.AreSame(selected, Inventory.FindCashPiece(chara, selected.Uid));
        Assert.IsNotNull(Inventory.FindCashPiece(chara, first));
    }

    [TestMethod]
    public void EtcTab_ListsNoRows()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 1));
        using var game = TestGame.Loaded("shop-etc-test.png", chara);
        TestGame.Get<Dictionary<int, ItemData>>(game, "_items")[ItemData.EyeOfFire] = new ItemData { ItemId = ItemData.EyeOfFire, Name = "Eye of Fire" };
        var rows = (List<(int id, int count, int uid, long price, int cell)>)TestGame.Call(game, "ShopBagRows", 2)!;
        Assert.AreEqual(0, rows.Count);
    }

}
