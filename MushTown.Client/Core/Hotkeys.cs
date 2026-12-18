using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The official KMS defaults: key name -> target. Ctrl/Alt are aliases of
// both sides; a combo fires on either key.
public static class KeyDefaults
{
    public static Dictionary<string, string> Table() => new()
    {
        ["S"] = "Stat",
        ["E"] = "Equip",
        ["H"] = "EnhanceEquip", // the official KMS table has no default key for it; the window needs one to open
        ["I"] = "Inventory",
        ["K"] = "Skill",
        ["Q"] = "Quest",
        ["W"] = "WorldMap",
        ["U"] = "Guide",
        ["OemPipe"] = "KeyConfig",
        ["P"] = "Party",
        ["L"] = "Menu",
        ["T"] = "Bosses", // the official Boss UI key (the game guide: 단축키 [T])
        ["LeftControl+RightControl"] = "Attack",
        ["LeftAlt+RightAlt"] = "Jump",
        ["Space"] = "Talk",
        ["Z"] = "Pickup",
    };

    // The 32 keys of the bottom strip, row by row (16 a row): the default of every preset.
    public static List<string> QuickKeys() => new()
    {
        "Q", "W", "E", "R", "D1", "D2", "D3", "D4", "D5", "D6", "D7", "D8", "D9", "D0", "U", "P",
        "A", "S", "D", "F", "LeftControl", "LeftAlt", "Z", "X", "C", "V", "I", "J", "K", "L", "M", "N",
    };
}

// The table operations, testable without a game instance.
public static class KeyBindings
{
    // A character without the presets (the old save) starts from the defaults.
    // A character saved before this ticket has no H key, so Enhance is added once
    // (KeyDefaultsFilled); nothing else in its table is touched. The flag keeps
    // that from running every frame, and an H the player removed stays removed.
    public static void Ensure(CharaSlot chara)
    {
        if (chara.KeyPresets == null)
        {
            chara.KeyPresets = new List<Dictionary<string, string>>
            {
                KeyDefaults.Table(), KeyDefaults.Table(), KeyDefaults.Table(),
            };
            chara.KeyDefaultsFilled = true;
        }
        else if (!chara.KeyDefaultsFilled)
        {
            foreach (var table in chara.KeyPresets) FillEnhanceKey(table);
            chara.KeyDefaultsFilled = true;
        }
        chara.QuickKeys ??= new List<List<string>>
        {
            KeyDefaults.QuickKeys(), KeyDefaults.QuickKeys(), KeyDefaults.QuickKeys(),
        };
    }

    // Add only the H -> EnhanceEquip binding an old save lacks: the one default this ticket adds. A table that already
    // binds Enhance or already uses H is left alone; every other binding is untouched, so nothing comes back.
    private static void FillEnhanceKey(Dictionary<string, string> table)
    {
        if (table.ContainsValue("EnhanceEquip")) return;
        if (table.Keys.Any(k => KeyDraft.Parts(k).Contains("H"))) return;
        table["H"] = "EnhanceEquip";
    }

    // The strip: the cell takes the key. A key another cell holds goes to the cell's old key
    // (the two cells swap). Esc, Enter, Tab and the arrows take no cell. Returns a new list
    // (the strip parses a list once), or the same one when nothing changes.
    public static List<string> SetQuickKey(List<string> keys, int cell, string name)
    {
        if (!InputController.TryParseKeys(name, out _)) return keys;
        int other = keys.IndexOf(name);
        if (other == cell) return keys;
        var next = new List<string>(keys);
        if (other >= 0) next[other] = keys[cell];
        next[cell] = name;
        return next;
    }

    // The default action -> key map (the key window's Default button).
    public static Dictionary<HotkeyAction, string> Defaults()
    {
        var map = UiMap(KeyDefaults.Table());
        foreach (var action in Enum.GetValues<HotkeyAction>()) map.TryAdd(action, "");
        return map;
    }

    // The UI targets of a table as action -> key.
    public static Dictionary<HotkeyAction, string> UiMap(Dictionary<string, string> table)
    {
        var map = new Dictionary<HotkeyAction, string>();
        foreach (var (key, text) in table)
            if (BindTarget.TryParse(text, out var target) && target.Kind == BindKind.Ui)
                map[(HotkeyAction)target.Id] = key;
        return map;
    }

    // The key bound to a UI action, or "".
    public static string FindKey(Dictionary<string, string> table, HotkeyAction action)
    {
        foreach (var (key, text) in table)
            if (BindTarget.TryParse(text, out var target) && target.IsUi(action)) return key;
        return "";
    }

