namespace MushTown.Shared;

// The pets' own pickup box and spacing (T-20261215142552). The numbers are the user's (unverified); the same-set bonus is the
// players' measured lower bound (the official value has no number). A pet takes only monster drops whose owner is its player.
public static class PetPickup
{
    public const float HalfWidth = 300f;
    public const float HalfHeight = 200f;
    public const float SameSetUpBonus = 35f;
    public const float SameSetDownBonus = 70f;
    public const int IntervalMs = 40; // the user's 5x pickup speed (2026-12-19): 200 ms / 5
    public const int AskWindowMs = 200; // how long Z and a pet keep to the same drop after the pet asked (unchanged by the 5x speed)

    // Whether a drop lies in the pet's rectangle: wider horizontally, taller up and down while three distinct pets of one set are
    // out. Y grows down, so "up" is the smaller Y.
    public static bool Inside(float petX, float petY, float dropX, float dropY, bool wide)
    {
        float up = HalfHeight + (wide ? SameSetUpBonus : 0f);
        float down = HalfHeight + (wide ? SameSetDownBonus : 0f);
        return Math.Abs(dropX - petX) <= HalfWidth && dropY >= petY - up && dropY <= petY + down;
    }

    // A monster drop belongs to the player who killed it: local play is 0, a net player is its own id. A player-dropped item is
    // -1 (nobody's), so no pet takes it.
    public static bool Mine(int owner, int player) => owner >= 0 && owner == player;
}
