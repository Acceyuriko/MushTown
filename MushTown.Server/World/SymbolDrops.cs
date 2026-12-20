using MushTown.Shared;

namespace MushTown.Server;

// The Arcane Symbol a kill can drop (T-20261114000523; unified with every other item, T-20261221002830). drops/symbols/arcane.json
// holds one row per Arcane River area (the symbol, the map prefix, the 1x chance). The chance is BaseChance1x x the world's drop
// multiplier (DropRate and the character's Drop%; no EXP multiplier), using the same rule as DropTable.Copies: every whole 100% is a
// sure drop, the remainder rolls one more, and a kill can drop more than one. Only on a map of one of the six areas.
internal sealed class SymbolDrops
{
    private readonly List<ArcaneSymbolArea> _areas;

    public SymbolDrops(string assetsDir)
    {
        string root = Path.GetDirectoryName(assetsDir)!;
        string table = Path.Combine(root, "drops", "symbols", "arcane.json");
        if (!File.Exists(table))
            throw new FileNotFoundException($"missing Arcane Symbol table: {Path.GetFullPath(table)} (repo data: restore it from git)", table);
        _areas = ServerAssets.LoadJson<ArcaneSymbolDropData>(table).Areas;
    }

    // The symbol this kill drops and how many: the area the map belongs to, its 1x chance times the same drop multiplier every
    // other item gets. (0, 0) when the map is not in an area or the roll pays nothing.
    public (int Symbol, int Count) Roll(int map, Random rng, double dropFactor)
    {
        int prefix = map / 1000;
        foreach (var area in _areas)
        {
            if (area.MapPrefix != prefix) continue;
            int count = DropTable.Copies((decimal)area.BaseChance1x * (decimal)dropFactor, rng);
            return count > 0 ? (area.Symbol, count) : (0, 0);
        }
        return (0, 0);
    }
}
