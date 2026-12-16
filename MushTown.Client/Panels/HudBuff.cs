using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The buff bar at the top right of the HUD: the live buff icons side by side, no frame and no padding.
// Each icon is the icon of the buffed skill, with the countdown (TimerOverlay) on it. A timed buff of the character (Epic Adventure) and a summon of the player (Ifrit, the totem) are buffs too: the icon with the time left.
public partial class MushTownGame
{
    // Every number of the bar lives in layouts/panel-buff.json.
    internal static readonly PanelLayout _buffLay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-buff.json"));

    // The art size: the skill icon is 32x32.
    public const int BuffIconSize = 32;
    // The live buffs: the skill id and its time, in id order.
    private readonly List<(int id, SkillTimer timer)> _liveBuffs = new();
    private readonly HiddenSummons _hiddenSummons = new(); // the summons of the character that the server hid because he is dead: only their buff icon is left

    // The buff bar object. The HUD chain puts it in the game scene. The art is one object that the clicks go through; over it lie
    // maxCount hover cells (one for each place an icon can stand, counted from the right edge), each with the skill window's tooltip of
    // the buff there. A cell is on only while an icon stands in its place, so an empty place takes no click.
    private GameObject BuildBuffBar()
    {
        var root = new GameObject(); // no Rect of its own: only the cells below can be hit
        var art = new GameObject { NoHit = true };
        art.Add(new Rect(BuffBarRect()));
        art.Add(new BuffBarArt(() => LiveBuffs(), id => SkillViewOf(id)!.Icon, () => CountedIcons()));
        root.AddChild(art);
        var box = BuffBarRect();
        int pitch = _buffLay.Get("iconPitch", 32);
        var cells = new List<GameObject>();
        for (int place = 0; place < _buffLay.Get("maxCount", 10); place++)
        {
            int p = place; // its own copy for the closure
            var cell = new GameObject { Enabled = false };
            cell.Add(new Rect(new Rectangle(box.Right - BuffIconSize - p * pitch, box.Y, BuffIconSize, BuffIconSize)));
            cell.Add(new SkillTip(() => BuffViewAt(p)));
            root.AddChild(cell);
            cells.Add(cell);
        }
        _buffCells = root.Add(new BuffCells(cells, () => BuffViews().Count));
        return root;
    }

    private BuffCells? _buffCells;

    // The tooltips of the icons on the bar, left to right: the layered buffs first, then the timed buffs in id order (the order BuffBarArt draws).
    // A pet set's icon carries its own view; any other buff is a skill.
    private readonly List<SkillView?> _buffViews = new();

    private List<SkillView?> BuffViews()
    {
        _buffViews.Clear();
        foreach (var c in CountedIcons()) _buffViews.Add(c.Tip ?? SkillViewOf(c.Id));
        foreach (var b in LiveBuffs()) _buffViews.Add(SkillViewOf(b.id));
        return _buffViews;
    }

    // The tooltip of the icon that stands the given place from the right edge (0 = the rightmost), null when no icon stands there.
    private SkillView? BuffViewAt(int place)
    {
        var views = BuffViews();
        return place < views.Count ? views[views.Count - 1 - place] : null;
    }

    // The buffs the bar shows by layers (no time): Elemental Drain's layers (gold digits top right) and Elemental Adaptation's shield (bottom right).
    private readonly List<BuffCount> _countedIcons = new();

    // The layered buffs that hold layers now: the skill icon and the layer count over it.
    private List<BuffCount> CountedIcons()
    {
        _countedIcons.Clear();
        AddCounted(WzSkillData.ElementalDrain, CurrentDrainLayers(), top: true);
        AddCounted(WzSkillData.ElementalAdaptation, _fighter.StatusShield, top: false);
        AddCounted(WzSkillData.ArcaneAim, _fighter.ArcaneStacks, top: true); // Arcane Aim's stacks: icon + gold count, gone at 0
        foreach (int id in _fighter.Toggles.Keys) _countedIcons.Add(new BuffCount(_wzSkills[id].Icon, 0, true, id)); // a toggle skill that is on: its icon, no count and no time
        if (_save?.Slots[_slot] is { } chara)
            foreach (var standing in PetSetRule.Standings(chara, _items)) // a pet set with a pet out: one icon, no count and no time (T-20261216115107)
            {
                var (icon, view) = PetSetBuff(standing);
                _countedIcons.Add(new BuffCount(icon, 0, true, 0) { Tip = view });
            }
        return _countedIcons;
    }

    private List<PetSetEntry> _petSets = new(); // the pet sets' names and set skills (assets/pet/set/sets.json)
    private readonly Dictionary<(int set, int count), (string icon, SkillView view)> _petSetBuffs = new();

    // The icon and the tooltip of a pet set at its count (the official Buff bar shows these set skill icons; one per set, the tier follows the count): the set skill of that count (1 pet = the first, 3 = the third) and the totals it gives.
    private (string Icon, SkillView View) PetSetBuff(PetSetRule.Standing standing)
    {
        if (_petSetBuffs.TryGetValue((standing.SetId, standing.Count), out var cached)) return cached;
        var set = _petSets.First(s => s.Id == standing.SetId);
        string icon = $"pet/set/{set.Skills[standing.Count - 1]}.png";
        var view = new SkillView(set.Name, icon, 3, standing.Count,
            ["Different pets of this set are summoned: Attack and Magic ATT go up."],
            [$"Attack Power: +{standing.Bonus}, Magic ATT: +{standing.Bonus}"], 0, true);
        return _petSetBuffs[(standing.SetId, standing.Count)] = (icon, view);
    }

