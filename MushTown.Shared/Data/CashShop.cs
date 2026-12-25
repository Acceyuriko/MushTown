namespace MushTown.Shared;

// Buying cash shop items and the rename Utility effect. Every method checks the
// whole price before it changes the character.
public static class CashShop
{
    public enum BuyResult { Ok, NoMesos, BagFull, SkinOwned }

    public const int SkinPrice = 27_000_000;

    // The starter tone is never sold, even if the player discarded it.
    public static bool CanBuySkin(CharaSlot chara, int id) =>
        id != ItemData.DefaultSkinItem && chara.CashWorn?.Contains(id) != true && chara.DecBag?.GetValueOrDefault(id) is not > 0;

    // The bag a bought item goes into. A damage skin coupon is a consumable, never a cash item.
    public static string Tab(ItemData def, bool decorative) => def.DamageSkin != 0 ? "use" : decorative ? "dec" : "cash";

    // One catalog item as a purchase row: only a Utility item (a pet, a coupon) is not decorative; Fashion and Beauty are.
    public static (int Id, long Price, int Count, ItemData Def, bool Decorative) Row(CashShopItem item, ItemData def) =>
        (item.Id, item.Price, item.Count, def, item.Group != "Utility");

    public static bool Buy(CharaSlot chara, int id, long price, ItemData def, int count, bool decorative)
    {
        if (ItemData.IsSkinItem(id) && (count != 1 || !CanBuySkin(chara, id))) return false;
        long total = price * count;
        string tab = Tab(def, decorative);
        if (count <= 0 || total > chara.Mesos || !Inventory.CanAdd(chara, tab, id, count)) return false;
        chara.Mesos -= total;
        return Inventory.Add(chara, tab, id, count);
    }

    // Buys a whole cart or nothing (T-20261212200505): each row goes into its own bag (a pet into CASH, fashion into DEC), and the
    // total price and the room of every bag are checked before anything changes.
    public static BuyResult BuyAll(CharaSlot chara, IReadOnlyList<(int Id, long Price, int Count, ItemData Def, bool Decorative)> rows)
    {
        foreach (var skin in rows.Where(r => ItemData.IsSkinItem(r.Id)).GroupBy(r => r.Id))
            if (skin.Count() != 1 || skin.First().Count != 1 || !CanBuySkin(chara, skin.Key)) return BuyResult.SkinOwned;
        long total = rows.Sum(r => r.Price * r.Count);
        if (total > chara.Mesos) return BuyResult.NoMesos;
        foreach (var bag in rows.GroupBy(r => Tab(r.Def, r.Decorative)))
            if (!Inventory.CanAddAll(chara, bag.Key, bag.Select(r => (r.Id, r.Count)).ToList())) return BuyResult.BagFull;
        chara.Mesos -= total;
        foreach (var r in rows) Inventory.Add(chara, Tab(r.Def, r.Decorative), r.Id, r.Count);
        return BuyResult.Ok;
    }

    public static bool BuyHair(CharaSlot chara, int id, long price) => BuyPack(chara, id, price);

    public static bool BuyFace(CharaSlot chara, int id, long price) => BuyPack(chara, id, price);

    private static bool BuyPack(CharaSlot chara, int id, long price)
    {
        if (price > chara.Mesos || !Inventory.CanAdd(chara, "dec", id, 1)) return false;
        chara.Mesos -= price;
        return Inventory.Add(chara, "dec", id, 1);
    }

    // Renames one character when the name follows the creation rules and is not
    // used by another character in any save.
    public static bool Rename(SaveStore store, int save, int slot, string name)
    {
        if (save < 0 || save >= SaveStore.MaxSaves || slot < 0 || slot >= SaveStore.MaxCharas) return false;
        if (name.Length is < 1 or > 12 || !name.All(SaveStore.IsIdChar)) return false;
        var target = store.Saves[save]?.Slots[slot];
        if (target == null) return false;
        if (target.Name == name) return false;
        foreach (var data in store.Saves)
        {
            if (data == null) continue;
            foreach (var chara in data.Slots)
                if (chara != null && chara != target && chara.Name == name) return false;
        }
        target.Name = name;
        return true;
    }
}
