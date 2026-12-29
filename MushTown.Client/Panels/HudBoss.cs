using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The Boss UI (UIBoss.img, T-20261218223818): the official "BOSS CONTENTS" window with the
// "Move to Boss" page. The left column lists the boss families that have an implemented difficulty,
// in the WZ Move order (row art has the icon and name); the right area shows the selected family's
// illustration, the implemented difficulties' level line, prerequisite and item requirement, and the
// entry box of the implemented difficulties (the WZ difficulty plate and the font's infinity as the
// count). The Move page only shows the difficulties, it picks none. Every number lives in
// layouts/panel-boss.json.
public sealed class BossWindow : UiWindow
{
    private readonly MushTownGame _game;

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-boss.json"));

    private static readonly Color Ink = new(235, 235, 235);
    private static readonly Color LabelInk = new(185, 185, 185);
    private static readonly Color Shadow = new(0, 0, 0, 150);

    private int _sel;    // the picked family row (index into Rows)
    private int _scroll; // the first row shown
    private int _wheel;  // the last wheel value the list saw

    public BossWindow(MushTownGame game) : base(HotkeyAction.Bosses) { _game = game; }

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 616), _lay.Get("h", 641));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 34));
    public override Point LayoutPos() => new(_lay.Get("x", 375), _lay.Get("y", 63));

    private BossPartyData Data => _game.BossParty;
    private bool InField => _game.InBossField;

    // The WZ Move order, then the families missing from it by key; only the families with an implemented difficulty.
    internal List<BossFamily> Rows => MushTownGame.ImplementedFamilies(Data);

    private Rectangle ListBox() => new(_lay.Get("listX", 24), _lay.Get("listY", 136), _lay.Get("listW", 135), _lay.Get("listH", 429));
    private int Pitch => _lay.Get("rowPitch", 33);
    private int RowH => _lay.Get("rowH", 30);
    private int VisibleRows => ListBox().Height / Pitch;
    private int MaxScroll(int rows) => Math.Max(0, rows - VisibleRows);

    private BossFamily? Selected => _sel >= 0 && _sel < Rows.Count ? Rows[_sel] : null;
    internal BossDifficulty? SelectedDifficulty => Selected is { } f ? MushTownGame.DefaultDifficulty(f) : null;

    // The shot poses: pick a family (by WZ key); the detail shows its implemented difficulty.
    internal void PoseForShot(int familyId)
    {
        var rows = Rows;
        int at = rows.FindIndex(f => f.Id == familyId);
        _sel = at < 0 ? 0 : at;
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
        Dirty = true;
    }

    internal int SelectedIndex => _sel;

    private void EnsureSelVisible()
    {
        int vis = Math.Max(1, VisibleRows);
        if (_sel < _scroll) _scroll = _sel;
        else if (_sel >= _scroll + vis) _scroll = _sel - vis + 1;
        _scroll = Math.Clamp(_scroll, 0, MaxScroll(Rows.Count));
    }

    internal bool UpdateKeys(InputController input)
    {
        var rows = Rows;
        if (rows.Count == 0) return false;
        if (input.Fresh(Keys.Up))
        {
            if (_sel > 0) { _sel--; EnsureSelVisible(); Dirty = true; }
        }
        else if (input.Fresh(Keys.Down))
        {
            if (_sel < rows.Count - 1) { _sel++; EnsureSelVisible(); Dirty = true; }
        }
        else if (input.Fresh(Keys.Space) || input.Fresh(Keys.Enter))
        {
            if (Selected is { } fam && CanEnter(fam))
            {
                _game.EnterBossLobby(fam);
                Hide();
            }
            return true; // consume confirm key so it never bleeds through to TalkNearest
        }
        return false;
    }

    // The entry button is live when the family has its official exit and the player is not already
    // inside a boss field. Level, quest, item and reset counts do not participate.
    internal bool CanEnter(BossFamily family) => _game.BossOpen(family) && !InField;

    private int Px(string text, int px) => _game.Ui.GetSized(text, px).Width;

    private int FitPx(string text, int px, int minPx, int maxW)
    {
        while (px > minPx && Px(text, px) > maxW) px--;
        return px;
    }

    private static string DifficultyName(int difficulty) => difficulty switch
    {
        0 => "Easy",
        1 => "Normal",
        2 => "Hard",
        3 => "Chaos",
        4 => "Extreme",
        _ => $"Difficulty {difficulty}",
    };

    internal static string LevelLine(BossFamily family) =>
        string.Join("/", MushTownGame.ImplementedDifficulties(family).Select(d => $"{DifficultyName(d.Difficulty)} {d.LevelMin}"));

    private void AddText(GameObject root, string text, int x, int y, int px, Color color)
    {
        int off = _lay.Get("textShadow", 1);
        root.Add(new Label(text, x + off, y + off, px) { Tint = Shadow });
        root.Add(new Label(text, x, y, px) { Tint = color });
    }

    // Writes a whole-line string (with the WZ's literal \n changed to a real line break), shrinking
    // the font to fit the text column. Returns the y after the last line.
    private int AddLines(GameObject root, string text, int x, int y, int px, Color color)
    {
        int maxW = _lay.Get("infoMaxW", 235);
        int minPx = _lay.Get("infoMinPx", 8);
        int lineH = _lay.Get("infoLine", 16);
        foreach (string line in text.Replace("\\n", "\n").Split('\n'))
        {
            AddText(root, line, x, y, FitPx(line, px, minPx, maxW), color);
            y += lineH;
        }
        return y;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect())); // the window box: the children ride it
        root.Add(new Picture("ui/boss_bg.png", 0, 0));
        root.Add(new Picture("ui/boss_move_bg.png", _lay.Get("moveX", 11), _lay.Get("moveY", 107)));
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect())); // the top strip drags the window
        AddTabs(root);
        AddMatch(root);
        AddClose(root);
        AddList(root);
        AddArrows(root);
        AddScrollBar(root);
        AddDetail(root);
        AddEntry(root);
        Host.AddChild(root);
    }

    // Every picture of the page, the row art of the rows in view and the selected illustration.
    private void LoadArt()
    {
        foreach (string f in new[]
        {
            "boss_bg.png", "boss_move_bg.png", "boss_tab.png", "boss_tab_recruit_n.png",
            "boss_match_n.png", "boss_match_h.png", "boss_match_p.png",
            "boss_close_n.png", "boss_close_h.png", "boss_close_p.png",
            "boss_up_n.png", "boss_up_h.png", "boss_up_p.png", "boss_up_d.png",
            "boss_down_n.png", "boss_down_h.png", "boss_down_p.png", "boss_down_d.png",
            "boss_entry_n.png", "boss_entry_h.png", "boss_entry_p.png", "boss_entry_d.png",
            "boss_enter_bottom.png",
            "chat_scroll_base_t.png", "chat_scroll_base_c.png", "chat_scroll_base_b.png",
            "chat_scroll_off_base_t.png", "chat_scroll_off_base_c.png", "chat_scroll_off_base_b.png",
            "chat_scroll_thumb0.png", "chat_scroll_thumb1.png", "chat_scroll_thumb2.png",
        })
            _game.LoadTexture("ui/" + f);
        for (int n = 0; n <= 4; n++)
        {
            _game.LoadTexture($"ui/boss_enter_diff_{n}.png");
            _game.LoadTexture($"ui/boss_enter_diff_off_{n}.png");
        }
        var rows = Rows;
        for (int i = 0; i < VisibleRows; i++)
        {
            int row = _scroll + i;
            if (row >= rows.Count) break;
            _game.LoadTexture($"ui/boss_row_{rows[row].Id}_n.png");
            _game.LoadTexture($"ui/boss_row_{rows[row].Id}_c.png");
            _game.LoadTexture($"ui/boss_row_{rows[row].Id}_h.png");
        }
        if (Selected is { } family) _game.LoadTexture($"ui/boss_mob_{family.Id}.png");
    }

    private void AddClose(GameObject root)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("closeX", 594), _lay.Get("closeY", 2), _lay.Get("closeW", 13), _lay.Get("closeH", 13))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = Hide });
        o.Add(new Image("ui/boss_close"));
        root.AddChild(o);
    }

    // Three tabs. Only Move to Boss is a page: the other two keep the official art and the cursor
    // but do nothing when clicked. The tab art has baked words, so its clean middle is stretched
    // between the two caps and the words are drawn here.
    private void AddTabs(GameObject root)
    {
        int x = _lay.Get("tabX", 20), y = _lay.Get("tabY", 77);
        int w = _lay.Get("tabW", 187), h = _lay.Get("tabH", 27), gap = _lay.Get("tabGap", 7);
        string[] labels = { "Move to Boss", "Recruit Party", "Clear Status" };
        for (int i = 0; i < labels.Length; i++)
        {
            var o = new GameObject();
            var box = new Rectangle(x + i * (w + gap), y, w, h);
            o.Add(new Rect(box));
            o.Add(new Button { Kind = ButtonKind.Silent });
            bool selected = i == 0;
            string label = labels[i];
            o.Add(new Invoke(gfx => DrawTab(gfx, o.Get<Rect>()!.Screen, selected, label)));
            root.AddChild(o);
        }
    }

    private void DrawTab(UiGfx gfx, Rectangle r, bool selected, string label)
    {
        var art = gfx.Tex(selected ? "ui/boss_tab.png" : "ui/boss_tab_recruit_n.png");
        int cap = _lay.Get("tabCap", 12);
        gfx.Sb.Draw(art, new Rectangle(r.X, r.Y, cap, r.Height), new Rectangle(0, 0, cap, art.Height), Color.White);
        gfx.Sb.Draw(art, new Rectangle(r.X + cap, r.Y, r.Width - cap * 2, r.Height),
            new Rectangle(cap, 0, _lay.Get("tabMidW", 60), art.Height), Color.White);
        gfx.Sb.Draw(art, new Rectangle(r.Right - cap, r.Y, cap, r.Height),
            new Rectangle(art.Width - cap, 0, cap, art.Height), Color.White);
        var text = gfx.Ui.GetSized(label, _lay.Get("tabPx", 12));
        gfx.Sb.Draw(text, new Vector2(r.X + (r.Width - text.Width) / 2, r.Y + (r.Height - text.Height) / 2), Color.White);
    }

    private void AddMatch(GameObject root)
    {
        var box = new Rectangle(_lay.Get("matchX", 497), _lay.Get("matchY", 35), _lay.Get("matchW", 89), _lay.Get("matchH", 27));
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Button { Kind = ButtonKind.Silent }); // no action, no click sound and no pressed art
        o.Add(new Invoke(gfx => gfx.Sb.Draw(gfx.Tex(gfx.Hovered == o ? "ui/boss_match_h.png" : "ui/boss_match_n.png"), o.Get<Rect>()!.Screen, Color.White)));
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
            var o = new GameObject();
            o.Add(new Rect(new Rectangle(box.X, box.Y + i * Pitch, box.Width, RowH)));
            int index = row; // the row's own number: the click reads it, not the loop variable
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => Pick(index) });
            o.Add(new Invoke(gfx =>
            {
                string state = index == _sel ? "_c" : gfx.Hovered == o ? "_h" : "_n";
                gfx.Sb.Draw(gfx.Tex($"ui/boss_row_{family.Id}{state}.png"), o.Get<Rect>()!.Screen, Color.White);
            }));
            root.AddChild(o);
        }
    }

    private void AddArrows(GameObject root)
    {
        AddArrow(root, up: true, _lay.Get("upX", 24), _lay.Get("upY", 119));
        AddArrow(root, up: false, _lay.Get("downX", 24), _lay.Get("downY", 600));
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

    // The chat bar art in the gap right of the rows. The thumb only shows the current scroll
    // position; the wheel and the arrows do the scrolling.
    private void AddScrollBar(GameObject root)
    {
        var box = new Rectangle(_lay.Get("scrollX", 164), _lay.Get("scrollY", 136), _lay.Get("scrollW", 5), _lay.Get("scrollH", 429));
        int rows = Rows.Count;
        int max = MaxScroll(rows);
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Button { Kind = ButtonKind.Silent });
        o.Add(new ChatScrollBar(() => max == 0 ? 0f : (float)_scroll / max, () => max > 0));
        root.AddChild(o);
    }

    private void AddDetail(GameObject root)
    {
        if (Selected is not { } family || SelectedDifficulty is not { } difficulty) return;
        root.Add(new Picture($"ui/boss_mob_{family.Id}.png", _lay.Get("detailX", 173), _lay.Get("detailY", 114)));

        int x = _lay.Get("infoX", 194), y = _lay.Get("infoY", 199);
        int px = _lay.Get("infoPx", 11), line = _lay.Get("infoLine", 16);
        AddLines(root, "Level Requirement", x, y, px, LabelInk);
        y += line;
        y = AddLines(root, LevelLine(family), x, y, px, Ink);
        y = AddLines(root, family.QuestInfo, x, y, px, Ink);
        string item = difficulty.ReqItem?.Name ?? "-";
        AddLines(root, "Item Requirement: " + item, x, y, px, Ink);

        AddCountBox(root, family);
    }

    // The entry box's pictures and their offsets: one difficulty plate per implemented difficulty (the
    // off plate when the family has no official exit), then the bottom plate only when a second row
    // needs it (T-20261221002830: one row is the whole box and leaves no empty half box below it).
    // There are no date headings; the drawing and the tests share this list.
    internal List<(string Key, int X, int Y)> CountBoxArt(BossFamily family, bool open)
        => CountBoxArt(MushTownGame.ImplementedDifficulties(family), open);

    internal List<(string Key, int X, int Y)> CountBoxArt(List<BossDifficulty> difficulties, bool open)
    {
        int x = _lay.Get("countX", 435), y = _lay.Get("countY", 132);
        int rowH = _lay.Get("countRowH", 26);
        var draw = new List<(string Key, int X, int Y)>();
        foreach (var d in difficulties)
        {
            draw.Add(($"ui/boss_enter_diff_{(open ? "" : "off_")}{d.Difficulty}.png", x, y));
            y += rowH;
        }
        if (difficulties.Count > 1) draw.Add(("ui/boss_enter_bottom.png", x, y));
        return draw;
    }

    // The WZ entry box: the implemented difficulties in their WZ order, each one row (the official
    // difficulty plate and the font's infinity as the count), then the bottom plate when there is more
    // than one row. There are no date headings and no picked row; a family with no implemented difficulty
    // has no box.
    private void AddCountBox(GameObject root, BossFamily family)
    {
        var difficulties = MushTownGame.ImplementedDifficulties(family);
        if (difficulties.Count == 0) return;
        int x = _lay.Get("countX", 435), y = _lay.Get("countY", 132);
        int rowH = _lay.Get("countRowH", 26);
        int numDx = _lay.Get("countNumDx", 105), numDy = _lay.Get("countNumDy", 2);
        int numPx = _lay.Get("countNumPx", 9);
        var draw = CountBoxArt(family, _game.BossOpen(family));
        root.Add(new Invoke(gfx =>
        {
            var origin = root.Get<Rect>()!.Screen;
            foreach (var (key, dx, dy) in draw)
                gfx.Sb.Draw(gfx.Tex(key), new Vector2(origin.X + dx, origin.Y + dy), Color.White);
        }));
        foreach (var _ in difficulties)
        {
            root.Add(new Label("∞", x + numDx, y + numDy, numPx) { Tint = Ink });
            y += rowH;
        }
    }

    private void AddEntry(GameObject root)
    {
        var family = Selected;
        bool can = family != null && CanEnter(family);
        var box = new Rectangle(_lay.Get("entryX", 440), _lay.Get("entryY", 542), _lay.Get("entryW", 140), _lay.Get("entryH", 60));
        root.AddChild(UiWindow.PopButton(box, "ui/boss_entry", can,
            () => { _game.EnterBossLobby(family!); Hide(); }));
    }
}
