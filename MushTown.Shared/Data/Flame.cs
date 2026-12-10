using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// The two flames this game offers (T-20261208094042). Eternal is the rainbow one (WZ 2048717) and Black is the Black Rebirth Flame (WZ 2048753; two more
// items carry the same name, 2048755 and 2048767). Both roll the same tiers (the WZ exGradeWeight of the items is the same, so RollFlame has no flame
// argument); the Black one will only differ in the keep/replace choice, which is not here yet (T-20261208095253). Neither has an NPC price: 12,000,000
// and 22,000,000 are the user's own numbers (2026-12-08), the prices of the Glowing and Bright Cubes (Potential.Price). The price is what one reroll
// spends. The red flame was taken out the same day.
public enum RebirthFlame { Eternal, Black }

// The flame (Bonus Stats) numbers a level 140-300 piece uses: the T1..T7 tables of .dsh/research/gmsr-enhancement.md
// sections 4.5 and 4.6 (flame.json) and the pure roll of one piece. A line is points (FLAT) of its key, or percent points (PERCENT: All Stats, Speed
// and Jump); Boss Damage and Damage are FLAT percent points of the damage bucket. A double stat adds the same value to a second key
// (EnhanceLine.Key2). A weapon's attack line adds the weapon's base attack times (coefficient - 1), and a weapon rolls only the attack kinds it has
// (a weapon with no base Magic ATT has no Magic ATT line). Pure: the client rolls locally (the ticket's decision, like Star Force and VMatrix) and the tests fix
// the Random.
public static class Flame
{
    public const int MaxLines = 4;

    public static long Price(RebirthFlame flame) => flame == RebirthFlame.Eternal ? 12_000_000L : 22_000_000L;

    private sealed class WeaponRow
    {
        public double[] Normal { get; set; } = Array.Empty<double>();
        public double[] Advantaged { get; set; } = Array.Empty<double>();
    }

    private sealed class FixedRow
    {
        public int[] Attack { get; set; } = Array.Empty<int>();
        public int[] AllStats { get; set; } = Array.Empty<int>();
        public int[] Boss { get; set; } = Array.Empty<int>();
        public int[] Damage { get; set; } = Array.Empty<int>();
        public int[] Speed { get; set; } = Array.Empty<int>();
        public int[] Jump { get; set; } = Array.Empty<int>();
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

    // Max MP has the same table as Max HP.
    public static int MaxMp(int level, int tier) => MaxHp(level, tier);

    // The multiplier of a weapon's base attack at this tier: Normal rows hold T1..T5, Advantaged rows hold T3..T7.
    public static double WeaponCoefficient(int level, int tier, bool advantaged)
    {
        var row = D.Weapon[WeaponBand(level)];
        return advantaged ? row.Advantaged[tier - 3] : row.Normal[tier - 1];
    }

    // The flat non-weapon attack / magic attack value at this tier (1..7).
    public static int AttackStat(int tier) => D.Fixed.Attack[tier - 1];

    // The percent lines do not change with the level: All Stats T x 1%, Boss Damage T x 2% (weapon), Damage T x 1% (weapon), Speed and Jump T x 1 (not a weapon).
    public static int AllStatsPct(int tier) => D.Fixed.AllStats[tier - 1];

    public static int BossPct(int tier) => D.Fixed.Boss[tier - 1];

    public static int DamagePct(int tier) => D.Fixed.Damage[tier - 1];

    public static int SpeedPct(int tier) => D.Fixed.Speed[tier - 1];

    public static int JumpPct(int tier) => D.Fixed.Jump[tier - 1];

    // A weapon flame's actual number: the base attack times (coefficient - 1), floored.
    public static int WeaponAttack(int level, int tier, int baseAttack, bool advantaged) =>
        (int)Math.Floor(baseAttack * (WeaponCoefficient(level, tier, advantaged) - 1));

    private static readonly StatKey[] SingleKeys = { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK };
    private static readonly (StatKey A, StatKey B)[] DoubleKeys =
    {
        (StatKey.STR, StatKey.DEX), (StatKey.STR, StatKey.INT), (StatKey.STR, StatKey.LUK),
        (StatKey.DEX, StatKey.INT), (StatKey.DEX, StatKey.LUK), (StatKey.INT, StatKey.LUK),
    };

    // The parts a flame can not sit on (section 4.10, and the emblem and heart): the slots of enhance_rules.json (EnhanceRules). Such
    // pieces exist in the exported data (an Arcane Umbra Knight Shoulder, a Spiegelmann badge, and so on), and CanEnhancePiece lets any
    // non-cash equip into the window, so CanFlame is what stops an illegal flame.
    public static bool CanFlame(ItemData item) =>
        item.Slot != null && !item.Cash && !EnhanceRules.NoFlame(item);

