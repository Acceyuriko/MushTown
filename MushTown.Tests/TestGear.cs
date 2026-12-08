using MushTown.Shared;

namespace MushTown.Tests;

// Test shorthand around EquipPiece. Wear = one new worn piece per item id; Bag = one new bag piece per item id;
// WearId / TakeOffId reach a piece by its item id (the first one found) and call the real Uid-based path.
internal static class TestGear
{
    public static CharaSlot Wear(this CharaSlot chara, params int[] itemIds)
    {
        chara.Gear = itemIds.Select(id => chara.NewPiece(id)).ToList();
        return chara;
    }

    public static CharaSlot Bag(this CharaSlot chara, params int[] itemIds)
    {
        foreach (int id in itemIds) Assert.IsTrue(Inventory.Add(chara, "equip", id, 1));
        return chara;
    }

    public static bool WearId(this CharaSlot chara, int itemId, IReadOnlyDictionary<int, ItemData> defs) =>
        chara.GearBag?.FirstOrDefault(p => p?.ItemId == itemId) is { } piece && Progression.WearPiece(chara, piece.Uid, defs);

    public static bool TakeOffId(this CharaSlot chara, int itemId) =>
        chara.Gear?.FirstOrDefault(p => p.ItemId == itemId) is { } piece && Progression.TakeOffPiece(chara, piece.Uid);

    public static int BagCount(this CharaSlot chara, int itemId) => Inventory.Count(chara, "equip", itemId);
}
