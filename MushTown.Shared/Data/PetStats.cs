namespace MushTown.Shared;

// What the pets on the Pet page give the character (T-20261212142948): the numbers of the equipment each summoned pet wears (WZ
// incPAD / incMAD) and the set bonus (PetSetRule). A pet in the bag wears nothing and gives nothing. Shaped like WornGear.Modifiers:
// the stat panel builds the records here and the panel and the Build read the one snapshot, so nothing is added twice.
public static class PetStats
{
    public static (int Att, int Mad) Total(CharaSlot chara, IReadOnlyDictionary<int, ItemData> items)
    {
        int att = PetSetRule.AttackBonus(chara, items), mad = att;
        if (chara.PetSlots == null) return (att, mad);
        foreach (var pet in chara.PetSlots)
            if (pet?.Gear is { } gear && items.TryGetValue(gear.ItemId, out var def))
            {
                att += def.Atk;
                mad += def.Mad;
            }
        return (att, mad);
    }

    public static IEnumerable<StatModifier> Modifiers(CharaSlot chara, IReadOnlyDictionary<int, ItemData> items)
    {
        var (att, mad) = Total(chara, items);
        yield return new(StatKey.ATT, StatValueType.FLAT, att, StatSource.Equipment, "Pet");
        yield return new(StatKey.MATT, StatValueType.FLAT, mad, StatSource.Equipment, "Pet");
    }
}
