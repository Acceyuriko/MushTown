using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// The two cubes this game offers (T-20261114000515). Glowing (the cube the ticket called Shining; GMS's old Red Cube) costs
// 12,000,000 meso and applies the new lines at once; Bright Cube (22,000,000; the keep/replace screen is T-20261208094915) applies
// them only when the player picks the AFTER card.
public enum PotentialCube { Glowing, Bright }

// The potential numbers a level 140-300 piece uses: the two-column value table of .dsh/research/gmsr-enhancement.md section
// 5.8 (potential.json), the three lines of section 5.11, the cube prices of section 5.10, and the grade-up chances of
// .dsh/research/gms-cube-rates.md (a census of GMS Reboot players, 2015-2019, before v239; GMS has no official rate page and
// no pity). A line is points (FLAT) or a percent (PERCENT) of one stat key; its Tier is its grade (1 = Rare .. 4 =
// Legendary), which is the badge the window draws. Pure: the client rolls locally (the ticket's decision, like Star Force and
// the flame) and the tests fix the Random.
public static class Potential
{
    private sealed class CubeRow
    {
        public long Price { get; set; }
        public int[] SameGradePct { get; set; } = Array.Empty<int>();
        public double[] UpgradePct { get; set; } = Array.Empty<double>();
    }

    private sealed class Data
    {
        public Dictionary<string, CubeRow> Cubes { get; set; } = new();
        public Dictionary<string, Dictionary<string, int[][]>> Bands { get; set; } = new();
    }

    private static readonly Data D = Load();

    public static long Price(PotentialCube cube) => D.Cubes[cube.ToString()].Price;

    // A gear piece takes potential unless it is a cash item (cosmetics carry none), the WZ says noPotential, or its slot takes none
    // (the medal, the pocket and the badge: EnhanceRules, with the badges that do take it named by id).
    public static bool CanRoll(ItemData def) => def.Slot != null && !def.Cash && !def.NoPotential && !EnhanceRules.NoPotential(def);

    // The cube may reroll its lines: it takes potential and the WZ does not say fixedPotential (those lines are given and stay; the
    // piece still shows them).
    public static bool CanReroll(ItemData def) => CanRoll(def) && !def.FixedPotential;

    // 140~150 uses the "140" column and 151~300 the "151" one (section 5.7: L14 = L15, L16..L20 are all the same). This game
    // only makes 140 gear, so anything below 140 uses the 140 column too, the same simplification the flame makes.
    private static string Band(int level) => level <= 150 ? "140" : "151";

    // The values one word can roll, per grade (index Rare..Legendary); an empty list means the word does not exist at that
    // grade. A word the table does not have at all is a broken data file, not an empty row (Resolve throws the same way).
    // Internal for the tests that check the report's table.
    internal static int[][] Values(int level, string kind)
    {
        string band = Band(level);
        if (!D.Bands[band].TryGetValue(kind, out var rows)) throw new InvalidDataException($"potential table {band} has no {kind}");
        return rows;
    }

    // The chance that one cube lifts this grade by one, in percent, with the always-on event (PotentialEvent).
    public static double UpgradeChance(PotentialGrade grade, PotentialCube cube) =>
        grade is PotentialGrade.None or PotentialGrade.Legendary ? 0 : D.Cubes[cube.ToString()].UpgradePct[(int)grade - 1] * PotentialEvent.UpgradeRateMultiplier;

    // Three new lines at this grade: the first at the piece's own grade, the second and third one grade lower, climbing back
    // with the cube's chance (Glowing 10% / 1%, Bright 20% / 5%; section 5.11). The caller checks that the part takes potential
    // and that the grade is not None (EquipDefaults, the window's reset); with no grade there is no line to roll.
    public static List<EnhanceLine> Roll(ItemData def, PotentialGrade grade, PotentialCube cube, Random rng)
    {
        var lines = new List<EnhanceLine>();
        for (int i = 0; i < EquipEnhance.PotentialLines; i++)
            lines.Add(Line(def, i == 0 ? grade : Lower(grade, cube, i, rng), rng));
        return lines;
    }

    // The piece's grade and lines after one cube: the rolled ones are written into the piece. Called only when the player takes
    // them: the Glowing Cube's Reset, or the Bright Cube's AFTER card on its keep/replace screen (T-20261208094915).
    public static void Apply(EquipEnhance enh, PotentialGrade grade, List<EnhanceLine> lines)
    {
        enh.Grade = grade;
        enh.Potential = lines;
    }

    // The piece's grade after one cube: the same, or one higher with the cube's chance (gms-cube-rates.md, doubled by
    // PotentialEvent). A piece with no grade starts at Rare; Legendary never climbs.
    public static PotentialGrade Upgrade(PotentialGrade grade, PotentialCube cube, Random rng)
    {
        if (grade == PotentialGrade.None) return PotentialGrade.Rare;
        if (grade == PotentialGrade.Legendary) return grade;
        return rng.NextDouble() * 100 < UpgradeChance(grade, cube) ? (PotentialGrade)((int)grade + 1) : grade;
    }

