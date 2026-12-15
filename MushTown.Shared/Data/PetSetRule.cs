namespace MushTown.Shared;

// The pet sets on the Pet page: how many different pet kinds of one set are out (T-20261215142552; the same count is reused by
// the 8/18/36 set bonus ticket). Repeated copies of one pet count once; an unknown or set-less pet counts for no set.
public static class PetSetRule
{
    public static int Count(CharaSlot chara, int setId, IReadOnlyDictionary<int, ItemData> items)
    {
        if (setId == 0 || chara.PetSlots == null) return 0;
        var kinds = new List<int>();
        foreach (var pet in chara.PetSlots)
            if (pet != null && items.TryGetValue(pet.ItemId, out var def) && def.PetSetId == setId && !kinds.Contains(pet.ItemId))
                kinds.Add(pet.ItemId);
        return kinds.Count;
    }

    public static int MaxCount(CharaSlot chara, IReadOnlyDictionary<int, ItemData> items)
    {
        int max = 0;
        if (chara.PetSlots == null) return 0;
        foreach (var pet in chara.PetSlots)
            if (pet != null && items.TryGetValue(pet.ItemId, out var def))
                max = Math.Max(max, Count(chara, def.PetSetId, items));
        return max;
    }
}
