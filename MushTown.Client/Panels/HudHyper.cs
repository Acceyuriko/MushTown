using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The Hyper Stats window (UICharacterInfo.img/local/detailStat/HyperStat, T-20261209142849): the official 212x479 frame with the
// title, the 17 row names and every row's Lv. baked in, the level digits, a plus per row and the points left in the POINT strip.
// A plus opens the 212x230 level up popup over the window (modal): current level > the level one more click reaches, the points
// left, what that level costs, and the plus / minus / MAX buttons that spend and refund the points right away. RESET asks in the
// system popup and then pays 10,000,000 mesos to put every term back to 0. The Character Info window's Hyper Stats button opens
// this window. Every number of it lives in layouts/panel-hyper.json; the points and the costs are HyperStat's.
public sealed class HyperStatWindow : UiWindow
{
    private readonly MushTownGame _game;
    public HyperStatWindow(MushTownGame game) : base(HotkeyAction.HyperStat) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-hyper.json"));

    private int _open = -1; // the row whose level up popup is open (-1 = none)
    private bool _resetAsk; // the reset question is open

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 212), _lay.Get("h", 479));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 1095), _lay.Get("y", 29));

    private CharaSlot? Chara => _game.Chara;

    // The --screen hyperpop and hyperreset shots open one popup, so it can be photographed.
    internal void OpenRowForShot(int row) { _open = row; Dirty = true; }
    internal void AskResetForShot() { _resetAsk = true; Dirty = true; }

    // Esc closes the popup first: the game calls this before it closes the window.
    internal bool EscPopup()
    {
        if (_open < 0 && !_resetAsk) return false;
        _open = -1;
        _resetAsk = false;
        Dirty = true;
        return true;
    }

    public override void OnClosed()
    {
        _open = -1;
        _resetAsk = false;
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
            if (_open >= 0) root.AddChild(ModalPopup(Popup(_open, chara)));
            if (_resetAsk) root.AddChild(ModalPopup(ResetAsk()));
        }
        Host.AddChild(root);
    }

    // One row: its level digits (right of the baked Lv.) and its plus, which opens the popup; a row that cannot go up draws the
    // greyed plus and takes no click.
    private GameObject Row(int row, CharaSlot chara)
    {
        int id = HyperStat.Terms[row];
        int y = RowY(row);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(0, y, Rect().Width, _lay.Get("rowH", 20))));
        var digits = new GameObject { NoHit = true };
        digits.Add(new Rect(new Rectangle(_lay.Get("lvX", 176), _lay.Get("lvY", 3), _lay.Get("lvW", 24), _lay.Get("textH", 12))));
        digits.Add(new Text { Value = () => HyperStat.LevelOf(chara, id).ToString(), Line = TextLine.Top });
        o.AddChild(digits);
        var plus = new Rectangle(_lay.Get("plusX", 138), _lay.Get("plusY", -1),
            _lay.Get("plusSize", 16), _lay.Get("plusSize", 16));
        o.AddChild(PopButton(plus, "ui/hyper_plus", HyperStat.CanUp(chara, id), () => { _open = row; Dirty = true; }));
        return o;
    }

    // The points left, right of the baked POINT.
    private GameObject Points(CharaSlot chara)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(_lay.Get("pointX", 60), _lay.Get("pointY", 456), _lay.Get("pointW", 120), _lay.Get("textH", 12))));
        o.Add(new Text { Value = () => HyperStat.Left(chara).ToString(), Line = TextLine.Top });
        return o;
    }

    // RESET: live while the purse covers it, otherwise the greyed art.
    private GameObject ResetButton(CharaSlot chara)
    {
        var box = new Rectangle(_lay.Get("resetX", 138), _lay.Get("resetY", 448), _lay.Get("resetW", 66), _lay.Get("resetH", 24));
        return PopButton(box, "ui/hyper_reset", HyperStat.CanReset(chara), () => { _resetAsk = true; Dirty = true; });
    }

    // The level up popup of one row. Every click spends or refunds the points right away, so the popup always shows the row as it
    // stands: its level, the level one more click reaches, the points left and the cost of that level.
    private GameObject Popup(int row, CharaSlot chara)
    {
        int id = HyperStat.Terms[row];
        int level = HyperStat.LevelOf(chara, id);
        int boxX = _lay.Get("popX", 0), boxY = _lay.Get("popY", 124);
        int w = _lay.Get("popW", 212), h = _lay.Get("popH", 230);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(boxX, boxY, w, h)));
        o.Add(new Picture("ui/hyper_pop.png", 0, 0));
        int close = _lay.Get("popCloseSize", 11);
        o.AddChild(FixedButton(new Rectangle(_lay.Get("popCloseX", 191), _lay.Get("popCloseY", 10), close, close),
            "ui/hyper_x.png", () => { _open = -1; Dirty = true; }));
        // The Lv. bar: the level now, and the level the next plus reaches (15 at 15, so the right side never reads empty).
        o.AddChild(Number(level.ToString(), _lay.Get("popLvX", 65), _lay.Get("popLvY", 79),
            _lay.Get("popLvW", 30), TextAlign.Left, BarInk));
        o.AddChild(Number(Math.Min(level + 1, HyperStat.MaxLevel).ToString(), _lay.Get("popLvRightX", 162), _lay.Get("popLvY", 79),
            _lay.Get("popLvW", 30), TextAlign.Left, BarInk));
        // Current Points (the points left) and Required Points (the cost of the next level, a dash at 15); both end at the same right edge.
        int right = _lay.Get("popPointRightX", 192);
        int numW = _lay.Get("popNumW", 60);
        o.AddChild(Number(HyperStat.Left(chara).ToString(), right - numW, _lay.Get("popPointY", 137), numW, TextAlign.Right));
        o.AddChild(Number(level < HyperStat.MaxLevel ? HyperStat.Cost[level].ToString() : "-",
            right - numW, _lay.Get("popRequireY", 162), numW, TextAlign.Right));
        int btnY = _lay.Get("popActY", 104), btnH = _lay.Get("popActH", 20);
        o.AddChild(PopButton(new Rectangle(_lay.Get("popMinusX", 13), btnY, _lay.Get("popMinusW", 45), btnH),
            "ui/hyper_pop_minus", level > 0, () => { HyperStat.Down(chara, id); Changed(); }));
        o.AddChild(PopButton(new Rectangle(_lay.Get("popPlusX", 60), btnY, _lay.Get("popPlusW", 45), btnH),
            "ui/hyper_pop_plus", HyperStat.CanUp(chara, id), () => { HyperStat.Up(chara, id); Changed(); }));
        o.AddChild(PopButton(new Rectangle(_lay.Get("popMaxX", 107), btnY, _lay.Get("popMaxW", 92), btnH),
            "ui/hyper_pop_max", HyperStat.MaxTo(chara, id) > level, () => { HyperStat.SetLevel(chara, id, HyperStat.MaxTo(chara, id)); Changed(); }));
        return o;
    }

    // The ink of the baked Lv. bar: the official digits there are dark on the light plate.
    private static readonly Color BarInk = new(62, 74, 90);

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

    // One point went in or came back: the window rebuilds and the save follows. The stats do not move yet (T-20261114000518).
    private void Changed()
    {
        Dirty = true;
        _game.HyperChanged();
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
        _open = -1;
        Dirty = true;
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
            "hyper_bg", "hyper_pop", "hyper_x",
            "hyper_plus_n", "hyper_plus_h", "hyper_plus_p", "hyper_plus_d",
            "hyper_reset_n", "hyper_reset_h", "hyper_reset_p", "hyper_reset_d",
            "hyper_pop_plus_n", "hyper_pop_plus_h", "hyper_pop_plus_p", "hyper_pop_plus_d",
            "hyper_pop_minus_n", "hyper_pop_minus_h", "hyper_pop_minus_p", "hyper_pop_minus_d",
            "hyper_pop_max_n", "hyper_pop_max_h", "hyper_pop_max_p", "hyper_pop_max_d",
        })
            _game.LoadTexture($"ui/{art}.png");
    }
}

// The game side of the Hyper Stats window (T-20261209142849): the way in from the Character Info window and the save after a
// point moved.
public partial class MushTownGame
{
    // The Character Info window's Hyper Stats button opens the window, and closes it again.
    internal void ToggleHyperWindow() => ToggleWindow(HotkeyAction.HyperStat);

    // A point went in or came back, or the reset ran: the levels live in the save. The stats and the damage do not change yet
    // (T-20261114000518).
    internal void HyperChanged()
    {
        SaveChara();
        if (WindowFor(HotkeyAction.HyperStat) is { } window) window.Dirty = true;
    }
}
