using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The widgets of the NPC dialogue box: split out of Widgets.cs, nothing changed.

// Talk body lines: the text of the dialogue box (reads the Hud wrap cache).
public sealed class TalkBody : Component, IDrawable
{
    private readonly Func<List<string>> _lines;
    private readonly int _dx, _dy, _step;
    public TalkBody(Func<List<string>> lines, int dx, int dy, int step)
    { _lines = lines; _dx = dx; _dy = dy; _step = step; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int y = r.Y + _dy;
        foreach (string line in _lines())
        {
            gfx.Sb.Draw(gfx.Ui.GetSmall(line), new Vector2(r.X + _dx, y), Color.Black);
            y += _step;
        }
    }
}

// The NPC dialogue box (UI/UIWindow2.img/UtilDlgEx): the top piece with
// the name tab, the middle piece that repeats for every line and the
// bottom piece with the blue button bar. Pass "talk_dlgi" for the item-exchange variant.
public sealed class TalkFrame : Component, IDrawable
{
    private readonly string _prefix;
    public TalkFrame(string prefix = "talk_dlg") => _prefix = prefix;
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var top = gfx.Tex($"ui/{_prefix}_top.png");
        var mid = gfx.Tex($"ui/{_prefix}_mid.png");
        var bottom = gfx.Tex($"ui/{_prefix}_bottom.png");
        gfx.Sb.Draw(top, new Vector2(r.X, r.Y), Color.White);
        int y = r.Y + top.Height;
        int bottomY = r.Bottom - bottom.Height;
        while (y < bottomY)
        {
            gfx.Sb.Draw(mid, new Vector2(r.X, y), Color.White);
            y += mid.Height;
        }
        gfx.Sb.Draw(bottom, new Vector2(r.X, bottomY), Color.White);
    }
}

// One dialogue button: the official blank button art (UtilDlgEx
// BtOK/BtClose/BtYes/BtNo); the official art carries the label.
public sealed class TalkButton : Component, IDrawable
{
    private readonly string _stem, _id;
    private readonly Func<string> _hover;
    public TalkButton(string stem, string id, Func<string> hover) { _stem = stem; _id = id; _hover = hover; }
    public void Draw(UiGfx gfx)
    {
        var b = Owner.Get<Rect>()!.Screen;
        string state = _hover() == _id ? (gfx.Pressed ? "_p.png" : "_h.png") : "_n.png";
        gfx.Sb.Draw(gfx.Tex($"ui/{_stem}{state}"), new Vector2(b.X, b.Y), Color.White);
    }
}
