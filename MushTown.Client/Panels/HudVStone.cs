using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The Use Nodestones box (UI/VMatrixUI.img/coreGemStoneOpen) of a V point item (any gemstone of Etc/VCore.img coreGemstone that gives V points, the plain Nodestone too): a double-click in
// the bag opens it, you type or step the quantity (up to what the bag has and the 9999 V point cap leaves room for, Progression.MaxVPointUse), Confirm uses them all at once
// (Progression.UseVPointItem, saved at once) and the result box says how many V points you got. Modal, draggable by its body; Esc closes it like any window.
// No animation (the art has ani*: not made). The common nodes are all open in this game, so every gemstone just gives its V points (the openCore of Amazing, Mirror World and
// Mitra's is ignored). The texts of the two boxes are baked in the art; the numbers are MapleStory (the WZ asks Arial). The two tips of the disabled buttons are the WZ texts.
public sealed class VStoneWindow : UiWindow
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-vstone.json"));
    // The two disabled-button tips are the WZ texts, copied here (not exported). MoreTip = UI/VMatrixUI.img/coreGemStoneOpen/open/button:UP/toolTipDisabled (the up arrow).
    // MaxTip = open/button:All/toolTipDisabled (the MAX button): the WZ text is its first sentence, a literal backslash-r backslash-n text (not a real line break), then the same sentence as MoreTip (we draw them as one wrapped text).
    private const string MoreTip = "You cannot enter a number larger than the amount you own, or one that's larger than the max V Points you can own.";
    private const string MaxTip = "The max number that can be used has been set. " + MoreTip;

    private readonly MushTownGame _game;
    private readonly TextField _field = new(_lay) { DigitsOnly = true, Limit = 4, Ink = Color.Black };
    private int _id; // the item of the box
    private int _gain; // the V points the result box shows
    private bool _result; // the result box, not the quantity box
    private Point _center; // the center of the box on the screen: a drag moves it, the next box keeps it
    private Rect? _popRect;

    public VStoneWindow(MushTownGame game) : base(HotkeyAction.VStone) { _game = game; }

    // The window is the whole screen (the blocker of the modal box); the boxes sit in it.
    public override Rectangle Rect() => new(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight);
    public override Rectangle TitleRect() => Rectangle.Empty;
    public override Point LayoutPos() => Point.Zero;

    private CharaSlot Hero => _game.Hero!;
    private ItemData Item => _game.Items[_id];
    private int Max() => Progression.MaxVPointUse(Hero, Item);

    // The quantity in the field, kept inside 1..Max (0 when nothing can be used).
    private int Count() => Math.Clamp(int.TryParse(_field.Text, out int n) ? n : 1, Math.Min(1, Max()), Max());

    private void SetCount(int n)
    {
        _field.SetText(Math.Clamp(n, Math.Min(1, Max()), Max()).ToString());
        _field.ReplaceOnType = true;
    }

    internal void Open(int id)
    {
        _id = id;
        _result = false;
        _center = new Point(_lay.Get("cx", 683), _lay.Get("cy", 384));
        SetCount(1);
        _field.Focus(Keyboard.GetState());
        _game.ShowWindow(HotkeyAction.VStone);
    }

    public override void OnClosed()
    {
        _field.Unfocus();
        _result = false;
    }

    private void Close()
    {
        OnClosed();
        Show = false;
    }

    private void Confirm()
    {
        int n = Count();
        if (n == 0 || !Progression.UseVPointItem(Hero, Item, n)) return;
        _game.SaveVStoneUse();
        _gain = n * Item.VPoints;
        var r = _popRect!;
        _center = new Point(r.Offset.X + r.Size.X / 2, r.Offset.Y + r.Size.Y / 2); // a dragged box stays where it is under the result box
        _result = true;
        Dirty = true;
    }

    // The typing mode of the box (the game calls it each frame while the window is open): the digits go to the field, Enter confirms. Esc is the game's own layer.
    internal void UpdateKeys(KeyboardState kb, float dtMs)
    {
        var key = _field.Read(kb, dtMs);
        if (_result)
        {
            if (key == FieldKey.Submit) Close();
            return;
        }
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
        foreach (string art in new[] { "open_bg", "res_bg", "res_text", "res_icon" }) _game.LoadTexture($"ui/vgem_{art}.png");
        foreach (string stem in new[] { "confirm", "cancel", "up", "down", "max", "done" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" }) _game.LoadTexture($"ui/vgem_{stem}{state}.png");
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.AddChild(ModalPopup(_result ? ResultBox() : QuantityBox()));
        Host.AddChild(root);
    }

    private Rectangle Box(int w, int h) => new(_center.X - w / 2, _center.Y - h / 2, w, h);

    private static GameObject Part(Rectangle at)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(at));
        return o;
    }

    private GameObject QuantityBox()
    {
        var box = Box(_lay.Get("openW", 285), _lay.Get("openH", 470));
        var o = new GameObject();
        _popRect = o.Add(new Rect(box));
        o.Add(new Picture("ui/vgem_open_bg.png", 0, 0));
        o.Add(new DragHandle());
        int size = _lay.Get("iconSize", 64), px = _lay.Get("textPx", 12);
        var icon = Part(new Rectangle(_lay.Get("iconX", 113), _lay.Get("iconY", 63), size, size));
        icon.Add(new InvItem(() => Item.Image, 0, true));
        o.AddChild(icon);
        o.AddChild(VMatrixWindow.Label(() => Inventory.Count(Hero, "use", _id).ToString(), _lay.Get("ownedX", 123), _lay.Get("ownedY", 134), px, () => Color.White, TextAlign.Left));
        var field = new GameObject();
        field.Add(new Rect(new Rectangle(_lay.Get("fieldX", 139), _lay.Get("fieldY", 200), _lay.Get("fieldW", 48), _lay.Get("fieldH", 15))));
        field.Add(_field);
        o.AddChild(field);
        o.AddChild(VMatrixWindow.Label(() => Hero.VPoints.ToString(), _lay.Get("vOwnedRight", 230), _lay.Get("vOwnedY", 308), px, () => new Color(0xba, 0xdd, 0xe0), TextAlign.Right));
        o.AddChild(VMatrixWindow.Label(() => (Count() * Item.VPoints).ToString(), _lay.Get("vGetRight", 231), _lay.Get("vGetY", 339), px, () => Color.White, TextAlign.Right));
        int wrap = _lay.Get("tipW", 260);
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_max", _lay.Get("maxX", 44), _lay.Get("maxY", 196), _lay.Get("maxW", 44), _lay.Get("maxH", 23), () => SetCount(Max()),
            () => Count() >= Max(), () => Count() >= Max() ? MaxTip : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_up", _lay.Get("upX", 197), _lay.Get("upY", 196), _lay.Get("upW", 22), _lay.Get("upH", 23), () => SetCount(Count() + 1),
            () => Count() >= Max(), () => Count() >= Max() ? MoreTip : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_down", _lay.Get("downX", 220), _lay.Get("downY", 196), _lay.Get("downW", 22), _lay.Get("downH", 23), () => SetCount(Count() - 1),
            () => Count() <= 1, null));
        int bw = _lay.Get("btnW", 84), bh = _lay.Get("btnH", 30), by = _lay.Get("btnY", 410);
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_confirm", _lay.Get("confirmX", 59), by, bw, bh, Confirm, () => Count() == 0, null));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_cancel", _lay.Get("cancelX", 146), by, bw, bh, Close, () => false, null));
        return o;
    }

    private GameObject ResultBox()
    {
        var box = Box(_lay.Get("resultW", 294), _lay.Get("resultH", 291));
        var o = new GameObject();
        _popRect = o.Add(new Rect(box));
        o.Add(new Picture("ui/vgem_res_bg.png", 0, 0));
        o.Add(new DragHandle());
        var orb = Part(new Rectangle(_lay.Get("resultIconX", 96), _lay.Get("resultIconY", 34), _lay.Get("resultIconW", 104), _lay.Get("resultIconH", 103)));
        orb.Add(new Picture("ui/vgem_res_icon.png", 0, 0));
        o.AddChild(orb);
        var text = Part(new Rectangle(_lay.Get("resultTextX", 24), _lay.Get("resultTextY", 145), _lay.Get("resultTextW", 246), _lay.Get("resultTextH", 118)));
        text.Add(new Picture("ui/vgem_res_text.png", 0, 0));
        o.AddChild(text);
        o.AddChild(VMatrixWindow.Label(() => $"{_gain} P", _lay.Get("gainCx", 146), _lay.Get("gainY", 147), _lay.Get("textPx", 12), () => Color.White, TextAlign.Center));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_done", _lay.Get("doneX", 104), _lay.Get("doneY", 244), _lay.Get("doneW", 86), _lay.Get("doneH", 23), Close, () => false, null));
        return o;
    }

    // The shot poses: the box with a quantity typed, and the result box after a real use of that quantity (without the save).
    internal void PoseForShot(int id, int count, bool result)
    {
        Open(id);
        SetCount(count);
        if (!result) return;
        Sync(); // the box has to be built once before it can be confirmed (the center is read off it)
        Confirm();
    }
}

public partial class MushTownGame
{
    private readonly VStoneWindow _vstoneWindow; // the Use Nodestones box (a double-clicked V point item)

    // The Use Nodestones box changed the save (V points and the bag): write it to the save file.
    internal void SaveVStoneUse() => SaveChara();
}
