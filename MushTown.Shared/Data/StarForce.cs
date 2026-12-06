using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// What one star of Star Force adds to a piece, summed over the stars it already has. Every number is a total of the
// increments, not a per-star value. MainStat is added to STR, DEX, INT and LUK all (the star page's six-row table shows
// the four equal); Defense is a flat count of defense points (section 3.13), never a percent.
public readonly record struct StarForceGain(int MainStat, int Attack, int MaxHp, int Defense);

// What one enhancement attempt did. Safeguard turns a Destroy roll into a Fail.
public enum StarForceOutcome { Fail, Success, Destroy }

// The Star Force numbers a level 140-300 piece uses (GMS; the tables and their sources are .dsh/research/gmsr-enhancement.md
// section 3). The odds are level-independent (StarForceTable); the meso cost is the §3.4/§3.10 formula of the piece's
// requirement level; the stat increments are the data file starforce_stats.json. Pure: the server (T-20261114000513) rolls
// and spends with these; the window shows them.
public static class StarForce
{
    public const int MaxStars = StarForceTable.MaxStars;

    private sealed class Stats
    {
        public double WeaponAttackBase { get; set; }
        public int WeaponAttackFlat { get; set; }
        public int[] LowMain { get; set; } = Array.Empty<int>();
        public int[] LowMaxHp { get; set; } = Array.Empty<int>();
        public Dictionary<string, int[][]> Weapon { get; set; } = new();
        public Dictionary<string, int[][]> Armor { get; set; } = new();
    }

    private static readonly Stats Data = Load();

    // The most stars a piece can reach: 138 and up is 30. Below that the wiki's lower caps apply; this game only enhances
    // 140-300 gear, so those rows are here for completeness only.
    public static int MaxStarsFor(int reqLevel) => reqLevel switch
    {
        >= 138 => 30,
        >= 128 => 20,
        >= 118 => 15,
        >= 108 => 10,
        >= 95 => 8,
        _ => 5,
    };

    // The odds of the next star (level-independent). Clamped to the table.
    public static StarForceStep Step(int stars) => StarForceTable.Step(stars);

    // The meso one attempt costs (stars -> stars+1) for a piece of this requirement level. Four rounds to 100 meso.
    public static long Cost(int stars, int reqLevel)
    {
        int s = Math.Clamp(stars, 0, MaxStars - 1);
        double l3 = (double)reqLevel * reqLevel * reqLevel;
        double raw = s switch
        {
            <= 9 => 1000 + l3 * (s + 1) / 25,
            10 => 1000 + l3 * Pow(11) / 400,
            11 => 1000 + l3 * Pow(12) / 220,
            12 => 1000 + l3 * Pow(13) / 150,
            13 => 1000 + l3 * Pow(14) / 110,
            14 => 1000 + l3 * Pow(15) / 75,
            15 => 1000 + l3 * Pow(16) / 200,
            16 => 1000 + l3 * Pow(17) / 200,
            17 => 1000 + l3 * Pow(18) / 150,
            18 => 1000 + l3 * Pow(19) / 70,
            19 => 1000 + l3 * Pow(20) / 45,
            20 => 1000 + l3 * Pow(21) / 200,
            21 => 1000 + l3 * Pow(22) / 125,
            _ => 1000 + l3 * Pow(s + 1) / 200,
        };
        return (long)(Math.Round(raw / 100.0, MidpointRounding.AwayFromZero) * 100);
    }

    // x^2.7 of the §3.10 cost formula.
    private static double Pow(int n) => Math.Pow(n, 2.7);

    // The cost of one Safeguard attempt: the base cost times 3 (section 3.11). Safeguard is only allowed at 15-17 stars.
    public static long SafeguardCost(int stars, int reqLevel) => Cost(stars, reqLevel) * 3;

    // Safeguard is offered at 15, 16 and 17 stars (the 15->16, 16->17 and 17->18 attempts).
    public static bool CanSafeguard(int stars) => stars is 15 or 16 or 17;

