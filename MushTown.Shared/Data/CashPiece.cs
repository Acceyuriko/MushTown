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
    // The two PET SKILL icons: auto HP potion and expanded pickup range. The pet already has both effects (the potion
    // boxes and the pickup radius), so both icons show by default (T-20261216115107, the user's rule); a click on an icon hides
    // it or shows it again, and these flags save the hidden ones (so a save from before this ticket, which wrote the old
    // PetSkillAutoHp / PetSkillLongRange keys, shows both icons: the old keys are ignored). Unverified: the official client may not
    // show a pet's built-in skills in these cells; this is the user's requested behavior, not an official restoration.
    // WZ has no node that says whether the official client shows a pet's built-in skills in these cells.
    public bool PetSkillAutoHpHidden { get; set; }
    public bool PetSkillLongRangeHidden { get; set; }
}
