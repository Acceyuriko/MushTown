namespace MushTown.Shared;

// The seven words an Inner Ability line can carry (T-20261210094712). There is no Damage word (the user's decision, 2026-12-10).
// The order is the save format (the save writes the number): a new word may only be added at the end.
public enum AbilityKind { Int, AllStats, Matt, Boss, CritRate, BuffDuration, CooldownSkip }

// One of the three lines: its word, its number and its own grade (Rare..Legendary, the PotentialGrade names; None is never used).
public sealed class AbilityLine
{
    public AbilityKind Kind { get; set; }
    public int Value { get; set; }
    public PotentialGrade Grade { get; set; }
}

public enum AbilityResult { Ok, NotEnoughHonor, CannotLock }

// The Inner Ability of one character: the word table, the reroll cost, the grade rules and the reroll (a pure function with the
// Random passed in, like Potential), and the stat records the lines give (Modifiers, like HyperStat). A character keeps its three lines,
// its total grade and its Honor EXP (CharaSlot.AbilityLines / AbilityGrade / Honor); null = an old save, filled with the defaults on load.
//
// What is verified and what is not (the same words are in the ticket report):
//   verified (Etc.wz/InnerAbility.img/OptionRequirePoint): the cost table.
//   verified (WZ UIWindow4.img/AbilitySetting art): a Rare or Epic line can not be locked.
//   未核实 (wiki, maplestorywiki.net/w/Inner_Ability): the number ranges and the grade each word first appears at.
//   未核实 (nothing says): each word is equally likely, each integer of the range is equally likely.
//   未核实 (the wiki does not say): after a grade-up, lines 2 and 3 are drawn with the NEW grade's spread.
//   decided by the user: the grade-up chances (Epic 2%, Unique 1%), the start grade, the 1,000,000 Honor EXP.
public static class InnerAbility
{
    public const long StartHonor = 1_000_000;
    public const int Lines = 3;
    private const int MaxLocks = 2; // the cost table has 0, 1 and 2 locked lines

    // The reroll cost [grade - 1][locked lines]: Etc.wz/InnerAbility.img/OptionRequirePoint/{rare,epic,unique,legendary}/{0,1,2}.
    public static readonly long[][] Cost =
    {
        new long[] { 100, 400, 900 },
        new long[] { 200, 1100, 2600 },
        new long[] { 1500, 3000, 5500 },
        new long[] { 8000, 11000, 16000 },
    };

    // The chance (percent) that a reroll with no line locked lifts the total grade one step, by the grade before the reroll: Rare 100,
    // Epic 2, Unique 1, Legendary never. No pity.
    private static readonly double[] UpgradePct = { 100, 2, 1, 0 };

    // Lines 2 and 3 by the total grade: the grade they take with LowPct percent, else the higher one. Line 1 is always the total grade.
    private static readonly (PotentialGrade Low, int LowPct, PotentialGrade High)[] Spread =
    {
        (PotentialGrade.Rare, 100, PotentialGrade.Rare),
        (PotentialGrade.Rare, 100, PotentialGrade.Rare),
        (PotentialGrade.Rare, 70, PotentialGrade.Epic),
        (PotentialGrade.Epic, 85, PotentialGrade.Unique),
    };

    // The number range of each word at Rare / Epic / Unique / Legendary; null = the word does not come at that grade (未核实: wiki).
    private static readonly Dictionary<AbilityKind, (int Min, int Max)?[]> Ranges = new()
    {
        [AbilityKind.Int] = new (int, int)?[] { (5, 10), (15, 20), (25, 30), (35, 40) },
        [AbilityKind.AllStats] = new (int, int)?[] { (5, 10), (15, 20), (25, 30), (35, 40) },
        [AbilityKind.Matt] = new (int, int)?[] { null, (6, 12), (15, 21), (27, 30) },
        [AbilityKind.Boss] = new (int, int)?[] { null, null, (5, 10), (15, 20) },
        [AbilityKind.CritRate] = new (int, int)?[] { null, (5, 10), (15, 20), (25, 30) },
        [AbilityKind.BuffDuration] = new (int, int)?[] { (7, 13), (19, 25), (32, 38), (44, 50) },
        [AbilityKind.CooldownSkip] = new (int, int)?[] { null, null, (5, 10), (15, 20) },
    };

    // The words a line shows: the name and the unit after the number (the format is 未核实: the wiki words, not a WZ string; the WZ has no
    // Inner Ability text). A new word needs only its row here and in Ranges (and its stat records in Modifiers); the window reads LineText.
    private static readonly Dictionary<AbilityKind, (string Name, string Unit)> Words = new()
    {
        [AbilityKind.Int] = ("INT", ""),
        [AbilityKind.AllStats] = ("All Stats", ""),
        [AbilityKind.Matt] = ("Magic ATT", ""),
        [AbilityKind.Boss] = ("Boss Monster Damage", "%"),
        [AbilityKind.CritRate] = ("Critical Rate", "%"),
        [AbilityKind.BuffDuration] = ("Buff Duration", "%"),
        [AbilityKind.CooldownSkip] = ("Cooldown Skip Chance", "%"),
    };

    // One line as the page writes it: "INT +15", "Boss Monster Damage +7%".
    public static string LineText(AbilityLine line) => $"{Words[line.Kind].Name} +{line.Value}{Words[line.Kind].Unit}";

    public static (int Min, int Max)? Range(AbilityKind kind, PotentialGrade grade) => Ranges[kind][(int)grade - 1];

    // The words a line of that grade can carry.
    public static AbilityKind[] Pool(PotentialGrade grade) => Ranges.Keys.Where(k => Range(k, grade) != null).ToArray();

