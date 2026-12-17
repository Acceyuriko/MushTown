using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The Convert box (UI/VMatrixUI.img/vPointTransform) of the V Matrix window: V points are turned into Nodestone items at VMatrixData.TransformValue V points for one Nodestone
// (the user fixed 2 V points = 1 Nodestone). The V Matrix window's Convert button opens it (grayed with the WZ tip when the character has fewer than one Nodestone's V points);
// you type or step the quantity (1 .. MaxTransform, what the V points can pay), Confirm pays the V points and puts the Nodestones in the USE bag (VMatrixData.TryTransform,
// saved at once). The three numbers are the WZ's: the V points owned (vector:myVPoint), the V points to spend (vector:costVPointEA) and the Nodestones obtained
// (vector:coreGemstoneEA). The box art, the two item icons, the arrow and the texts are baked in the background; this draws the numbers, the field and the buttons.
// The background is the WZ art; its "...and can be used for 1 week." tail is painted out by the exporter (ExportVMatrixUi.CoverTransformWeekText) because this game does not
// implement the 7 day expiry (the user approved covering that bit of the official art, 2026-12-04). The rest of the text stays as WZ has it.
// Modal, draggable by its body, Esc closes it.
public sealed class VPointTransformWindow : UiWindow
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-vtransform.json"));
    private readonly MushTownGame _game;
    private readonly TextField _field = new(_lay) { DigitsOnly = true, Limit = 4, Ink = Color.Black };
    private Point _center;

    public VPointTransformWindow(MushTownGame game) : base(HotkeyAction.VPointTransform) { _game = game; }

    // The window is the whole screen (the blocker of the modal box); the box sits in it.
    public override Rectangle Rect() => new(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight);
    public override Rectangle TitleRect() => Rectangle.Empty;
    public override Point LayoutPos() => Point.Zero;

    private CharaSlot Chara => _game.Chara!;
    private int Value => _game.VMatrix.TransformValue; // V points one Nodestone costs (2)
    private int Max() => _game.VMatrix.MaxTransform(Chara);

    // The quantity in the field, kept inside 1..Max (0 when nothing can be converted).
    private int Count() => Math.Clamp(int.TryParse(_field.Text, out int n) ? n : 1, Math.Min(1, Max()), Max());

    private void SetCount(int n)
    {
        _field.SetText(Math.Clamp(n, Math.Min(1, Max()), Max()).ToString());
        _field.ReplaceOnType = true;
    }

    public override void OnShown()
    {
        _center = new Point(_lay.Get("cx", 683), _lay.Get("cy", 384));
        SetCount(1);
        _field.Focus(_game.ReadKeyboard());
    }

    public override void OnClosed() => _field.Unfocus();

    private void Close()
    {
        OnClosed();
        Show = false;
    }

    private void Confirm()
    {
        int n = Count();
        if (n < 1 || !_game.VMatrix.TryTransform(Chara, n)) return;
        _game.SaveVPointTransform();
        Close();
    }

    // The typing mode of the box (the game calls it each frame while the window is open): the digits go to the field, Enter confirms. Esc is the game's own layer.
    internal void UpdateKeys(KeyboardState kb, float dtMs)
    {
        var key = _field.Read(kb, dtMs);
        string text = Count().ToString();
        if (_field.Text != text)
        {
            _field.SetText(text);
            _field.ReplaceOnType = true;
        }
        if (key == FieldKey.Submit) Confirm();
    }

    public override void Build()
    {
        _game.LoadTexture("ui/vtransform_bg.png");
        foreach (string stem in new[] { "confirm", "close", "up", "down", "max" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" }) _game.LoadTexture($"ui/vtransform_{stem}{state}.png");
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.AddChild(ModalPopup(Box()));
        Host.AddChild(root);
    }

    private GameObject Box()
    {
        var box = new Rectangle(_center.X - _lay.Get("openW", 372) / 2, _center.Y - _lay.Get("openH", 445) / 2, _lay.Get("openW", 372), _lay.Get("openH", 445));
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Picture("ui/vtransform_bg.png", 0, 0));
        o.Add(new DragHandle());
        int px = _lay.Get("numPx", 12);
        o.AddChild(VMatrixWindow.Label(() => Chara.VPoints.ToString(), _lay.Get("myVRight", 295), _lay.Get("myVY", 157), px, () => Color.White, TextAlign.Right));
        o.AddChild(VMatrixWindow.Label(() => (Count() * Value).ToString(), _lay.Get("costCx", 114), _lay.Get("numY", 257), px, () => Color.White, TextAlign.Center));
        o.AddChild(VMatrixWindow.Label(() => Count().ToString(), _lay.Get("gemCx", 258), _lay.Get("numY", 257), px, () => Color.White, TextAlign.Center));
        var field = new GameObject();
        field.Add(new Rect(new Rectangle(_lay.Get("fieldX", 84), _lay.Get("fieldY", 295), _lay.Get("fieldW", 120), _lay.Get("fieldH", 16))));
        field.Add(_field);
        o.AddChild(field);
        int wrap = _lay.Get("tipW", 300);
        o.AddChild(VMatrixWindow.PopButton("ui/vtransform_max", _lay.Get("maxX", 258), _lay.Get("maxY", 290), _lay.Get("maxW", 39), _lay.Get("maxH", 22), () => SetCount(Max()),
            () => Count() >= Max(), () => Count() >= Max() ? "Sets all V Points to be converted." : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vtransform_up", _lay.Get("upX", 212), _lay.Get("upY", 290), _lay.Get("upW", 21), _lay.Get("upH", 22), () => SetCount(Count() + 1),
            () => Count() >= Max(), () => Count() >= Max() ? "Either the max was already set, or you don't have enough V Points." : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vtransform_down", _lay.Get("downX", 235), _lay.Get("downY", 290), _lay.Get("downW", 21), _lay.Get("downH", 22), () => SetCount(Count() - 1),
            () => Count() <= 1, null));
        o.AddChild(VMatrixWindow.PopButton("ui/vtransform_confirm", _lay.Get("confirmX", 96), _lay.Get("confirmY", 398), _lay.Get("confirmW", 86), _lay.Get("confirmH", 23), Confirm,
            () => Count() < 1, () => Count() < 1 ? "You don't have enough V Points to proceed with the conversion." : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vtransform_close", _lay.Get("closeX", 190), _lay.Get("closeY", 398), _lay.Get("closeW", 86), _lay.Get("closeH", 23), Close, () => false, null));
        return o;
    }

    // The shot poses: the box with a quantity typed (the V points owned come from the character the shot set up).
    internal void PoseForShot(int count)
    {
        OnShown();
        SetCount(count);
        Dirty = true;
    }
}

public partial class MushTownGame
{
    private readonly VPointTransformWindow _vpointWindow; // the Convert box (the V Matrix window's Convert button)

    // The Convert box changed the save (V points and the Nodestone bag): write it to the save file.
    internal void SaveVPointTransform() => SaveChara();
}
