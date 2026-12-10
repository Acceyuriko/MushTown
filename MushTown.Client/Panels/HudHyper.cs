using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The Hyper Stats window (UICharacterInfo.img/local/detailStat/HyperStat, T-20261209142849): the official 212x479 frame with the
// title, the 17 row names and every row's Lv. baked in, the level digits, a plus per row and the points left in the POINT strip.
// A plus opens the 212x230 level up popup over the window (modal): the term's name in its green bar, the level now and the level
// Level Up would reach, the points in hand and what that target costs, the minus / plus / MAX buttons that only move the target,
// and the big Level Up button that applies it (the save follows, the popup closes). The popup's green bar drags it; its X, Esc and
// closing the window drop the target without writing. RESET asks in the system popup and then pays 10,000,000 mesos to put every
// term back to 0. The Character Info window's Hyper Stats button opens this window and its own X (the stat window's 11x11 art, the
// WZ frame has no close node) closes it. Every number of it lives in layouts/panel-hyper.json; the points and the costs are
// HyperStat's.
public sealed class HyperStatWindow : UiWindow
{
    private readonly MushTownGame _game;
    public HyperStatWindow(MushTownGame game) : base(HotkeyAction.HyperStat) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-hyper.json"));

    private int _open = -1; // the row whose level up popup is open (-1 = none)
    private int _target; // the level its Level Up would apply
    private bool _resetAsk; // the reset question is open
    private Point? _popAt; // the popup's spot relative to the window (null = the layout spot)
    private Point? _popGrab; // the grab offset while the popup's green bar is held

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 212), _lay.Get("h", 479));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 235), _lay.Get("y", 259));

    private CharaSlot? Chara => _game.Chara;

    private Point PopAt => _popAt ?? new Point(_lay.Get("popX", 0), _lay.Get("popY", -230));

    // The popup stays on the screen: a window dragged to an edge would otherwise open it out of sight, where no click reaches it.
    // The layout spot is inside the limits, so the default spot is unchanged.
    private Point KeepOnScreen(Point at) => new(
        Math.Clamp(at.X, -Pos.X, MushTownGame.GameWidth - _lay.Get("popW", 212) - Pos.X),
        Math.Clamp(at.Y, -Pos.Y, MushTownGame.GameHeight - _lay.Get("popH", 230) - Pos.Y));

    // The --screen hyperpop / hyperpopdrag / hyperup shots pose the popup, so it can be photographed.
    internal void OpenRowForShot(int row, int target)
    {
        if (Chara is { } chara) OpenRow(row, chara);
        _target = target;
        Dirty = true;
    }

    // The hyperpopdrag shot: the popup picked up by its green bar and put down away from the window.
    internal void DragPopupForShot(Point at)
    {
        _popAt = at;
        Dirty = true;
    }

    // The hyperup shot: the target is applied the way the Level Up button applies it.
    internal void ApplyForShot(int row, int target)
    {
        _open = row;
        _target = target;
        LevelUp();
    }

    // The hyperhover shots: a point on the name of that row, where the mouse is parked.
    internal (int X, int Y) RowSpotForShot(int row) => (Pos.X + 60, Pos.Y + RowY(row) + _lay.Get("rowH", 20) / 2);

    internal void AskResetForShot() { _resetAsk = true; Dirty = true; }

    // Esc closes the popup first: the game calls this before it closes the window.
    internal bool EscPopup()
    {
        if (_open < 0 && !_resetAsk) return false;
        _resetAsk = false;
        ClosePopup();
        return true;
    }

    public override void OnClosed()
    {
        _resetAsk = false;
        ClosePopup();
    }

    // The popup's green bar drags the popup on its own: the window stays where it is, and the popup keeps its own spot until it is
    // opened again.
    public override void DragPart(bool held, int gx, int gy)
    {
        if (!_popGrab.HasValue) return;
        if (!held) { _popGrab = null; return; }
        var at = KeepOnScreen(new Point(gx - Pos.X - _popGrab.Value.X, gy - Pos.Y - _popGrab.Value.Y));
        if (at == PopAt) return;
        _popAt = at;
        Dirty = true;
    }

    // The row top: the layout file lists all 17 (the official origins are not exactly 22 apart).
    private int RowY(int row) => _lay.Get($"row{row}Y", 41 + row * 22);

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture("ui/hyper_bg.png", 0, 0));
        if (Chara is { } chara)
        {
            for (int row = 0; row < HyperStat.Terms.Length; row++) root.AddChild(Row(row, chara));
            root.AddChild(Points(chara));
            root.AddChild(ResetButton(chara));
            root.AddChild(MapWindowParts.TitleDrag(this, TitleRect())); // the top strip drags the window
            // The window's own X: the WZ frame has no close node, so it is the stat window's art; added after the title strip so a
            // click on it closes the window instead of starting a drag.
            root.AddChild(FixedButton(CloseBox(), "ui/stat_x.png", Hide));
            if (_open >= 0) root.AddChild(ModalPopup(Popup(_open, chara)));
            if (_resetAsk) root.AddChild(ModalPopup(ResetAsk()));
        }
        Host.AddChild(root);
    }

    private Rectangle CloseBox() =>
        new(_lay.Get("closeX", 190), _lay.Get("closeY", 11), _lay.Get("closeSize", 11), _lay.Get("closeSize", 11));

    // One row: its level digits (right of the baked Lv.) and its plus, which opens the popup; a row that cannot go up draws the
    // greyed plus and takes no click. Hovering anywhere on the row (the plus too) shows the row's tooltip.
    private GameObject Row(int row, CharaSlot chara)
    {
        int id = HyperStat.Terms[row];
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(0, RowY(row), Rect().Width, _lay.Get("rowH", 20))));
        var digits = new GameObject { NoHit = true };
        // The baked Lv. of a row sits on its own 22px grid, which the row origins do not follow, so each row's offset is listed.
        digits.Add(new Rect(new Rectangle(_lay.Get("lvX", 176), _lay.Get($"lvY{row}", 2), _lay.Get("lvW", 24), _lay.Get("textH", 12))));
        digits.Add(new Text { Value = () => HyperStat.LevelOf(chara, id).ToString(), Line = TextLine.Top });
        o.AddChild(digits);
        var plus = new Rectangle(_lay.Get("plusX", 138), _lay.Get("plusY", -1),
            _lay.Get("plusSize", 16), _lay.Get("plusSize", 16));
        var plusButton = PopButton(plus, "ui/hyper_plus", HyperStat.CanUp(chara, id), () => OpenRow(row, chara));
        plusButton.Add(new HyperTip(() => TipFor(id, chara))); // the plus is part of the row: the hover stays on it
        o.AddChild(plusButton);
        o.Add(new HyperTip(() => TipFor(id, chara)));
        return o;
    }

    // The points left, right of the baked POINT.
    private GameObject Points(CharaSlot chara)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(_lay.Get("pointX", 60), _lay.Get("pointY", 455), _lay.Get("pointW", 120), _lay.Get("textH", 12))));
        o.Add(new Text { Value = () => HyperStat.Left(chara).ToString(), Line = TextLine.Top });
        return o;
    }

    // RESET: live while the purse covers it, otherwise the greyed art.
    private GameObject ResetButton(CharaSlot chara)
    {
        var box = new Rectangle(_lay.Get("resetX", 138), _lay.Get("resetY", 448), _lay.Get("resetW", 66), _lay.Get("resetH", 24));
        return PopButton(box, "ui/hyper_reset", HyperStat.CanReset(chara), () => { _resetAsk = true; Dirty = true; });
    }

    // A row's plus: the popup opens at the row's own level.
    private void OpenRow(int row, CharaSlot chara)
    {
        _open = row;
        _target = HyperStat.LevelOf(chara, HyperStat.Terms[row]);
        _popAt = null;
        Dirty = true;
    }

    // The level up popup of one row: the term's name in the green bar, the level now and the level Level Up would reach, the points
    // in hand and what the target costs, the three buttons that move only the target, and the big Level Up button that applies it.
    private GameObject Popup(int row, CharaSlot chara)
    {
        int id = HyperStat.Terms[row];
        int level = HyperStat.LevelOf(chara, id);
        int max = HyperStat.MaxTo(chara, id);
        int w = _lay.Get("popW", 212), h = _lay.Get("popH", 230);
        var at = KeepOnScreen(PopAt);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(at.X, at.Y, w, h)));
        o.Add(new Picture("ui/hyper_pop.png", 0, 0));
        o.AddChild(PopupDrag(w)); // its title row and green bar drag it
        int close = _lay.Get("popCloseSize", 11);
        o.AddChild(FixedButton(new Rectangle(_lay.Get("popCloseX", 191), _lay.Get("popCloseY", 10), close, close),
            "ui/hyper_x.png", ClosePopup));
        // The green bar's name: the art has the bar empty, the WZ draws the name at run time (vector:namePos).
        string name = Desc(id).Short;
        var title = new GameObject { NoHit = true };
        title.Add(new Rect(new Rectangle(_lay.Get("popNameLeftX", 12),
            _lay.Get("popNameY", 41), _lay.Get("popNameW", 186), _lay.Get("popNameH", 14))));
        title.Add(new Text { Value = () => name, Align = TextAlign.Center, Line = TextLine.Middle });
        o.AddChild(title);
        // The Lv. bar: the level now, and the level Level Up reaches (its own y: the WZ vectors of these two do not match the art).
        o.AddChild(Number(level.ToString(), _lay.Get("popLvX", 65), _lay.Get("popLvY", 79),
            _lay.Get("popLvW", 30), TextAlign.Left, BarInk));
        o.AddChild(Number(_target.ToString(), _lay.Get("popLvRightX", 162), _lay.Get("popLvY", 79),
            _lay.Get("popLvW", 30), TextAlign.Left, BarInk));
        // The points in hand (#9CADB3, the WZ font:remainPoint colour) and what the target costs; both end at the same right edge.
        // At the row's own level the cost is a dash: a 0 there reads like a part that was not drawn (the second review's P2-4).
        int right = _lay.Get("popPointRightX", 192);
        int numW = _lay.Get("popNumW", 60);
        int cost = HyperStat.CostTo(_target) - HyperStat.CostTo(level);
        o.AddChild(Number(HyperStat.Left(chara).ToString(), right - numW, _lay.Get("popPointY", 137), numW, TextAlign.Right, HeldInk));
        o.AddChild(Number(cost == 0 ? "-" : cost.ToString(), right - numW, _lay.Get("popRequireY", 162), numW, TextAlign.Right));
        int btnY = _lay.Get("popActY", 104), btnH = _lay.Get("popActH", 20);
        o.AddChild(PopButton(new Rectangle(_lay.Get("popMinusX", 13), btnY, _lay.Get("popMinusW", 45), btnH),
            "ui/hyper_pop_minus", _target > level, () => { _target--; Dirty = true; }));
        o.AddChild(PopButton(new Rectangle(_lay.Get("popPlusX", 60), btnY, _lay.Get("popPlusW", 45), btnH),
            "ui/hyper_pop_plus", _target < max, () => { _target++; Dirty = true; }));
        o.AddChild(PopButton(new Rectangle(_lay.Get("popMaxX", 107), btnY, _lay.Get("popMaxW", 92), btnH),
            "ui/hyper_pop_max", max > _target, () => { _target = max; Dirty = true; }));
        o.AddChild(PopButton(new Rectangle(_lay.Get("lvUpX", 10), _lay.Get("lvUpY", 185), _lay.Get("lvUpW", 194),
            _lay.Get("lvUpH", 36)), "ui/hyper_pop_lvup", _target > level, LevelUp));
        return o;
    }

    // The popup's header strip (its title row and the green name bar): holding it moves the popup, the same way a window's title
    // strip moves the window.
    private GameObject PopupDrag(int w)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(0, 0, w, _lay.Get("popDragH", 62))));
        o.Add(new Button
        {
            Kind = ButtonKind.Silent, // a drag, not a click: no click sound and no click action
            // The grab is read off the spot the popup is drawn at, not the layout spot: near an edge the clamp moves it, and a grab
            // taken from the unclamped spot would make the popup jump by that difference on the first move.
            OnClick = () =>
            {
                var at = KeepOnScreen(PopAt);
                _popGrab = new Point(Scene.LastClick.X - Pos.X - at.X, Scene.LastClick.Y - Pos.Y - at.Y);
            },
        });
        return o;
    }

    // The ink of the baked Lv. bar: the official digits there are dark on the light plate.
    private static readonly Color BarInk = new(62, 74, 90);

    // The points in hand: the WZ gives font:remainPoint this grey blue.
    private static readonly Color HeldInk = new(156, 173, 179);

    private static GameObject Number(string value, int x, int y, int w, TextAlign align, Color? ink = null)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, _lay.Get("textH", 12))));
        o.Add(new Text { Value = () => value, X = 0, W = w, Line = TextLine.Top, Align = align, Ink = ink ?? Color.White });
        return o;
    }

    // A button that is only usable while live: its art and its click then, the greyed art (<stem>_d.png) and no click when not.
    private static GameObject PopButton(Rectangle box, string stem, bool live, Action onClick)
    {
        if (live) return ImageButton(box, stem, onClick);
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Picture(stem + "_d.png", 0, 0));
        return o;
    }

    // The 17 terms' texts (assets/ui/hyper_desc.json), the same rows as HyperStat.Terms.
    private static HyperDescData? _descFile;
    private static HyperDescData Descs => _descFile ??=
        MushTownGame.LoadJson<HyperDescData>(Path.Combine(MushTownGame.AssetsDir, "ui", "hyper_desc.json"));

    private static HyperDescRow Desc(int id) => Descs.Rows.First(r => r.Id == id);

    // What the hover of one row shows: the term's name, its max level and description, then the next level's sentence (or, at the
    // cap, that there is no next level).
    private static HyperTipView TipFor(int id, CharaSlot chara)
    {
        var desc = Desc(id);
        int level = HyperStat.LevelOf(chara, id);
        bool max = level >= desc.MaxLevel;
        return new HyperTipView(desc.Name, $"[Max Level: {desc.MaxLevel}]", desc.Desc,
            max ? null : $"[Next Level {level + 1}]", max ? "Max Level reached." : desc.NextText(level + 1));
    }

    // Level Up: the target becomes the row's level now, so the points are spent and the save follows; the popup closes and the
    // window redraws. The levels are stat records (HyperStat.Modifiers), so the snapshot and the judge's Build follow (HyperChanged).
    private void LevelUp()
    {
        HyperStat.SetLevel(Chara!, HyperStat.Terms[_open], _target);
        ClosePopup();
        _game.HyperChanged();
    }

    // The popup closes and its target is dropped (Level Up has already written it).
    private void ClosePopup()
    {
        _open = -1;
        _popAt = null;
        _popGrab = null;
        Dirty = true;
    }

    // The reset question, in the system popup.
    private GameObject ResetAsk()
    {
        var lines = new List<string>
        {
            "Hyper Stat Reset",
            $"{HyperStat.ResetMesos:#,##0} mesos required",
            "Every Hyper Stat goes back to 0.",
            "Reset?",
        };
        var box = new Rectangle(_lay.Get("askX", -53), _lay.Get("askY", 60), _lay.Get("askW", 318), _lay.Get("askH", 160));
        return SysPopUi.Build(box, lines, ConfirmReset, CancelReset, _lay, _lay.Get("askTextY", 34));
    }

    // Yes: the mesos go, every term drops to 0, so every point is back in hand.
    private void ConfirmReset()
    {
        _resetAsk = false;
        ClosePopup();
        if (Chara is { } chara) HyperStat.Reset(chara);
        _game.HyperChanged();
    }

    private void CancelReset()
    {
        _resetAsk = false;
        Dirty = true;
    }

    private void LoadArt()
    {
        foreach (string art in new[]
        {
            "hyper_bg", "hyper_pop", "hyper_x", "stat_x",
            "hyper_plus_n", "hyper_plus_h", "hyper_plus_p", "hyper_plus_d",
            "hyper_reset_n", "hyper_reset_h", "hyper_reset_p", "hyper_reset_d",
            "hyper_pop_lvup_n", "hyper_pop_lvup_h", "hyper_pop_lvup_p", "hyper_pop_lvup_d",
            "hyper_pop_plus_n", "hyper_pop_plus_h", "hyper_pop_plus_p", "hyper_pop_plus_d",
            "hyper_pop_minus_n", "hyper_pop_minus_h", "hyper_pop_minus_p", "hyper_pop_minus_d",
            "hyper_pop_max_n", "hyper_pop_max_h", "hyper_pop_max_p", "hyper_pop_max_d",
        })
            _game.LoadTexture($"ui/{art}.png");
    }
}

