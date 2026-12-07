using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// The two flames this game offers (T-20261114000514). Powerful is the NPC-sold red flame (WZ 2048716, 9,500,000 meso);
// Eternal is the rainbow one the NPC does not sell, so its 18,000,000 is the user's own number (2026-12-06). The price is
// what one reroll spends.
public enum RebirthFlame { Powerful, Eternal }

// The flame (Bonus Stats) numbers a level 140-300 piece uses: the T1..T7 tables of .dsh/research/gmsr-enhancement.md
// sections 4.5 and 4.6 (flame.json) and the pure roll of one piece. A line adds points (FLAT) to its key; a double stat
// adds the same value to a second key (EnhanceLine.Key2). A weapon line adds the weapon's base attack times
// (coefficient - 1). Pure: the client rolls locally (the ticket's decision, like Star Force and VMatrix) and the tests fix
// the Random.
public static class Flame
{
    public const int MaxLines = 4;

    public static long Price(RebirthFlame flame) => flame == RebirthFlame.Powerful ? 9_500_000L : 18_000_000L;

    private sealed class WeaponRow
    {
        public double[] Normal { get; set; } = Array.Empty<double>();
        public double[] Advantaged { get; set; } = Array.Empty<double>();
    }

    private sealed class FixedRow
    {
        public int[] Attack { get; set; } = Array.Empty<int>();
    }

    private sealed class Data
    {
        public Dictionary<string, int[]> Single { get; set; } = new();
        public Dictionary<string, int[]> Double { get; set; } = new();
        public Dictionary<string, int> MaxHp { get; set; } = new();
        public Dictionary<string, WeaponRow> Weapon { get; set; } = new();
        public FixedRow Fixed { get; set; } = new();
    }

    private static readonly Data D = Load();

    // 140..159 / 160..179 / 180..199 / 200..229 / 230+ (sections 4.2 and 4.5).
    private static string SingleBand(int level) =>
        level >= 230 ? "230" : level >= 200 ? "200" : level >= 180 ? "180" : level >= 160 ? "160" : "140";

    // 120..159 / 160..199 / 200..249 / 250+.
    private static string DoubleBand(int level) =>
        level >= 250 ? "250" : level >= 200 ? "200" : level >= 160 ? "160" : "120";

    // Max HP is per ten levels, 140..149 through 250+, Tn = T1 x n.
    private static string HpBand(int level) => Math.Clamp(level / 10 * 10, 140, 250).ToString();

    // Weapon coefficients: 140..159 / 160..199 / 200..249 / 250+ (section 4.6).
    private static string WeaponBand(int level) =>
        level >= 250 ? "250" : level >= 200 ? "200" : level >= 160 ? "160" : "140";

    // One single stat's (or Defense's) value at this tier, the tier being 1..7.
    public static int SingleStat(int level, int tier) => D.Single[SingleBand(level)][tier - 1];

    public static int DoubleStat(int level, int tier) => D.Double[DoubleBand(level)][tier - 1];

    public static int MaxHp(int level, int tier) => D.MaxHp[HpBand(level)] * tier;

    // The multiplier of a weapon's base attack at this tier: Normal rows hold T1..T5, Advantaged rows hold T3..T7.
    public static double WeaponCoefficient(int level, int tier, bool advantaged)
    {
        var row = D.Weapon[WeaponBand(level)];
        return advantaged ? row.Advantaged[tier - 3] : row.Normal[tier - 1];
    }

    // The flat non-weapon attack / magic attack value at this tier (1..7).
    public static int AttackStat(int tier) => D.Fixed.Attack[tier - 1];

    // A weapon flame's actual number: the base attack times (coefficient - 1), floored.
    public static int WeaponAttack(int level, int tier, int baseAttack, bool advantaged) =>
        (int)Math.Floor(baseAttack * (WeaponCoefficient(level, tier, advantaged) - 1));

