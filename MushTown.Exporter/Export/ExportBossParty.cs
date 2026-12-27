using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Boss UI's boss table (Etc.wz/BossParty.img, plus UIBoss.img and String.wz for the Move page's fields) to
// assets/bossparty.json: every boss family with its name, each difficulty's entry level, entry map and party cap,
// and what the Move page shows: the list order, the prerequisite line, the required item and the daily/weekly
// counts. The client reads it through BossPartyData (MushTown.Shared/Data/BossParty.cs) and lists what this file
// holds, so the boss list is the WZ's, never hand-written.
// Re-run `panel boss` for this table and the Boss UI art, `export` for the boss entry maps and their return maps
// (lists/maps.json: their map data and art) and `sound` for those maps' bgm.
public static partial class Export
{
    // The boss table of Etc.wz/BossParty.img: every family that has a difficulty, by id, with the Move page's
    // fields from UIBoss.img and String.wz (null when an image is missing). The boss list the client draws is
    // exactly these families.
    public static BossPartyData? ReadBossParty(WzRoot etc, WzRoot ui, WzRoot str)
    {
        var node = etc.Find(@"BossParty.img");
        if (node == null) return null;
        var order = ui.Find(@"UIBoss.img/BossList/order/Move");
        if (order == null)
        {
            Console.WriteLine(@"UIBoss.img/BossList/order/Move not found in UI");
            return null;
        }
        var data = new BossPartyData();
        foreach (Wz_Node item in order.Nodes) data.Order.Add(item.GetValueEx<int>(0));
        foreach (Wz_Node family in node.Nodes)
        {
            if (!int.TryParse(family.Text, out int id)) continue; // "order" and "recruit" are not families
            var fam = new BossFamily
            {
                Id = id,
                Name = family.Nodes["info"]?.GetValueEx<string>("") ?? "",
                QuestInfo = ui.Find($"UIBoss.img/BossList/{id}/questinfo")?.GetValueEx<string>("") ?? "",
            };
            foreach (Wz_Node diff in family.Nodes)
            {
                if (!int.TryParse(diff.Text, out _)) continue;
                // Ursus records its entries under recordInfo/enter, the rest under recordInfo/clear; Balrog has an
                // empty recordInfo, so both values stay null there.
                var record = diff.Nodes["recordInfo"];
                var clear = record?.Nodes["clear"];
                var enter = record?.Nodes["enter"];
                int reqItem = Int(diff, "reqItem");
                int rawDiff = Int(diff, "difficulty");
                // Gollux is implemented as Hard-only (plans/2026-12-23-gollux.md); WZ 271 BossParty.img/16/0 stores 1 (Normal).
                if (id == 16 && rawDiff == 1) rawDiff = 2;
                fam.Difficulties.Add(new BossDifficulty
                {
                    Difficulty = rawDiff,
                    LevelMin = Int(diff, "levelMin"),
                    EnterFieldId = Int(diff, "enterFieldID"),
                    MaxMemberCount = Int(diff, "maxMemberCount", 0),
                    ReqItem = reqItem == 0 ? null : new BossReqItem
                    {
                        ItemId = reqItem,
                        Name = str.Find($"Etc.img/Etc/{reqItem}/name")?.GetValueEx<string>("") ?? "",
                    },
                    DateType = id == CygnusData.Family && rawDiff == CygnusData.NormalDifficulty
                        ? 1 // Normal Cygnus is Weekly per user decision (WZ 271 stores 0 = Daily)
                        : (clear?.Nodes["dateType"] ?? enter?.Nodes["dateType"])?.GetValueEx<int>(0),
                    MaxCnt = (clear?.Nodes["maxCnt"] ?? enter?.Nodes["maxCnt"])?.GetValueEx<int>(0),
                });
            }
            if (fam.Difficulties.Count == 0) continue; // a family with no difficulty has nothing to enter
            data.Families.Add(fam);
        }
        data.Families.Sort((a, b) => a.Id.CompareTo(b.Id));
        return data;
    }

    public static bool ExportBossParty(WzRoot etc, WzRoot ui, WzRoot str, string outDir, IReadOnlyCollection<int>? mapIds = null)
    {
        var data = ReadBossParty(etc, ui, str);
        if (data == null)
        {
            Console.WriteLine("bossparty: the boss table could not be read (see the line above)");
            return false;
        }
        if (data.Families.Count == 0 || data.Lowest() is not { } low)
        {
            Console.WriteLine("BossParty.img has no boss family");
            return false;
        }
        // Every difficulty's entry map must be exported, not only the lowest one.
        if (mapIds != null)
        {
            var missing = MissingEntryMaps(data, mapIds);
            if (missing.Count > 0)
            {
                Console.WriteLine($"bossparty: {missing.Count} boss entry map(s) not in lists/maps.json: {string.Join(", ", missing)}");
                return false;
            }
        }
        Console.WriteLine($"bossparty: {data.Families.Count} families, {data.Families.Sum(f => f.Difficulties.Count)} difficulties, " +
            $"lowest {low.Family.Name} ({low.Family.Id}) level {low.Difficulty.LevelMin} map {low.Difficulty.EnterFieldId}");
        WriteJson(Path.Combine(outDir, "bossparty.json"), data);
        return true;
    }

    // The entry maps of the boss table that are not in the export list (lists/maps.json), sorted and without repeats.
    public static List<int> MissingEntryMaps(BossPartyData data, IReadOnlyCollection<int> mapIds) =>
        data.Families.SelectMany(f => f.Difficulties).Select(d => d.EnterFieldId)
            .Where(id => !mapIds.Contains(id)).Distinct().OrderBy(id => id).ToList();
}
