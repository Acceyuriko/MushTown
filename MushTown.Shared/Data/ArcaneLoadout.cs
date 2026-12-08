namespace MushTown.Shared;

// The Arcane Symbols a character wears (T-20261114000522): which symbol sits in which of the six slots, how many of one area
// the bag holds, and what an upgrade takes out of the save. A symbol goes on from the bag and stays on, one per area, so the
// bag only ever holds symbols that are not on. The upgrade is the client's, like the save it pays from: the window asks
// CanUpgrade and then calls ApplyUpgrade, with nothing in flight.
public static class ArcaneLoadout
{
    public static int Slots => ArcaneSymbol.ItemIds.Length;

    // The symbols the character owns (null until the first one goes on).
    public static List<ArcaneSymbolSlot> Owned(CharaSlot chara) => chara.Arcane ??= new List<ArcaneSymbolSlot>();

    // The symbol in one slot (null = the slot is empty).
    public static ArcaneSymbolSlot? InSlot(CharaSlot chara, int area) =>
        Owned(chara).FirstOrDefault(s => ArcaneSymbol.AreaOf(s.ItemId) == area);

    // How many symbols of one area the bag holds.
    public static int BagCount(CharaSlot chara, int area) => Inventory.Count(chara, "use", ArcaneSymbol.ItemIds[area]);

    // Puts one of the area's symbols from the bag in its slot at level 1. False when the slot already holds one (one symbol
    // per area), the id is no symbol, or the bag has none.
    public static bool Equip(CharaSlot chara, int itemId)
    {
        int area = ArcaneSymbol.AreaOf(itemId);
        if (area < 0 || InSlot(chara, area) != null) return false;
        if (!Inventory.Remove(chara, "use", itemId, 1)) return false;
        Owned(chara).Add(new ArcaneSymbolSlot { ItemId = itemId, Level = 1 });
        return true;
    }

    // Whether the next level can be paid for: a symbol in the slot, below the cap, and the bag and the purse holding what
    // that level takes. The window's ENHANCE button asks this before it offers itself.
    public static bool CanUpgrade(CharaSlot chara, int area)
    {
        if (InSlot(chara, area) is not { } symbol || symbol.Level >= ArcaneSymbol.MaxLevel) return false;
        return BagCount(chara, area) >= ArcaneSymbol.NextLevelCost(symbol.Level)
            && chara.Mesos >= ArcaneSymbol.Meso(area, symbol.Level);
    }

    // One upgrade: the symbol goes up one level, and the bag and the purse pay what the old level costs.
    public static void ApplyUpgrade(CharaSlot chara, int area)
    {
        var symbol = InSlot(chara, area)!;
        int from = symbol.Level;
        symbol.Level++;
        Inventory.Remove(chara, "use", ArcaneSymbol.ItemIds[area], ArcaneSymbol.NextLevelCost(from));
        chara.Mesos -= ArcaneSymbol.Meso(area, from);
    }
}
