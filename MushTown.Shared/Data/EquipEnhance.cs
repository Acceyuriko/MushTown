namespace MushTown.Shared;

// One line of a flame or a potential: the stat it raises, whether the number is points or a percent (the two cases the
// stat aggregator already knows), how much, and the tier it was rolled at (a flame's T1..T7; a potential line keeps the
// level of its own table).
public readonly record struct EnhanceLine(StatKey Key, StatValueType Type, int Value, int Tier);

// The four potential grades. None = the piece has no potential (no cube was ever used).
public enum PotentialGrade { None, Rare, Epic, Unique, Legendary }

// What one equipment piece carries beyond its item id: Star Force stars, the flame lines and the potential grade with
// its lines. A piece that was never enhanced has no record at all, so every reader must treat a missing record as
// 0 stars and no lines. The key of the record is the item id: the same id twice shares one record (the bag allows two
// copies of one id; nothing in the game gives two yet).
public sealed class EquipEnhance
{
    public const int FlameLines = 4;
    public const int PotentialLines = 3;

    public int Stars { get; set; }
    public PotentialGrade Grade { get; set; }
    public List<EnhanceLine> Flame { get; set; } = new();
    public List<EnhanceLine> Potential { get; set; } = new();
}
