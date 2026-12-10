namespace MushTown.Shared;

// The words of an enhancement line, shared by the enhancement window and the item tooltip so a name is written once. The stat keys an equipment
// tooltip or the star page shows have a name here; the other keys read as their key name until the flame ticket (T-20261114000514) and the potential ticket
// (T-20261114000515) add the rest here and both screens pick them up.
public static class EnhanceText
{
    public static string Name(StatKey key) => key switch
    {
        StatKey.STR => "STR",
        StatKey.DEX => "DEX",
        StatKey.INT => "INT",
        StatKey.LUK => "LUK",
        StatKey.MAX_HP => "Max HP",
        StatKey.MAX_MP => "Max MP",
        StatKey.DEF => "Defense",
        StatKey.ATT => "Attack Power",
        StatKey.MATT => "Magic ATT",
        StatKey.SPEED => "Speed",
        StatKey.JUMP => "Jump",
        StatKey.MDD => "Magic Defense",
        StatKey.ACC => "Accuracy",
        StatKey.EVA => "Avoidability",
        StatKey.ATT_PCT => "Attack Power",
        StatKey.MATT_PCT => "Magic ATT",
        StatKey.DAMAGE_PCT => "Damage",
        StatKey.BOSS_PCT => "Boss Damage",
        StatKey.IED_PCT => "Ignore Defense",
        StatKey.CRIT_RATE => "Critical Rate",
        StatKey.CRIT_DAMAGE => "Critical Damage",
        StatKey.CDR_SECONDS => "Cooldown",
        StatKey.ALL_STATS_PCT => "All Stats",
        _ => key.ToString(),
    };

    // The lines in the order the flame page and the Black flame's keep/replace screen show them (T-20261208093339): by the whole display name, case-sensitive ordinal (a capital before a small letter:
    // "DEX" before "Damage"; "STR" before "STR, DEX"). Display only: the piece keeps its lines in the order they were rolled (RollFlame, the save), and the tooltip and the potential lines are not sorted.
    public static List<EnhanceLine> Sorted(IEnumerable<EnhanceLine> lines) => lines.OrderBy(Name, StringComparer.Ordinal).ToList();

    // The name(s) of a line: "STR", or "STR, DEX" for a double-stat flame.
    public static string Name(EnhanceLine line) => line.Key2 is { } key2 ? Name(line.Key) + ", " + Name(key2) : Name(line.Key);

    // One potential line as the tooltip writes it: "LUK: +12%".
    public static string Line(EnhanceLine line) => Name(line) + ": " + Amount(line);

    // One flame or potential line's number, with the percent sign on a percent record (a MULTIPLIER line keeps its percent
    // points too: Ignore Defense 30 is "+30%"), and the two special displays the potential table needs: critical damage is points
    // but the stat panel shows it with a percent (so are critical rate, damage and boss damage points: a flame line and a potential line keep them as FLAT), and cooldown is seconds taken off ("-1 sec", the report's own wording).
    public static string Amount(EnhanceLine line)
    {
        if (line.Key == StatKey.CDR_SECONDS) return "-" + line.Value + " sec";
        bool pct = line.Type is StatValueType.PERCENT or StatValueType.MULTIPLIER || line.Key is StatKey.CRIT_DAMAGE or StatKey.CRIT_RATE or StatKey.DAMAGE_PCT or StatKey.BOSS_PCT;
        return (line.Value >= 0 ? "+" : "") + line.Value + (pct ? "%" : "");
    }
}
