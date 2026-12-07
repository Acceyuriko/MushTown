namespace MushTown.Shared;

// One piece of equipment: this one thing, not its kind. Uid is the number of the piece inside one character (CharaSlot.NextUid hands them out, never twice);
// ItemId is the WZ item (art, base stats, name). Enhance is what this piece carries (stars, flame, potential): it lives on the piece, so two pieces of
// one item id each have their own and the record moves with the piece (worn, bagged, moved to another cell). Null = never enhanced (0 stars, no lines).
// Cash decorations are no pieces: they stay plain item ids (CashWorn, the DEC bag).
public sealed class EquipPiece
{
    public int Uid { get; set; }
    public int ItemId { get; set; }
    public EquipEnhance? Enhance { get; set; }
}
