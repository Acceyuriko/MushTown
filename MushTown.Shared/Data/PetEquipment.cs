namespace MushTown.Shared;

// What the cash shop preview of a pet equipment piece may do (PetEquipment.PreviewOn).
public enum GearPreview
{
    Ok,
    NoPet, // no pet is in preview
    WrongPet, // the pet in preview is not one the piece fits
}

// Equipped pets leave the CASH bag but retain their individual identity. Taking a pet back gives it and the equipment it
// wears their own CASH cells: a pet in the bag carries no equipment.
public static class PetEquipment
{
    public const int Capacity = 3;

    public static CashPiece? At(CharaSlot chara, int slot) => chara.PetSlots?[slot];

    public static bool Full(CharaSlot chara) => chara.PetSlots != null && chara.PetSlots.All(p => p != null);

    // The pet equipment a pet wears (null: none).
    public static CashPiece? GearAt(CharaSlot chara, int slot) => At(chara, slot)?.Gear;

    // The slot this pet sits in (null: not on the Pet page).
    public static int? SlotOf(CharaSlot chara, int uid)
    {
        int slot = chara.PetSlots?.FindIndex(p => p?.Uid == uid) ?? -1;
        return slot < 0 ? null : slot;
    }

    // The slot whose pet wears this equipment (null: not on a pet of the page).
    public static int? SlotOfGear(CharaSlot chara, int uid)
    {
        int slot = chara.PetSlots?.FindIndex(p => p?.Gear?.Uid == uid) ?? -1;
        return slot < 0 ? null : slot;
    }

    // Whether a piece fits a pet: the export lists every pet id the piece goes on (CompatiblePets).
    private static bool Fits(ItemData gear, int petId) => gear.CompatiblePets?.Contains(petId) == true;

    // The cash shop preview of a pet equipment piece: it goes on the pet in preview (petId, 0 = none). A generic piece fits any pet it lists,
    // a specific one only the pet of its own set; the piece never reads the Pet page.
    public static GearPreview PreviewOn(ItemData gear, int petId) =>
        petId == 0 ? GearPreview.NoPet : Fits(gear, petId) ? GearPreview.Ok : GearPreview.WrongPet;

    // Wears the bag pet in the first empty box: false when all three are taken or the piece is no pet.
    public static bool Wear(CharaSlot chara, int uid) => WearAt(chara, uid, chara.PetSlots?.IndexOf(null) ?? 0);

    // Wears the bag pet in that box. A taken box refuses and the pet stays in the bag.
    public static bool WearAt(CharaSlot chara, int uid, int slot)
    {
        if (slot < 0 || slot >= Capacity || At(chara, slot) != null) return false;
        if (Inventory.FindCashPiece(chara, uid) is not { } pet || pet.ItemId / 10000 != 500) return false;
        Inventory.RemoveCashPiece(chara, uid);
        pet.Cell = -1;
        (chara.PetSlots ??= [null, null, null])[slot] = pet;
        return true;
    }

    // Whether the CASH bag has room for the pet and for the equipment it wears (a cell each).
    public static bool CanTakeOff(CharaSlot chara, int slot) =>
        Inventory.FreeCells(chara) >= (GearAt(chara, slot) != null ? 2 : 1);

    // Whether this pet's equipment can come off alone: it has to be there and the bag needs one free cell.
    public static bool CanTakeOffGear(CharaSlot chara, int slot) =>
        GearAt(chara, slot) != null && Inventory.FreeCells(chara) >= 1;

    // Takes the pet back to the CASH bag: the pet lands first (in `cell`, or the first free cell when cell < 0), then the
    // equipment it wears, each in a cell of its own. False when the cell is taken or the bag cannot hold both: nothing moves.
    private static bool PutBack(CharaSlot chara, int slot, int cell)
    {
        if (At(chara, slot) is not { } pet || !CanTakeOff(chara, slot)) return false;
        bool landed = cell < 0 ? Inventory.AddCashPiece(chara, pet) : Inventory.PutCashPieceAt(chara, pet, cell);
        if (!landed) return false;
        if (pet.Gear is { } gear) { pet.Gear = null; Inventory.AddCashPiece(chara, gear); }
        chara.PetSlots![slot] = null;
        return true;
    }

    // Takes the pet back into the first free CASH cell.
    public static bool TakeOff(CharaSlot chara, int slot) => PutBack(chara, slot, -1);

    // Takes the pet back into that CASH cell (its equipment takes the first free one). False when the cell is taken or the bag
    // has no room for both: nothing moves.
    public static bool TakeOffTo(CharaSlot chara, int slot, int cell) => PutBack(chara, slot, cell);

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

    // Puts the bag's pet equipment on the first pet of the page that fits it (the page order, not the bag's).
    public static bool WearGearFirst(CharaSlot chara, int uid, IReadOnlyDictionary<int, ItemData> items)
    {
        if (Inventory.FindCashPiece(chara, uid) is not { } gear || !items.TryGetValue(gear.ItemId, out var def)) return false;
        for (int i = 0; i < Capacity; i++)
            if (At(chara, i) is { } pet && Fits(def, pet.ItemId)) return WearGear(chara, i, uid, items);
        return false;
    }

    // Takes the pet's equipment off to the CASH bag. False when the bag is full.
    public static bool TakeOffGear(CharaSlot chara, int slot) => At(chara, slot) is { } pet && TakeOffGear(chara, pet);

    // Takes the pet's equipment off into that CASH cell. False when that cell is taken or the pet wears nothing: nothing moves.
    public static bool TakeOffGearTo(CharaSlot chara, int slot, int cell)
    {
        if (GearAt(chara, slot) is not { } gear || !Inventory.PutCashPieceAt(chara, gear, cell)) return false;
        At(chara, slot)!.Gear = null;
        return true;
    }

    // The equipment of a pet that leaves (dropped or sold) goes back to the CASH bag first. False when the bag is full: the pet stays.
    // Only an old save still has equipment on a pet in the bag; a take-off gives the pair its own cells.
    public static bool TakeOffGear(CharaSlot chara, CashPiece pet)
    {
        if (pet.Gear is not { } gear) return true;
        if (!Inventory.AddCashPiece(chara, gear)) return false;
        pet.Gear = null;
        return true;
    }
}
