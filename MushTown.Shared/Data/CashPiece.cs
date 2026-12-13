namespace MushTown.Shared;

// A pet or pet equipment in the CASH grid. Uid identifies this copy; Cell is its place beside the ordinary stacks.
// A pet carries the pet equipment it wears: that piece leaves the grid (Cell -1) and follows its pet everywhere, so a relog or
// a take-off and summon keeps the pair together.
public sealed class CashPiece
{
    public int Uid { get; set; }
    public int ItemId { get; set; }
    public int Cell { get; set; }
    public CashPiece? Gear { get; set; } // the pet equipment this pet wears (a pet only; null = none)
}
