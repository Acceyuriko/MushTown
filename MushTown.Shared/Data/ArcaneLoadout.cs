namespace MushTown.Shared;

// The Arcane Symbols a character wears (T-20261208224304): which symbol sits in which of the six slots and the exp each one
// has earned. A symbol never enters the bag: one picked up off the ground goes straight into its area's slot (level 1), and
// each further one of that area adds a point of exp. When a symbol's exp is full the ARC window offers its ENHANCE button; the
// upgrade is the client's, like the save it pays from: the window asks CanUpgrade and then calls ApplyUpgrade, nothing in
// flight.
public static class ArcaneLoadout
{
    public static int Slots => ArcaneSymbol.ItemIds.Length;

    // The symbols the character owns (null until the first one is picked up).
    public static List<ArcaneSymbolSlot> Owned(CharaSlot chara) => chara.Arcane ??= new List<ArcaneSymbolSlot>();

    // The symbol in one slot (null = the slot is empty).
    public static ArcaneSymbolSlot? InSlot(CharaSlot chara, int area) =>
        Owned(chara).FirstOrDefault(s => ArcaneSymbol.AreaOf(s.ItemId) == area);

    // One symbol picked up: its area's slot is empty, so the symbol goes on at level 1, else a symbol below the cap takes one
    // more point of exp (it may pass what the next level takes: the rest stays for the level after). False = the id is no
    // Arcane Symbol, so it belongs in the bag; a level 20 symbol is a symbol all the same and is taken (it just has no room for
    // exp).
    public static bool Gain(CharaSlot chara, int itemId)
    {
        int area = ArcaneSymbol.AreaOf(itemId);
        if (area < 0) return false;
        if (InSlot(chara, area) is not { } symbol)
        {
            Owned(chara).Add(new ArcaneSymbolSlot { ItemId = itemId });
            return true;
        }
        if (symbol.Level < ArcaneSymbol.MaxLevel) symbol.Exp++;
        return true;
    }

    // Whether a symbol's exp is full: its card shows the ENHANCE button instead of the exp bar. A level 20 symbol has no next
    // level, so it is never full.
    public static bool ExpFull(ArcaneSymbolSlot symbol) =>
        symbol.Level < ArcaneSymbol.MaxLevel && symbol.Exp >= ArcaneSymbol.NextLevelCost(symbol.Level);

    // Whether the next level can be paid for: a symbol in the slot, its exp full and the purse holding the mesos. The window
    // asks this before it offers a live ENHANCE button.
    public static bool CanUpgrade(CharaSlot chara, int area) =>
        InSlot(chara, area) is { } symbol && ExpFull(symbol) && chara.Mesos >= ArcaneSymbol.Meso(area, symbol.Level);

    // One upgrade: the symbol takes the next level, the exp that level took is spent (what passes it stays for the level after)
    // and the purse pays. The window offers it only when CanUpgrade says the mesos are there.
    public static void ApplyUpgrade(CharaSlot chara, int area)
    {
        var symbol = InSlot(chara, area)!;
        chara.Mesos -= ArcaneSymbol.Meso(area, symbol.Level);
        symbol.Exp -= ArcaneSymbol.NextLevelCost(symbol.Level);
        symbol.Level++;
    }
}
