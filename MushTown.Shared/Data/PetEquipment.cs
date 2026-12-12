namespace MushTown.Shared;

// Equipped pets leave the CASH bag but retain their individual identity.
public static class PetEquipment
{
    public const int Capacity = 3;

    public static CashPiece? At(CharaSlot chara, int slot) => chara.PetSlots?[slot];

    public static bool Full(CharaSlot chara) => chara.PetSlots != null && chara.PetSlots.All(p => p != null);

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
}
