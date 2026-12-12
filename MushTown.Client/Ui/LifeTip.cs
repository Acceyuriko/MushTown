using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The tip of one NPC or monster: the name, its stand picture playing, and the
// maps of ours that hold it, one green line each. The left column of the world
// map and the NPC list of the minimap show the same tip, so they share it. The
// stand itself is the row's LifeStand, the same component the NPC in the map
// carries: one animation, one place. The tip layer draws it for whichever row
// the mouse is on.
public sealed class LifeTip : Component
{
    private LifeStand Stand => Owner.Get<LifeStand>()!;

    // The maps we have that hold this life. The official writes them green.
    private static readonly Color MapInk = new(0x00, 0xFF, 0x00);

    internal LifeTipLayout Measure(UiGfx gfx)
    {
        var idle = Stand.Art;
        var maps = WorldMapUi.Holds(Stand.Kind, Stand.Id);
        int pad = MapLay.Lay.Get("tipPad", 7);
        int rowH = MapLay.Lay.Get("tipRowH", 14);
        int room = MapLay.Lay.Get("tipW", 200);
        int font = MapLay.Lay.Get("tipTextFont", 12);
        int artGap = MapLay.Lay.Get("tipArtGap", 2);
        var titles = gfx.Ui.Wrap(Stand.Name, room, font).Select(text => gfx.Ui.GetSized(text, font)).ToList();
        var rows = maps.SelectMany(map => gfx.Ui.Wrap("- " + map, room, font)).Select(text => gfx.Ui.GetSized(text, font)).ToList();
        // The box keeps the room of every frame around its origin, so the box
        // does not jump while the animation plays.
        int minX = 0, maxX = 0, minY = 0, maxY = 0;
        for (int i = 0; i < idle.Images.Count; i++)
        {
            var pic = gfx.Tex(idle.Images[i]);
            var origin = idle.Origins[i];
            minX = Math.Min(minX, -origin.X);
            maxX = Math.Max(maxX, pic.Width - origin.X);
            minY = Math.Min(minY, -origin.Y);
            maxY = Math.Max(maxY, pic.Height - origin.Y);
        }
        int wide = maxX - minX, tall = maxY - minY;
        int inner = Math.Max(wide, titles.Concat(rows).Max(t => t.Width));
        int gap = MapLay.Lay.Get("tipGap", 4);
        int lineH = gfx.Tex("ui/wm_tip_line.png").Height;
        int titleH = titles[0].Height;
        int height = pad * 2 + titles.Count * titleH + gap * 2 + lineH + tall + artGap + rows.Count * rowH;
        string key = Stand.Kind + ":" + Stand.Id + ":" + Stand.Name + ":" + string.Join("\n", maps) + ":" + string.Join("|", idle.Images)
            + $":{minX}:{maxX}:{minY}:{maxY}";
        return new LifeTipLayout(titles, rows, inner + pad * 2, height, minX, minY, tall, key);
    }

    public void DrawAt(UiGfx gfx, TipAnchor anchor, LifeTipScroll scroll)
    {
        var layout = Measure(gfx);
        int pad = MapLay.Lay.Get("tipPad", 7), gap = MapLay.Lay.Get("tipGap", 4);
        int rowH = MapLay.Lay.Get("tipRowH", 14), artGap = MapLay.Lay.Get("tipArtGap", 2);
        var idle = Stand.Art;
        int frame = Stand.IndexAt();
        var art = gfx.Tex(idle.Images[frame]);
        var box = anchor.At(gfx, layout.Width, layout.Height);
        if (layout.Width > MushTownGame.GameWidth) box.X = -scroll.XFor(this, layout);
        if (scroll.ViewHeight(layout) < layout.Height) box.Y = -scroll.YFor(this, layout);
        NineSlice.Draw(gfx, "tip", box);
        int y = box.Y + pad;
        foreach (var title in layout.Titles)
        {
            Text.Draw(gfx.Sb, gfx.Ui, title, new Rectangle(box.X + pad, y, title.Width, title.Height), Color.White);
            y += title.Height;
        }
        var line = gfx.Tex("ui/wm_tip_line.png");
        y += gap;
        gfx.Sb.Draw(line, new Rectangle(box.X + pad, y, box.Width - pad * 2, line.Height), Color.White);
        y += line.Height + gap;
        // The origin pixel lands on the same spot every frame: the feet stay put.
        var feet = idle.Origins[frame];
        gfx.Sb.Draw(art, new Vector2(box.X + pad - layout.MinX - feet.X, y - layout.MinY - feet.Y), Color.White);
        y += layout.ArtHeight + artGap;
        foreach (var row in layout.Rows)
        {
            Text.Draw(gfx.Sb, gfx.Ui, row, new Rectangle(box.X + pad, y, box.Width - pad * 2, rowH), MapInk);
            y += rowH;
        }
        if (layout.Width > MushTownGame.GameWidth || layout.Height > scroll.ViewHeight(layout))
        {
            string hint = layout.Width > MushTownGame.GameWidth && layout.Height > scroll.ViewHeight(layout)
                ? "Wheel: up/down   Shift + wheel: left/right"
                : layout.Width > MushTownGame.GameWidth ? "Shift + wheel: left/right" : "Wheel: up/down";
            int x = MapLay.Lay.Get("tipScrollHintX", 8), hy = MapLay.Lay.Get("tipScrollHintY", 740);
            int w = MapLay.Lay.Get("tipScrollHintW", 340), h = MapLay.Lay.Get("tipScrollHintH", 22);
            // A wide but screen-height tip has no spare strip. Move the hint to the
            // opposite side after scrolling, so neither side stays hidden by it.
            if (layout.Width > MushTownGame.GameWidth && layout.Height <= MushTownGame.GameHeight
                && box.Bottom > hy && scroll.XFor(this, layout) == 0)
                x = MushTownGame.GameWidth - x - w;
            HoverTip.DrawBox(gfx, new Rectangle(x, hy, w, h));
            var text = gfx.Ui.GetSized(hint, MapLay.Lay.Get("tipScrollHintFont", 12));
            Text.Draw(gfx.Sb, gfx.Ui, text, new Rectangle(x, hy, w, h), Color.White, align: TextAlign.Center);
        }
    }

