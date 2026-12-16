namespace MushTown.Shared;

// When the owner's client sends its PetState (T-20261212142743, the user's rule of 2026-12-16): the list of the pets he has out and what they wear
// is sent when it changes, and again every KeepAliveMs while he has a pet, so a player who comes into the map later gets the list within that
// time (the server stores nothing). Taking every pet back is sent once as an empty list; no pet and nothing sent before sends nothing, so a player
// who never had a pet puts no PetState on the wire. Pure numbers in, a yes or no out: the game asks every frame with its clock, the tests drive the
// same code with a fake one.
public sealed class PetStateSync : Component
{
    public const int KeepAliveMs = 500;

    private PetStateEntry[]? _sent; // the list of the last send; null = nothing sent yet
    private int _sentWarp;
    private double _sentAtMs;

    // Whether to send the list now; a yes counts as sent (the caller sends in the same frame).
    public bool Due(IReadOnlyList<PetStateEntry> pets, int warp, double nowMs)
    {
        if (pets.Count == 0)
        {
            if (_sent == null || _sent.Length == 0) return false; // never had one, or the empty list already went out
            _sent = Array.Empty<PetStateEntry>();
            _sentWarp = warp;
            _sentAtMs = nowMs;
            return true;
        }
        bool same = _sent != null && warp == _sentWarp && _sent.SequenceEqual(pets);
        if (same && nowMs - _sentAtMs < KeepAliveMs) return false;
        _sent = pets.ToArray();
        _sentWarp = warp;
        _sentAtMs = nowMs;
        return true;
    }
}
