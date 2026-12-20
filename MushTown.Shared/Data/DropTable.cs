namespace MushTown.Shared;

// One mob's live drop table (S9): thin object over the def row (same
// shape as SkillCost). Roll pays the meso pile plus each
// paying item; the world places them (VR clamp + landing + ids stay
// server-side with the other bookkeeping).
public sealed class DropTable : Component
{
    public DropData Def { get; }
    public DropTable(DropData def) { Def = def; } // dumb ctor

    // One kill's payouts, in table order: (kind, item id, count, meso amount).
    // The world lays them out as one row; the roll only decides what pays.
    public List<(int kind, int id, int count, long amount)> Roll(Random rng, decimal mesoFactor = 1m, double dropFactor = 1, int expRate = 1)
    {
        var list = new List<(int kind, int id, int count, long amount)>();
        long span = Def.MesoMax - Def.MesoMin + 1;
        long amount = Def.MesoMin + (span <= int.MaxValue
            ? rng.Next((int)span)
            : rng.NextInt64(span));
        list.Add((DropKind.Mesos, 0, 1, RewardStats.Amount(amount * mesoFactor)));
        foreach (var d in Def.Items)
        {
            double factor = d.Item == ItemData.Nodestone ? expRate : dropFactor;
            // The user's drop rule (2026-12-19): chance x multiplier, every whole 100% is a sure drop, the remainder rolls one
            // more at its chance. Decimal keeps the shares exact (0.29 x 100 is 29, not 28.999...). A paid drop rolls its Times
            // range like any other.
            decimal chance = (decimal)d.Chance * (decimal)factor;
            int pays = chance >= 1m ? (int)decimal.Floor(chance) : 0;
            decimal rest = chance - pays;
            if (rest > 0m && rng.NextDouble() < (double)rest) pays++;
            for (int n = 0; n < pays; n++)
            {
                int times = d.TimesMax > d.Times ? rng.Next(d.Times, d.TimesMax + 1) : d.Times; // no random number is spent on a row with a fixed number of drops
                for (int i = 0; i < times; i++) list.Add((DropKind.Item, d.Item, d.Count, 0));
            }
        }
        return list;
    }
}