    // The head every tip of the world map shares: the box, the name and the grey
    // rule under it. The body starts at y and is bodyH tall.
    public static Rectangle Head(UiGfx gfx, TipAnchor anchor, Texture2D title, int inner, int bodyH, out int y)
    {
        int pad = MapLay.Lay.Get("tipPad", 7);
        int gap = MapLay.Lay.Get("tipGap", 4); // above and below the rule
        var line = gfx.Tex("ui/wm_tip_line.png");
        var box = anchor.At(gfx, inner + pad * 2, pad + title.Height + gap + line.Height + gap + bodyH + pad);
        NineSlice.Draw(gfx, "tip", box);
        y = box.Y + pad;
        Text.Draw(gfx.Sb, gfx.Ui, title, new Rectangle(box.X + pad, y, title.Width, title.Height), Color.White);
        y += title.Height + gap;
        gfx.Sb.Draw(line, new Rectangle(box.X + pad, y, box.Width - pad * 2, line.Height), Color.White);
        y += line.Height + gap;
        return box;
    }
}

internal sealed record LifeTipLayout(List<Texture2D> Titles, List<Texture2D> Rows, int Width, int Height,
    int MinX, int MinY, int ArtHeight, string Key);

// Input owns the offset. The tip never takes a mouse hit itself.
public sealed class LifeTipScroll
{
    private LifeTip? _source;
    private string _key = "";
    private int _rawWheel;
    private long _fractionX, _fractionY;
    internal int X { get; private set; }
    internal int Y { get; private set; }

    public void Reset(int wheel)
    {
        _source = null;
        _key = "";
        X = Y = 0;
        _fractionX = _fractionY = 0;
        _rawWheel = wheel;
    }

    internal int ViewHeight(LifeTipLayout layout) =>
        layout.Height > MushTownGame.GameHeight
            ? MapLay.Lay.Get("tipScrollViewH", 734) : MushTownGame.GameHeight;

    internal int XFor(LifeTip tip, LifeTipLayout layout) => _source == tip && _key == layout.Key ? X : 0;
    internal int YFor(LifeTip tip, LifeTipLayout layout) => _source == tip && _key == layout.Key ? Y : 0;

    public bool Update(LifeTip? tip, UiGfx gfx, int wheel, bool shift)
    {
        int delta = wheel - _rawWheel;
        _rawWheel = wheel;
        if (tip == null) { Reset(wheel); return false; }
        var layout = tip.Measure(gfx);
        if (_source != tip || _key != layout.Key)
        {
            _source = tip;
            _key = layout.Key;
            X = Y = 0;
            _fractionX = _fractionY = 0;
        }
        int maxX = Math.Max(0, layout.Width - MushTownGame.GameWidth);
        int maxY = Math.Max(0, layout.Height - ViewHeight(layout));
        X = Math.Clamp(X, 0, maxX);
        Y = Math.Clamp(Y, 0, maxY);
        int step = MapLay.Lay.Get("tipScrollStep", 70);
        if (maxX == 0) _fractionX = 0;
        if (maxY == 0) _fractionY = 0;
        if (shift && maxX > 0) X = Move(X, delta, step, maxX, ref _fractionX);
        else if (!shift && maxY > 0) Y = Move(Y, delta, step, maxY, ref _fractionY);
        return delta != 0 && (shift ? maxX > 0 : maxY > 0);
    }

    private static int Move(int position, int delta, int step, int max, ref long fraction)
    {
        long amount = fraction - (long)delta * step;
        int result = (int)Math.Clamp(position + amount / 120, 0, max);
        fraction = result == 0 && amount < 0 || result == max && amount > 0 ? 0 : amount % 120;
        return result;
    }
}
