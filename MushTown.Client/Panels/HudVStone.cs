using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The Use Nodestones box (UI/VMatrixUI.img/coreGemStoneOpen) of a V point item (any gemstone of Etc/VCore.img coreGemstone that gives V points, the plain Nodestone too): a double-click in
// the bag opens it, you type or step the quantity (up to what the bag has and the 9999 V point cap leaves room for, Progression.MaxVPointUse), Confirm uses them all at once
// (Progression.UseVPointItem, saved at once), the gem animation plays over the box and the result box follows. Modal, draggable by its body.
// A gem with an openCore whose node is still locked (VMatrixData.Unlocks: Mirror World and Mitra's, the two GemOnly nodes) unlocks the node with its first use and gives V points for the
// others: the V Points Obtained row counts that way, and the result shows the unlocked node first ("Node unlocked!"), then the V points of the rest (a second page, when there are some).
// The animation is the WZ open/ani, ani1, ani2 or ani3 of the item's GemAnim (25 frames, no delay in the WZ: fxFrameMs is our own, unverified), drawn from the box top-left, the gem
// icon hidden while it plays. Esc closes the whole window at any time (the use is already paid and saved at Confirm, so an Esc during the animation skips the result box, like the Enhance burst).
// The texts of the boxes are baked in the art; the numbers are MapleStory (the WZ asks Arial). The two tips of the disabled buttons are the WZ texts.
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
    internal enum Stage { Quantity, Effect, Result }

    private Stage _stage;
    private bool _unlocks; // the first use of this gem unlocks its node (read when the box opens; it stays after the Confirm)
    private int _unlocked; // the node the result shows as unlocked (0 = none)
    private bool _unlockPage; // the result page is the unlock page, not the V point page
    private int _used, _ownedBefore, _vBefore, _maxBefore; // what the animation still shows of the box (the use is already paid): the quantity, the bag, the V points and the cap it had
    private float _fxStart; // where the animation starts, in seconds (0; a shot poses a later frame)
    private Point _center; // the center of the box on the screen: a drag moves it, the next box keeps it
    private Rect? _popRect;

    public VStoneWindow(MushTownGame game) : base(HotkeyAction.VStone) { _game = game; }

    // The window is the whole screen (the blocker of the modal box); the boxes sit in it.
    public override Rectangle Rect() => new(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight);
    public override Rectangle TitleRect() => Rectangle.Empty;
    public override Point LayoutPos() => Point.Zero;

    private CharaSlot Chara => _game.Chara!;
    private ItemData Item => _game.Items[_id];
    private int Max() => Progression.MaxVPointUse(Chara, Item, _unlocks);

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
        _stage = Stage.Quantity;
        _unlocks = _game.VMatrix.Unlocks(Chara, Item);
        _center = new Point(_lay.Get("cx", 683), _lay.Get("cy", 384));
        SetCount(1);
        _field.Focus(Keyboard.GetState());
        _game.ShowWindow(HotkeyAction.VStone);
    }

    public override void OnClosed()
    {
        _field.Unfocus();
        _stage = Stage.Quantity;
    }

    private void Close()
    {
        OnClosed();
        Show = false;
    }

    private void Confirm()
    {
        int n = Count();
        int owned = Inventory.Count(Chara, "use", _id), points = Chara.VPoints, max = Max();
        if (n == 0 || !Progression.UseVPointItem(Chara, Item, n, _unlocks)) return;
        _game.SaveVStoneUse();
        (_used, _ownedBefore, _vBefore, _maxBefore) = (n, owned, points, max);
        _unlocked = _unlocks ? Item.OpenCore : 0;
        _unlockPage = _unlocked != 0;
        SetStage(Stage.Effect);
    }

    private void SetStage(Stage stage)
    {
        var r = _popRect!;
        _center = new Point(r.Offset.X + r.Size.X / 2, r.Offset.Y + r.Size.Y / 2); // a dragged box stays where it is under the next one
        _stage = stage;
        _fxStart = 0;
        Dirty = true;
    }

    // The Confirm of the result box: the V point page after the unlock page (when the use gave points too), else the window closes.
    private void NextPage()
    {
        if (_unlockPage && Progression.VPointsOf(Item, _used, _unlocks) > 0)
        {
            _unlockPage = false;
            SetStage(Stage.Result);
        }
        else Close();
    }

    // The typing mode of the box (the game calls it each frame while the window is open): the digits go to the field, Enter confirms. Esc is the game's own layer.
    internal void UpdateKeys(KeyboardState kb, float dtMs)
    {
        var key = _field.Read(kb, dtMs);
        if (_stage != Stage.Quantity)
        {
            if (_stage == Stage.Result && key == FieldKey.Submit) NextPage();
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
        foreach (string art in new[] { "open_bg", "res_bg", "res_text", "res_icon", "res_unlock", "res_cover" }) _game.LoadTexture($"ui/vgem_{art}.png");
        for (int i = 0; i < VMatrixData.GemFxFrames; i++) _game.LoadTexture($"ui/vgem_fx{Item.GemAnim}_{i}.png");
        foreach (string stem in new[] { "confirm", "cancel", "up", "down", "max", "done" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" }) _game.LoadTexture($"ui/vgem_{stem}{state}.png");
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.AddChild(ModalPopup(_stage == Stage.Result ? ResultBox() : QuantityBox(_stage == Stage.Effect)));
        Host.AddChild(root);
    }

    private Rectangle Box(int w, int h) => new(_center.X - w / 2, _center.Y - h / 2, w, h);

    private static GameObject Part(Rectangle at)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(at));
        return o;
    }

    // The quantity box. While the animation plays (frozen) it shows the numbers as they were, the gem icon is the animation, and a cover over it takes the clicks.
    private GameObject QuantityBox(bool frozen)
    {
        var box = Box(_lay.Get("openW", 285), _lay.Get("openH", 470));
        var o = new GameObject();
        _popRect = o.Add(new Rect(box));
        o.Add(new Picture("ui/vgem_open_bg.png", 0, 0));
        o.Add(new DragHandle());
        int size = _lay.Get("iconSize", 64), px = _lay.Get("textPx", 12);
        if (!frozen)
        {
            var icon = Part(new Rectangle(_lay.Get("iconX", 113), _lay.Get("iconY", 63), size, size));
            icon.Add(new InvItem(() => Item.Image, 0, true));
            o.AddChild(icon);
        }
        o.AddChild(VMatrixWindow.Label(() => (frozen ? _ownedBefore : Inventory.Count(Chara, "use", _id)).ToString(), _lay.Get("ownedX", 123), _lay.Get("ownedY", 134), px, () => Color.White, TextAlign.Left));
        var field = new GameObject();
        field.Add(new Rect(new Rectangle(_lay.Get("fieldX", 139), _lay.Get("fieldY", 200), _lay.Get("fieldW", 48), _lay.Get("fieldH", 15))));
        field.Add(_field);
        o.AddChild(field);
        o.AddChild(VMatrixWindow.Label(() => (frozen ? _vBefore : Chara.VPoints).ToString(), _lay.Get("vOwnedRight", 230), _lay.Get("vOwnedY", 308), px, () => new Color(0xba, 0xdd, 0xe0), TextAlign.Right));
        Func<int> shownCount = () => frozen ? _used : Count(), shownMax = () => frozen ? _maxBefore : Max(); // the buttons keep their grays while the animation plays
        o.AddChild(VMatrixWindow.Label(() => Progression.VPointsOf(Item, shownCount(), _unlocks).ToString(), _lay.Get("vGetRight", 231), _lay.Get("vGetY", 339), px, () => Color.White, TextAlign.Right));
        int wrap = _lay.Get("tipW", 260);
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_max", _lay.Get("maxX", 44), _lay.Get("maxY", 196), _lay.Get("maxW", 44), _lay.Get("maxH", 23), () => SetCount(Max()),
            () => shownCount() >= shownMax(), () => shownCount() >= shownMax() ? MaxTip : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_up", _lay.Get("upX", 197), _lay.Get("upY", 196), _lay.Get("upW", 22), _lay.Get("upH", 23), () => SetCount(Count() + 1),
            () => shownCount() >= shownMax(), () => shownCount() >= shownMax() ? MoreTip : "", wrap));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_down", _lay.Get("downX", 220), _lay.Get("downY", 196), _lay.Get("downW", 22), _lay.Get("downH", 23), () => SetCount(Count() - 1),
            () => shownCount() <= 1, null));
        int bw = _lay.Get("btnW", 84), bh = _lay.Get("btnH", 30), by = _lay.Get("btnY", 410);
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_confirm", _lay.Get("confirmX", 59), by, bw, bh, Confirm, () => shownCount() == 0, null));
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_cancel", _lay.Get("cancelX", 146), by, bw, bh, Close, () => false, null));
        if (frozen)
        {
            var fx = new GameObject { NoHit = true };
            fx.Add(new Rect(new Rectangle(0, 0, 1, 1)));
            fx.Add(new VMatrixBurst($"ui/vgem_fx{Item.GemAnim}_", VMatrixData.GemFxFrames, (VMatrixData.GemFxAnchorX, VMatrixData.GemFxAnchorY), _fxStart,
                _lay.Get("fxFrameMs", 60) / 1000f, _lay.Get("fxTotalMs", 1500) / 1000f, () => SetStage(Stage.Result)));
            o.AddChild(fx);
            var cover = new GameObject();
            cover.Add(new Rect(new Rectangle(0, 0, box.Width, box.Height)));
            cover.Add(new Button { Kind = ButtonKind.Silent });
            o.AddChild(cover);
        }
        return o;
    }

    private GameObject ResultBox()
    {
        var box = Box(_lay.Get("resultW", 294), _lay.Get("resultH", 291));
        var o = new GameObject();
        _popRect = o.Add(new Rect(box));
        o.Add(new Picture("ui/vgem_res_bg.png", 0, 0));
        o.Add(new DragHandle());
        var text = Part(new Rectangle(_lay.Get("resultTextX", 24), _lay.Get("resultTextY", 145), _lay.Get("resultTextW", 246), _lay.Get("resultTextH", 118)));
        if (_unlockPage)
        {
            AddUnlockedNode(o);
            text.Add(new Picture("ui/vgem_res_unlock.png", 0, 0));
            o.AddChild(text);
        }
        else
        {
            var orb = Part(new Rectangle(_lay.Get("resultIconX", 96), _lay.Get("resultIconY", 34), _lay.Get("resultIconW", 104), _lay.Get("resultIconH", 103)));
            orb.Add(new Picture("ui/vgem_res_icon.png", 0, 0));
            o.AddChild(orb);
            text.Add(new Picture("ui/vgem_res_text.png", 0, 0));
            o.AddChild(text);
            o.AddChild(VMatrixWindow.Label(() => $"{Progression.VPointsOf(Item, _used, _unlocks)} P", _lay.Get("gainCx", 146), _lay.Get("gainY", 147), _lay.Get("textPx", 12), () => Color.White, TextAlign.Center));
        }
        o.AddChild(VMatrixWindow.PopButton("ui/vgem_done", _lay.Get("doneX", 104), _lay.Get("doneY", 244), _lay.Get("doneW", 86), _lay.Get("doneH", 23), NextPage, () => false, null));
        return o;
    }

    // The node the result box shows as unlocked: its icon and the glow frame over it (the icon sits where the cell art of the Matrix puts it: WZ result openSkillCore 152,90 is the cell anchor, so the icon is at +13,+12 from it minus the anchor 34,39; the cell art itself is not drawn).
    private void AddUnlockedNode(GameObject o)
    {
        var node = _game.VMatrix.Node(_unlocked);
        _game.LoadTexture($"ui/vmatrix_node_{node.Id}.png");
        var icon = Part(new Rectangle(_lay.Get("nodeX", 131), _lay.Get("nodeY", 63), _lay.Get("nodeSize", 32), _lay.Get("nodeSize", 32)));
        icon.Add(new Picture($"ui/vmatrix_node_{node.Id}.png", 0, 0));
        o.AddChild(icon);
        var glow = Part(new Rectangle(_lay.Get("coverX", 109), _lay.Get("coverY", 41), _lay.Get("coverW", 76), _lay.Get("coverH", 86)));
        glow.Add(new Picture("ui/vgem_res_cover.png", 0, 0));
        o.AddChild(glow);
    }

    // The shot poses: the box with a quantity typed; the animation at a time, and the result box (both after a real use of that quantity, as the Confirm does it, without the save).
    internal void PoseForShot(int id, int count, Stage stage, float fxSeconds = 0, bool secondPage = false)
    {
        Open(id);
        SetCount(count);
        if (stage == Stage.Quantity) return;
        Sync(); // the box has to be built once before it can be confirmed (the center is read off it)
        Confirm();
        if (stage == Stage.Result) SetStage(Stage.Result);
        else _fxStart = fxSeconds;
        Sync();
        if (secondPage) NextPage(); // the V point page after the unlock page
    }
}

public partial class MushTownGame
{
    private readonly VStoneWindow _vstoneWindow; // the Use Nodestones box (a double-clicked V point item)

    // The Use Nodestones box changed the save (V points and the bag): write it to the save file.
    internal void SaveVStoneUse() => SaveChara();
}
