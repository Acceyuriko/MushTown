namespace MushTown.Shared;

// One Arcane Symbol the character owns: the item and the level it grew to. The level belongs to the symbol, not to the slot
// (research/character-stats.md 9.5). The area is the item itself (ArcaneSymbol.AreaOf), so nothing here can disagree with the
// item it is. The "Slot" in the name is history: this type has no slot field. The ARC window (T-20261114000522) puts them on
// and upgrades them.
public sealed class ArcaneSymbolSlot
{
    public int ItemId { get; set; }
    public int Level { get; set; } = 1;
}

// The six Arcane Symbols (T-20261114000523): the numbers of .dsh/research/character-stats.md section 9, and nothing that
// changes while the game runs. A symbol is level 1..20; ARC = 10 x level + 20 and the main stat = 100 x level + 200, both
// final fixed values (no percent touches them). Which area drops which symbol is in drops/symbols/arcane.json (its map
// prefix and its 1x chance), not here.
public static class ArcaneSymbol
{
    public const int MaxLevel = 20;

    // The six symbols in area order, Vanishing Journey .. Esfera (Character.wz/ArcaneForce 01712001..01712006.img).
    public static readonly int[] ItemIds = { 1712001, 1712002, 1712003, 1712004, 1712005, 1712006 };

    // The gold coefficient of the six areas, in area order (research/character-stats.md 9.3).
    public static readonly int[] GoldCoef = { 8, 10, 12, 14, 16, 18 };

    // The area of one symbol id (0..5), or -1 for an item that is no Arcane Symbol.
    public static int AreaOf(int itemId) => Array.IndexOf(ItemIds, itemId);

    public static int Arc(int level) => 10 * level + 20;

    public static int MainStat(int level) => 100 * level + 200;

    // One upgrade from level to level + 1 feeds level x level + 11 symbols of the same area (1 -> 2 needs 12, 19 -> 20 needs 372).
    public static int NextLevelCost(int level) => level * level + 11;

    // The mesos one upgrade costs: 10,000 x floor((area coefficient + 0.1 x level) x symbols of the next level).
    // Integer math on purpose: (8 + 0.1 x 2) x 15 is 123, but 0.1 comes out as 0.1000000000000000055, 8.2 as
    // 8.199999999999999289 and that product floors to 122.
    public static long Meso(int area, int level) => 10_000L * ((10L * GoldCoef[area] + level) * NextLevelCost(level) / 10);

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
