namespace MushTown.Shared;

// Buy/sell math (per-keeper stocks live in shops/): buys at WZ price,
// sells back anything in the bags at half (min 1); 0-price cash gear sells
// for nothing. An item with its own price (Intense Power Crystal) sells at
// that price (SellPriced). Worn gear never sells
// (take it off first: the sell list shows bags only). The caller passes the
// bag tab: cash and decoration gear do not live in the equip/use bags.
public static class Shop
{
    public static long SellPrice(long price) => price <= 0 ? 0 : Math.Max(1, price / 2); // a 0-price item (cash gear) sells for nothing

    public static string BagFor(ItemData def) =>
        def.Cash ? (Inventory.IsCashPiece(def.ItemId) ? "cash" : def.Slot != null || def.Cosmetic != 0 ? "dec" : "cash")
            : def.Slot != null ? "equip" : "use";

    // items/rng: the item defs let a bought equipment piece carry the default potential and flame (EquipDefaults), like every
    // other new piece.
    public static bool Buy(CharaSlot chara, int id, long price, string tab, int count = 1, IReadOnlyDictionary<int, ItemData>? items = null, Random? rng = null)
    {
        long total = price * count;
        if (chara.Mesos < total) return false;
        if (!Inventory.Add(chara, tab, id, count, items, rng)) return false; // full bag: no charge
        chara.Mesos -= total;
        return true;
    }

    // Coin-exchange purchase using an ETC currency item (e.g. Gollux Coin 4310288), with no purchase limit.
    public static bool BuyWithItem(CharaSlot chara, int id, int currencyItemId, long unitPrice, string tab, int count = 1,
        IReadOnlyDictionary<int, ItemData>? items = null, Random? rng = null)
    {
        if (count <= 0 || unitPrice < 0) return false;
        long total = unitPrice * count;
        if (total > int.MaxValue || Inventory.Count(chara, "etc", currencyItemId) < total) return false;
        if (!Inventory.Add(chara, tab, id, count, items, rng)) return false; // full bag: no charge
        if (total > 0) Inventory.Remove(chara, "etc", currencyItemId, (int)total);
        return true;
    }

    // Buys a sold piece back: the same piece (same Uid, same enhancement) goes into the EQUIP bag, at the item price. A short purse or a full bag: no change.
    public static bool BuyBack(CharaSlot chara, EquipPiece piece, long price)
    {
        if (chara.Mesos < price || !Inventory.AddPiece(chara, piece)) return false;
        chara.Mesos -= price;
        return true;
    }

    // Sells one piece of equipment (by its Uid) out of the EQUIP bag, with its enhancement: the price is the item's, half as always. An equipment
    // trace cannot be sold (it would turn a destroyed piece into mesos): it stays put.
    public static bool SellPiece(CharaSlot chara, int uid, long price)
    {
        if (Inventory.FindBagPiece(chara, uid) is { IsTrace: true }) return false;
        if (!Inventory.RemovePiece(chara, uid)) return false;
        chara.Mesos += SellPrice(price);
        return true;
    }

    // A CASH piece is sold and bought back by its Uid, not by the shared item id. A pet's equipment comes off to the bag first,
    // so the pet never leaves with it; a bag with no room keeps the pet.
    public static bool SellCashPiece(CharaSlot chara, int uid, long price)
    {
        if (Inventory.FindCashPiece(chara, uid) is not { } piece) return false;
        if (!PetEquipment.TakeOffGear(chara, piece)) return false;
        Inventory.RemoveCashPiece(chara, uid);
        chara.Mesos += SellPrice(price);
        return true;
    }

    public static bool BuyBack(CharaSlot chara, CashPiece piece, long price)
    {
        if (chara.Mesos < price || !Inventory.AddCashPiece(chara, piece)) return false;
        chara.Mesos -= price;
        return true;
    }

    // Sells from the ETC stack of that item and price, at that price in full (an item with its own price is not sold at half).
    public static bool SellPriced(CharaSlot chara, int id, long price, int count)
    {
        if (count <= 0 || !Inventory.RemovePriced(chara, id, price, count)) return false;
        chara.Mesos += price * count;
        return true;
    }

    // Sells a count of one item id from a stacking tab. The EQUIP tab sells one piece by its Uid (SellPiece).
    public static bool Sell(CharaSlot chara, int id, long price, string tab, int count = 1)
    {
        if (tab == "equip") throw new ArgumentException("the equip tab sells one piece by its Uid (SellPiece)");
        if (tab == "cash" && Inventory.IsCashPiece(id)) return false; // selling individual pets and pet equipment is not implemented
        if (count <= 0) return false;
        long gain = SellPrice(price) * count;
        if (!Inventory.Remove(chara, tab, id, count)) return false;
        chara.Mesos += gain;
        return true;
    }
}
