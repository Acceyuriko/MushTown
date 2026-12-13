namespace MushTown.Shared;

// Equipped pets leave the CASH bag but retain their individual identity.
public static class PetEquipment
{
    public const int Capacity = 3;

    public static CashPiece? At(CharaSlot chara, int slot) => chara.PetSlots?[slot];

    public static bool Full(CharaSlot chara) => chara.PetSlots != null && chara.PetSlots.All(p => p != null);

    // The pet equipment a pet wears (null: none).
    public static CashPiece? GearAt(CharaSlot chara, int slot) => At(chara, slot)?.Gear;

    // Whether a piece fits a pet: the export lists every pet id the piece goes on (CompatiblePets).
    private static bool Fits(ItemData gear, int petId) => gear.CompatiblePets?.Contains(petId) == true;

    public static bool Wear(CharaSlot chara, int uid)
    {
        var piece = Inventory.FindCashPiece(chara, uid);
        if (piece == null || piece.ItemId / 10000 != 500 || Full(chara)) return false;
        var slots = chara.PetSlots ??= [null, null, null];
        int slot = slots.IndexOf(null);
        Inventory.RemoveCashPiece(chara, uid);
        piece.Cell = -1;
        slots[slot] = piece;
        return true;
    }

    public static bool TakeOff(CharaSlot chara, int slot)
    {
        if (At(chara, slot) is not { } piece || !Inventory.AddCashPiece(chara, piece)) return false;
        chara.PetSlots![slot] = null;
        return true;
    }

    // Puts the bag's pet equipment on the pet. What the pet wore goes back to the bag: the new piece had a cell, so the old one
    // takes it and the swap never runs out of room.
    public static bool WearGear(CharaSlot chara, int slot, int uid, IReadOnlyDictionary<int, ItemData> items)
    {
        if (At(chara, slot) is not { } pet) return false;
        if (Inventory.FindCashPiece(chara, uid) is not { } gear || !items.TryGetValue(gear.ItemId, out var def) || !Fits(def, pet.ItemId)) return false;
        if (!Inventory.RemoveCashPiece(chara, uid)) return false;
        if (pet.Gear is { } old) Inventory.AddCashPiece(chara, old);
        gear.Cell = -1;
        pet.Gear = gear;
        return true;
    }

    // Takes the pet's equipment off to the CASH bag. False when the bag is full.
    public static bool TakeOffGear(CharaSlot chara, int slot) => At(chara, slot) is { } pet && TakeOffGear(chara, pet);

    // The equipment of a pet that leaves (dropped or sold) goes back to the CASH bag first. False when the bag is full: the pet stays.
    public static bool TakeOffGear(CharaSlot chara, CashPiece pet)
    {
        if (pet.Gear is not { } gear) return true;
        if (!Inventory.AddCashPiece(chara, gear)) return false;
        pet.Gear = null;
        return true;
    }
}
