using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Boss UI's boss table (Etc.wz/BossParty.img) to assets/bossparty.json: every boss family with its
// name and each difficulty's entry level, entry map and party cap. The client reads it through
// BossPartyData (MushTown.Shared/Data/BossParty.cs) and lists what this file holds, so the boss list is
// the WZ's, never hand-written.
// Re-run `panel boss` for this table and the Boss UI art, `export` for the entry map 211042300
// (lists/maps.json: its map data and art) and `sound` for that map's bgm.
public static partial class Export
{
    // The boss table of Etc.wz/BossParty.img: every family that has a difficulty, by id (null when the
    // image is missing). The boss list the client draws is exactly these families.
    public static BossPartyData? ReadBossParty(WzRoot etc)
    {
        var node = etc.Find(@"BossParty.img");
        if (node == null) return null;
        var data = new BossPartyData();
        foreach (Wz_Node family in node.Nodes)
        {
            if (!int.TryParse(family.Text, out int id)) continue; // "order" and "recruit" are not families
            var fam = new BossFamily { Id = id, Name = family.Nodes["info"]?.GetValueEx<string>("") ?? "" };
            foreach (Wz_Node diff in family.Nodes)
            {
                if (!int.TryParse(diff.Text, out _)) continue;
                fam.Difficulties.Add(new BossDifficulty
                {
                    Difficulty = Int(diff, "difficulty"),
                    LevelMin = Int(diff, "levelMin"),
                    EnterFieldId = Int(diff, "enterFieldID"),
                    MaxMemberCount = Int(diff, "maxMemberCount", 0),
                });
            }
            if (fam.Difficulties.Count == 0) continue; // a family with no difficulty has nothing to enter
            data.Families.Add(fam);
        }
        data.Families.Sort((a, b) => a.Id.CompareTo(b.Id));
        return data;
    }

    public static bool ExportBossParty(WzRoot etc, string outDir, IReadOnlyCollection<int>? mapIds = null)
    {
        var data = ReadBossParty(etc);
        if (data == null)
        {
            Console.WriteLine("BossParty.img not found in Etc");
            return false;
        }
        if (data.Families.Count == 0 || data.Lowest() is not { } low)
        {
            Console.WriteLine("BossParty.img has no boss family");
            return false;
        }
        // The one open entry is the one the player can travel to: its map must be exported.
        if (mapIds != null && !mapIds.Contains(low.Difficulty.EnterFieldId))
        {
            Console.WriteLine($"bossparty: the open boss {low.Family.Name} enters map {low.Difficulty.EnterFieldId}, which is not in lists/maps.json");
            return false;
        }
        Console.WriteLine($"bossparty: {data.Families.Count} families, {data.Families.Sum(f => f.Difficulties.Count)} difficulties, " +
            $"lowest {low.Family.Name} ({low.Family.Id}) level {low.Difficulty.LevelMin} map {low.Difficulty.EnterFieldId}");
        WriteJson(Path.Combine(outDir, "bossparty.json"), data);
        return true;
    }
}
