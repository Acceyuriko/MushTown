namespace MushTown.Shared;

// Reward attributes ride the existing Build values in hundredths of a percentage point.
public static class RewardStats
{
    public static readonly PassiveKey MesoPct = new(0, nameof(MesoPct));
    public static readonly PassiveKey ExpPct = new(0, nameof(ExpPct));
    public static readonly PassiveKey DropPct = new(0, nameof(DropPct));

    public static IEnumerable<(PassiveKey, int)> From(StatSnapshot stats)
    {
        yield return (MesoPct, (int)Math.Round(stats.Exact(StatKey.MESO_PCT) * 100));
        yield return (ExpPct, (int)Math.Round(stats.Exact(StatKey.EXP_PCT) * 100));
        yield return (DropPct, (int)Math.Round(stats.Exact(StatKey.DROP_PCT) * 100));
    }

    public static decimal Factor(Build build, PassiveKey key) => 1m + build.Passive(key) / 10_000m;

    public static long Amount(decimal value) => (long)Math.Clamp(value, 0m, long.MaxValue);
}