    private void AddCounted(int id, int layers, bool top)
    {
        if (layers > 0) _countedIcons.Add(new BuffCount(_wzSkills[id].Icon, layers, top, id));
    }

    // The live buffs of this frame: the timed buffs of the character (Epic Adventure) and the summons of the player (the look holds their time left and the whole time).
    private List<(int id, SkillTimer timer)> LiveBuffs()
    {
        _liveBuffs.Clear();
        foreach (var (skill, clock) in _fighter.TimedBuffs) _liveBuffs.Add((skill, new SkillTimer(clock.LeftMs, clock.TotalMs)));
        foreach (var s in _summonFx)
            if (s.Attacker == MyId && !s.Owner.Dead) _liveBuffs.Add((s.Skill, new SkillTimer(s.LifeMs, s.TotalMs)));
        foreach (var h in _hiddenSummons.Entries) _liveBuffs.Add((h.Skill, new SkillTimer(h.LeftMs, h.TotalMs))); // Ifrit while its owner is dead: no look, the icon and the time stay
        _liveBuffs.Sort((a, b) => a.id.CompareTo(b.id));
        return _liveBuffs;
    }

    // The bar box: the right edge is fixed, the icons grow to the left.
    // The width is the widest the bar gets (the official max count).
    private Rectangle BuffBarRect()
    {
        int right = _buffLay.Get("right", 1357);
        int top = _buffLay.Get("top", 5);
        int w = _buffLay.Get("iconPitch", 32) * _buffLay.Get("maxCount", 10);
        return new Rectangle(right - w, top, w, BuffIconSize);
    }
}

// The summons of the character that follow him (Ifrit) and are hidden while he is dead: the server takes their look away (a gone event), but the buff bar keeps their icon with the time that is left, and
// the time runs on. The revive tells the summon again (Show), a summon whose time ran out is dropped. Held by the player's own client only.
public sealed class HiddenSummons
{
    public readonly record struct Entry(int Skill, float LeftMs, float TotalMs);

    private readonly Dictionary<int, Entry> _byUid = new();

    public IEnumerable<Entry> Entries => _byUid.Values;

    public void Hide(int uid, int skill, float leftMs, float totalMs) => _byUid[uid] = new Entry(skill, leftMs, totalMs);

    public void Show(int uid) => _byUid.Remove(uid);

    public void Clear() => _byUid.Clear();

    public void Tick(float dtMs)
    {
        foreach (var (uid, e) in _byUid.ToList())
        {
            if (e.LeftMs - dtMs <= 0) _byUid.Remove(uid);
            else _byUid[uid] = e with { LeftMs = e.LeftMs - dtMs };
        }
    }
}

// A layered buff on the bar: the skill icon and the layer count drawn on it in gold (TimerOverlay.DrawCount), at the top right or the bottom right (0 layers: the icon alone, a toggle skill that is on).
public readonly record struct BuffCount(string Icon, int Layers, bool Top, int Id)
{
    public SkillView? Tip { get; init; } // the tooltip of a buff that is no skill (a pet set); null = the tooltip of skill Id
}

// Turns the hover cells of the buff bar on for the places that hold an icon, and off for the rest.
public sealed class BuffCells : Component
{
    private readonly List<GameObject> _cells;
    private readonly Func<int> _count;
    public BuffCells(List<GameObject> cells, Func<int> count)
    {
        _cells = cells; _count = count;
    }

    public override void Update(float dt) => Sync();

    // Also called by the shots, which never run Update.
    public void Sync()
    {
        int count = _count();
        for (int place = 0; place < _cells.Count; place++) _cells[place].Enabled = place < count;
    }
}

// The buff bar art: the live buff icons (the skill icon of each buff) with the countdown over the icon (TimerOverlay). The layered buffs (Elemental
// Drain, Elemental Adaptation) come first with their layer count on the icon (no time).
public sealed class BuffBarArt : Component, IDrawable
{
    private readonly Func<List<(int id, SkillTimer timer)>> _buffs;
    private readonly Func<int, string> _icon;
    private readonly Func<List<BuffCount>> _counted;
    public BuffBarArt(Func<List<(int id, SkillTimer timer)>> buffs, Func<int, string> icon, Func<List<BuffCount>> counted)
    {
        _buffs = buffs; _icon = icon; _counted = counted;
    }

    public void Draw(UiGfx gfx)
    {
        var entries = new List<(string image, SkillTimer timer, BuffCount? count)>();
        foreach (var c in _counted()) entries.Add((c.Icon, default, c)); // the layered buffs first: no time left, the count is drawn over the icon
        foreach (var b in _buffs()) entries.Add((_icon(b.id), b.timer, null));
        if (entries.Count == 0) return; // no buff, no bar
        var box = Owner.Get<Rect>()!.Screen;
        int size = MushTownGame.BuffIconSize; // the skill icon is 32x32
        int pitch = MushTownGame._buffLay.Get("iconPitch", 32);
        int x = box.Right - size - (entries.Count - 1) * pitch;
        for (int i = 0; i < entries.Count; i++)
        {
            int ix = x + i * pitch;
            if (entries[i].image != "")
                gfx.Sb.Draw(gfx.Tex(entries[i].image), new Vector2(ix, box.Y), Color.White);
            var icon = new Rectangle(ix, box.Y, size, size);
            if (entries[i].count is { Layers: > 0 } count) TimerOverlay.DrawCount(gfx, icon, count.Layers, count.Top);
            TimerOverlay.Draw(gfx, icon, entries[i].timer);
        }
    }
}
