namespace MushTown.Shared;

// The stat modifiers of the Arcane Symbols (T-20261114000523): their ARC, and their main stat on the job's own main stat (a
// Fire/Poison Mage: INT). Both are final fixed values, so no percent touches them. Shaped like WornGear.Modifiers: the stat
// panel builds its modifiers here, and the panel and the Build then read one snapshot (T-20261114000522).
public static class SymbolStats
{
    public static IEnumerable<StatModifier> Modifiers(IReadOnlyList<ArcaneSymbolSlot> symbols, JobProfile job)
    {
        yield return new(StatKey.ARCANE_POWER, StatValueType.FLAT, ArcaneSymbol.TotalArc(symbols), StatSource.Symbol, "Arcane Symbol");
        yield return new(job.Main, StatValueType.FINAL_FLAT, ArcaneSymbol.TotalMainStat(symbols), StatSource.Symbol, "Arcane Symbol");
    }

    // The Arcane Power the combat reads (the map's Arcane Force, the touch damage): the snapshot's ARC without the worn gear's share (the totems' incARC).
    // The stat panel shows the gear's ARC; whether it counts in combat is left to the ARC system ticket.
    public static int CombatArc(StatSnapshot stats) =>
        (int)stats.IntValue(StatKey.ARCANE_POWER) - (int)stats.Modifiers.Where(m => m.Key == StatKey.ARCANE_POWER && m.Source == StatSource.Equipment).Sum(m => m.Value);
}
