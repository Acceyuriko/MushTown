namespace MushTown.Shared;

// One line of a flame or a potential: the stat it raises, how its number is read (the four cases the stat aggregator already
// knows), how much, and the tier it was rolled at (a flame's T1..T7; a potential line keeps the level of its own table). A
// MULTIPLIER line keeps its percent points in Value (Ignore Defense +30%: 30 here, 0.7 in the aggregator), the way the source
// tables write it. Key2 is the second stat of a double-stat flame (STR&DEX and the like): the same value lands on both keys;
// null for every other line.
public readonly record struct EnhanceLine(StatKey Key, StatValueType Type, int Value, int Tier, StatKey? Key2 = null);

// The four potential grades. None = the piece has no potential (no cube was ever used).
public enum PotentialGrade { None, Rare, Epic, Unique, Legendary }

// What one equipment piece carries beyond its item id: Star Force stars, the flame lines and the potential grade with
// its lines. A piece that was never enhanced has no record at all (EquipPiece.Enhance null), so every reader must treat
// a missing record as 0 stars and no lines. The record belongs to one piece (EquipPiece), not to its item id.
public sealed class EquipEnhance
{
    public const int FlameLines = 4;
    public const int PotentialLines = 3;
    private static readonly StatKey[] MainStats = { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK };

    public int Stars { get; set; }
    public PotentialGrade Grade { get; set; }
    public List<EnhanceLine> Flame { get; set; } = new();
    public List<EnhanceLine> Potential { get; set; } = new();

    // A copy that shares nothing with this record (the lines are values).
    public EquipEnhance Clone() => new() { Stars = Stars, Grade = Grade, Flame = new List<EnhanceLine>(Flame), Potential = new List<EnhanceLine>(Potential) };

    // The record as bytes, for a drop on the wire (the server keeps them as they are and never reads them): stars, grade, the number of flame lines, the number
    // of potential lines, then per line the key, the type, the value (16 bits), the tier and the second key (0 = none, else key + 1). A line's value is at most a few thousand (a Max HP flame).
    public byte[] Encode()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)Stars);
        w.Write((byte)Grade);
        w.Write((byte)Flame.Count);
        w.Write((byte)Potential.Count);
        foreach (var l in Flame.Concat(Potential))
        {
            w.Write((byte)l.Key);
            w.Write((byte)l.Type);
            w.Write(checked((short)l.Value));
            w.Write((byte)l.Tier);
            w.Write(l.Key2 is { } k2 ? (byte)((byte)k2 + 1) : (byte)0);
        }
        return ms.ToArray();
    }

    public static EquipEnhance Decode(byte[] bytes)
    {
        using var r = new BinaryReader(new MemoryStream(bytes));
        var e = new EquipEnhance { Stars = r.ReadByte(), Grade = (PotentialGrade)r.ReadByte() };
        int flame = r.ReadByte(), potential = r.ReadByte();
        for (int i = 0; i < flame + potential; i++)
        {
            var key = (StatKey)r.ReadByte();
            var type = (StatValueType)r.ReadByte();
            int value = r.ReadInt16();
            int tier = r.ReadByte();
            int second = r.ReadByte();
            (i < flame ? e.Flame : e.Potential).Add(new EnhanceLine(key, type, value, tier, second == 0 ? null : (StatKey)(second - 1)));
        }
        return e;
    }

    // The flame and potential lines as aggregator records (Equipment source): a line is points (FLAT), percent points (PERCENT),
    // or a share left (MULTIPLIER: the line's percent points become 1 - v/100, so Ignore Defense 30 on the line is 0.7 here and
    // two such lines multiply); a double-stat line adds its value to Key2 too; an All Stats line adds its value to each of the four main stats.
    // A Speed or Jump flame line is a PERCENT line (percent points of the base, like the item's own speed), so it passes as it is.
    public IEnumerable<StatModifier> Modifiers()
    {
        foreach (var l in Flame.Concat(Potential))
        {
            double value = l.Type == StatValueType.MULTIPLIER ? 1 - l.Value / 100.0 : l.Value;
            if (l.Key == StatKey.ALL_STATS_PCT)
            {
                foreach (var stat in MainStats) yield return new StatModifier(stat, l.Type, value, StatSource.Equipment);
                continue;
            }
            yield return new StatModifier(l.Key, l.Type, value, StatSource.Equipment);
            if (l.Key2 is { } key2) yield return new StatModifier(key2, l.Type, value, StatSource.Equipment);
        }
    }
}
