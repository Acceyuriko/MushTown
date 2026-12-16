namespace MushTown.Shared;

// The pet sets on the Pet page: how many different pet kinds of one set are out (T-20261215142552; the same count gives the
// 8/18/36 attack bonus, T-20261212142948). Repeated copies of one pet count once; an unknown or set-less pet counts for no set.
public static class PetSetRule
{
    // Weapon ATT and Magic ATT the set gives for 1, 2 and 3 different pets of it: the totals, not steps (WZ writes the steps 8, 10, 18).
    private static readonly int[] AttackByCount = [0, 8, 18, 36];

    public static int AttackBonus(int count) => AttackByCount[count];

    // The bonus of every set that has a pet out: each set counts by its own different pets, and the sets add up (the user decided on
    // 2026-12-16: different sets each count on their own, then add). The pickup range is another rule (PetPickup): it takes the best set.
    public static int AttackBonus(CharaSlot chara, IReadOnlyDictionary<int, ItemData> items) =>
        Standings(chara, items).Sum(s => s.Bonus);

    // One set that has a pet out: its id, how many different pets of it are out (1..3) and the attack it gives for that count.
    public readonly record struct Standing(int SetId, int Count, int Bonus);

    // Every set that has a pet out, by set id (T-20261216115107): the sum of the Bonus is the total above, and the Buff bar shows one icon for each.
    public static List<Standing> Standings(CharaSlot chara, IReadOnlyDictionary<int, ItemData> items)
    {
        var list = new List<Standing>();
        if (chara.PetSlots == null) return list;
        var sets = new SortedSet<int>();
        foreach (var pet in chara.PetSlots)
            if (pet != null && items.TryGetValue(pet.ItemId, out var def) && def.PetSetId != 0) sets.Add(def.PetSetId);
        foreach (int set in sets)
        {
            int count = Count(chara, set, items);
            list.Add(new Standing(set, count, AttackBonus(count)));
        }
        return list;
    }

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
