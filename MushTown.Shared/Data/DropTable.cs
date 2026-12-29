namespace MushTown.Shared;

// One mob's live drop table (S9): thin object over the def row (same
// shape as SkillCost). Roll pays the meso pile plus each
// paying item; the world places them (VR clamp + landing + ids stay
// server-side with the other bookkeeping).
public sealed class DropTable : Component
{
    public DropData Def { get; }
    public DropTable(DropData def) { Def = def; } // dumb ctor

    // One kill's payouts, in table order: (kind, item id, count, amount). Amount is the mesos of the meso pile, or the sell price of an item
    // that carries its own (a SplitPrice row), else 0. jobs is one job per player in the boss room (null on a table without room rows).
    // The world lays them out as one row; the roll only decides what pays.
    // Every table item rolls at dropFactor (world DropRate x the killer's Drop%). The Nodestone is not judged here:
    // DropKill strips any stone row and judges the level curve once (T-20261229213208).
    public List<(int kind, int id, int count, long amount)> Roll(Random rng, decimal mesoFactor = 1m, double dropFactor = 1, IReadOnlyList<int>? jobs = null)
    {
        jobs ??= Array.Empty<int>();
        var list = new List<(int kind, int id, int count, long amount)>();
        if (Def.MesoMax > 0)
        {
            long span = Def.MesoMax - Def.MesoMin + 1;
            long amount = Def.MesoMin + (span <= int.MaxValue
                ? rng.Next((int)span)
                : rng.NextInt64(span));
            list.Add((DropKind.Mesos, 0, 1, RewardStats.Amount(amount * mesoFactor)));
        }
        foreach (var d in Def.Items)
        {
            if (d.Item == ItemData.Nodestone) continue; // judged by the level curve in DropKill, never here (T-20261229213208)
            if (d.Job != 0 && !jobs.Contains(d.Job)) continue;
            if (d.OtherJobs && !jobs.Any(job => job != 0 && Def.Items.All(row => row.Job != job))) continue; // job 0 = no build from that player
            int players = d.SplitPrice > 0 ? jobs.Count : d.PerPlayer ? Math.Max(1, jobs.Count) : 1;
            for (int player = 0; player < players; player++)
            {
                long price = d.SplitPrice > 0 ? d.SplitPrice / jobs.Count : 0;
                // Every item's drop follows Copies (T-20261221002830; the user's rule of 2026-12-19).
                // Boss energy crystals (SplitPrice > 0) now scale with drop rate like other items (user 2026-12-29);
                // only IgnoreDropRate rows remain exempt. SplitPrice still splits price per player.
                bool exempt = d.IgnoreDropRate;
                decimal effChance = exempt ? (decimal)d.Chance : (decimal)d.Chance * (decimal)dropFactor;
                int pays = Copies(effChance, rng);
                for (int n = 0; n < pays; n++)
                {
                    int times = d.TimesMax > d.Times ? rng.Next(d.Times, d.TimesMax + 1) : d.Times; // no random number is spent on a row with a fixed number of drops
                    for (int i = 0; i < times; i++) list.Add((DropKind.Item, d.Item, d.Count, price));
                }
            }
        }
        return list;
    }

    // The Nodestone's 1x chance by the killed mob's level (drops/README.md): the curve only applies to level-200+ mobs
    // (below 200 it returns 0); 0.00054631 at level 200, rising linearly to twice that at 250; above 250 (the Limina
    // mobs of 260-264 included) it stays at the 250 value. Judged once per river kill by the server (MobWorld.DropKill),
    // never from a per-mob table row, so a kill cannot pay it twice.
    public static double NodestoneChance(int level) =>
        level < 200 ? 0 : 0.00054631 * (1 + (Math.Clamp(level, 200, 250) - 200) / 50.0);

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