    // One roll of the next star. Roll is a uniform value in [0, 1). Destroy is impossible while the step has no destroy
    // chance; Safeguard turns the destroy outcome into a fail (section 3.11).
    public static StarForceOutcome Roll(double roll, int stars, bool safeguard)
    {
        var step = Step(stars);
        double success = step.Success / 100.0;
        double fail = step.Fail / 100.0;
        if (roll < success) return StarForceOutcome.Success;
        if (roll < success + fail) return StarForceOutcome.Fail;
        return safeguard ? StarForceOutcome.Fail : StarForceOutcome.Destroy;
    }

    // The star increments a piece of this item has after `stars` stars: main stat (to the four stats), attack, MaxHP and
    // flat defense points. A weapon's attack per star below 16 is floor(baseAttack*0.02+1); a weapon at 26-30 stars
    // reads 0 because the wiki has no weapon column there (section 3.12). Defense is the section 3.13 recurrence: each
    // star adds floor(currentDefense/20)+1 flat points, and currentDefense grows from the piece's own base ItemData.Def,
    // so it snowballs. A weapon (Wp) adds none.
    public static StarForceGain Gain(ItemData item, int stars)
    {
        int n = Math.Clamp(stars, 0, MaxStarsFor(item.ReqLevel));
        int main = 0, attack = 0, maxHp = 0, def = 0;
        bool weapon = item.Slot == "Wp";
        int baseAttack = Math.Max(item.Atk, item.Mad);
        int lowWeaponAttack = (int)Math.Floor(baseAttack * Data.WeaponAttackBase + Data.WeaponAttackFlat);
        int[][] high = Bracket(item, weapon);
        for (int s = 1; s <= n; s++)
        {
            if (s <= 15)
            {
                main += Data.LowMain[s - 1];
                maxHp += Data.LowMaxHp[s - 1];
                if (weapon) attack += lowWeaponAttack;
            }
            else if (s - 16 < high.Length)
            {
                main += high[s - 16][0];
                attack += high[s - 16][1];
            }
        }
        if (!weapon)
        {
            int d = item.Def;
            for (int s = 1; s <= n; s++) d += d / 20 + 1;
            def = d - item.Def;
        }
        return new StarForceGain(main, attack, maxHp, def);
    }

    // The aggregator records of a piece's star increments. The four main stats all get MainStat; a weapon's (or a magic
    // glove's) attack is magic attack when the piece's Mad is above its Atk, else physical attack; defense is a flat count.
    public static IEnumerable<StatModifier> Modifiers(ItemData item, int stars)
    {
        var g = Gain(item, stars);
        if (g.MainStat != 0)
        {
            yield return new(StatKey.STR, StatValueType.FLAT, g.MainStat, StatSource.Equipment);
            yield return new(StatKey.DEX, StatValueType.FLAT, g.MainStat, StatSource.Equipment);
            yield return new(StatKey.INT, StatValueType.FLAT, g.MainStat, StatSource.Equipment);
            yield return new(StatKey.LUK, StatValueType.FLAT, g.MainStat, StatSource.Equipment);
        }
        if (g.MaxHp != 0) yield return new(StatKey.MAX_HP, StatValueType.FLAT, g.MaxHp, StatSource.Equipment);
        if (g.Attack != 0)
            yield return new(item.Mad > item.Atk ? StatKey.MATT : StatKey.ATT, StatValueType.FLAT, g.Attack, StatSource.Equipment);
        if (g.Defense != 0) yield return new(StatKey.DEF, StatValueType.FLAT, g.Defense, StatSource.Equipment);
    }

    private static int[][] Bracket(ItemData item, bool weapon)
    {
        string key = item.ReqLevel switch
        {
            < 150 => "138",
            < 160 => "150",
            < 200 => "160",
            _ => weapon ? "200" : item.ReqLevel >= 250 ? "250" : "200",
        };
        return (weapon ? Data.Weapon : Data.Armor)[key];
    }

    private static Stats Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("starforce_stats.json")!;
        return JsonSerializer.Deserialize<Stats>(stream)!;
    }
}
