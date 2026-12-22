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
    // Every item, the Nodestone included, rolls at dropFactor (world DropRate x the killer's Drop%):
    // the Nodestone's old EXP-rate special case is gone (T-20261222110325).
    public List<(int kind, int id, int count, long amount)> Roll(Random rng, decimal mesoFactor = 1m, double dropFactor = 1)
    {
        var list = new List<(int kind, int id, int count, long amount)>();
        long span = Def.MesoMax - Def.MesoMin + 1;
        long amount = Def.MesoMin + (span <= int.MaxValue
            ? rng.Next((int)span)
            : rng.NextInt64(span));
        list.Add((DropKind.Mesos, 0, 1, RewardStats.Amount(amount * mesoFactor)));
        foreach (var d in Def.Items)
        {
            double factor = dropFactor;
            // Every item's drop follows Copies (T-20261221002830; the user's rule of 2026-12-19). A paid drop rolls its Times
            // range like any other.
            int pays = Copies((decimal)d.Chance * (decimal)factor, rng);
            for (int n = 0; n < pays; n++)
            {
                int times = d.TimesMax > d.Times ? rng.Next(d.Times, d.TimesMax + 1) : d.Times; // no random number is spent on a row with a fixed number of drops
                for (int i = 0; i < times; i++) list.Add((DropKind.Item, d.Item, d.Count, 0));
            }
        }
        return list;
    }

    // The user's drop rule (2026-12-19), shared by every item (T-20261221002830: the Arcane Symbol too): chance x multiplier,
    // every whole 100% is a sure drop, the remainder rolls one more at its chance. Decimal keeps the shares exact (0.29 x 100 is
    // 29, not 28.999...). No cap: a chance above 100% pays more than one.
    public static int Copies(decimal chance, Random rng)
    {
        int pays = chance >= 1m ? (int)decimal.Floor(chance) : 0;
        decimal rest = chance - pays;
        if (rest > 0m && rng.NextDouble() < (double)rest) pays++;
        return pays;
    }
}