    private static readonly StatKey[] SingleKeys = { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK };
    private static readonly (StatKey A, StatKey B)[] DoubleKeys =
    {
        (StatKey.STR, StatKey.DEX), (StatKey.STR, StatKey.INT), (StatKey.STR, StatKey.LUK),
        (StatKey.DEX, StatKey.INT), (StatKey.DEX, StatKey.LUK), (StatKey.INT, StatKey.LUK),
    };

    // The parts a flame can not sit on (section 4.10): a sub-weapon (shield Si), badge (Ba), medal (Me), ring (Ri),
    // shoulder (Sh). Such pieces exist in the exported data (an Arcane Umbra Knight Shoulder, a Spiegelmann badge, and
    // so on), and CanEnhancePiece lets any non-cash equip into the window, so CanFlame is what stops an illegal flame.
    private static readonly string[] NoFlameSlots = { "Si", "Ba", "Me", "Ri", "Sh" };

    public static bool CanFlame(ItemData item) =>
        item.Slot != null && !item.Cash && Array.IndexOf(NoFlameSlots, item.Slot) < 0;

    // Rolls the four flame lines of one piece (the ticket's 4-line maximum; the piece's own level, base attack and Flame
    // Advantaged flag decide the numbers). Stat kinds are drawn without repeats (a single and a double of the same stat may
    // both appear); the official per-stat weights are not in the report, so the kind is uniform. Each line's tier is rolled
    // from the flame's weights (section 4.8), +2 for a Flame Advantaged piece.
    public static List<EnhanceLine> RollFlame(ItemData item, RebirthFlame flame, Random rng)
    {
        int level = item.ReqLevel;
        bool weapon = item.Slot == "Wp";
        var kinds = new List<Func<int, EnhanceLine>>();
        foreach (var key in SingleKeys) kinds.Add(tier => new EnhanceLine(key, StatValueType.FLAT, SingleStat(level, tier), tier));
        foreach (var (a, b) in DoubleKeys) kinds.Add(tier => new EnhanceLine(a, StatValueType.FLAT, DoubleStat(level, tier), tier, b));
        kinds.Add(tier => new EnhanceLine(StatKey.MAX_HP, StatValueType.FLAT, MaxHp(level, tier), tier));
        if (weapon)
        {
            bool magic = item.Mad >= item.Atk;
            int baseAttack = magic ? item.Mad : item.Atk;
            StatKey key = magic ? StatKey.MATT : StatKey.ATT;
            kinds.Add(tier => new EnhanceLine(key, StatValueType.FLAT, WeaponAttack(level, tier, baseAttack, item.FlameAdvantaged), tier));
        }
        else
        {
            kinds.Add(tier => new EnhanceLine(StatKey.DEF, StatValueType.FLAT, SingleStat(level, tier), tier));
            // This game only has the Fire/Poison mage, so a non-weapon flame gives Magic ATT. When a physical job arrives,
            // pick ATT or MATT by the job here.
            kinds.Add(tier => new EnhanceLine(StatKey.MATT, StatValueType.FLAT, AttackStat(tier), tier));
        }
        var lines = new List<EnhanceLine>();
        foreach (var kind in kinds.OrderBy(_ => rng.Next()).Take(MaxLines))
            lines.Add(kind(Tier(flame, item.FlameAdvantaged, rng)));
        return lines;
    }

    // A flame's set tier (1..5) drawn by its weights (section 4.8), then +2 when the piece is Flame Advantaged (so a Boss
    // piece reads T3..T7). Powerful's 5th weight is 0, so it never passes T4 (T6 on a Boss piece).
    private static int Tier(RebirthFlame flame, bool advantaged, Random rng)
    {
        int[] weights = flame == RebirthFlame.Powerful ? new[] { 20, 30, 36, 14, 0 } : new[] { 0, 29, 45, 25, 1 };
        int total = weights.Sum();
        int roll = rng.Next(total);
        int set = 1;
        for (int i = 0; i < weights.Length; i++)
        {
            if (roll < weights[i]) { set = i + 1; break; }
            roll -= weights[i];
        }
        return set + (advantaged ? 2 : 0);
    }

    private static Data Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("flame.json")!;
        return JsonSerializer.Deserialize<Data>(stream)!;
    }
}
