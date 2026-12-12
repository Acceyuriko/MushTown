using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// What a tip measures: the key of its content (another key starts the offset again) and the space it needs on the screen.
public readonly record struct TipSize(string Key, int Width, int Height);

// A tip taller or wider than the screen scrolls: the input owns the offset and the tip only reads it. One controller serves every
// tip. The input step (Update) starts the offset again when the hovered object or the content key changes, so another row or cell
// starts at the top left even when its text is the same. The draw step (Box, DrawHint) knows the content key only: it moves the box
// of the tip whose key was measured, and a source that changed after the input step is not seen there. The wheel moves it up/down,
// Shift + wheel left/right; a side that fits the screen never takes the wheel, so a short tip leaves it to the world, the panels and
// the chat. The hint's numbers are in layouts/panel-map.json (tipScroll*): one hint for every tip of the game.
public sealed class TipScroll
{
    private GameObject? _source; // the row, cell or symbol the offset belongs to
    private string _key = ""; // the content the offset belongs to
    private int _rawWheel;
    private long _fractionX, _fractionY;
    internal int X { get; private set; }
    internal int Y { get; private set; }

    // The room a tip has: the screen, less the strip that carries the hint when the tip is taller than it (a wide tip keeps the
    // whole height: its hint moves to the side instead).
    internal int ViewHeight(TipSize size) =>
        size.Height > MushTownGame.GameHeight ? MapLay.Lay.Get("tipScrollViewH", 734) : MushTownGame.GameHeight;

    public void Reset(int wheel)
    {
        _source = null;
        _key = "";
        X = Y = 0;
        _fractionX = _fractionY = 0;
        _rawWheel = wheel;
    }

    // The input step: source is the hovered object and size what its tip measures (null: no tip there). A changed source or a
    // changed key starts the offset again. Returns true when the tip took the wheel, so the world, the panels and the chat must not
    // see it.
    public bool Update(GameObject? source, TipSize? size, int wheel, bool shift)
    {
        int delta = wheel - _rawWheel;
        _rawWheel = wheel;
        if (size is not { } tip) { Reset(wheel); return false; }
        if (!ReferenceEquals(_source, source) || _key != tip.Key)
        {
            _source = source;
            _key = tip.Key;
            X = Y = 0;
            _fractionX = _fractionY = 0;
        }
        int maxX = Math.Max(0, tip.Width - MushTownGame.GameWidth);
        int maxY = Math.Max(0, tip.Height - ViewHeight(tip));
        X = Math.Clamp(X, 0, maxX);
        Y = Math.Clamp(Y, 0, maxY);
        int step = MapLay.Lay.Get("tipScrollStep", 70);
        if (maxX == 0) _fractionX = 0;
        if (maxY == 0) _fractionY = 0;
        if (shift && maxX > 0) X = Move(X, delta, step, maxX, ref _fractionX);
        else if (!shift && maxY > 0) Y = Move(Y, delta, step, maxY, ref _fractionY);
        return delta != 0 && (shift ? maxX > 0 : maxY > 0);
    }

    // Where the tip goes: on the pointer's corner, then moved past the screen edge by the offset when it is wider or taller than
    // the screen. A tip that is not the measured one keeps its corner.
    public Rectangle Box(UiGfx gfx, TipAnchor anchor, TipSize size)
    {
        var box = anchor.At(gfx, size.Width, size.Height);
        bool mine = _key == size.Key;
        if (size.Width > MushTownGame.GameWidth && mine) box.X = -X;
        if (ViewHeight(size) < size.Height && mine) box.Y = -Y;
        return box;
    }

    // The line naming the wheel that scrolls this tip.
    public void DrawHint(UiGfx gfx, TipSize size, Rectangle box)
    {
        bool wide = size.Width > MushTownGame.GameWidth, tall = ViewHeight(size) < size.Height;
        if (!wide && !tall) return;
        string hint = wide && tall ? "Wheel: up/down   Shift + wheel: left/right"
            : wide ? "Shift + wheel: left/right" : "Wheel: up/down";
        int x = MapLay.Lay.Get("tipScrollHintX", 8), y = MapLay.Lay.Get("tipScrollHintY", 740);
        int w = MapLay.Lay.Get("tipScrollHintW", 340), h = MapLay.Lay.Get("tipScrollHintH", 22);
        // A wide but screen-height tip has no free strip under it. The hint moves to the opposite side once the tip is scrolled,
        // so neither side stays hidden under it.
        if (wide && !tall && box.Bottom > y && box.X == 0) x = MushTownGame.GameWidth - x - w;
        HoverTip.DrawBox(gfx, new Rectangle(x, y, w, h));
        var text = gfx.Ui.GetSized(hint, MapLay.Lay.Get("tipScrollHintFont", 12));
        Text.Draw(gfx.Sb, gfx.Ui, text, new Rectangle(x, y, w, h), Color.White, align: TextAlign.Center);
    }

    // A wheel notch is 120; a device that reports less keeps its remainder until the next frame makes a whole notch. The remainder
    // is dropped at the ends and for a tip that has no room on that side, so it never moves another tip.
    private static int Move(int position, int delta, int step, int max, ref long fraction)
    {
        long amount = fraction - (long)delta * step;
        int result = (int)Math.Clamp(position + amount / 120, 0, max);
        fraction = result == 0 && amount < 0 || result == max && amount > 0 ? 0 : amount % 120;
        return result;
    }
}
