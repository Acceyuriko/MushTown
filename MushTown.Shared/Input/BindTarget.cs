namespace MushTown.Shared;

// What a key can be bound to: a UI action, a skill, an item or a macro.
public enum BindKind
{
    Ui,
    Skill,
    Item,
    Macro,
}

public readonly record struct BindTarget(BindKind Kind, int Id)
{
    public static BindTarget Ui(HotkeyAction action) => new(BindKind.Ui, (int)action);

    public bool IsUi(HotkeyAction action) => Kind == BindKind.Ui && Id == (int)action;

    // "Inventory", "Skill:2101004", "Item:2000000" or "Macro:2". Only the exact enum
    // names parse: a numeric string is not an action.
    public static bool TryParse(string text, out BindTarget target)
    {
        target = default;
        if (text.StartsWith("Skill:", StringComparison.Ordinal))
        {
            if (!int.TryParse(text.AsSpan(6), out int skill)) return false;
            target = new(BindKind.Skill, skill);
            return true;
        }
        if (text.StartsWith("Item:", StringComparison.Ordinal))
        {
            if (!int.TryParse(text.AsSpan(5), out int item)) return false;
            target = new(BindKind.Item, item);
            return true;
        }
        if (text.StartsWith("Macro:", StringComparison.Ordinal))
        {
            if (!int.TryParse(text.AsSpan(6), out int macro)) return false;
            target = new(BindKind.Macro, macro);
            return true;
        }
        if (!Enum.TryParse<HotkeyAction>(text, out var action) || Enum.GetName(action) != text) return false;
        target = Ui(action);
        return true;
    }
}
