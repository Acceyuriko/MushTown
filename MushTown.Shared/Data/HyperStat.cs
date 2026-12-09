namespace MushTown.Shared;

// The Hyper Stats (T-20261209142849): the 17 rows of the official window in its own order, what one level costs, how many
// points a character's level has earned, and the spend, refund and reset of one character. A character keeps only its levels
// (CharaSlot.Hyper: WZ term id -> level); the points in hand are never saved, they are Points(level) minus what the levels cost.
// What each term does to the stats (and the stat keys it feeds) is T-20261114000518.
public static class HyperStat
{
    public const int MaxLevel = 15; // one term stops at 15 levels
    public const int ResetMesos = 10_000_000; // a reset charges this much

    // The 17 rows of the window, top to bottom (UICharacterInfo.img/local/detailStat/HyperStat): the WZ term ids the save
    // keys on. The row names are burned into the window art, so nothing here names them.
    public static readonly int[] Terms =
    {
        80000400, 80000401, 80000402, 80000403, 80000404, 80000405, 80000406,
        80000409, 80000410, 80000412, 80000413, 80000414, 80000422, 80000416, 80000419, 80000420, 80000421,
    };

    // What the step to that level costs (level 1..15): 1/2/4/8/10/15/20/25/30/35/50/65/80/95/110, 550 points to 15.
    public static readonly int[] Cost = { 1, 2, 4, 8, 10, 15, 20, 25, 30, 35, 50, 65, 80, 95, 110 };

    // The points a term of that level has cost from level 0.
    public static int CostTo(int level)
    {
        int sum = 0;
        for (int i = 0; i < Math.Min(level, MaxLevel); i++) sum += Cost[i];
        return sum;
    }

    // The hyper points a character of that level has: every level from 140 up gives 3 + (level - 140) / 10, so level 200 has
    // 339 (30 + 40 + 50 + 60 + 70 + 80 + 9) and every level past 200 keeps giving 9, then 10 from 210 (the curve of the wiki,
    // not a WZ constant: 未核实).
    public static int Points(int level)
    {
        int total = 0;
        for (int l = 140; l <= level; l++) total += 3 + (l - 140) / 10;
        return total;
    }

    // The level of one term (0 when the character never put a point there).
    public static int LevelOf(CharaSlot chara, int id) => chara.Hyper?.GetValueOrDefault(id) ?? 0;

    // The points the character's levels have spent.
    public static int Spent(CharaSlot chara)
    {
        int sum = 0;
        if (chara.Hyper is { } levels)
            foreach (int level in levels.Values) sum += CostTo(level);
        return sum;
    }

    // The points still in hand.
    public static int Left(CharaSlot chara) => Points(chara.Level) - Spent(chara);

    // One more level of that term, if it has room and the points cover it.
    public static bool CanUp(CharaSlot chara, int id) =>
        LevelOf(chara, id) < MaxLevel && Left(chara) >= Cost[LevelOf(chara, id)];

    // The highest level that term can reach with the points in hand (the MAX button): what the term already spent comes back
    // first, so a term above its own budget is lowered to what the rest of the points cover.
    public static int MaxTo(CharaSlot chara, int id)
    {
        int budget = Left(chara) + CostTo(LevelOf(chara, id));
        int level = 0;
        while (level < MaxLevel && CostTo(level + 1) <= budget) level++;
        return level;
    }

    // The level that term ends at: a target of 0 or below removes it, a target past 15 or past what the points cover stops at
    // MaxTo. Returns the level it ends at.
    public static int SetLevel(CharaSlot chara, int id, int target)
    {
        int level = Math.Min(Math.Max(target, 0), MaxTo(chara, id));
        if (level == 0)
        {
            chara.Hyper?.Remove(id);
            if (chara.Hyper is { Count: 0 }) chara.Hyper = null; // nothing spent reads the same as an old save
        }
        else
        {
            chara.Hyper ??= new Dictionary<int, int>();
            chara.Hyper[id] = level;
        }
        return level;
    }

    // The purse covers a reset.
    public static bool CanReset(CharaSlot chara) => chara.Mesos >= ResetMesos;

    // The reset: 10,000,000 mesos, every term back to 0, so every point is in hand again. False (and nothing paid) when the
    // purse is short.
    public static bool Reset(CharaSlot chara)
    {
        if (!CanReset(chara)) return false;
        chara.Mesos -= ResetMesos;
        chara.Hyper = null;
        return true;
    }
}

// The 17 terms' names, in the row order of HyperStat.Terms (assets/ui/hyper_terms.json): the level up popup's green bar draws the
// name of the row it was opened for (T-20261209231854). Most come from String.wz/Skill.img/<id>/name; the four whose WZ name is longer
// than the row's own short name use that short name, so the bar reads the same word as the row under it.
public sealed class HyperTermData
{
    public List<HyperTermRow> Rows { get; set; } = new();
}

public sealed class HyperTermRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
