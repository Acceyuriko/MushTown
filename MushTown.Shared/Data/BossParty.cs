namespace MushTown.Shared;

// The Boss UI's boss table, exported from Etc.wz/BossParty.img and UIBoss.img (MushTown.Exporter/Export/ExportBossParty.cs):
// every boss family of the official window, each difficulty's entry data, and what the Move page shows (the list order,
// the prerequisite line, the required items and the reset counts). The list is the WZ's, not ours.
// The client reads it from assets/bossparty.json.
public sealed class BossPartyData
{
    // The Move page's list order (UIBoss.img/BossList/order/Move): family ids, in the WZ's order. The page draws
    // its rows in this order, so it is the game's own, not a sort of ours.
    public List<int> Order { get; set; } = new();

    public List<BossFamily> Families { get; set; } = new();

    // The family with this WZ key, or null.
    public BossFamily? Family(int id) => Families.FirstOrDefault(f => f.Id == id);

    // The Move page's rows: the WZ order first, then any family missing from it by key. The page draws
    // every family; an order entry with no family is skipped.
    public List<BossFamily> Ordered()
    {
        var rows = new List<BossFamily>();
        foreach (int id in Order)
            if (Family(id) is { } family && !rows.Contains(family)) rows.Add(family);
        rows.AddRange(Families.Where(f => !rows.Contains(f)).OrderBy(f => f.Id));
        return rows;
    }

    // Every family and difficulty whose entry map is this map (several bosses share one, e.g. the
    // four Root Abyss masters). Empty when the map is no boss field.
    public IEnumerable<(BossFamily Family, BossDifficulty Difficulty)> InField(int mapId)
    {
        foreach (var f in Families)
            foreach (var d in f.Difficulties)
                if (d.EnterFieldId == mapId) yield return (f, d);
    }

    // The difficulty with the lowest entry level of the table (ties: the lower family key, then
    // the lower difficulty). It is a data summary for the exporter and tests; opening is decided by
    // the entry map's official exit, not by this.
    public (BossFamily Family, BossDifficulty Difficulty)? Lowest()
    {
        BossFamily? family = null;
        BossDifficulty? difficulty = null;
        foreach (var f in Families)
            foreach (var d in f.Difficulties)
                if (difficulty == null || d.LevelMin < difficulty.LevelMin
                    || (d.LevelMin == difficulty.LevelMin
                        && (f.Id < family!.Id || (f.Id == family.Id && d.Difficulty < difficulty.Difficulty))))
                {
                    family = f;
                    difficulty = d;
                }
        return family == null ? null : (family, difficulty!);
    }

}

// One boss family of BossParty.img (its WZ child key and its name).
public sealed class BossFamily
{
    public int Id { get; set; } // the WZ child name: stable across versions
    public string Name { get; set; } = "";
    public string QuestInfo { get; set; } = ""; // the WZ's whole line, e.g. "Prerequisite Quest: [Root Abyss]"
    public List<BossDifficulty> Difficulties { get; set; } = new();

    // The family's lowest difficulty: the difficulty the detail opens on.
    public BossDifficulty First() => Difficulties.MinBy(d => d.LevelMin)!;
}

// One difficulty of a family: its entry level and map.
public sealed class BossDifficulty
{
    public int Difficulty { get; set; } // 0 Easy, 1 Normal, 2 Hard, 3 Chaos, 4 Extreme (the UIBoss difficulty labels)
    public int LevelMin { get; set; }
    public int EnterFieldId { get; set; }
    public int MaxMemberCount { get; set; } // the WZ field (0 = the WZ has none); the party cap of the room
    public BossReqItem? ReqItem { get; set; } // the item the entry needs (null = the WZ has none; only 6 difficulties have one)
    public int? DateType { get; set; } // recordInfo clear/enter dateType: 0 daily, 1 weekly, 2 monthly (inferred) (null = the WZ has none, Balrog)
    public int? MaxCnt { get; set; } // recordInfo clear/enter maxCnt: entries per reset (null = the WZ has none, Balrog)
}

// One required item of a difficulty's entry: the WZ item id and its name (String.wz/Etc.img).
public sealed class BossReqItem
{
    public int ItemId { get; set; }
    public string Name { get; set; } = "";
}