    // The kinds of line one piece can roll, each a maker from the tier to the line (18 for a weapon and 18 for any other piece; the official 19th, the Required
    // Level reduction, is not in this game). A weapon: STR, DEX, INT, LUK, the six doubles, Max HP, Max MP, Defense, Attack, Magic ATT (each only when the weapon has that base attack, so a one-attack weapon has 17), Boss Damage (level 90
    // and up), Damage, All Stats. Any other piece: the same first twelve kinds with its own Attack and Magic ATT (level 60 and up), then Speed, Jump and All Stats
    // (level 70 and up). The line types are what the tooltip and the aggregator read: Boss Damage and Damage are FLAT (points of the damage bucket), All Stats, Speed
    // and Jump are PERCENT, Max MP is FLAT.
    public static List<Func<int, EnhanceLine>> Candidates(ItemData item)
    {
        int level = item.ReqLevel;
        bool weapon = item.Slot == "Wp";
        var kinds = new List<Func<int, EnhanceLine>>();
        foreach (var key in SingleKeys) kinds.Add(tier => new EnhanceLine(key, StatValueType.FLAT, SingleStat(level, tier), tier));
        foreach (var (a, b) in DoubleKeys) kinds.Add(tier => new EnhanceLine(a, StatValueType.FLAT, DoubleStat(level, tier), tier, b));
        kinds.Add(tier => new EnhanceLine(StatKey.MAX_HP, StatValueType.FLAT, MaxHp(level, tier), tier));
        kinds.Add(tier => new EnhanceLine(StatKey.MAX_MP, StatValueType.FLAT, MaxMp(level, tier), tier));
        kinds.Add(tier => new EnhanceLine(StatKey.DEF, StatValueType.FLAT, SingleStat(level, tier), tier));
        if (weapon)
        {
            if (item.Atk > 0) kinds.Add(tier => new EnhanceLine(StatKey.ATT, StatValueType.FLAT, WeaponAttack(level, tier, item.Atk, item.FlameAdvantaged), tier));
            if (item.Mad > 0) kinds.Add(tier => new EnhanceLine(StatKey.MATT, StatValueType.FLAT, WeaponAttack(level, tier, item.Mad, item.FlameAdvantaged), tier));
            if (level >= 90) kinds.Add(tier => new EnhanceLine(StatKey.BOSS_PCT, StatValueType.FLAT, BossPct(tier), tier));
            kinds.Add(tier => new EnhanceLine(StatKey.DAMAGE_PCT, StatValueType.FLAT, DamagePct(tier), tier));
            kinds.Add(tier => new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, AllStatsPct(tier), tier));
        }
        else
        {
            if (level >= 60)
            {
                kinds.Add(tier => new EnhanceLine(StatKey.ATT, StatValueType.FLAT, AttackStat(tier), tier));
                kinds.Add(tier => new EnhanceLine(StatKey.MATT, StatValueType.FLAT, AttackStat(tier), tier));
            }
            kinds.Add(tier => new EnhanceLine(StatKey.SPEED, StatValueType.PERCENT, SpeedPct(tier), tier));
            kinds.Add(tier => new EnhanceLine(StatKey.JUMP, StatValueType.PERCENT, JumpPct(tier), tier));
            if (level >= 70) kinds.Add(tier => new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, AllStatsPct(tier), tier));
        }
        return kinds;
    }

    // Rolls the four flame lines of one piece (the ticket's 4-line maximum; the piece's own level, base attack and Flame
    // Advantaged flag decide the numbers). Kinds are drawn without repeats from Candidates (a single and a double of the same stat may
    // both appear); the official KMS page gives every kind the same chance, so the kind is uniform. Each line's tier is rolled
    // from the flame's weights (section 4.8), +2 for a Flame Advantaged piece.
    public static List<EnhanceLine> RollFlame(ItemData item, Random rng)
    {
        var lines = new List<EnhanceLine>();
        foreach (var kind in Candidates(item).OrderBy(_ => rng.Next()).Take(MaxLines))
            lines.Add(kind(Tier(item.FlameAdvantaged, rng)));
        return lines;
    }

    // The set tier (1..5) of a line, drawn by the weights of both flames (section 4.8: T2..T5), then +2 when the piece is Flame Advantaged (so a Boss
    // piece reads T4..T7).
    private static readonly int[] TierWeights = { 0, 29, 45, 25, 1 };

    private static int Tier(bool advantaged, Random rng)
    {
        int total = TierWeights.Sum();
        int roll = rng.Next(total);
        int set = 1;
        for (int i = 0; i < TierWeights.Length; i++)
        {
            if (roll < TierWeights[i]) { set = i + 1; break; }
            roll -= TierWeights[i];
        }
        return set + (advantaged ? 2 : 0);
    }

    private static Data Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("flame.json")!;
        return JsonSerializer.Deserialize<Data>(stream)!;
    }
}
