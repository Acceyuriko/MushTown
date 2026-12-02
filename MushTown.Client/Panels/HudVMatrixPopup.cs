using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The popups of the V Matrix window (UI/VMatrixUI.img/vSkillUpgradePopUp). A click on a node opens the upgrade box: a preview level the Add 1, Add Max and Reset buttons move,
// and Enhance, which pays the V points and saves at once, plays the burst on the node and then shows the result box. The top Reset button asks first (SysPopUi), then
// gives the V points back and takes ResetMeso. A short purse shows a one-button notice. All of them are modal, draggable by their body, and Esc closes the top one.
// The upgrade and the result box carry their fixed texts in the art; the numbers and the "Rank" words are drawn here in MapleStory (the WZ asks Arial and GyeokdongRg).
// The texts of the reset question and of the two "not enough" notices are not in the WZ: they are this game's own (unverified).
public sealed partial class VMatrixWindow
{
    internal enum Stage { None, Upgrade, Effect, Result }

    private Stage _stage;
    private VNode? _node; // the node of the open box
    private int _to; // the preview level (Upgrade), then the level it reached (Effect, Result)
    private int _from; // the level before the Enhance: the result box shows it
    private float _fxStart; // where the burst starts, in seconds (0; a shot poses a later frame)
    private Point _popCenter; // the center of the popup in the window: a drag moves it, the next stage keeps it
    private Rect? _popRect;
    private bool _resetAsk;
    private string _notice = "";

    private static readonly Color _owned = new(0x9c, 0xad, 0xb3), _total = new(0xbe, 0xf4, 0xff), _short = new(255, 96, 96);

    private CharaSlot Chara => _game.Chara!;

    private void OpenUpgrade(VNode node)
    {
        _node = node;
        _to = Math.Min(VMatrixData.Level(Chara, node) + 1, node.MaxLevel);
        _stage = Stage.Upgrade;
        _popCenter = new Point(_lay.Get("popCx", 253), _lay.Get("popCy", 362));
        Dirty = true;
    }

    // A dragged box stays where it is through a rebuild: the center of the box on the screen is kept before the content is built again.
    private void KeepCenter()
    {
        if (_popRect is not { } r) return;
        _popCenter = new Point(r.Offset.X + r.Size.X / 2, r.Offset.Y + r.Size.Y / 2);
    }

    private void SetStage(Stage stage)
    {
        KeepCenter();
        _stage = stage;
        Dirty = true;
    }

    internal void Enhance()
    {
        var data = _game.VMatrix;
        var node = _node!;
        _from = VMatrixData.Level(Chara, node);
        if (!data.TryUpgrade(Chara, node, _to))
        {
            _notice = "Not enough V Points.";
            KeepCenter();
            Dirty = true;
            return;
        }
        _game.SaveMatrixChange();
        _fxStart = 0;
        SetStage(Stage.Effect);
    }

    private void ClosePopup()
    {
        _stage = Stage.None;
        Dirty = true;
    }

    // The top Reset button: the question first (the button only works while some V points sit in nodes).
    internal void AskReset()
    {
        _resetAsk = true;
        Dirty = true;
    }

    private void ConfirmReset()
    {
        _resetAsk = false;
        Dirty = true;
        if (!_game.VMatrix.TryReset(Chara))
        {
            _notice = $"Not enough mesos.\nYou need {_game.VMatrix.ResetMeso:#,##0} mesos.";
            return;
        }
        _game.SaveMatrixChange();
    }

    public override void OnClosed()
    {
        _stage = Stage.None;
        _resetAsk = false;
        _notice = "";
        Dirty = true;
    }

    // Esc closes the top layer: the notice, then the reset question, then the upgrade or result box; false when none is open.
    internal bool EscPopup()
    {
        if (_notice != "") _notice = "";
        else if (_resetAsk) _resetAsk = false;
        else if (_stage != Stage.None) _stage = Stage.None;
        else return false;
        KeepCenter();
        Dirty = true;
        return true;
    }

    private Rectangle PopBox(int w, int h) => new(_popCenter.X - w / 2, _popCenter.Y - h / 2, w, h);

