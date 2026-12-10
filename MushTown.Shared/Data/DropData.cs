namespace MushTown.Shared;

// One mob's drop table (drops/{mob}.json, repo data): a meso range that
// always pays, plus items the server rolls independently on each kill.
public sealed class DropData
{
    public int MobId { get; set; }
    public long MesoMin { get; set; }
    public long MesoMax { get; set; }
    public List<DropItem> Items { get; set; } = new();
}

public sealed class DropItem
{
    public int Item { get; set; }
    public double Chance { get; set; } // 0..1, rolled per entry (a 10% red + 4% blue rarely pays both)
    public int Count { get; set; } // the stack of one drop
    // How many separate drops of this item one kill makes, when the chance is met: Times, or a whole number from Times to TimesMax (each equally likely) when TimesMax is above Times. Each is its own icon on the ground
    // (a Count of 10 would be one icon). Boss Medal of Honor of Mushmom: 5 to 15 (T-20261210111044; the chances and numbers of the medals are design values, not official).
    public int Times { get; set; } = 1;
    public int TimesMax { get; set; }
}
