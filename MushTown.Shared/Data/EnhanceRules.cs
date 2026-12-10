using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// The slot tables of the three enhancements (enhance_rules.json, T-20261208161122): which slots take no potential, no flame and no
// Star Force, and the pieces that take potential though their slot does not. One file, read once; Potential, Flame and StarForce ask here.
public static class EnhanceRules
{
    private sealed class Data
    {
        public string[] NoPotentialSlots { get; set; } = Array.Empty<string>();
        public int[] PotentialPieces { get; set; } = Array.Empty<int>();
        public string[] NoFlameSlots { get; set; } = Array.Empty<string>();
        public string[] NoStarSlots { get; set; } = Array.Empty<string>();
        public string[] NoEnhanceSlots { get; set; } = Array.Empty<string>();
    }

    private static readonly Data D = Load();

    // A slot of the table ("Me", "Ba", ...): a piece with no slot (a potion) is in none.
    public static bool NoPotential(ItemData def) => def.Slot != null && D.NoPotentialSlots.Contains(def.Slot) && !D.PotentialPieces.Contains(def.ItemId);

    public static bool NoFlame(ItemData def) => def.Slot != null && D.NoFlameSlots.Contains(def.Slot);

    public static bool NoStar(ItemData def) => def.Slot != null && D.NoStarSlots.Contains(def.Slot);

    // The piece does not go into the enhancement window at all (the totem).
    public static bool NoEnhance(ItemData def) => def.Slot != null && D.NoEnhanceSlots.Contains(def.Slot);

    private static Data Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("enhance_rules.json")!;
        return JsonSerializer.Deserialize<Data>(stream)!;
    }
}