    private void AddPopups(GameObject root)
    {
        if (_stage == Stage.Result) root.AddChild(ModalPopup(ResultPopup()));
        else if (_stage != Stage.None) root.AddChild(ModalPopup(UpgradePopup(_stage == Stage.Effect)));
        int w = _lay.Get("noticeW", 318), h = _lay.Get("noticeH", 160);
        var box = new Rectangle(_lay.Get("popCx", 253) - w / 2, _lay.Get("popCy", 362) - h / 2, w, h);
        if (_resetAsk)
        {
            var lines = _game.Ui.Wrap($"Reset all nodes and get the V Points back?\nIt costs {_game.VMatrix.ResetMeso:#,##0} mesos.\nContinue?", _lay.Get("noticeTextW", 286));
            root.AddChild(ModalPopup(SysPopUi.Build(box, lines, ConfirmReset, EscReset, _lay, _lay.Get("noticeTextY", 34))));
        }
        else if (_notice != "")
        {
            root.AddChild(ModalPopup(SysPopUi.BuildOk(box, _game.Ui.Wrap(_notice, _lay.Get("noticeTextW", 286)), () => EscPopup(),
                _lay.Get("noticeTextY", 34), _lay.Get("noticeLineStep", 17), _lay.Get("noticeTextPad", 32), _lay.Get("noticeOkY", 115), _lay.Get("noticeFontPx", 12), _lay)));
        }
    }

    private void EscReset()
    {
        _resetAsk = false;
        Dirty = true;
    }

    // The upgrade box. While the burst plays (frozen) a cover over it takes the clicks.
    private GameObject UpgradePopup(bool frozen)
    {
        var data = _game.VMatrix;
        var node = _node!;
        var box = PopBox(_lay.Get("popW", 340), _lay.Get("popH", 491));
        var o = new GameObject();
        _popRect = o.Add(new Rect(box));
        o.Add(new Picture("ui/vmatrix_pop_bg.png", 0, 0));
        o.Add(new DragHandle());
        o.AddChild(Core(node, () => _to));
        int px = _lay.Get("popInfoPx", 12);
        Func<int> level = () => frozen ? _from : VMatrixData.Level(Chara, node); // the Enhance already paid: the burst still shows the box as it was
        Func<int> owned = () => Chara.VPoints + (frozen ? data.Cost(node, _from, _to) : 0);
        o.AddChild(Label(() => data.Spent(node, _to).ToString(), _lay.Get("curX", 162), _lay.Get("costY", 158), px, () => Color.White, TextAlign.Center));
        o.AddChild(Label(() => data.Spent(node, node.MaxLevel).ToString(), _lay.Get("totX", 195), _lay.Get("costY", 158), px, () => _total, TextAlign.Center));
        o.AddChild(Rank(() => level(), _lay.Get("beforeX", 97), _lay.Get("rankY", 226), NodeTip.Cyan));
        o.AddChild(Rank(() => _to, _lay.Get("afterX", 232), _lay.Get("rankY", 226), Color.White));
        o.AddChild(Label(() => owned().ToString("#,##0"), _lay.Get("ownedRight", 286), _lay.Get("ownedY", 295), px, () => _owned, TextAlign.Right));
        o.AddChild(Label(() => data.Cost(node, level(), _to).ToString("#,##0"), _lay.Get("requiredRight", 286), _lay.Get("requiredY", 320), px,
            () => data.Cost(node, level(), _to) > owned() ? _short : Color.White, TextAlign.Right));

        const string noMore = "Either the max was already set, or you don't have enough V Points.";
        int smallW = _lay.Get("smallBtnW", 70), smallH = _lay.Get("smallBtnH", 22), smallY = _lay.Get("smallBtnY", 349);
        o.AddChild(PopButton("ui/vmatrix_plus", _lay.Get("plusX", 61), smallY, smallW, smallH, () => _to++, () => !data.CanRaise(Chara, node, _to),
            () => data.CanRaise(Chara, node, _to) ? "Set to enhance 1 more rank." : noMore));
        o.AddChild(PopButton("ui/vmatrix_max", _lay.Get("maxX", 135), smallY, smallW, smallH, () => _to = data.MaxAffordable(Chara, node), () => _to >= data.MaxAffordable(Chara, node),
            () => _to < data.MaxAffordable(Chara, node) ? "Set the max rank possible based on how many V Points you have" : noMore));
        o.AddChild(PopButton("ui/vmatrix_init", _lay.Get("initX", 209), smallY, smallW, smallH, () => _to = level(), () => _to == level(),
            () => "Reset the currently set enhancement rank."));
        int bigW = _lay.Get("bigBtnW", 86), bigH = _lay.Get("bigBtnH", 23), bigY = _lay.Get("bigBtnY", 444);
        o.AddChild(PopButton("ui/vmatrix_enhance", _lay.Get("enhanceX", 80), bigY, bigW, bigH, Enhance, () => _to == level(), null));
        o.AddChild(PopButton("ui/vmatrix_cancel", _lay.Get("cancelX", 174), bigY, bigW, bigH, ClosePopup, () => false, null));
        if (frozen)
        {
            o.AddChild(Burst());
            var cover = new GameObject();
            cover.Add(new Rect(new Rectangle(0, 0, box.Width, box.Height)));
            cover.Add(new Button { Kind = ButtonKind.Silent });
            o.AddChild(cover);
        }
        return o;
    }

