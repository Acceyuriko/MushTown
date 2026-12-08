namespace MushTown.Shared;

// One stat row of an equipment tooltip: the total and where it comes from. Base is the item's own number, Star the Star Force increments of
// the piece, Flame the flame lines of the piece, Potential its potential lines. Percent rows (a percent flame or potential line) have no base
// or star. A row with Plus false writes its total without a "+" (the cooldown row: its label carries the unit).
public readonly record struct StatRow(string Label, bool Percent, int Base, int Star, int Flame, int Potential = 0, bool Plus = true)
{
    public int Total => Base + Star + Flame + Potential;
}

// The stat rows of one piece, in tooltip order. The names and the first rows follow the reference picture (equip-tooltip-reference-gms.png):
// STR, DEX, INT, LUK, Attack Power, Magic ATT, Defense, Speed. The stats the picture does not show come after them, in this order: Max HP,
// Max MP, Magic Defense, Accuracy, Avoidability, Jump (the order and the names are UNVERIFIED), then Critical Damage, Cooldown, Boss Damage,
// Damage and Critical Rate (only a potential line rolls them). Then a row per percent flame or potential line.
// A row is there when any of its four parts is not 0. A piece that was never enhanced (Enhance null) reads 0 stars and no lines.
// The star part is StarForce.Modifiers, the same records the stat snapshot adds, so the tooltip and the panel agree.
public static class EquipStatRows
{
    private static string Name(StatKey key) => EnhanceText.Name(key);

    public static List<StatRow> Of(ItemData item, EquipEnhance? enhance)
    {
        var star = new Dictionary<StatKey, int>();
        if (enhance is { Stars: > 0 })
            foreach (var m in StarForce.Modifiers(item, enhance.Stars)) star[m.Key] = star.GetValueOrDefault(m.Key) + (int)m.Value;
        // A flat flame line may carry a second key (a double stat): its value goes to both keys. Potential lines hold one key.
        var flame = new Dictionary<StatKey, int>();
        foreach (var line in (enhance?.Flame ?? new List<EnhanceLine>()).Where(l => l.Type == StatValueType.FLAT))
        {
            flame[line.Key] = flame.GetValueOrDefault(line.Key) + line.Value;
            if (line.Key2 is { } key2) flame[key2] = flame.GetValueOrDefault(key2) + line.Value;
        }
        var potential = new Dictionary<StatKey, int>();
        foreach (var line in (enhance?.Potential ?? new List<EnhanceLine>()).Where(l => l.Type == StatValueType.FLAT))
            potential[line.Key] = potential.GetValueOrDefault(line.Key) + line.Value;

        // label, the key that stars and flame/potential lines of this row carry (null = none do), the item's own number
        var table = new (string Label, StatKey? Key, int Base)[]
        {
            (Name(StatKey.STR), StatKey.STR, item.Str), (Name(StatKey.DEX), StatKey.DEX, item.Dex), (Name(StatKey.INT), StatKey.INT, item.Int), (Name(StatKey.LUK), StatKey.LUK, item.Luk),
            (Name(StatKey.ATT), StatKey.ATT, item.Atk), (Name(StatKey.MATT), StatKey.MATT, item.Mad), (Name(StatKey.DEF), StatKey.DEF, item.Def),
            (Name(StatKey.SPEED), StatKey.SPEED, item.Speed),
            (Name(StatKey.MAX_HP), StatKey.MAX_HP, item.MaxHp), (Name(StatKey.MAX_MP), StatKey.MAX_MP, item.MaxMp), (Name(StatKey.MDD), StatKey.MDD, item.Mdd),
            (Name(StatKey.ACC), StatKey.ACC, item.Acc), (Name(StatKey.EVA), StatKey.EVA, item.Eva), (Name(StatKey.JUMP), StatKey.JUMP, item.Jump),
            // No item carries these; only a potential line does (gloves roll critical damage, hats cooldown, a weapon the three combat
            // words). A cooldown line is a number of seconds: the label carries the unit and the value is written like any other flat
            // number, without a plus. No skill cooldown reads CDR_SECONDS yet (the cooldown system is its own ticket; the stat panel's
            // row 16 does read it).
            (Name(StatKey.CRIT_DAMAGE), StatKey.CRIT_DAMAGE, 0), (Name(StatKey.CDR_SECONDS) + " (sec)", StatKey.CDR_SECONDS, 0),
            // Boss Damage, Damage and Critical Rate are percentage points as well (FLAT), so they read like the rows above them.
            (Name(StatKey.BOSS_PCT), StatKey.BOSS_PCT, 0), (Name(StatKey.DAMAGE_PCT), StatKey.DAMAGE_PCT, 0), (Name(StatKey.CRIT_RATE), StatKey.CRIT_RATE, 0),
        };
        var rows = new List<StatRow>();
        foreach (var (label, key, baseValue) in table)
        {
            int s = key is { } k1 ? star.GetValueOrDefault(k1) : 0, f = key is { } k2 ? flame.GetValueOrDefault(k2) : 0, p = key is { } k3 ? potential.GetValueOrDefault(k3) : 0;
            // Critical damage is points but both the stat panel and the potential table show it with a percent, and so do these three words.
            bool pct = key is StatKey.CRIT_DAMAGE or StatKey.BOSS_PCT or StatKey.DAMAGE_PCT or StatKey.CRIT_RATE;
            if (baseValue != 0 || s != 0 || f != 0 || p != 0) rows.Add(new StatRow(label, pct, baseValue, s, f, p, key is not StatKey.CDR_SECONDS));
        }
        var pctFlame = new Dictionary<StatKey, int>();
        AddPercent(pctFlame, enhance?.Flame ?? new List<EnhanceLine>());
        var pctPotential = new Dictionary<StatKey, int>();
        AddPercent(pctPotential, enhance?.Potential ?? new List<EnhanceLine>());
        foreach (var key in pctFlame.Keys.Union(pctPotential.Keys))
            rows.Add(new StatRow(EnhanceText.Name(key), true, 0, 0, pctFlame.GetValueOrDefault(key), pctPotential.GetValueOrDefault(key)));
        return rows;
    }

    // The percent part of one source's lines, one entry per key: percent points add up; an Ignore Defense line is a MULTIPLIER (its
    // points are the share it ignores), so two such lines combine the official way, 1-(1-a)(1-b) (30 and 35 are 54.5%, not 65%),
    // and that result rounds half away from zero (54.5 is 55, the whole number the stat panel's 54.50% is closest to).
    private static void AddPercent(Dictionary<StatKey, int> into, IEnumerable<EnhanceLine> lines)
    {
        foreach (var line in lines.Where(l => l.Type is StatValueType.PERCENT or StatValueType.MULTIPLIER))
        {
            int have = into.GetValueOrDefault(line.Key);
            into[line.Key] = line.Type == StatValueType.MULTIPLIER
                ? (int)Math.Round(100 * (1 - (1 - have / 100.0) * (1 - line.Value / 100.0)), MidpointRounding.AwayFromZero)
                : have + line.Value;
        }
    }
}
