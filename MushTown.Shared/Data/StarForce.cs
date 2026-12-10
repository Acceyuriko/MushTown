using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// What one star of Star Force adds to a piece, summed over the stars it already has. Every number is a total of the
// increments, not a per-star value. MainStat is added to STR, DEX, INT and LUK all (the star page's six-row table shows
// the four equal); Defense is a flat count of defense points (section 3.13), never a percent. Attack and MagicAttack are
// separate numbers (.dsh/research/starforce-attack-attribution.md).
public readonly record struct StarForceGain(int MainStat, int Attack, int MagicAttack, int MaxHp, int Defense);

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
        public int[] LowMain { get; set; } = Array.Empty<int>();
        public int[] LowMaxHp { get; set; } = Array.Empty<int>();
        public Dictionary<string, int[][]> Weapon { get; set; } = new();
        public Dictionary<string, int[][]> Armor { get; set; } = new();
    }

    private static readonly Stats Data = Load();

    // The piece can take stars at all: gear (not cash) whose slot is not in enhance_rules.json (the emblem and the medal). A badge can:
    // a badge with potential takes stars, so Ba is not in the table.
    public static bool CanStar(ItemData def) => def.Slot != null && !def.Cash && !EnhanceRules.NoStar(def);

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

    // The odds of the next star (level-independent), with the Sunny Sunday event on (StarForceEvent): a guaranteed star is a sure
    // success; below the cut line the destroy chance is lower and the cut part is a fail instead. Clamped to the table.
    public static StarForceStep Step(int stars)
    {
        var step = StarForceTable.Step(stars);
        if (StarForceEvent.IsGuaranteed(stars)) return step with { Success = 100, Fail = 0, Destroy = 0 };
        if (stars >= StarForceEvent.DestroyCutBelow) return step;
        double destroy = step.Destroy * (100 - StarForceEvent.DestroyCutPct) / 100;
        return step with { Fail = step.Fail + step.Destroy - destroy, Destroy = destroy };
    }

    // The base meso of one attempt (stars -> stars+1) for a piece of this requirement level (no event). Four rounds to 100 meso.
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

    // The meso one attempt really takes: the base cost with the event discount (rounded to 100 meso), plus, when Safeguard is on and
    // allowed, 200% of the base cost (not discounted: base*0.7 + base*2, section 3.11 and the event report 1.2).
    public static long Charge(int stars, int reqLevel, bool safeguard)
    {
        long cost = Cost(stars, reqLevel);
        long discounted = Discounted(cost);
        return safeguard && CanSafeguard(stars) ? discounted + cost * 2 : discounted;
    }

    // A cost with the event discount, rounded to 100 meso with .5 up, in whole numbers (see StarForceEvent.CostDiscountPct).
    public static long Discounted(long cost) => (cost * (100 - StarForceEvent.CostDiscountPct) + 5000) / 10000 * 100;

    // Safeguard is offered at 15, 16 and 17 stars (the 15->16, 16->17 and 17->18 attempts), except where the event makes the
    // attempt a sure success (it can not destroy, so the switch is off and nothing is charged for it).
    public static bool CanSafeguard(int stars) => stars is 15 or 16 or 17 && !StarForceEvent.IsGuaranteed(stars);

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

    // The stars of a glove (not Superior: this game has none) that add 1 attack and 1 magic attack on top of the table: 5, 7, 9, 11,
    // 13, 14 and 15, 7 in all (maplestorywiki Stat Tables, .dsh/research/starforce-glove-weapon-snowball.md 1.1). Unverified (未核实):
    // namu has one line "attack or magic" that may mean only one of the two is added.
    private static readonly int[] GloveBonusStars = { 5, 7, 9, 11, 13, 14, 15 };

    // The star increments a piece of this item has after `stars` stars: main stat (to the four stats), attack, magic attack,
    // MaxHP and flat defense points. Any piece that is not a weapon gets the same attack and magic attack, whatever its own
    // Atk and Mad are (a glove also gets the GloveBonusStars). A weapon gets attack only when its own Atk is not 0 and magic attack
    // only when its own Mad is not 0; each one per star below 16 is floor(currentAttack/50)+1, where the current attack is its base
    // plus the star attack of the stars before (it snowballs; the flame is not in it: Gain reads only the item and the star count, and scrolls do not exist here). A weapon at 26-30 stars
    // reads 0 because the wiki has no weapon column there (section 3.12). Defense is the section 3.13 recurrence: each
    // star adds floor(currentDefense/20)+1 flat points, and currentDefense grows from the piece's own base ItemData.Def,
    // so it snowballs. A weapon (Wp) adds none.
    public static StarForceGain Gain(ItemData item, int stars)
    {
        int n = Math.Clamp(stars, 0, MaxStarsFor(item.ReqLevel));
        int main = 0, attack = 0, magic = 0, maxHp = 0, def = 0;
        bool weapon = item.Slot == "Wp";
        bool giveAttack = !weapon || item.Atk != 0, giveMagic = !weapon || item.Mad != 0;
        int currentAttack = item.Atk, currentMagic = item.Mad;
        int[][] high = Bracket(item, weapon);
        for (int s = 1; s <= n; s++)
        {
            if (s <= 15)
            {
                main += Data.LowMain[s - 1];
                maxHp += Data.LowMaxHp[s - 1];
                if (weapon && giveAttack) { int add = currentAttack / 50 + 1; attack += add; currentAttack += add; }
                if (weapon && giveMagic) { int add = currentMagic / 50 + 1; magic += add; currentMagic += add; }
                if (item.Slot == "Gv" && Array.IndexOf(GloveBonusStars, s) >= 0) { attack++; magic++; }
            }
            else if (s - 16 < high.Length)
            {
                main += high[s - 16][0];
                if (giveAttack) attack += high[s - 16][1];
                if (giveMagic) magic += high[s - 16][1];
            }
        }
        if (!weapon)
        {
            int d = item.Def;
            for (int s = 1; s <= n; s++) d += d / 20 + 1;
            def = d - item.Def;
        }
        return new StarForceGain(main, attack, magic, maxHp, def);
    }

    // The aggregator records of a piece's star increments. The four main stats all get MainStat; attack goes to ATT and
    // magic attack to MATT, each one as its own record (see Gain for who gets which); defense is a flat count.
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
        if (g.Attack != 0) yield return new(StatKey.ATT, StatValueType.FLAT, g.Attack, StatSource.Equipment);
        if (g.MagicAttack != 0) yield return new(StatKey.MATT, StatValueType.FLAT, g.MagicAttack, StatSource.Equipment);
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