    // The box after the burst: the node at its new level, "Enhancement complete!" and "Rank Up" (in the art), the two ranks, Confirm.
    private GameObject ResultPopup()
    {
        var node = _node!;
        var box = PopBox(_lay.Get("resW", 340), _lay.Get("resH", 351));
        var o = new GameObject();
        _popRect = o.Add(new Rect(box));
        o.Add(new Picture("ui/vmatrix_res_bg.png", 0, 0));
        o.Add(new DragHandle());
        o.AddChild(Core(node, () => _to));
        o.AddChild(Rank(() => _from, _lay.Get("resBeforeX", 93), _lay.Get("resRankY", 229), NodeTip.Cyan));
        o.AddChild(Rank(() => _to, _lay.Get("resAfterX", 237), _lay.Get("resRankY", 229), Color.White));
        o.AddChild(PopButton("ui/vmatrix_done", _lay.Get("doneX", 127), _lay.Get("doneY", 304), _lay.Get("bigBtnW", 86), _lay.Get("bigBtnH", 23), ClosePopup, () => false, null));
        return o;
    }

    // The node of the box: its cell art at the node's level, then the glow frame over it (both boxes draw the upgrade box art; the result box has the same one at the same origin).
    private GameObject Core(VNode node, Func<int> level)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(0, 0, _lay.Get("popW", 340), _lay.Get("popH", 491))));
        var cell = new GameObject();
        cell.Add(new Rect(new Rectangle(_lay.Get("coreX", 175) - _lay.Get("cellOriginX", 34), _lay.Get("coreY", 92) - _lay.Get("cellOriginY", 39), _lay.Get("cellW", 58), _lay.Get("cellH", 68))));
        cell.Add(new NodeCell(node, level));
        o.AddChild(cell);
        var glow = new GameObject();
        glow.Add(new Rect(new Rectangle(_lay.Get("coverX", 132), _lay.Get("coverY", 43), _lay.Get("coverW", 76), _lay.Get("coverH", 86))));
        glow.Add(new Picture("ui/vmatrix_pop_cover.png", 0, 0));
        o.AddChild(glow);
        return o;
    }

    // A rank: the level in the big size and "Rank" after it in the small size, both from the left edge x.
    private static GameObject Rank(Func<int> level, int x, int y, Color ink)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(0, 0, 1, 1)));
        o.Add(new PopRank(level, x, y, _lay.Get("popNumPx", 18), _lay.Get("popGradePx", 14), _lay.Get("gradeDy", 3), _lay.Get("rankGap", 4), ink));
        return o;
    }

    internal static GameObject Label(Func<string> text, int x, int y, int px, Func<Color> ink, TextAlign align)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(0, 0, 1, 1)));
        o.Add(new PopLabel(text, x, y, px, ink, align));
        return o;
    }

    internal static GameObject PopButton(string stem, int x, int y, int w, int h, Action onClick, Func<bool> disabled, Func<string>? tip, int tipWrapW = 0)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { if (!disabled()) onClick(); } });
        o.Add(new StateArt(stem, 0, 0, true, disabled));
        if (tip != null) o.Add(new HoverTip(tip, false, tipWrapW));
        return o;
    }

    private GameObject Burst()
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(_lay.Get("fxX", 175), _lay.Get("fxY", 92), 1, 1)));
        o.Add(new VMatrixBurst("ui/vmatrix_fx_", VMatrixData.FxFrames, (VMatrixData.FxAnchorX, VMatrixData.FxAnchorY), _fxStart, _lay.Get("fxFrameMs", 60) / 1000f, _lay.Get("fxTotalMs", 1000) / 1000f, () => SetStage(Stage.Result)));
        return o;
    }

    // The shot poses: the upgrade box on a node at a preview level; the burst at a time and the result box (both after a real Enhance, as the click does it, without the save).
    internal void ShowUpgradeForShot(VNode node, int to)
    {
        OpenUpgrade(node);
        _to = to;
    }

    internal void ShowEnhancedForShot(VNode node, int to, Stage stage, float seconds)
    {
        _node = node;
        _from = VMatrixData.Level(Chara, node);
        _to = to;
        _game.VMatrix.TryUpgrade(Chara, node, to);
        _fxStart = seconds;
        _stage = stage;
        _popCenter = new Point(_lay.Get("popCx", 253), _lay.Get("popCy", 362));
        Dirty = true;
    }
}

