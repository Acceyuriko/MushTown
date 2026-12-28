namespace MushTown.Shared;

// The enhancement a brand-new piece of equipment carries from every source (starter kit, shop, drops): an Epic potential of
// three lines rolled with the Glowing Cube's dice, and four random flame lines on a part that takes flames
// (T-20261114000515). One place: CharaSlot.NewPiece calls it. Cash gear carries neither.
public static class EquipDefaults
{
    public static void Apply(EquipPiece piece, ItemData def, Random rng)
    {
        bool rollPotential = Potential.CanRoll(def); // User 2026-12-28: no FixedPotential special case; anything with potential can be rerolled.
        bool rollFlame = Flame.CanFlame(def);
        if (!rollPotential && !rollFlame) return;
        piece.Enhance = new EquipEnhance
        {
            Grade = rollPotential ? PotentialGrade.Epic : PotentialGrade.None,
            Potential = rollPotential ? Potential.Roll(def, PotentialGrade.Epic, PotentialCube.Glowing, rng) : new List<EnhanceLine>(),
            Flame = rollFlame ? Flame.RollFlame(def, rng) : new List<EnhanceLine>(),
        };
    }
}
