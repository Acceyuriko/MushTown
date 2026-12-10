using System.Text.Json.Serialization;

namespace MushTown.Shared;

// One piece of equipment: this one thing, not its kind. Uid is the number of the piece inside one character (CharaSlot.NextUid hands them out, never twice);
// ItemId is the WZ item (art, base stats, name). Enhance is what this piece carries (stars, flame, potential): it lives on the piece, so two pieces of
// one item id each have their own and the record moves with the piece (worn, bagged, moved to another cell). Null = never enhanced (0 stars, no lines).
// Cash decorations are no pieces: they stay plain item ids (CashWorn, the DEC bag).
//
// A destroyed piece leaves a trace: TraceOf = the ItemId of the piece it is the trace of (0 = a real piece). A trace is still an EquipPiece in the same
// bag, keeps the original ItemId for its icon, and its Enhance holds what the destroyed piece carried (stars = the stars it had before it broke, flame,
// potential). A trace cannot be worn, sold or dropped (the recovery ticket T-20261207163806 turns it back into equipment). The field is new: an old save
// has none and reads 0 (a real piece).
public sealed class EquipPiece
{
    public int Uid { get; set; }
    public int ItemId { get; set; }
    public EquipEnhance? Enhance { get; set; }
    public int TotemBox { get; set; } // a worn totem: the totem box it sits in (1 to 3); 0 for every piece that is not a worn totem. The field is new: an old save has no totem, so it reads 0
    public int TraceOf { get; set; } // 0 = a real piece; else the ItemId this equipment trace was destroyed from

    [JsonIgnore] // derived from TraceOf: never written to a save (an old save reads TraceOf 0)
    public bool IsTrace => TraceOf != 0;
}
