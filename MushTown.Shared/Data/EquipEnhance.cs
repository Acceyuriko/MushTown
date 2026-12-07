namespace MushTown.Shared;

// One line of a flame or a potential: the stat it raises, whether the number is points or a percent (the two cases the
// stat aggregator already knows), how much, and the tier it was rolled at (a flame's T1..T7; a potential line keeps the
// level of its own table).
public readonly record struct EnhanceLine(StatKey Key, StatValueType Type, int Value, int Tier);

// The four potential grades. None = the piece has no potential (no cube was ever used).
public enum PotentialGrade { None, Rare, Epic, Unique, Legendary }

// What one equipment piece carries beyond its item id: Star Force stars, the flame lines and the potential grade with
// its lines. A piece that was never enhanced has no record at all (EquipPiece.Enhance null), so every reader must treat
// a missing record as 0 stars and no lines. The record belongs to one piece (EquipPiece), not to its item id.
public sealed class EquipEnhance
{
    public const int FlameLines = 4;
    public const int PotentialLines = 3;

    public int Stars { get; set; }
    public PotentialGrade Grade { get; set; }
    public List<EnhanceLine> Flame { get; set; } = new();
    public List<EnhanceLine> Potential { get; set; } = new();

    // A copy that shares nothing with this record (the lines are values).
    public EquipEnhance Clone() => new() { Stars = Stars, Grade = Grade, Flame = new List<EnhanceLine>(Flame), Potential = new List<EnhanceLine>(Potential) };

    // The record as bytes, for a drop on the wire (the server keeps them as they are and never reads them): stars, grade, the number of flame lines, the number
    // of potential lines, then per line the key, the type, the value (16 bits) and the tier. A line's value is at most a few thousand (a Max HP flame).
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
        }
        return ms.ToArray();
    }

    public static EquipEnhance Decode(byte[] bytes)
    {
        using var r = new BinaryReader(new MemoryStream(bytes));
        var e = new EquipEnhance { Stars = r.ReadByte(), Grade = (PotentialGrade)r.ReadByte() };
        int flame = r.ReadByte(), potential = r.ReadByte();
        for (int i = 0; i < flame + potential; i++)
            (i < flame ? e.Flame : e.Potential).Add(new EnhanceLine((StatKey)r.ReadByte(), (StatValueType)r.ReadByte(), r.ReadInt16(), r.ReadByte()));
        return e;
    }

    // The flame and potential lines as aggregator records (Equipment source): a line is points (FLAT) or a percent (PERCENT) of its key.
    public IEnumerable<StatModifier> Modifiers() =>
        Flame.Concat(Potential).Select(l => new StatModifier(l.Key, l.Type, l.Value, StatSource.Equipment));
}