// One line of MapleStory text at a spot of its owner's box: left edge, center or right edge at x.
public sealed class PopLabel : Component, IDrawable
{
    private readonly Func<string> _text;
    private readonly int _x, _y, _px;
    private readonly Func<Color> _ink;
    private readonly TextAlign _align;
    public PopLabel(Func<string> text, int x, int y, int px, Func<Color> ink, TextAlign align) { _text = text; _x = x; _y = y; _px = px; _ink = ink; _align = align; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var t = gfx.Ui.GetSized(_text(), _px);
        int x = _align switch { TextAlign.Center => _x - t.Width / 2, TextAlign.Right => _x - t.Width, _ => _x };
        gfx.Sb.Draw(t, new Vector2(r.X + x, r.Y + _y), _ink());
    }
}

// "60 Rank": the level in the big size, then the word "Rank" in the small size after it, its top gradeDy lower.
public sealed class PopRank : Component, IDrawable
{
    private readonly Func<int> _level;
    private readonly int _x, _y, _numPx, _gradePx, _gradeDy, _gap;
    private readonly Color _ink;
    public PopRank(Func<int> level, int x, int y, int numPx, int gradePx, int gradeDy, int gap, Color ink) { _level = level; _x = x; _y = y; _numPx = numPx; _gradePx = gradePx; _gradeDy = gradeDy; _gap = gap; _ink = ink; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var number = gfx.Ui.GetSized(_level().ToString(), _numPx);
        gfx.Sb.Draw(number, new Vector2(r.X + _x, r.Y + _y), _ink);
        gfx.Sb.Draw(gfx.Ui.GetSized("Rank", _gradePx), new Vector2(r.X + _x + number.Width + _gap, r.Y + _y + _gradeDy), _ink);
    }
}

// A burst of frames (one canvas each, the origin at one spot): the Enhance burst (10 WZ frames) and the gem open animation, one frame per frameTime, the last one held until total seconds; then done runs once.
// The frame art is stem + index + ".png" and every canvas has the same anchor.
public sealed class VMatrixBurst : Component, IDrawable
{
    private readonly string _stem;
    private readonly int _frames, _anchorX, _anchorY;
    private readonly float _frameTime, _total;
    private readonly Action _done;
    private float _time;
    private bool _finished;
    public VMatrixBurst(string stem, int frames, (int X, int Y) anchor, float start, float frameTime, float total, Action done)
    {
        _stem = stem; _frames = frames; (_anchorX, _anchorY) = anchor; _time = start; _frameTime = frameTime; _total = total; _done = done;
    }

    public override void Update(float dt)
    {
        _time += dt;
        if (_finished || _time < _total) return;
        _finished = true;
        _done();
    }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int frame = Math.Min((int)(_time / _frameTime), _frames - 1);
        gfx.Sb.Draw(gfx.Tex($"{_stem}{frame}.png"), new Vector2(r.X - _anchorX, r.Y - _anchorY), Color.White);
    }
}
