using MushTown.Shared;

namespace MushTown.Client;

// The detail lines of one item: the level and job it asks for, then the bonuses. The
// stat window's detail box and the item tooltip show the same lines, so they
// come from here and not from either panel.
public static class ItemLines
{
    // WZ reqJob bit mask: one bit per first-job class.
    private static readonly (int Bit, string Name)[] Jobs =
    {
        (1, "Warrior"), (2, "Magician"), (4, "Bowman"), (8, "Thief"), (16, "Pirate"),
    };

    // The equipment tooltip's Required Job: "Shared" when any job can wear it, else the job names the item asks for.
    public static string JobText(ItemData data) =>
        data.ReqJob == 0 ? "Shared" : string.Join(", ", Jobs.Where(j => (data.ReqJob & j.Bit) != 0).Select(j => j.Name));

    // Whether the job (a class id such as 210) can wear the item: the first digit of the id is the first-job class, one reqJob bit each.
    // Job 0 means no character on show (the tip is drawn without one): nothing is flagged, so the answer is yes.
    public static bool JobAllows(ItemData data, int jobId) =>
        jobId == 0 || data.ReqJob == 0 || (data.ReqJob & (1 << (jobId / 100 - 1))) != 0;

    // The job family of a class id (only the 100..500 first-job ids), spelled the way the Required Job row spells it
    // (210 -> "Magician"). The Arcane Symbol's tooltip writes the family of the job wearing it (T-20261114000926).
    public static string JobFamily(int jobId) => Jobs[jobId / 100 - 1].Name;

    // A potion's own String.wz description already says what it restores, so
    // only a worn equip's max HP/MP (Hp/Mp are the potion heal) gets a line.
    public static List<string> Detail(ItemData data)
    {
        var lines = new List<string>();
        if (data.ReqLevel > 0) lines.Add($"Required Level Lv. {data.ReqLevel}");
        if (data.ReqJob != 0) lines.Add("Job: " + string.Join(", ", Jobs.Where(j => (data.ReqJob & j.Bit) != 0).Select(j => j.Name)));
        lines.AddRange(Bonuses(data));
        return lines;
    }

    // Only the bonus lines (the equipment tooltip prints the level and job its own way).
    public static List<string> Bonuses(ItemData data)
    {
        var lines = new List<string>();
        if (data.Atk != 0) lines.Add($"Attack +{data.Atk}");
        if (data.Mad != 0) lines.Add($"Magic Attack +{data.Mad}");
        if (data.Def != 0) lines.Add($"Defense +{data.Def}");
        if (data.Mdd != 0) lines.Add($"Magic Defense +{data.Mdd}");
        if (data.Str != 0) lines.Add($"STR +{data.Str}");
        if (data.Dex != 0) lines.Add($"DEX +{data.Dex}");
        if (data.Int != 0) lines.Add($"INT +{data.Int}");
        if (data.Luk != 0) lines.Add($"LUK +{data.Luk}");
        if (data.MaxHp != 0) lines.Add($"Max HP +{data.MaxHp}");
        if (data.MaxMp != 0) lines.Add($"Max MP +{data.MaxMp}");
        if (data.MaxHpPct != 0) lines.Add($"Max HP +{data.MaxHpPct}%");
        if (data.MaxMpPct != 0) lines.Add($"Max MP +{data.MaxMpPct}%");
        if (data.BossPct != 0) lines.Add($"Boss Damage +{data.BossPct}%");
        if (data.IedPct != 0) lines.Add($"Ignore Enemy Defense +{data.IedPct}%");
        if (data.Acc != 0) lines.Add($"Accuracy +{data.Acc}");
        if (data.Eva != 0) lines.Add($"Avoidability +{data.Eva}");
        if (data.Speed != 0) lines.Add($"Speed +{data.Speed}");
        if (data.Jump != 0) lines.Add($"Jump +{data.Jump}");
        return lines;
    }
}
