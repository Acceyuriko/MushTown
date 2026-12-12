namespace MushTown.Shared;

// A pet or pet equipment in the CASH grid. Uid identifies this copy; Cell is its place beside the ordinary stacks.
public sealed class CashPiece
{
    public int Uid { get; set; }
    public int ItemId { get; set; }
    public int Cell { get; set; }
}
