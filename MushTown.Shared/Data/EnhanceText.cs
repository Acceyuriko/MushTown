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
        _ => key.ToString(),
    };

    // The name(s) of a line: "STR", or "STR, DEX" for a double-stat flame.
    public static string Name(EnhanceLine line) => line.Key2 is { } key2 ? Name(line.Key) + ", " + Name(key2) : Name(line.Key);

    // One potential line as the tooltip writes it: "LUK: +12%".
    public static string Line(EnhanceLine line) => Name(line) + ": " + Amount(line);

    // One flame or potential line's number, with the percent sign on a percent record.
    public static string Amount(EnhanceLine line) =>
        (line.Value >= 0 ? "+" : "") + line.Value + (line.Type == StatValueType.PERCENT ? "%" : "");
}