    // What a reroll costs: by the total grade and how many lines are locked.
    public static long RerollCost(PotentialGrade grade, int locked) => Cost[(int)grade - 1][locked];

    // The three lines of a new character (and of an old save, on load): total grade Epic, line 1 Epic and lines 2 and 3 Rare (the
    // user's decision, 2026-12-10), every word All Stats at the lowest number: 15 + 5 + 5 = +25.
    public static void EnsureDefaults(CharaSlot chara)
    {
        if (chara.AbilityLines == null || chara.AbilityGrade == null)
        {
            chara.AbilityGrade = PotentialGrade.Epic;
            chara.AbilityLines = new List<AbilityLine>
            {
                new() { Kind = AbilityKind.AllStats, Value = Range(AbilityKind.AllStats, PotentialGrade.Epic)!.Value.Min, Grade = PotentialGrade.Epic },
                new() { Kind = AbilityKind.AllStats, Value = Range(AbilityKind.AllStats, PotentialGrade.Rare)!.Value.Min, Grade = PotentialGrade.Rare },
                new() { Kind = AbilityKind.AllStats, Value = Range(AbilityKind.AllStats, PotentialGrade.Rare)!.Value.Min, Grade = PotentialGrade.Rare },
            };
        }
        chara.Honor ??= StartHonor;
    }

    // Whether a line can be locked now: it is Unique or Legendary (a Rare or Epic line never can) and fewer than two lines are locked
    // already (lockedCount does not count this line). Reroll and the reroll window both ask here.
    public static bool CanLock(AbilityLine line, int lockedCount) => line.Grade >= PotentialGrade.Unique && lockedCount < MaxLocks;

    // One reroll. locked[i] keeps line i (word, number and grade) as it is. It fails, changing nothing, when more than two lines are
    // locked or a locked line is Rare or Epic (CannotLock), or the Honor EXP does not cover the cost (NotEnoughHonor). Otherwise the
    // cost comes off; with no line locked the total grade may climb one step (UpgradePct); line 1 takes the total grade, lines 2 and 3
    // the grade of its spread; each free line draws a word of its grade that no other line of this reroll has (the locked lines
    // count), then a number of the word's range. The characters must have been through EnsureDefaults.
    public static AbilityResult Reroll(CharaSlot chara, bool[] locked, Random rng)
    {
        var old = chara.AbilityLines!;
        int count = locked.Count(l => l);
        if (Enumerable.Range(0, Lines).Any(i => locked[i] && !CanLock(old[i], count - 1)))
            return AbilityResult.CannotLock;
        var grade = chara.AbilityGrade!.Value;
        long cost = RerollCost(grade, count);
        if (chara.Honor < cost) return AbilityResult.NotEnoughHonor;

        if (count == 0 && rng.NextDouble() * 100 < UpgradePct[(int)grade - 1]) grade = (PotentialGrade)((int)grade + 1);
        var lines = new List<AbilityLine>();
        var used = new HashSet<AbilityKind>(Enumerable.Range(0, Lines).Where(i => locked[i]).Select(i => old[i].Kind));
        for (int i = 0; i < Lines; i++)
        {
            if (locked[i]) { lines.Add(old[i]); continue; }
            var lineGrade = i == 0 ? grade : LineGrade(grade, rng);
            var pool = Pool(lineGrade).Where(k => !used.Contains(k)).ToArray();
            var kind = pool[rng.Next(pool.Length)];
            used.Add(kind);
            var (min, max) = Range(kind, lineGrade)!.Value;
            lines.Add(new AbilityLine { Kind = kind, Value = rng.Next(min, max + 1), Grade = lineGrade });
        }
        chara.Honor -= cost;
        chara.AbilityGrade = grade;
        chara.AbilityLines = lines;
        return AbilityResult.Ok;
    }

    private static PotentialGrade LineGrade(PotentialGrade total, Random rng)
    {
        var (low, lowPct, high) = Spread[(int)total - 1];
        return rng.Next(100) < lowPct ? low : high;
    }

    // The stat records of the character's lines (none for an old save before the defaults are filled). Intelligence, All Stats (one record
    // for each of the four stats; there is no All Stats key) and Magic ATT are final fixed values like the Hyper Stats; Boss damage, Critical
    // Rate, Buff Duration and Cooldown Skip add to their key (FLAT). Cooldown Skip has no reader in the fight yet (not a bug).
    public static IEnumerable<StatModifier> Modifiers(CharaSlot chara)
    {
        if (chara.AbilityLines is not { } lines) yield break;
        foreach (var line in lines)
        {
            StatKey[] keys;
            var type = StatValueType.FLAT;
            switch (line.Kind)
            {
                case AbilityKind.Int: keys = new[] { StatKey.INT }; type = StatValueType.FINAL_FLAT; break;
                case AbilityKind.AllStats: keys = new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK }; type = StatValueType.FINAL_FLAT; break;
                case AbilityKind.Matt: keys = new[] { StatKey.MATT }; type = StatValueType.FINAL_FLAT; break;
                case AbilityKind.Boss: keys = new[] { StatKey.BOSS_PCT }; break;
                case AbilityKind.CritRate: keys = new[] { StatKey.CRIT_RATE }; break;
                case AbilityKind.BuffDuration: keys = new[] { StatKey.BUFF_DURATION_PCT }; break;
                default: keys = new[] { StatKey.COOLDOWN_SKIP_PCT }; break;
            }
            foreach (var key in keys)
                yield return new(key, type, line.Value, StatSource.InnerAbility, "Inner Ability");
        }
    }
}