    // Write the given actions into one table. A key (or a combo part) taken
    // here leaves the target it came from; a target left with no key goes.
    public static void Apply(Dictionary<string, string> table, Dictionary<HotkeyAction, string> map) =>
        Write(table, map.Select(kv => new KeyValuePair<string, string>(kv.Key.ToString(), kv.Value)));

    // The same for the skills and items the key window binds ("Skill:<id>" /
    // "Item:<id>" / "Macro:<n>"). They share the action table, so a key moves between them.
    public static void ApplySkills(Dictionary<string, string> table, Dictionary<int, string> skills) =>
        ApplyTargets(table, "Skill", skills);

    public static void ApplyItems(Dictionary<string, string> table, Dictionary<int, string> items) =>
        ApplyTargets(table, "Item", items);

    public static void ApplyMacros(Dictionary<string, string> table, Dictionary<int, string> macros) =>
        ApplyTargets(table, "Macro", macros);

    private static void ApplyTargets(Dictionary<string, string> table, string kind, Dictionary<int, string> targets) =>
        Write(table, targets.Select(kv => new KeyValuePair<string, string>($"{kind}:{kv.Key}", kv.Value)));

    // Does a binding already carry this key? Writing it again would drop the
    // other half of a combo, so a drop on the key it came from changes nothing.
    public static bool HasPart(string keys, string key) => KeyDraft.HasPart(keys, key);

    // A quick slot's target is gone: the whole binding goes, combo or not.
    public static void ClearTarget(Dictionary<string, string> table, BindTarget target)
    {
        foreach (var (key, text) in table.ToList())
            if (BindTarget.TryParse(text, out var bound) && bound == target) table.Remove(key);
    }

    private static void Write(Dictionary<string, string> table, IEnumerable<KeyValuePair<string, string>> targets)
    {
        foreach (var (target, key) in targets)
        {
            foreach (string old in table.Where(kv => kv.Value == target).Select(kv => kv.Key).ToList())
                table.Remove(old);
            if (key == "") continue;
            foreach (string part in key.Split('+', StringSplitOptions.RemoveEmptyEntries))
                RemoveKeyPart(table, part);
            table[key] = target;
        }
    }

    // Take one key out of every entry (a combo loses the part; an empty
    // combo goes). "LeftControl" also leaves "LeftControl+RightControl"
    // as just "RightControl". A shortened key that is already taken means
    // the table was invalid (two targets on one key); the last write wins.
    private static void RemoveKeyPart(Dictionary<string, string> table, string part)
    {
        foreach (var (key, target) in table.ToList())
        {
            var parts = key.Split('+', StringSplitOptions.RemoveEmptyEntries);
            if (!parts.Contains(part)) continue;
            var left = parts.Where(p => p != part).ToArray();
            table.Remove(key);
            if (left.Length > 0) table[string.Join('+', left)] = target;
        }
    }
}

public partial class MushTownGame
{
    // The live table when there is no character (--host/--join): read by
    // the HUD every frame, so it is built once and never written.
    private static readonly Dictionary<string, string> DefaultKeys = KeyDefaults.Table();
    private bool _keysDirty; // the key window wrote a preset mid-frame

    // The key window's Save/Apply rebuilds the input table at the next
    // Update, before Poll, so the rest of this frame still uses the old one.
    private void InstallPendingKeys()
    {
        if (!_keysDirty) return;
        _keysDirty = false;
        InstallInput();
    }

    public int ActivePreset
    {
        get
        {
            var chara = Chara;
            return chara == null ? 0 : chara.ActivePreset;
        }
    }

    private Dictionary<string, string> LiveKeys
    {
        get
        {
            var chara = Chara;
            if (chara == null) return DefaultKeys;
            KeyBindings.Ensure(chara);
            return chara.KeyPresets![chara.ActivePreset];
        }
    }

    private void InstallInput() => _hud.Input.Install(LiveKeys);

    public string HotkeyKey(HotkeyAction action) => KeyBindings.FindKey(LiveKeys, action);

    // What a click picked up: one action, skill, item or macro target. It rides the
    // mouse until a click drops it on a key, a quick slot cell or the action
    // pool; Esc or a right click throws it away and changes nothing. Nothing
    // comes up while the inventory hand holds a piece: one thing at a time.
    // Not the mouse button (InputController.Held is that): this is the piece a
    // click picked up.
    public BindTarget? Held { get; private set; }
    public bool Holding => Held != null;
    private bool _heldFromSlot; // the quick slot a click picked the target from

    public void Hold(BindTarget target, bool fromSlot = false)
    {
        if (!_hand.Empty) return;
        Held = target;
        _heldFromSlot = fromSlot;
    }

    public void ClearHeld()
    {
        Held = null;
        _heldFromSlot = false;
        _heldMacroSlot = null;
        ClearWornHand();
    }

