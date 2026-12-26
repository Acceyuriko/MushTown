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
    public double Chance { get; set; } // 0..1, the base chance before the multipliers (exp/drop rate). The live roll multiplies it by the multiplier: every whole 100% of the result is a sure drop, the remainder rolls once more at its chance (a 10% red + 4% blue rarely pays both)
    public int Count { get; set; } // the stack of one drop
    // How many separate drops of this item one paid drop makes: Times, or a whole number from Times to TimesMax (each equally likely) when TimesMax is above Times; every paid drop rolls its own range. Each is its own icon on the ground
    // (a Count of 10 would be one icon). Boss Medal of Honor: 5 to 15 (T-20261210111044; the chances and numbers of the medals are design values, not official).
    public int Times { get; set; } = 1;
    public int TimesMax { get; set; }
    // The boss room rows (T-20261220213451). Job: the row rolls only when a player of this job is in the room (0 = any room).
    public int Job { get; set; }
    // The dummy row for the jobs whose weapons are not made yet: it rolls only when a player in the room has a job that no Job row of this table names.
    // 以后加职业时要按那个职业的武器行定掉率.
    public bool OtherJobs { get; set; }
    // Above 0: each player in the room rolls this row for himself, and each item sells for SplitPrice / the number of players (Intense Power Crystal).
    public long SplitPrice { get; set; }
    // True: each player in the room rolls this row independently (e.g. Gollux Coin 4310288 × 15–20).
    public bool PerPlayer { get; set; }
    // True: roll Chance directly without multiplying by world/player drop rate (fixed-range boss currency drops like Gollux Coin 15–20).
    public bool IgnoreDropRate { get; set; }
}
