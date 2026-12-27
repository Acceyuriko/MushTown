namespace MushTown.Shared;

// One stat row of an equipment tooltip: the total and where it comes from. Base is the item's own number, Star the Star Force increments of
// the piece, Flame the flame lines of the piece. Percent rows (a percent flame line) have no base or star. The potential lines are not here:
// the tooltip shows them in its own potential block, not again among the stats (T-20261209163457). A flame's Boss Damage and Damage lines (percent points)
// have a percent row of their own, so has a flame's All Stats line; a flame's Speed and Jump lines are part of the Speed and Jump rows.
public readonly record struct StatRow(string Label, bool Percent, int Base, int Star, int Flame)
{
    public int Total => Base + Star + Flame;
}

// The stat rows of one piece, in tooltip order. The names and the first rows follow the reference picture (equip-tooltip-reference-gms.png):
// STR, DEX, INT, LUK, Attack Power, Magic ATT, Defense, Speed. The stats the picture does not show come after them, in this order: Max HP,
// Max MP, Magic Defense, Accuracy, Avoidability, Jump (the order and the names are UNVERIFIED). Then the item's own Max HP % and Max MP %, then Boss Damage
// (the item's own and the flame's) and Damage, then a row per other percent flame line.
// A row is there when any of its three parts is not 0. A piece that was never enhanced (Enhance null) reads 0 stars and no lines.
// The star part is StarForce.Modifiers, the same records the stat snapshot adds, so the tooltip and the panel agree.
public static class EquipStatRows
{
    private static string Name(StatKey key) => EnhanceText.Name(key);

    public static List<StatRow> Of(ItemData item, EquipEnhance? enhance)
    {
        var star = new Dictionary<StatKey, int>();
        if (enhance is { Stars: > 0 })
            foreach (var m in StarForce.Modifiers(item, enhance.Stars)) star[m.Key] = star.GetValueOrDefault(m.Key) + (int)m.Value;
        // A flat flame line may carry a second key (a double stat): its value goes to both keys. A Speed or Jump line is percent points, as the item's own
        // speed and jump are, so it joins the flat flame part of its row; any other percent line goes to pctFlame.
        var flame = new Dictionary<StatKey, int>();
        var pctFlame = new Dictionary<StatKey, int>();
        foreach (var line in enhance?.Flame ?? new List<EnhanceLine>())
        {
            var into = line.Type == StatValueType.FLAT || line.Key is StatKey.SPEED or StatKey.JUMP ? flame : pctFlame;
            into[line.Key] = into.GetValueOrDefault(line.Key) + line.Value;
            if (line.Key2 is { } key2) into[key2] = into.GetValueOrDefault(key2) + line.Value;
        }

        // label, the key that stars and flame lines of this row carry, the item's own number
        var table = new (string Label, StatKey Key, int Base)[]
        {
            (Name(StatKey.STR), StatKey.STR, item.Str), (Name(StatKey.DEX), StatKey.DEX, item.Dex), (Name(StatKey.INT), StatKey.INT, item.Int), (Name(StatKey.LUK), StatKey.LUK, item.Luk),
            (Name(StatKey.ATT), StatKey.ATT, item.Atk), (Name(StatKey.MATT), StatKey.MATT, item.Mad), (Name(StatKey.DEF), StatKey.DEF, item.Def),
            (Name(StatKey.SPEED), StatKey.SPEED, item.Speed),
            (Name(StatKey.MAX_HP), StatKey.MAX_HP, item.MaxHp), (Name(StatKey.MAX_MP), StatKey.MAX_MP, item.MaxMp), (Name(StatKey.MDD), StatKey.MDD, item.Mdd),
            (Name(StatKey.ACC), StatKey.ACC, item.Acc), (Name(StatKey.EVA), StatKey.EVA, item.Eva), (Name(StatKey.JUMP), StatKey.JUMP, item.Jump),
        };
        var rows = new List<StatRow>();
        foreach (var (label, key, baseValue) in table)
        {
            int s = star.GetValueOrDefault(key), f = flame.GetValueOrDefault(key);
            if (baseValue != 0 || s != 0 || f != 0) rows.Add(new StatRow(label, false, baseValue, s, f));
        }
        if (item.MaxHpPct != 0) rows.Add(new StatRow(Name(StatKey.MAX_HP), true, item.MaxHpPct, 0, 0));
        if (item.MaxMpPct != 0) rows.Add(new StatRow(Name(StatKey.MAX_MP), true, item.MaxMpPct, 0, 0));
        foreach (var (key, own) in new[] { (StatKey.BOSS_PCT, item.BossPct), (StatKey.IED_PCT, item.IedPct), (StatKey.DAMAGE_PCT, 0) })
            if (own != 0 || flame.GetValueOrDefault(key) != 0) rows.Add(new StatRow(Name(key), true, own, 0, flame.GetValueOrDefault(key)));
        foreach (var (key, value) in pctFlame)
            rows.Add(new StatRow(EnhanceText.Name(key), true, 0, 0, value));
        return rows;
    }
}
