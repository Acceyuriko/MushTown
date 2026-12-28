namespace MushTown.Shared;

// Character medal collection book and reissue rules (T-20261227160005).
// Persists obtained/equipped medal item IDs in CharaSlot.CollectedMedals (null-safe for old saves).
// Reissue is free only when the medal is collected and no copy exists in either worn gear or the EQUIP bag.
public static class MedalCollection
{
    public static bool IsMedalId(int itemId) => itemId / 10000 == 114;

    public static List<int> Ensure(CharaSlot chara) => chara.CollectedMedals ??= new List<int>();

    public static bool RecordById(CharaSlot chara, int itemId)
    {
        if (!IsMedalId(itemId)) return false;
        var list = Ensure(chara);
        if (list.Contains(itemId)) return false;
        list.Add(itemId);
        return true;
    }

    public static bool Record(CharaSlot chara, int itemId, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (!defs.TryGetValue(itemId, out var def) || def.Slot != "Me") return false;
        var list = Ensure(chara);
        if (list.Contains(itemId)) return false;
        list.Add(itemId);
        return true;
    }

    // Backfills any medals already worn or sitting in EQUIP bag (covers old saves cleanly).
    public static int SyncFromChara(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs)
    {
        int added = 0;
        if (chara.Gear != null)
            foreach (var p in chara.Gear)
                if (Record(chara, p.ItemId, defs)) added++;
        if (chara.GearBag != null)
            foreach (var p in chara.GearBag)
                if (p != null && Record(chara, p.ItemId, defs)) added++;
        return added;
    }

    public static bool IsWorn(CharaSlot chara, int itemId) =>
        chara.Gear?.Any(p => p.ItemId == itemId) == true;

    public static bool IsInBag(CharaSlot chara, int itemId) =>
        chara.GearBag?.Any(p => p != null && p.ItemId == itemId) == true;

    public static bool HasCopy(CharaSlot chara, int itemId) =>
        IsWorn(chara, itemId) || IsInBag(chara, itemId);

    public static bool CanReissue(CharaSlot chara, int itemId, IReadOnlyDictionary<int, ItemData> defs) =>
        defs.TryGetValue(itemId, out var def) && def.Slot == "Me"
        && chara.CollectedMedals?.Contains(itemId) == true
        && !HasCopy(chara, itemId);

    public static bool TryReissue(CharaSlot chara, int itemId, IReadOnlyDictionary<int, ItemData> defs, out string error)
    {
        error = "";
        if (!defs.TryGetValue(itemId, out var def) || def.Slot != "Me")
        {
            error = "Not a medal.";
            return false;
        }
        if (chara.CollectedMedals?.Contains(itemId) != true)
        {
            error = "Medal not yet collected.";
            return false;
        }
        if (HasCopy(chara, itemId))
        {
            error = "You already have this medal.";
            return false;
        }
        if (!Inventory.CanAdd(chara, "equip", itemId, 1))
        {
            error = "Your EQUIP bag is full.";
            return false;
        }
        Inventory.AddPiece(chara, chara.NewPlainPiece(itemId));
        return true;
    }
}
