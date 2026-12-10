namespace MushTown.Shared;

// The words an Inner Ability line can carry: the first seven came with T-20261210094712, the next ones with T-20261210111041 (the wiki's whole
// list, except Mesos Obtained and Drop Rate, which the user left out, and the words that need a new mechanism: AP conversion, Final Damage
// +% of DEF; a later ticket adds them at the end), four with T-20261210111043 (ATT / Magic ATT +1 every X levels, Passive Skills
// +Level, multi-target +1) and the last four with T-20261210111044 (the AP conversions). There is no general Damage
// word (the user's decision, 2026-12-10). The order is the save format (the save writes the number): a new word may only be added at the
// end. The twelve pairs (StrDex .. LukInt) are in the wiki's order: the first stat takes the main value, the second the smaller one.
public enum AbilityKind
{
    Int, AllStats, Matt, Boss, CritRate, BuffDuration, CooldownSkip,
    Str, Dex, Luk,
    StrDex, StrInt, StrLuk, DexInt, DexLuk, IntLuk, DexStr, IntStr, LukStr, IntDex, LukDex, LukInt,
    MaxHp, MaxMp, MaxHpPct, MaxMpPct, Att, NormalDamage, StatusDamage, AttackSpeed,
    AttLevel, MattLevel, PassiveLevel, MultiTarget,
    ApStrDex, ApDexStr, ApIntLuk, ApLukDex,
}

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
//   wiki (maplestorywiki.net/w/Inner_Ability, read 2026-12-10 twice, the tables summed to 100% in each grade column): the grade each word
//     first appears at, the chance of each word (Line Type Probability) and the chance of each number (Line Value Probability), all in
//     the one Defs table below. That is the wiki, not the game: the wiki page itself is not checked against a client.
//   未核实 (the wiki does not say): the Line Type table has a row "Damage" with the numbers of "Attack" and no value row; it is read as
//     Magic ATT (the Attack row is ATT). The dual stats' two numbers (the page does not say which is which): the first stat takes the
//     bigger one. A word is never drawn twice in one reroll (the wiki does not say; the other words then share the chance again).
//     After a grade-up, lines 2 and 3 are drawn with the NEW grade's spread. MAX HP / MAX MP flat is in the FLAT bucket, the
//     ATT / STR / DEX / LUK words are final fixed values like INT. The words' on-screen format (not a WZ string; the WZ has no text).
//   not a bug: ATT adds nothing for the
//     mage (its damage reads MATT), it only shows on the panel.
//   decided by the user: the grade-up chances (Epic 2%, Unique 1%), the start grade, the 1,000,000 Honor EXP.
public static class InnerAbility
{
    public const long StartHonor = 1_000_000;
    public const int Lines = 3;
    private const int MaxLocks = 2; // the cost table has 0, 1 and 2 locked lines
    private const AbilityKind FirstPair = AbilityKind.StrDex;
    private const int BaseStat = 4; // every stat of a new character (CharaSlot): the AP put on a stat is the stat minus this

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

    // How the numbers of a word are chosen: the chance (percent) of each slot. The wiki's value tables have six slots at 20/20/20/15/15/10
    // (some repeat a number: Attack 6, 6, 9, 9, 9, 12 is 6 at 40%, 9 at 50%, 12 at 10%), three at 40/35/25, or one.
    private static readonly int[] Six = { 20, 20, 20, 15, 15, 10 }, Three = { 40, 35, 25 }, One = { 100 };

    // One word: its on-screen name and unit, its chance by grade (percent of the Line Type table, 0 = the word does not come at that
    // grade), the shape and the numbers of each grade (null = does not come), and the stat records it gives. A dual stat also has its
    // second stat and the second number of each slot. Text is the line's own format ({0} = the number) for a word that does not read "name +number";
    // PerLevel: the number is X and the record is floor(character level / X) (ATT / Magic ATT +1 every X levels). ApFrom: an AP conversion, the record is floor((AP put on this stat) x number / 100) on the key of the word. A word with no keys gives no record: its effect is read from the lines (Total).
    private sealed record Def(string Name, string Unit, double[] Weight, int[] Shape, int[]?[] Values, StatKey[] Keys, StatValueType Type,
        string? SubName = null, StatKey? SubKey = null, int[][]? Subs = null, string? Text = null, bool PerLevel = false, StatKey? ApFrom = null);

