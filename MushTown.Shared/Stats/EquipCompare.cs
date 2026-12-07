namespace MushTown.Shared;

// The numbers of a worn list: its stat snapshot and its Combat Power. The caller builds it from its own aggregation (the
// client reads the same records as the stat panel, with the worn list swapped).
public readonly record struct GearReading(StatSnapshot Stats, long CombatPower);

// What wearing a piece would change. Equipped: the piece is already worn (no change, the tip says "equipped"). Shown: the worn
// piece the new one pushes off, the one the second frame shows (an overall pushes off a top and pants: the top is shown); null
// when the slot is empty. PowerDelta and StatDelta are new minus current; StatDelta holds the keys that differ.
public sealed record EquipCompareResult(bool Equipped, EquipPiece? Shown, long PowerDelta, IReadOnlyDictionary<StatKey, double> StatDelta);

// "What if I wore this" for the equipment tooltip. Pure: it reads the worn list it is given and never changes it. The numbers
// come from `read`, which must take the same path as the stat panel (WornGear.Modifiers and the weapon's Combat Power
// correction), so the Star Force, the flame, the potential and the reference weapon are all in the difference.
public static class EquipCompare
{
    public static EquipCompareResult Of(IReadOnlyList<EquipPiece> gear, EquipPiece piece, IReadOnlyDictionary<int, ItemData> items,
        Func<IReadOnlyList<EquipPiece>, GearReading> read)
    {
        if (gear.Any(p => p.Uid == piece.Uid))
            return new EquipCompareResult(true, null, 0, new Dictionary<StatKey, double>());
        var displaced = Progression.Displaced(gear, items[piece.ItemId], items);
        var after = gear.Except(displaced).Append(piece).ToList();
        var now = read(gear);
        var then = read(after);
        var delta = new Dictionary<StatKey, double>();
        foreach (var key in StatSnapshot.AllKeys)
        {
            double d = then.Stats.Value(key) - now.Stats.Value(key);
            if (d != 0) delta[key] = d;
        }
        var shown = displaced.FirstOrDefault(p => items[p.ItemId].Slot == "Ma") ?? displaced.FirstOrDefault(); // an overall: show the top
        return new EquipCompareResult(false, shown, then.CombatPower - now.CombatPower, delta);
    }
}
