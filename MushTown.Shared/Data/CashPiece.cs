namespace MushTown.Shared;

// A pet or pet equipment in the CASH grid. Uid identifies this copy; Cell is its place beside the ordinary stacks.
// A pet on the Pet page carries the equipment it wears: that piece leaves the grid (Cell -1) while it is worn, so a relog or
// a take-off and summon keeps the pair together. A pet in the grid carries no equipment: a take-off gives the pair a cell
// each (an old save may still have one on a bagged pet, the drop and the sale take it off first).
public sealed class CashPiece
{
    public int Uid { get; set; }
    public int ItemId { get; set; }
    public int Cell { get; set; }
    public CashPiece? Gear { get; set; } // the pet equipment this pet wears (a pet only; null = none)
}
