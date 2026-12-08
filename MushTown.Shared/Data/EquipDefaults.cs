namespace MushTown.Shared;

// The enhancement a brand-new piece of equipment carries from every source (starter kit, shop, drops): an Epic potential of
// three lines rolled with the Glowing Cube's dice, and four random flame lines on a part that takes flames
// (T-20261114000515). One place: CharaSlot.NewPiece calls it. Cash gear carries neither.
public static class EquipDefaults
{
    // The def and the random as the one pair NewPiece takes, or null when one of them is missing (a test with no item table, a
    // caller with no random): a def on its own would quietly make a plain piece.
    public static (ItemData Def, Random Rng)? Defaults(ItemData? def, Random? rng) => def != null && rng != null ? (def, rng) : null;

    public static void Apply(EquipPiece piece, ItemData def, Random rng)
    {
        if (!Potential.CanRoll(def)) return;
        piece.Enhance = new EquipEnhance
        {
            Grade = PotentialGrade.Epic,
            Potential = Potential.Roll(def, PotentialGrade.Epic, PotentialCube.Glowing, rng),
            Flame = Flame.CanFlame(def) ? Flame.RollFlame(def, RebirthFlame.Eternal, rng) : new List<EnhanceLine>(),
        };
    }
}
