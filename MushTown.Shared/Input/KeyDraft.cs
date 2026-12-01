namespace MushTown.Shared;

// The pending key bindings of the key window: what the player has dropped on the keys but not saved yet. The rules (a key never
// holds two targets, a combo is two keys, a drop on the pool unbinds) are here; the window only draws the draft and passes the clicks.
// Actions holds the pool actions (the ones with an icon); Skills, Items and Macros hold the targets that the other windows
// dropped (id -> key). A binding is one key or a combo "I+K" (either key fires it).
public sealed class KeyDraft
{
    public readonly Dictionary<HotkeyAction, string> Actions = new();
    public readonly Dictionary<int, string> Skills = new();
    public readonly Dictionary<int, string> Items = new();
    public readonly Dictionary<int, string> Macros = new();

    // The 32 strip keys of the picked preset; every change makes a new list (the strip parses a list once).
    public List<string> Quick = new();

    // Key -> what sits on it, built by Rebuild: the key caps read it every frame, and walking the draft for each of
    // the 73 keys would split a string 73 times a frame for every action.
    private readonly Dictionary<string, HotkeyAction> _keyAction = new();
    private readonly Dictionary<string, BindTarget> _keyTyped = new(); // skills, items and macros

    // The keys of a binding: one key, or the two of a combo.
    public static string[] Parts(string keys) => keys.Split('+', StringSplitOptions.RemoveEmptyEntries);

    // Does a binding already carry this key? Writing it again would drop the
    // other half of a combo, so a drop on the key it came from changes nothing.
    public static bool HasPart(string keys, string key) => Parts(keys).Contains(key);

    public string[] Keys(HotkeyAction action) => Parts(Actions.GetValueOrDefault(action, ""));

    // The pool actions, read back from a preset (an action it does not bind gets ""), and the targets of the other windows.
    public void Load(IEnumerable<HotkeyAction> pool, Dictionary<HotkeyAction, string> preset,
        Dictionary<int, string> skills, Dictionary<int, string> items, Dictionary<int, string> macros, List<string> quick)
    {
        Actions.Clear();
        foreach (var action in pool) Actions[action] = preset.GetValueOrDefault(action, "");
        Skills.Clear();
        foreach (var (id, key) in skills) Skills[id] = key;
        Items.Clear();
        foreach (var (id, key) in items) Items[id] = key;
        Macros.Clear();
        foreach (var (id, key) in macros) Macros[id] = key;
        Quick = quick;
    }

    // The window closed: the unsaved changes go away (the strip keys stay).
    public void Clear()
    {
        Actions.Clear();
        Skills.Clear();
        Items.Clear();
        Macros.Clear();
    }

    // The defaults come back for the pool actions. The defaults have no skill, item or macro keys. Blank every skill, item and macro
    // the draft knows instead of dropping them: Save writes the blank out,
    // so a saved preset really loses them.
    public void ResetActions(IEnumerable<HotkeyAction> pool, Dictionary<HotkeyAction, string> defaults)
    {
        Actions.Clear();
        foreach (var id in Skills.Keys.ToList()) Skills[id] = "";
        foreach (var id in Items.Keys.ToList()) Items[id] = "";
        foreach (var id in Macros.Keys.ToList()) Macros[id] = "";
        foreach (var action in pool) Actions[action] = defaults.GetValueOrDefault(action, ""); // the pool only: the sub-windows keep whatever they have
    }

