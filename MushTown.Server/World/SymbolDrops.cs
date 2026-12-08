using MushTown.Shared;

namespace MushTown.Server;

// The Arcane Symbol a kill can drop (T-20261114000523). drops/symbols/arcane.json holds one row per Arcane River area
// (the symbol, the map prefix, the 1x chance) and data/settings.json holds ExpRate. The chance is BaseChance1x x ExpRate,
// clamped to 0..1: the drop-rate multiplier is NOT applied (10x EXP and 10x drops would be 100x). One kill rolls at most
// one symbol, and only on a map of one of the six areas.
internal sealed class SymbolDrops
{
    private readonly List<ArcaneSymbolArea> _areas;
    private readonly int _expRate;

    public SymbolDrops(string assetsDir)
    {
        string root = Path.GetDirectoryName(assetsDir)!;
        string table = Path.Combine(root, "drops", "symbols", "arcane.json");
        if (!File.Exists(table))
            throw new FileNotFoundException($"missing Arcane Symbol table: {Path.GetFullPath(table)} (repo data: restore it from git)", table);
        _areas = ServerAssets.LoadJson<ArcaneSymbolDropData>(table).Areas;
        string settings = Path.Combine(root, "data", "settings.json");
        _expRate = File.Exists(settings) ? ServerAssets.LoadJson<GameSettings>(settings).ExpRate : new GameSettings().ExpRate;
    }

    // The 1x chance of one area, times the EXP rate, clamped to 0..1 (the table and the runtime rule in one place).
    public static double Chance(double baseChance1x, int expRate) => Math.Clamp(baseChance1x * expRate, 0.0, 1.0);

    // The symbol this kill drops (0 = none): the area the map belongs to, its 1x chance times the EXP rate.
    public int Roll(int map, Random rng)
    {
        int prefix = map / 1000;
        foreach (var area in _areas)
        {
            if (area.MapPrefix != prefix) continue;
            return rng.NextDouble() < Chance(area.BaseChance1x, _expRate) ? area.Symbol : 0;
        }
        return 0;
    }
}