    // The 2nd and 3rd lines stay at the piece's grade with the cube's SameGradePct chance, else one grade lower. Those two
    // chances are the KMS values (10% / 1% Glowing, 20% / 5% Bright): GMS has no data for them (未核实, the user is checking),
    // so unlike the grade-up table they are not a GMS census number yet.
    private static PotentialGrade Lower(PotentialGrade grade, PotentialCube cube, int line, Random rng)
    {
        if (grade == PotentialGrade.Rare) return grade;
        int pct = D.Cubes[cube.ToString()].SameGradePct[line - 1];
        return rng.Next(100) < pct ? grade : (PotentialGrade)((int)grade - 1);
    }

    // One line: a word the grade can roll on this part, then one of the word's values for the grade.
    private static EnhanceLine Line(ItemData def, PotentialGrade grade, Random rng)
    {
        var kinds = Kinds(def).Where(id => Values(def.ReqLevel, id)[(int)grade - 1].Length > 0).ToArray();
        string kind = kinds[rng.Next(kinds.Length)];
        var values = Values(def.ReqLevel, kind)[(int)grade - 1];
        int value = values[rng.Next(values.Length)];
        var (key, type) = Resolve(kind, def, rng);
        return new EnhanceLine(key, type, value, (int)grade);
    }

    // The parts that use the attack pool: the weapon, the secondary weapon (a shield) and the emblem (the WZ gives the six attack words
    // optionType 10, shared by those three).
    private static bool UsesAttackPool(ItemData def) => def.Slot is "Wp" or "Si" or "Em";

    // The words a part can roll: section 5.9's optionType groups. Flat attack is optionType 11 (non-weapon too); attack %,
    // damage, Boss, IED and critical rate are optionType 10 (the weapon, the secondary weapon and the emblem); critical damage
    // 54 (gloves), cooldown 51 (hats). Meso and Drop are left out on purpose (user decision 2026-12-08): the global meso/drop
    // rates are their own setting (T-20261114000520), so potential does not roll them. All Stats is left out too: a line holds
    // one key (or two for a flame), so the four-stat words have no record of their own yet.
    private static List<string> Kinds(ItemData def)
    {
        var ids = new List<string> { "STAT_PCT", "STAT_FLAT", "MAXHP_PCT", "MAXMP_PCT", "MAXHP_FLAT", "ATT_FLAT" };
        if (UsesAttackPool(def)) ids.AddRange(new[] { def.Mad > def.Atk ? "MATT_PCT" : "ATT_PCT", "DAMAGE_PCT", "BOSS_PCT", "IED_PCT", "CRIT_PCT" });
        if (def.Slot == "Gv") ids.Add("CRITDMG_PCT");
        if (def.Slot == "Cp") ids.Add("CD_SEC");
        return ids;
    }

    // The stat key a word lands on and how its number is read, the way every other source of these keys writes them
    // (FamiliarBonus, WzSkillStats, SetData): Boss, Damage and Critical Rate are percentage points (FLAT); Ignore Defense is a
    // MULTIPLIER of 1 - v/100 (EquipEnhance.Modifiers turns the line's points into that factor). Critical damage and cooldown
    // are points. A flat attack line is Magic ATT, except on a weapon or shield whose attack is higher; armour and the other
    // parts give Magic ATT too (this build has only the Fire/Poison Mage). A single-stat word picks its stat at random.
    private static (StatKey Key, StatValueType Type) Resolve(string kind, ItemData def, Random rng)
    {
        bool magic = !UsesAttackPool(def) || def.Mad > def.Atk;
        StatKey stat() => new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK }[rng.Next(4)];
        return kind switch
        {
            "STAT_PCT" => (stat(), StatValueType.PERCENT),
            "STAT_FLAT" => (stat(), StatValueType.FLAT),
            "MAXHP_PCT" => (StatKey.MAX_HP, StatValueType.PERCENT),
            "MAXMP_PCT" => (StatKey.MAX_MP, StatValueType.PERCENT),
            "MAXHP_FLAT" => (StatKey.MAX_HP, StatValueType.FLAT),
            "ATT_PCT" => (StatKey.ATT_PCT, StatValueType.PERCENT),
            "MATT_PCT" => (StatKey.MATT_PCT, StatValueType.PERCENT),
            "ATT_FLAT" => (magic ? StatKey.MATT : StatKey.ATT, StatValueType.FLAT),
            "DAMAGE_PCT" => (StatKey.DAMAGE_PCT, StatValueType.FLAT),
            "BOSS_PCT" => (StatKey.BOSS_PCT, StatValueType.FLAT),
            "IED_PCT" => (StatKey.IED_PCT, StatValueType.MULTIPLIER),
            "CRIT_PCT" => (StatKey.CRIT_RATE, StatValueType.FLAT),
            "CRITDMG_PCT" => (StatKey.CRIT_DAMAGE, StatValueType.FLAT),
            "CD_SEC" => (StatKey.CDR_SECONDS, StatValueType.FLAT),
            _ => throw new InvalidDataException($"unknown potential kind {kind}"),
        };
    }

    private static Data Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("potential.json")!;
        return JsonSerializer.Deserialize<Data>(stream)!;
    }
}
