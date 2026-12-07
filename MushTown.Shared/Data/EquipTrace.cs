namespace MushTown.Shared;

// The stars an Equipment Trace restores to (the GMS table, .dsh/research/destroyed-equip-trace.md 2.2): a piece destroyed at 15-19 stars restores to 12,
// 20 to 15, 21-22 to 17, 23-25 to 19, 26-30 to 20. The table values are exactly the five baked destroy info bars of the full-screen show (12/15/17/19/20).
// Source: maplestorywiki, medium confidence (the official notice was not readable). The recovery itself is T-20261207163806; this ticket only reads the
// stars to pick the show's info bar and stores the stars the piece broke at on the trace.
public static class EquipTrace
{
    public static int RestoreStars(int destroyedStars) => destroyedStars switch
    {
        <= 19 => 12,
        20 => 15,
        <= 22 => 17,
        <= 25 => 19,
        _ => 20,
    };
}