    // A drop landed on a key ("" = the pool). Combo mode gives an action a second key. False when nothing changed, so the
    // window is not rebuilt for nothing.
    public bool Drop(string key, BindTarget target, bool combo)
    {
        if (target.Kind != BindKind.Ui)
        {
            var draft = target.Kind == BindKind.Item ? Items : target.Kind == BindKind.Skill ? Skills : Macros;
            string had = draft.GetValueOrDefault(target.Id, "");
            if (key == "" ? had == "" : HasPart(had, key)) return false;
            if (key != "") TakeAway(key, null);
            draft[target.Id] = key; // "" on the pool: the target loses its key
            return true;
        }
        var action = (HotkeyAction)target.Id;
        if (key == Actions.GetValueOrDefault(action, "")) return false; // back where it came from
        if (key == "") Actions[action] = ""; // on the pool: the action loses its key
        else if (combo) { if (!AddKey(action, key)) return false; }
        else if (!Bind(action, key)) return false; // back where it came from: nothing to rebuild
        return true;
    }

    // The combo key mode: the action keeps its key and gets a second one
    // ("I+K"). The action then fires on either key.
    // Combo mode: the key joins the action's combo. False when nothing changed.
    private bool AddKey(HotkeyAction action, string key)
    {
        var parts = Keys(action);
        if (parts.Length == 0) return Bind(action, key);
        if (parts.Contains(key)) return false; // already one of the two parts
        TakeAway(key, action);
        if (parts.Length == 1) parts = new[] { parts[0], key };
        else parts[1] = key;
        Actions[action] = string.Join("+", parts);
        return true;
    }

    // The action takes the key. The key is taken away from the other actions;
    // a key that a skill or an item holds leaves it when the draft is saved.
    // False when nothing changed, so the window is not rebuilt for nothing.
    private bool Bind(HotkeyAction action, string key)
    {
        if (HasPart(Actions.GetValueOrDefault(action, ""), key))
            return false; // already on that key: a combo keeps both parts
        TakeAway(key, action);
        Actions[action] = key;
        return true;
    }

    // The key goes away from the other actions, skills and items (part by
    // part). A null keep means the new owner is a skill, an item or a macro.
    private void TakeAway(string key, HotkeyAction? keep)
    {
        foreach (var other in Actions.Keys.ToList())
        {
            if (other == keep) continue;
            var parts = Keys(other);
            if (!parts.Contains(key)) continue;
            Actions[other] = string.Join("+", parts.Where(p => p != key));
        }
        foreach (var id in Skills.Keys.ToList())
        {
            var parts = Parts(Skills[id]);
            if (!parts.Contains(key)) continue;
            Skills[id] = string.Join("+", parts.Where(p => p != key));
        }
        foreach (var id in Items.Keys.ToList())
        {
            var parts = Parts(Items[id]);
            if (!parts.Contains(key)) continue;
            Items[id] = string.Join("+", parts.Where(p => p != key));
        }
        foreach (var id in Macros.Keys.ToList())
        {
            var parts = Parts(Macros[id]);
            if (!parts.Contains(key)) continue;
            Macros[id] = string.Join("+", parts.Where(p => p != key));
        }
    }

    // Key -> action, skill, item or macro, rebuilt whenever the window's tree is: the key caps
    // read it every frame.
    public void Rebuild()
    {
        _keyAction.Clear();
        foreach (var (action, keys) in Actions)
            foreach (var key in Parts(keys))
                _keyAction.TryAdd(key, action);
        _keyTyped.Clear();
        foreach (var (id, keys) in Skills)
            foreach (var key in Parts(keys))
                _keyTyped.TryAdd(key, new BindTarget(BindKind.Skill, id));
        foreach (var (id, keys) in Items)
            foreach (var key in Parts(keys))
                _keyTyped.TryAdd(key, new BindTarget(BindKind.Item, id));
        foreach (var (id, keys) in Macros)
            foreach (var key in Parts(keys))
                _keyTyped.TryAdd(key, new BindTarget(BindKind.Macro, id));
    }

    // What the draft puts on a key (as of the last Rebuild), null when it has nothing there.
    public BindTarget? On(string key)
    {
        if (_keyAction.TryGetValue(key, out var action)) return BindTarget.Ui(action);
        return _keyTyped.TryGetValue(key, out var target) ? target : null;
    }
}
