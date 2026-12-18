using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The Boss UI (UIBoss.img, T-20261218142302): the official contents window with the "Move to Boss"
// page. The left column lists every boss family of BossParty.img (icon, name, its lowest entry level
// and its state), the right area shows the selected family's difficulties (the official difficulty
// plates, each entry level and its state) and the entry button travels to the open boss's field.
// Inside a boss field the page offers Leave instead, back to the map the player entered from.
// Every number lives in layouts/panel-boss.json.
public sealed class BossWindow : UiWindow
{
    private readonly MushTownGame _game;

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-boss.json"));

    // The inks of the dark page.
    private static readonly Color Ink = new(235, 235, 235);
    private static readonly Color Dim = new(145, 145, 145);
    private static readonly Color OpenInk = new(120, 230, 130);
    private static readonly Color LevelInk = new(255, 140, 140);
    private static readonly Color PickInk = new(129, 211, 235); // the shop's selection blue: the frame of the picked row

    private int _sel;    // the picked family row (index into Rows)
    private int _diff;   // the picked difficulty index of that family
    private int _scroll; // the first row shown
    private int _wheel;  // the last wheel value the list saw

    public BossWindow(MushTownGame game) : base(HotkeyAction.Bosses) { _game = game; }

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 616), _lay.Get("h", 641));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 34));
    public override Point LayoutPos() => new(_lay.Get("x", 375), _lay.Get("y", 63));

    private BossPartyData Data => _game.BossParty;
    private int Level => _game.Chara?.Level ?? 0;
    private bool InField => _game.InBossField;

    // The list order: entry level low to high (low bosses first), then the name.
    private List<BossFamily> Rows =>
        Data.Families.OrderBy(f => f.First().LevelMin).ThenBy(f => f.Name, StringComparer.Ordinal).ToList();

    private Rectangle ListBox() => new(_lay.Get("listX", 11), _lay.Get("listY", 124), _lay.Get("listW", 135), _lay.Get("listH", 462));
    private int Pitch => _lay.Get("rowPitch", 33);
    private int RowH => _lay.Get("rowH", 30);
    private int VisibleRows => ListBox().Height / Pitch;
    private int MaxScroll(int rows) => Math.Max(0, rows - VisibleRows);

    private BossFamily? Selected => _sel >= 0 && _sel < Rows.Count ? Rows[_sel] : null;
    private BossDifficulty? SelectedDifficulty => Selected is { } f && _diff >= 0 && _diff < f.Difficulties.Count ? f.Difficulties[_diff] : null;

    // The index of the difficulty the family's list row shows (its lowest level): the detail starts there.
    private static int FirstIndex(BossFamily family) => family.Difficulties.IndexOf(family.First());

    // A fresh open: the detail is on the same difficulty as the list row.
    public override void OnShown()
    {
        if (Selected is { } family) _diff = FirstIndex(family);
    }

    // The shot poses: pick a family (by WZ key) and one of its difficulties (by difficulty number).
    internal void PoseForShot(int familyId, int difficulty)
    {
        var rows = Rows;
        int at = rows.FindIndex(f => f.Id == familyId);
        _sel = at < 0 ? 0 : at;
        int diffAt = Selected?.Difficulties.FindIndex(d => d.Difficulty == difficulty) ?? -1;
        _diff = Math.Max(diffAt, 0);
        _scroll = Math.Clamp(_sel - VisibleRows / 2, 0, MaxScroll(rows.Count));
        Dirty = true;
    }

    // The wheel scrolls the family list under the mouse.
    public void UpdateWheel()
    {
        int wheel = _game.Input.Wheel;
        int delta = wheel - _wheel;
        _wheel = wheel;
        if (!Show || delta == 0 || !OnScreen(ListBox()).Contains(_game.Input.Mouse)) return;
        Scroll(-delta / 120);
    }

    private void Scroll(int rows)
    {
        int want = Math.Clamp(_scroll + rows, 0, MaxScroll(Rows.Count));
        if (want == _scroll) return;
        _scroll = want;
        Dirty = true;
    }

    private void Pick(int row)
    {
        if (row == _sel) return;
        _sel = row;
        _diff = FirstIndex(Rows[row]); // the detail opens on the difficulty the row shows
        Dirty = true;
    }

    private void PickDifficulty(int diff)
    {
        if (diff == _diff) return;
        _diff = diff;
        Dirty = true;
    }

    // The state of an entry and its word.
    private BossEntryState StateOf(BossFamily family, BossDifficulty difficulty) => Data.State(family, difficulty, Level);
    private string StateWord(BossEntryState state, int levelMin) => state switch
    {
        BossEntryState.Open when InField => "Inside", // already in the field: the entry button is off, so no Enter
        BossEntryState.Open => "Enter",
        BossEntryState.Level => $"Need Lv.{levelMin}",
        _ => "Locked",
    };
    private Color StateInk(BossEntryState state) => state switch
    {
        BossEntryState.Open => OpenInk,
        BossEntryState.Level => LevelInk,
        _ => Dim,
    };

    private int Px(string text, int px) => _game.Ui.GetSized(text, px).Width;

    // The longest start of the text that fits the width, with ".." when it was cut.
    private string Fit(string text, int px, int maxW)
    {
        if (Px(text, px) <= maxW) return text;
        string cut = text;
        while (cut.Length > 0 && Px(cut + "..", px) > maxW) cut = cut[..^1];
        return cut + "..";
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect())); // the window box: the children ride it
        root.Add(new Picture("ui/boss_bg.png", 0, 0));
        root.Add(new Picture("ui/boss_tab.png", _lay.Get("tabX", 21), _lay.Get("tabY", 77)));
        root.Add(new Picture("ui/boss_move_bg.png", _lay.Get("moveX", 11), _lay.Get("moveY", 107)));
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect())); // the top strip drags the window
        AddClose(root);
        AddList(root);
        AddArrows(root);
        AddDetail(root);
        AddEntry(root);
        Host.AddChild(root);
    }

    // Every picture of the page and the list icons of the families.
    private void LoadArt()
    {
        foreach (string f in new[]
        {
            "boss_bg.png", "boss_tab.png", "boss_move_bg.png",
            "boss_close_n.png", "boss_close_h.png", "boss_close_p.png",
            "boss_up_n.png", "boss_up_h.png", "boss_up_p.png", "boss_up_d.png",
            "boss_down_n.png", "boss_down_h.png", "boss_down_p.png", "boss_down_d.png",
            "boss_entry_n.png", "boss_entry_h.png", "boss_entry_p.png", "boss_entry_d.png",
        })
            _game.LoadTexture("ui/" + f);
        foreach (var f in Rows)
            _game.LoadTexture($"ui/boss_icon_{f.Id}.png");
        for (int n = 0; n <= 4; n++)
            _game.LoadTexture($"ui/boss_diff_{n}.png");
    }

    private void AddClose(GameObject root)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("closeX", 594), _lay.Get("closeY", 2), _lay.Get("closeW", 13), _lay.Get("closeH", 13))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = Hide });
        o.Add(new Image("ui/boss_close"));
        root.AddChild(o);
    }

    private void AddList(GameObject root)
    {
        var rows = Rows;
        var box = ListBox();
        for (int i = 0; i < VisibleRows; i++)
        {
            int row = _scroll + i;
            if (row >= rows.Count) break;
            var family = rows[row];
            var first = family.First();
            var state = StateOf(family, first);
            var o = new GameObject();
            o.Add(new Rect(new Rectangle(box.X, box.Y + i * Pitch, box.Width, RowH)));
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => Pick(row) });
            int index = row;
            o.Add(new Invoke(gfx => { if (_sel == index) Border.Draw(gfx, o.Get<Rect>()!.Screen, PickInk); }));
            o.Add(new Picture($"ui/boss_icon_{family.Id}.png", _lay.Get("iconDx", 2), _lay.Get("iconDy", 2)));
            int textX = _lay.Get("nameDx", 30);
            int namePx = _lay.Get("namePx", 12), statePx = _lay.Get("statePx", 11);
            o.Add(new Label(Fit(family.Name, namePx, box.Width - textX - _lay.Get("namePad", 2)), textX, _lay.Get("nameDy", 1), namePx) { Tint = Ink });
            string lv = $"Lv.{first.LevelMin}";
            o.Add(new Label(lv, textX, _lay.Get("stateDy", 15), statePx) { Tint = Dim });
            o.Add(new Label(StateWord(state, first.LevelMin), textX + Px(lv, statePx) + _lay.Get("stateGap", 6), _lay.Get("stateDy", 15), statePx) { Tint = StateInk(state) });
            root.AddChild(o);
        }
    }

    private void AddArrows(GameObject root)
    {
        AddArrow(root, up: true, _lay.Get("upX", 11), _lay.Get("upY", 111));
        AddArrow(root, up: false, _lay.Get("downX", 11), _lay.Get("downY", 588));
    }

    // The official up/down arrows: they scroll one row, the disabled art at the ends.
    private void AddArrow(GameObject root, bool up, int x, int y)
    {
        bool can = up ? _scroll > 0 : _scroll < MaxScroll(Rows.Count);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, _lay.Get("arrowW", 135), _lay.Get("arrowH", 13))));
        if (can) o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => Scroll(up ? -1 : 1) });
        if (can) o.Add(new Image($"ui/boss_{(up ? "up" : "down")}"));
        else o.Add(new Picture($"ui/boss_{(up ? "up" : "down")}_d.png", 0, 0));
        root.AddChild(o);
    }

    private void AddDetail(GameObject root)
    {
        int x = _lay.Get("detailX", 173), y = _lay.Get("detailY", 114);
        var family = Selected;
        if (family == null) return;
        root.Add(new Label(family.Name, x + _lay.Get("detailNameDx", 20), y + _lay.Get("detailNameDy", 8), _lay.Get("detailNamePx", 20)) { Tint = Ink });
        int dy = _lay.Get("diffDy", 46), pitch = _lay.Get("diffPitch", 26);
        int diffPx = _lay.Get("diffPx", 12), textY = _lay.Get("diffTextY", 4);
        for (int i = 0; i < family.Difficulties.Count; i++)
        {
            var difficulty = family.Difficulties[i];
            var state = StateOf(family, difficulty);
            var o = new GameObject();
            o.Add(new Rect(new Rectangle(x + _lay.Get("diffDx", 20), y + dy + i * pitch, _lay.Get("diffW", 260), _lay.Get("diffH", 22))));
            int index = i; // the row's own number: the click and the border read it, not the loop variable
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => PickDifficulty(index) });
            o.Add(new Invoke(gfx => { if (_diff == index) Border.Draw(gfx, o.Get<Rect>()!.Screen, PickInk); }));
            if (difficulty.Difficulty is >= 0 and <= 4)
                o.Add(new Picture($"ui/boss_diff_{difficulty.Difficulty}.png", 0, _lay.Get("diffArtY", 2)));
            o.Add(new Label($"Lv.{difficulty.LevelMin}", _lay.Get("diffLvDx", 76), textY, diffPx) { Tint = Ink });
            o.Add(new Label(StateWord(state, difficulty.LevelMin), _lay.Get("diffStateDx", 130), textY, diffPx) { Tint = StateInk(state) });
            root.AddChild(o);
        }
        AddLeave(root, x + _lay.Get("diffDx", 20), y + _lay.Get("leaveDy", 386));
    }

    // Inside a boss field: the way out, back to the map the player entered from.
    private void AddLeave(GameObject root, int x, int y)
    {
        if (!InField) return;
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, _lay.Get("leaveW", 260), _lay.Get("leaveH", 22))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _game.LeaveBoss(); Dirty = true; } });
        o.Add(new Invoke(gfx =>
        {
            string word = "Leave the boss field";
            int textY = _lay.Get("leaveTextY", 2);
            var tex = gfx.Ui.GetSized(word, _lay.Get("leavePx", 14));
            gfx.Sb.Draw(tex, new Vector2(o.Get<Rect>()!.Screen.X, o.Get<Rect>()!.Screen.Y + textY), PickInk);
            if (gfx.Hovered == o) gfx.Sb.Draw(gfx.Pixel, new Rectangle(o.Get<Rect>()!.Screen.X, o.Get<Rect>()!.Screen.Y + textY + tex.Height, tex.Width, 1), PickInk);
        }));
        root.AddChild(o);
    }

    private void AddEntry(GameObject root)
    {
        var difficulty = SelectedDifficulty;
        bool can = difficulty != null && Selected is { } family && StateOf(family, difficulty) == BossEntryState.Open && !InField;
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("entryX", 440), _lay.Get("entryY", 542), _lay.Get("entryW", 140), _lay.Get("entryH", 60))));
        if (can) o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _game.EnterBoss(Selected!, difficulty!); Hide(); } });
        if (can) o.Add(new Image("ui/boss_entry"));
        else o.Add(new Picture("ui/boss_entry_d.png", 0, 0));
        root.AddChild(o);
    }
}
