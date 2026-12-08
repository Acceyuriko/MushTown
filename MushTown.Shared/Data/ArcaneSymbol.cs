namespace MushTown.Shared;

// One equipped Arcane Symbol: the item and the level it grew to. The level belongs to the symbol, not to the slot
// (research/character-stats.md 9.5); the ARC window (T-20261114000522) equips and upgrades them.
public sealed class ArcaneSymbolSlot
{
    public int ItemId { get; set; }
    public int Level { get; set; } = 1;
}

// The six Arcane Symbols (T-20261114000523): the numbers of .dsh/research/character-stats.md section 9.
// A symbol is level 1..20; ARC = 10 x level + 20 and the main stat = 100 x level + 200, both final fixed values
// (no percent touches them). Only equipped symbols count. Which area drops which symbol is in
// drops/symbols/arcane.json (its map prefix and its 1x chance), not here.
public static class ArcaneSymbol
{
    // The six symbols in area order, Vanishing Journey .. Esfera (Character.wz/ArcaneForce 01712001..01712006.img).
    public static readonly int[] ItemIds = { 1712001, 1712002, 1712003, 1712004, 1712005, 1712006 };

    public static int Arc(int level) => 10 * level + 20;

    public static int MainStat(int level) => 100 * level + 200;

    // One upgrade from level to level + 1 feeds level x level + 11 symbols of the same area (1 -> 2 needs 12, 19 -> 20 needs 372).
    public static int NextLevelCost(int level) => level * level + 11;

    // The ARC of the equipped symbols, and their main stat: what the stat panel and the map damage multiplier read.
    public static int TotalArc(IEnumerable<ArcaneSymbolSlot> equipped) =>
        equipped.Sum(s => Arc(s.Level));

    public static int TotalMainStat(IEnumerable<ArcaneSymbolSlot> equipped) =>
        equipped.Sum(s => MainStat(s.Level));
}

// One area's Arcane Symbol drop (drops/symbols/arcane.json): the symbol its mobs drop, the map prefix of the area and the
// chance of one kill at 1x EXP (research/drop-tables.md section 2.4).
public sealed class ArcaneSymbolArea
{
    public string Name { get; set; } = "";
    public int Symbol { get; set; }
    public int MapPrefix { get; set; }
    public double BaseChance1x { get; set; }
}

public sealed class ArcaneSymbolDropData
{
    public List<ArcaneSymbolArea> Areas { get; set; } = new();
}
