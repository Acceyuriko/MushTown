namespace MushTown.Shared;

// The stat records the worn gear gives: the one path the stat panel and the equipment compare both take, so a number that
// reaches the panel reaches the compare. Takes the worn list as a parameter (the compare asks it of a list that is not the
// character's yet). The weapon's attack, the pieces' own numbers, the Star Force of each piece, the flame and potential lines
// of each piece (EquipEnhance.Modifiers) and the set effects.
public static class WornGear
{
    // The piece of the real weapon of a worn list (a cash weapon is only a look; the last one wins), or null.
    public static EquipPiece? WeaponPiece(IReadOnlyList<EquipPiece> gear, IReadOnlyDictionary<int, ItemData> items) =>
        gear.LastOrDefault(p => items.TryGetValue(p.ItemId, out var d) && d.Slot == "Wp" && !d.Cash);

    public static IEnumerable<StatModifier> Modifiers(IReadOnlyList<EquipPiece> gear, IReadOnlyDictionary<int, ItemData> items, IReadOnlyDictionary<int, SetData> sets)
    {
        var ids = gear.Select(p => p.ItemId).ToList();
        int weapon = ItemData.EquipBonus(ids, items).weapon;
        if (weapon > 0) yield return new(StatKey.ATT, StatValueType.FLAT, weapon, StatSource.Equipment);
        foreach (var m in ItemData.EquipModifiers(ids, items)) yield return m;
        foreach (var piece in gear)
        {
            if (piece.Enhance is not { } enhance) continue;
            if (enhance.Stars > 0 && items.TryGetValue(piece.ItemId, out var def))
                foreach (var m in StarForce.Modifiers(def, enhance.Stars)) yield return m;
            foreach (var m in enhance.Modifiers()) yield return m;
        }
        foreach (var m in SetRules.Modifiers(sets, ids)) yield return m;
    }
}
