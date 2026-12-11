using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// One openable window: a host in the one UI scene, a spot on the screen,
// and the rule to rebuild the content when its state changes. A move only
// repoints the host: the children are local and ride it.
public abstract class UiWindow
{
    // Every window that was made. The game walks this list, so the windows
    // are made in the game constructor and need no other wiring.
    public static readonly List<UiWindow> List = new();

    public bool Show;
    public readonly GameObject Host = new(); // the window's root in the one UI scene: its Z is the draw and hit order
    public Scene Scene = null!; // the one UI scene, set when the game builds its HUD: the click point is read from it
    public Point Pos;         // the window top-left on the screen
    public HotkeyAction Action; // the key that opens it
    public Point? Drag;       // the grab offset while the title is held
    private bool _built;      // the content was built at least once
    public bool Dirty;        // the state changed: the content has to be built again

    protected UiWindow(HotkeyAction action)
    {
        Action = action;
        List.Add(this);
    }

    // The window box, relative to its own top-left corner.
    public abstract Rectangle Rect();

    // The box the window swallows clicks with. A window that draws less than
    // its box (the chat without a typing row) says so, or the empty part eats
    // the clicks that belong to the world.
    public virtual Point HitSize() => Rect().Size;

    // The drag limits: at least 80px of the window stays on the screen. On the
    // left it may hang out as far as -Width + 80 (the right 80px show), on the
    // right as far as 1366 - 80 (the left 80px show); the top stays inside, so a
    // window taller than the screen throws here. A window whose side panels
    // must stay reachable overrides this.
    public virtual Point ClampPos(Point p) => MushTownGame.ClampBox(p, Rect().Width, 1366 - 80, 768 - Rect().Bottom);

    // The title strip the player drags the window by, in the same local coords.
    public abstract Rectangle TitleRect();

    // The spot the layout file gives. A reload puts the window back here.
    public abstract Point LayoutPos();

    // The window box on the screen. The rects a window makes are local, so a
    // hand drawn part or a hit test reads this. Pos is always current, so this
    // needs no layout pass.
    public Rectangle ScreenBox() => OnScreen(Rect());

    // A local box of this window on the screen (a window that draws its own
    // parts cannot read the tree's Screen).
    public Rectangle OnScreen(Rectangle local) => new(Pos.X + local.X, Pos.Y + local.Y, local.Width, local.Height);

    // Point a root at a spot without touching its children: a root that was
    // built once keeps its Rect, so a move only writes the offset.
    public static void Place(GameObject host, Point offset, Point size)
    {
        var r = host.Get<Rect>() ?? host.Add(new Rect(new Rectangle()));
        r.Offset = offset;
        r.Size = size;
    }

    // A clickable art button: its box (local to the parent), a click button and the three state art of Image (stem + _n/_h/_p). With on, it shows the pressed art while on is true.
    // The caller adds it to its parent.
    internal static GameObject ImageButton(Rectangle box, string stem, Action onClick, Func<bool>? on = null)
    {
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = onClick });
        o.Add(new Image(stem, on));
        return o;
    }

    // A one-line text that takes no click: its box (x, y, w, h, local to the parent), the alignment, the ink (white by default) and where the
    // line sits in the box down (Top by default; Middle centers it on the font's cap band, for a number in a bar). The Hyper Stats and Inner
    // Ability windows write their numbers and words with it.
    internal static GameObject TextBox(string value, int x, int y, int w, int h, TextAlign align, Color? ink = null, TextLine line = TextLine.Top)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Text { Value = () => value, X = 0, W = w, Line = line, Align = align, Ink = ink ?? Color.White });
        return o;
    }

    // A button that is only usable while live: its art and its click then, the greyed art (<stem>_d.png) and no click when not.
    internal static GameObject PopButton(Rectangle box, string stem, bool live, Action onClick)
    {
        if (live) return ImageButton(box, stem, onClick);
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Picture(stem + "_d.png", 0, 0));
        return o;
    }

    // The same with one fixed picture (art is the whole png name, like Picture takes it).
    internal static GameObject FixedButton(Rectangle box, string art, Action onClick)
    {
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = onClick });
        o.Add(new Picture(art));
        return o;
    }

    // A popup over this window that stops every click behind it: a modal root with a silent blocker the size of the window, then the popup.
    protected GameObject ModalPopup(GameObject popup)
    {
        var root = new GameObject { Modal = true };
        var blocker = new GameObject();
        blocker.Add(new Rect(Rect()));
        blocker.Add(new Button { Kind = ButtonKind.Silent });
        root.AddChild(blocker);
        root.AddChild(popup);
        return root;
    }

    // Build the content for the current state. Every rect it makes is local.
    public abstract void Build();

    // The game opened the window (the content is built right after this).
    public virtual void OnShown() { }

    // The game closed the window (Esc). A window with a draft throws it away.
    public virtual void OnClosed() { }

    // Whether Hide may close the window now (Esc, the key and the menu icon all close through Hide). A window that must not be closed in the middle of something says no.
    public virtual bool CanClose => true;

    // Close the window: the content hook first, then the flag. (A window that writes the two steps itself does the same thing.) Does nothing while CanClose is false.
    public void Hide()
    {
        if (!CanClose) return;
        OnClosed();
        Show = false;
    }

    // A part of the window that drags on its own (the Hyper Stats level up popup): the game calls it every frame, with the mouse
    // button in held, next to the title drag.
    public virtual void DragPart(bool held, int gx, int gy) { }

    // Start a title drag: the game moves the window while the mouse is held.
    public void StartDrag() => Drag = new Point(Scene.LastClick.X - Pos.X, Scene.LastClick.Y - Pos.Y);

    // Rebuild the content when the state changed. A move only repoints the
    // host rect: the children ride it, so the tree is not rebuilt.
    // Returns true when it built again: the buttons are new objects, so the hover the scene holds points at dead ones.
    public bool Sync()
    {
        bool built = !_built || Dirty;
        if (built)
        {
            Dirty = false; // the flag is cleared first: a build that wants a new build says so
            Build();
            _built = true;
        }
        var box = Rect(); // the folded chat sits at the bottom of its open box: the host follows the rect
        Place(Host, Pos + box.Location, HitSize());
        return built;
    }
}
