using MushTown.Shared;

namespace MushTown.Server;

// The Arcane Symbol a kill can drop (T-20261114000523; unified with every other item, T-20261221002830). drops/symbols/arcane.json
// holds one row per Arcane River area (the symbol, its actual maps, the 1x chance; the last three islands carry symbol 0 and
// drop none). Attribution is by the actual map of the kill, never by a map-id prefix or the mob's id. The chance is
// BaseChance1x x the world's drop multiplier (DropRate and the character's Drop%; no EXP multiplier), using the same rule as
// DropTable.Copies: every whole 100% is a sure drop, the remainder rolls one more, and a kill can drop more than one.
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
        // An old-shape table (symbol areas without a Maps list) must fail here, not load silently and drop no symbol ever.
        foreach (var area in _areas)
            if (area.Symbol != 0 && (area.Maps == null || area.Maps.Count == 0))
                throw new InvalidDataException(
                    $"Arcane Symbol area '{area.Name}' (symbol {area.Symbol}) lists no maps in {table}; restore the twelve-area table (drops/symbols/arcane.json)");
    }

    // Whether this is an Arcane River map at all (any area, the no-symbol islands included): the Nodestone curve judges
    // its kills, off-river maps never do (T-20261229213208).
    public bool IsRiverMap(int map) => _areas.Any(a => a.Maps.Contains(map));

    // The symbol this kill drops and how many: the area the actual map belongs to, its 1x chance times the same drop
    // multiplier every other item gets. (0, 0) when the map is in no area, in a symbol-0 area, or the roll pays nothing.
    public (int Symbol, int Count) Roll(int map, Random rng, double dropFactor)
    {
        foreach (var area in _areas)
        {
            if (!area.Maps.Contains(map)) continue;
            if (area.Symbol == 0) return (0, 0);
            int count = DropTable.Copies((decimal)area.BaseChance1x * (decimal)dropFactor, rng);
            return count > 0 ? (area.Symbol, count) : (0, 0);
        }
        return (0, 0);
    }
}