    // The numbers of a six-slot word from grade `from` on: first + grade steps of gradeStep + slot steps of `step`.
    private static int[]?[] Grades(int from, int first, int gradeStep, int step = 1) =>
        Enumerable.Range(0, 4).Select(g => g < from ? null : Enumerable.Range(0, 6).Select(i => first + (g - from) * gradeStep + i * step).ToArray()).ToArray();

    // The one table of the words (T-20261210111041): the wiki's Line Type Probability (Weight, Rare / Epic / Unique / Legendary) and Line Value
    // Probability (Shape and Values), in the wiki's order. A new word needs only its row here.
    private static readonly Dictionary<AbilityKind, Def> Defs = BuildDefs();

    private static Dictionary<AbilityKind, Def> BuildDefs()
    {
        var d = new Dictionary<AbilityKind, Def>();
        var stats = new[] { (AbilityKind.Str, StatKey.STR, "STR"), (AbilityKind.Dex, StatKey.DEX, "DEX"), (AbilityKind.Int, StatKey.INT, "INT"), (AbilityKind.Luk, StatKey.LUK, "LUK") };
        var single = new[] { 3.8927, 4.1705, 4.2254, 4.1628 };
        foreach (var (kind, key, name) in stats)
            d[kind] = new Def(name, "", single, Six, Grades(0, 5, 10), new[] { key }, StatValueType.FINAL_FLAT);
        // The twelve pairs: every ordered pair of two different stats, the first stat of the pair takes the main number. The wiki lists them
        // as STR,DEX STR,INT STR,LUK DEX,INT DEX,LUK INT,LUK and then the same six reversed.
        var pairs = new List<(int First, int Second)>();
        for (int a = 0; a < 4; a++) for (int b = a + 1; b < 4; b++) pairs.Add((a, b));
        pairs.AddRange(pairs.Select(p => (p.Second, p.First)).ToList());
        var dual = new[] { 3.8927, 3.8925, 3.7559, 3.2377 };
        var subs = Enumerable.Range(0, 4).Select(g => Enumerable.Range(0, 6).Select(i => 3 + g * 5 + i / 2).ToArray()).ToArray(); // 3 3 4 4 5 5, 8 8 9 9 10 10, ...
        for (int i = 0; i < pairs.Count; i++)
        {
            var (first, second) = (stats[pairs[i].First], stats[pairs[i].Second]);
            d[FirstPair + i] = new Def(first.Item3, "", dual, Six, Grades(0, 5, 10), new[] { first.Item2 }, StatValueType.FINAL_FLAT, second.Item3, second.Item2, subs);
        }
        d[AbilityKind.AllStats] = new Def("All Stats", "", new[] { 3.4602, 2.7804, 1.8779, 1.8501 }, Six, Grades(0, 5, 10),
            new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK }, StatValueType.FINAL_FLAT);
        var hp = new[] { 3.7197, 2.7804, 2.3474, 1.8501 };
        d[AbilityKind.MaxHp] = new Def("Max HP", "", hp, Six, Grades(0, 75, 150, 15), new[] { StatKey.MAX_HP }, StatValueType.FLAT);
        d[AbilityKind.MaxMp] = new Def("Max MP", "", hp, Six, Grades(0, 75, 150, 15), new[] { StatKey.MAX_MP }, StatValueType.FLAT);
        var hpPct = new[] { 0, 0, 1.8779, 1.8501 };
        d[AbilityKind.MaxHpPct] = new Def("Max HP", "%", hpPct, Six, Grades(2, 5, 10), new[] { StatKey.MAX_HP }, StatValueType.PERCENT);
        d[AbilityKind.MaxMpPct] = new Def("Max MP", "%", hpPct, Six, Grades(2, 5, 10), new[] { StatKey.MAX_MP }, StatValueType.PERCENT);
        // Attack and Magic ATT: Epic 6 6 9 9 9 12, Unique 15 18 18 18 21 21, Legendary 27 27 27 30 30 30 (the wiki's slots).
        var attack = new int[]?[] { null, new[] { 6, 6, 9, 9, 9, 12 }, new[] { 15, 18, 18, 18, 21, 21 }, new[] { 27, 27, 27, 30, 30, 30 } };
        var attackW = new[] { 0, 1.8536, 1.4085, 2.3127 };
        d[AbilityKind.Att] = new Def("ATT", "", attackW, Six, attack, new[] { StatKey.ATT }, StatValueType.FINAL_FLAT);
        d[AbilityKind.Matt] = new Def("Magic ATT", "", attackW, Six, attack, new[] { StatKey.MATT }, StatValueType.FINAL_FLAT);
        d[AbilityKind.CritRate] = new Def("Critical Rate", "%", new[] { 0, 0.9268, 0.4695, 0.4625 }, Six, Grades(1, 5, 10), new[] { StatKey.CRIT_RATE }, StatValueType.FLAT);
        d[AbilityKind.AttackSpeed] = new Def("Attack Speed", "", new[] { 0, 0, 0, 0.4625 }, One, new int[]?[] { null, null, null, new[] { 1 } }, new[] { StatKey.ATTACK_SPEED }, StatValueType.FLAT);
        d[AbilityKind.Boss] = new Def("Boss Monster Damage", "%", new[] { 0, 0, 0.9390, 2.3127 }, Six, Grades(2, 5, 10), new[] { StatKey.BOSS_PCT }, StatValueType.FLAT);
        var monster = new int[]?[] { new[] { 2, 2, 3 }, new[] { 4, 5, 5 }, new[] { 7, 7, 8 }, new[] { 9, 10, 10 } }; // 2 at 75%, 3 at 25%, ...
        var monsterW = new[] { 3.02768, 2.7804, 1.8779, 1.8501 };
        d[AbilityKind.NormalDamage] = new Def("Normal Monster Damage", "%", monsterW, Three, monster, new[] { StatKey.NORMAL_PCT }, StatValueType.FLAT);
        d[AbilityKind.StatusDamage] = new Def("Abnormal Status Damage", "%", monsterW, Three, monster, new[] { StatKey.STATUS_DAMAGE_PCT }, StatValueType.FLAT);
        d[AbilityKind.CooldownSkip] = new Def("Cooldown Skip Chance", "%", new[] { 0, 0, 1.8779, 1.8501 }, Six, Grades(2, 5, 10), new[] { StatKey.COOLDOWN_SKIP_PCT }, StatValueType.FLAT);
        var buff = new int[]?[] { new[] { 7, 8, 9, 10, 12, 13 }, new[] { 19, 20, 22, 23, 24, 25 }, new[] { 32, 33, 34, 35, 37, 38 }, new[] { 44, 45, 47, 48, 49, 50 } };
        d[AbilityKind.BuffDuration] = new Def("Buff Duration", "%", new[] { 3.4602, 1.3902, 0.9390, 0.9251 }, Six, buff, new[] { StatKey.BUFF_DURATION_PCT }, StatValueType.FLAT);
        // T-20261210111043, Legendary only. +1 ATT / Magic ATT every X levels: the number of the line is X (16 at 20%, 14 at 40%, 12 at 30%, 10 at 10%) and Modifiers gives
        // floor(level / X) (the bucket, FINAL_FLAT like the other ATT words, is 未核实). Passive Skills +Level and multi-target +1 are +1 (100%); they give no record:
        // the game reads them with Total (the passives' level bonus, SkillBoost.TargetCount).
        var every = new[] { 20, 40, 30, 10 };
        var levelX = new int[]?[] { null, null, null, new[] { 16, 14, 12, 10 } };
        var legendary = new[] { 0, 0, 0, 2.3127 };
        d[AbilityKind.AttLevel] = new Def("ATT", "", legendary, every, levelX, new[] { StatKey.ATT }, StatValueType.FINAL_FLAT, Text: "ATT +1 every {0} Levels", PerLevel: true);
        d[AbilityKind.MattLevel] = new Def("Magic ATT", "", legendary, every, levelX, new[] { StatKey.MATT }, StatValueType.FINAL_FLAT, Text: "Magic ATT +1 every {0} Levels", PerLevel: true);
        var one = new int[]?[] { null, null, null, new[] { 1 } };
        d[AbilityKind.PassiveLevel] = new Def("Passive Skills", "", new[] { 0, 0, 0, 0.7401 }, One, one, Array.Empty<StatKey>(), StatValueType.FLAT, Text: "Passive Skills +{0} Level");
        d[AbilityKind.MultiTarget] = new Def("Multi-target", "", new[] { 0, 0, 0, 0.7401 }, One, one, Array.Empty<StatKey>(), StatValueType.FLAT, Text: "Multi-target Hit Count +{0}");
        // T-20261210111044, the four AP conversions (all grades, 2 3 / 4 5 5 / 7 7 8 / 9 10 10 percent, the table of the normal monster damage): floor((the AP put on the first stat) x percent / 100) is added to the second
        // stat (FINAL_FLAT; the line reads "N% of AP in STR added to DEX", the wiki's "assigned to" does not fit the line box). The mage puts every AP on INT, so only INT to LUK ever gives a number: the other three are 0 (shown, no effect). 未核实: whether the AP counted is the stat minus the 4 every stat starts with.
        var ap = new[] { 2.5952, 2.7804, 2.8169, 2.3127 };
        var apPairs = new[] { (AbilityKind.ApStrDex, StatKey.STR, StatKey.DEX, "STR", "DEX"), (AbilityKind.ApDexStr, StatKey.DEX, StatKey.STR, "DEX", "STR"), (AbilityKind.ApIntLuk, StatKey.INT, StatKey.LUK, "INT", "LUK"), (AbilityKind.ApLukDex, StatKey.LUK, StatKey.DEX, "LUK", "DEX") };
        foreach (var (kind, from, to, fromName, toName) in apPairs)
            d[kind] = new Def(fromName, "", ap, Three, monster, new[] { to }, StatValueType.FINAL_FLAT, Text: "{0}% of AP in " + fromName + " added to " + toName, ApFrom: from);
        return d;
    }

    // One line as the page writes it: "INT +15", "Boss Monster Damage +7%", "STR +10, DEX +5".
    public static string LineText(AbilityLine line)
    {
        var def = Defs[line.Kind];
        if (def.Text != null) return string.Format(def.Text, line.Value);
        string text = $"{def.Name} +{line.Value}{def.Unit}";
        return def.SubName == null ? text : $"{text}, {def.SubName} +{SubValue(line)}";
    }

    // The numbers a word can take at a grade, with the chance (percent) of each slot; null = the word does not come at that grade.
    public static (int Value, int Pct)[]? Slots(AbilityKind kind, PotentialGrade grade) =>
        Defs[kind].Values[(int)grade - 1]?.Zip(Defs[kind].Shape, (value, pct) => (value, pct)).ToArray();

    // The chance of a word at a grade, in percent of the whole Line Type table (the words that are not in this table are missing from the
    // sum, so a draw shares the chance among the words that are).
    public static double Weight(AbilityKind kind, PotentialGrade grade) => Defs[kind].Weight[(int)grade - 1];

    // The words a line of that grade can carry.
    public static AbilityKind[] Pool(PotentialGrade grade) => Defs.Keys.Where(k => Weight(k, grade) > 0).ToArray();

    // The second number of a dual stat: the slot of the main number gives it (this needs the main numbers of one grade to be all different, which they are).
    private static int SubValue(AbilityLine line)
    {
        var def = Defs[line.Kind];
        return def.Subs![(int)line.Grade - 1][Array.IndexOf(def.Values[(int)line.Grade - 1]!, line.Value)];
    }

    // A weighted draw: the index of the item the roll lands on.
    private static int Pick(IReadOnlyList<double> weights, Random rng)
    {
        double roll = rng.NextDouble() * weights.Sum();
        for (int i = 0; i < weights.Count - 1; i++)
        {
            roll -= weights[i];
            if (roll < 0) return i;
        }
        return weights.Count - 1;
    }

    // The word of a line: by the Line Type chances of that grade, without the words in `used` (the rest share the chance again).
    internal static AbilityKind DrawKind(PotentialGrade grade, ISet<AbilityKind> used, Random rng)
    {
        var pool = Pool(grade).Where(k => !used.Contains(k)).ToArray();
        return pool[Pick(pool.Select(k => Weight(k, grade)).ToArray(), rng)];
    }

    // The number of a line: by the Line Value chances of that word at that grade.
    internal static int DrawValue(AbilityKind kind, PotentialGrade grade, Random rng)
    {
        var slots = Slots(kind, grade)!;
        return slots[Pick(slots.Select(slot => (double)slot.Pct).ToArray(), rng)].Value;
    }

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
                new() { Kind = AbilityKind.AllStats, Value = Slots(AbilityKind.AllStats, PotentialGrade.Epic)![0].Value, Grade = PotentialGrade.Epic },
                new() { Kind = AbilityKind.AllStats, Value = Slots(AbilityKind.AllStats, PotentialGrade.Rare)![0].Value, Grade = PotentialGrade.Rare },
                new() { Kind = AbilityKind.AllStats, Value = Slots(AbilityKind.AllStats, PotentialGrade.Rare)![0].Value, Grade = PotentialGrade.Rare },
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
    // the grade of its spread; each free line draws a word of its grade by the wiki's chances that no other line of this reroll has
    // (the locked lines count), then a number of the word by the wiki's chances. The characters must have been through EnsureDefaults.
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
            var kind = DrawKind(lineGrade, used, rng);
            used.Add(kind);
            lines.Add(new AbilityLine { Kind = kind, Value = DrawValue(kind, lineGrade, rng), Grade = lineGrade });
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

    // The sum of the numbers of the character's lines of one word (0 for an old save): the words with no stat record are read from here.
    public static int Total(CharaSlot chara, AbilityKind kind) => chara.AbilityLines?.Where(l => l.Kind == kind).Sum(l => l.Value) ?? 0;

    // A Medal of Honor picked up (an old save with no Honor yet starts from the default first).
    public static void AddHonor(CharaSlot chara, long points) => chara.Honor = (chara.Honor ?? StartHonor) + points;

    // The stat records of the character's lines (none for an old save before the defaults are filled), each in the bucket of its Def row:
    // the attributes, ATT and Magic ATT are final fixed values like the Hyper Stats; Max HP / MP are fixed (FLAT) or percent (PERCENT); the
    // damage words (Boss, normal monsters, Abnormal Status), Critical Rate, Buff Duration, Cooldown Skip and Attack Speed (+1 stage) add to
    // their key (FLAT). An AP conversion gives floor((the stat's AP) x number / 100), the AP being the stat minus the 4 it starts with. A dual stat gives two records, the second stat with the smaller number. ATT / Magic ATT +1 every X levels give floor(level / X)
    // (read again every time the stats are, so a level up changes it).
    public static IEnumerable<StatModifier> Modifiers(CharaSlot chara)
    {
        if (chara.AbilityLines is not { } lines) yield break;
        foreach (var line in lines)
        {
            var def = Defs[line.Kind];
            foreach (var key in def.Keys)
                yield return new(key, def.Type, def.PerLevel ? chara.Level / line.Value : def.ApFrom is { } from ? (Progression.StatValue(chara, from) - BaseStat) * line.Value / 100 : line.Value, StatSource.InnerAbility, "Inner Ability");
            if (def.SubKey is { } sub)
                yield return new(sub, def.Type, SubValue(line), StatSource.InnerAbility, "Inner Ability");
        }
    }
}