// What a row hover shows (T-20261209234603): the term's name, the max level line and description, then the next level's header
// (null at the cap) and its sentence.
public sealed record HyperTipView(string Name, string MaxHead, List<string> Desc, string? NextHead, string Next);

// The hover box of a Hyper Stats row, in the stat row tooltip's frame (the official Default tooltip: the nine-slice "tip", its pad,
// line gap and width from panel-stat.json) at the cursor's TipAnchor: the name on top, then the max level and the description, a
// divider, and the next level. The tip layer draws it next to the cursor.
public sealed class HyperTip : Component
{
    private static readonly Color Body = new(214, 216, 222);
    private readonly Func<HyperTipView> _view;
    public HyperTip(Func<HyperTipView> view) => _view = view;

    public void DrawAt(UiGfx gfx, TipAnchor anchor, PanelLayout lay)
    {
        var view = _view();
        int pad = lay.Get("statTipPad", 8), gap = lay.Get("statTipLineGap", 16);
        int textW = lay.Get("statTipW", 260) - pad * 2;
        var title = gfx.Ui.GetSmall(view.Name);
        var rows = new List<(Texture2D? Tex, Color Ink)> { (gfx.Ui.GetSmall(view.MaxHead), Color.White) }; // a null Tex = the divider row
        foreach (string wrapped in view.Desc.SelectMany(l => gfx.Ui.Wrap(l, textW)))
            rows.Add((gfx.Ui.GetSmall(wrapped), Body));
        rows.Add((null, Color.White));
        if (view.NextHead != null) rows.Add((gfx.Ui.GetSmall(view.NextHead), Color.White));
        foreach (string wrapped in gfx.Ui.Wrap(view.Next, textW))
            rows.Add((gfx.Ui.GetSmall(wrapped), Body));
        int w = Math.Max(title.Width, rows.Max(r => r.Tex?.Width ?? 0)) + pad * 2;
        var box = anchor.At(gfx, w, pad * 2 + (2 + rows.Count) * gap); // the name, a blank row, then the rows
        NineSlice.Draw(gfx, "tip", box);
        gfx.Sb.Draw(title, new Vector2(box.X + (w - title.Width) / 2, box.Y + pad), Color.White);
        int y = box.Y + pad + gap * 2;
        foreach (var (tex, ink) in rows)
        {
            if (tex == null) gfx.Sb.Draw(gfx.Pixel, new Rectangle(box.X + pad, y + gap / 2, w - pad * 2, 1), new Color(105, 110, 120));
            else gfx.Sb.Draw(tex, new Vector2(box.X + pad, y), ink);
            y += gap;
        }
    }
}

// The game side of the Hyper Stats window (T-20261209142849): the way in from the Character Info window and the save after a
// point moved.
public partial class MushTownGame
{
    // The Character Info window's Hyper Stats button opens the window, and closes it again.
    internal void ToggleHyperWindow() => ToggleWindow(HotkeyAction.HyperStat);

    // A point went in or came back, or the reset ran: the levels live in the save, and the stat records they give (HyperStat.Modifiers)
    // change the snapshot: the Build the judge keeps is sent again, like after a V Matrix change.
    internal void HyperChanged()
    {
        SaveChara();
        PushBuild();
        if (WindowFor(HotkeyAction.HyperStat) is { } window) window.Dirty = true;
    }
}