    // The icon art of a skill id, or "" when it is not a skill of this
    // character (the key window draws the skill the draft put on a key).
    internal string SkillIconTex(int id) => _wzSkills.TryGetValue(id, out var wz) ? wz.Icon : "";

    // One preset as an action -> key map (the key window). No character
    // (--host/--join) shows the defaults, like the live table.
    public Dictionary<HotkeyAction, string> HotkeyPreset(int slot)
    {
        var chara = Chara;
        if (chara == null) return KeyBindings.Defaults();
        KeyBindings.Ensure(chara);
        return KeyBindings.UiMap(chara.KeyPresets![slot]);
    }

    // The skills or items a preset binds, read back as id -> key (the key
    // window's draft).
    public Dictionary<int, string> HotkeySkills(int slot) => HotkeyTargets(slot, BindKind.Skill);
    public Dictionary<int, string> HotkeyItems(int slot) => HotkeyTargets(slot, BindKind.Item);
    public Dictionary<int, string> HotkeyMacros(int slot) => HotkeyTargets(slot, BindKind.Macro);

    private Dictionary<int, string> HotkeyTargets(int slot, BindKind kind)
    {
        var map = new Dictionary<int, string>();
        var chara = Chara;
        if (chara == null) return map;
        KeyBindings.Ensure(chara);
        foreach (var (key, text) in chara.KeyPresets![slot])
            if (BindTarget.TryParse(text, out var target) && target.Kind == kind)
                map[target.Id] = key;
        return map;
    }

    // The 32 strip keys of one preset (a copy: the key window's draft).
    public List<string> HotkeyQuickKeys(int slot)
    {
        var chara = Chara;
        if (chara == null) return KeyDefaults.QuickKeys();
        KeyBindings.Ensure(chara);
        return new List<string>(chara.QuickKeys![slot]);
    }

    // Write the given actions, skills, items and macros into one preset; the strip keys too when given
    // (a drop on a cell leaves them alone).
    public void SaveHotkeyPreset(int slot, Dictionary<HotkeyAction, string> map,
        Dictionary<int, string> skills, Dictionary<int, string> items, Dictionary<int, string> macros,
        List<string>? quickKeys = null)
    {
        var chara = Chara!; // the key window hides Save/Copy without a character
        KeyBindings.Ensure(chara);
        var table = chara.KeyPresets![slot];
        KeyBindings.Apply(table, map);
        KeyBindings.ApplySkills(table, skills);
        KeyBindings.ApplyItems(table, items);
        KeyBindings.ApplyMacros(table, macros);
        if (quickKeys != null) chara.QuickKeys![slot] = new List<string>(quickKeys); // a new list: the strip parses it again (the live and the saved list are never one object)
        if (slot == chara.ActivePreset) _keysDirty = true;
        SaveChara();
    }

    // A drop on a quick slot cell while the key window is closed: the key binds
    // now. The caller checked that there is a character to write. The strip
    // reads the live table, so the new binding shows on the next frame, when
    // InstallPendingKeys runs before Poll (never mid-click).
    public void BindLive(Keys key, BindTarget target)
    {
        var chara = Chara!;
        if (_hud.Input.TargetOf(key) == target) return; // already on that key: a combo keeps both parts
        string name = key.ToString();
        if (target.Kind == BindKind.Skill)
            SaveHotkeyPreset(chara.ActivePreset, new(), new() { [target.Id] = name }, new(), new());
        else if (target.Kind == BindKind.Item)
            SaveHotkeyPreset(chara.ActivePreset, new(), new(), new() { [target.Id] = name }, new());
        else if (target.Kind == BindKind.Macro)
            SaveHotkeyPreset(chara.ActivePreset, new(), new(), new(), new() { [target.Id] = name });
        else
            SaveHotkeyPreset(chara.ActivePreset, new() { [(HotkeyAction)target.Id] = name }, new(), new(), new());
    }

    // Copy: the source preset covers the picked one whole (skills and items
    // come along). The live table follows when the picked one is active.
    public void CopyHotkeyPreset(int from, int to)
    {
        var chara = Chara!; // the key window hides Copy without a character
        KeyBindings.Ensure(chara);
        chara.KeyPresets![to] = new Dictionary<string, string>(chara.KeyPresets[from]);
        chara.QuickKeys![to] = new List<string>(chara.QuickKeys[from]);
        if (to == chara.ActivePreset) _keysDirty = true;
        SaveChara();
    }

    public void SetActivePreset(int slot)
    {
        var chara = Chara!; // the key window hides Apply without a character
        KeyBindings.Ensure(chara);
        chara.ActivePreset = slot;
        _keysDirty = true;
        SaveChara();
    }
}
