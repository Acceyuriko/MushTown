using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The core widgets. The ones of one theme are in their own files: WidgetsMenu.cs (menu screens), WidgetsTalk.cs (NPC dialogue), KeyBadge.cs (MENU key badge), SysPopUi.cs (system popup).

// Hit + layout rect. Offset is relative to the parent's origin, Size is the
// box, and Scene.Layout fills Screen on every layout pass (more than once a
// frame, see §8 #35 of the plan): hit, hover and draw all read Screen, so a
// window that moves only repoints its root.
public sealed class Rect : Component
{
    public Point Offset;
    public Point Size;
    public Rectangle Screen;
    public Rect(Rectangle box) { Offset = box.Location; Size = box.Size; }
    public bool Contains(int gx, int gy) => Screen.Contains(gx, gy);
}

// 3-slice stretched background. Children (added after) draw on top.
public sealed class Panel : Component, IDrawable
{
    private readonly string _top, _mid, _bot;
    public Panel(string top, string mid, string bot) { _top = top; _mid = mid; _bot = bot; }
    public void Draw(UiGfx gfx)
    {
        var p = Owner.Get<Rect>()!.Screen;
        var t0 = gfx.Tex(_top); var t1 = gfx.Tex(_mid); var t2 = gfx.Tex(_bot);
        gfx.Sb.Draw(t0, new Vector2(p.X, p.Y), Color.White);
        gfx.Sb.Draw(t1, new Rectangle(p.X, p.Y + t0.Height, p.Width, p.Height - t0.Height - t2.Height), Color.White);
        gfx.Sb.Draw(t2, new Vector2(p.X, p.Y + p.Height - t2.Height), Color.White);
    }
}

// 3-slice stretched row: the two ends keep their size, the middle stretches.
// The chat input line is built this way (ui/chat_input_{w,c,e}.png).
public sealed class PanelH : Component, IDrawable
{
    private readonly string _left, _mid, _right;
    public PanelH(string left, string mid, string right) { _left = left; _mid = mid; _right = right; }
    public void Draw(UiGfx gfx)
    {
        var p = Owner.Get<Rect>()!.Screen;
        var l = gfx.Tex(_left); var m = gfx.Tex(_mid); var r = gfx.Tex(_right);
        gfx.Sb.Draw(l, new Vector2(p.X, p.Y), Color.White);
        gfx.Sb.Draw(m, new Rectangle(p.X + l.Width, p.Y, p.Width - l.Width - r.Width, p.Height), Color.White);
        gfx.Sb.Draw(r, new Vector2(p.Right - r.Width, p.Y), Color.White);
    }
}

// The official nine piece frame: the corners stay, the edges and the center
// stretch. The art names the pieces (ui/<stem>_nw.png and so on) and the
// corner piece gives the border size.
public static class NineSlice
{
    public static void Draw(UiGfx gfx, string stem, Rectangle r, bool center = true)
    {
        var nw = gfx.Tex("ui/" + stem + "_nw.png"); var ne = gfx.Tex("ui/" + stem + "_ne.png");
        var sw = gfx.Tex("ui/" + stem + "_sw.png"); var se = gfx.Tex("ui/" + stem + "_se.png");
        var n = gfx.Tex("ui/" + stem + "_n.png"); var s = gfx.Tex("ui/" + stem + "_s.png");
        var w = gfx.Tex("ui/" + stem + "_w.png"); var e = gfx.Tex("ui/" + stem + "_e.png");

        gfx.Sb.Draw(nw, new Vector2(r.X, r.Y), Color.White);
        gfx.Sb.Draw(ne, new Vector2(r.Right - ne.Width, r.Y), Color.White);
        gfx.Sb.Draw(sw, new Vector2(r.X, r.Bottom - sw.Height), Color.White);
        gfx.Sb.Draw(se, new Vector2(r.Right - se.Width, r.Bottom - se.Height), Color.White);
        gfx.Sb.Draw(n, new Rectangle(r.X + nw.Width, r.Y, r.Width - nw.Width - ne.Width, n.Height), Color.White);
        gfx.Sb.Draw(s, new Rectangle(r.X + sw.Width, r.Bottom - s.Height, r.Width - sw.Width - se.Width, s.Height), Color.White);
        gfx.Sb.Draw(w, new Rectangle(r.X, r.Y + nw.Height, w.Width, r.Height - nw.Height - sw.Height), Color.White);
        gfx.Sb.Draw(e, new Rectangle(r.Right - e.Width, r.Y + ne.Height, e.Width, r.Height - ne.Height - se.Height), Color.White);
        if (center) gfx.Sb.Draw(gfx.Tex("ui/" + stem + "_c.png"), new Rectangle(r.X + w.Width, r.Y + n.Height, r.Width - w.Width - e.Width, r.Height - n.Height - s.Height), Color.White);
    }
}

// The official nine piece frame around the owner rect: the art names the
// pieces, so a window frames any box with one line.
public sealed class Box : Component, IDrawable
{
    private readonly string _stem;
    private readonly bool _center;
    public Box(string stem, bool center = true) { _stem = stem; _center = center; }
    public void Draw(UiGfx gfx) => NineSlice.Draw(gfx, _stem, Owner.Get<Rect>()!.Screen, _center);
}

// Clickable rect: hit via Rect, action via OnClick. The Scene resolves
// the hovered Button and plays the hover sfx (LegacyId bridges the old
// _hoverId world; gone at the W5 cleanup).
public enum ButtonKind { Silent, Click } // click sfx via ClickTree (conditional sounds stay explicit in callbacks)

public class Button : Component
{
    public string LegacyId = "";
    public ButtonKind Kind; // Silent by default (slots, titles, furniture, gated clicks)
    public Action? OnClick;
    public void Press() => OnClick?.Invoke();
}

// A marker: the thing under the mouse can be picked up by a click. The cursor
// shows the grab hand over it. The answer is live, because a quick slot cell
// goes grabbable when the table binds it, without a rebuild.
public sealed class Grab : Component
{
    private readonly Func<bool> _can;
    public Grab(Func<bool> can) => _can = can;
    public bool Can => _can();
}

// State art: stem + _n/_h/_p by hover/pressed (the HUD buttons moved here from DrawHudButton).
// Stretches to the rect: callers size rects from the _n art, so a future art resize would stretch, not overflow.
// A widget with an "on" flag shows the art named by onSuffix while the flag is
// set (a picked preset shows its checked art, "_c"), the hover art otherwise.
public sealed class Image : Component, IDrawable
{
    private readonly string _stem;
    private readonly Func<bool>? _on;
    private readonly string _onSuffix;
    public Image(string stem, Func<bool>? on = null, string onSuffix = "_p") { _stem = stem; _on = on; _onSuffix = onSuffix; }
    public void Draw(UiGfx gfx)
    {
        string key = _on?.Invoke() == true ? _stem + _onSuffix + ".png"
            : _stem + (gfx.Hovered == Owner ? (gfx.Pressed ? "_p.png" : "_h.png") : "_n.png");
        gfx.Sb.Draw(gfx.Tex(key), Owner.Get<Rect>()!.Screen, Color.White);
    }
}

// Bar visual: full backing, partial fill by live value/max, full cover
// on top. The fill starts at the rect's top-left (matches DrawExpBar).
public sealed class Bar : Component, IDrawable
{
    private readonly string _back, _fill, _cover;
    private readonly Func<(long Value, long Max)> _amount;
    public Bar(string back, string fill, string cover, Func<(long Value, long Max)> amount)
    {
        _back = back; _fill = fill; _cover = cover; _amount = amount;
    }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        gfx.Sb.Draw(gfx.Tex(_back), r, Color.White);
        var f = gfx.Tex(_fill);
        var (v, m) = _amount();
        int w = SceneMath.BarWidth(f.Width, v, m);
        if (w > 0)
            gfx.Sb.Draw(f, new Vector2(r.X, r.Y), new Rectangle(0, 0, w, f.Height), Color.White);
        gfx.Sb.Draw(gfx.Tex(_cover), new Vector2(r.X, r.Y), Color.White);
    }
}

// A fill drawn raw at an offset and cut from the left to its share of the amount (the HP and MP fills of the HUD).
public sealed class FillPicture : Component, IDrawable
{
    private readonly string _key;
    private readonly int _dx, _dy;
    private readonly Func<(long Value, long Max)> _amount;
    public FillPicture(string key, int dx, int dy, Func<(long Value, long Max)> amount) { _key = key; _dx = dx; _dy = dy; _amount = amount; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var f = gfx.Tex(_key);
        var (v, m) = _amount();
        int w = SceneMath.BarWidth(f.Width, v, m);
        if (w > 0) gfx.Sb.Draw(f, new Vector2(r.X + _dx, r.Y + _dy), new Rectangle(0, 0, w, f.Height), Color.White);
    }
}

// Fixed art: stretched to the Owner rect, or raw at an offset.
public sealed class Picture : Component, IDrawable
{
    private readonly string? _key;
    private readonly Texture2D? _tex; // prebuilt backing (stat/skill/quest/settings bodies): no art key
    private readonly int _dx, _dy;
    private readonly bool _stretch;
    public Color Tint = Color.White;
    public float HoverAlpha = 1f, PressAlpha = 1f; // wooden buttons answer with transparency (0.9/0.6)
    public Picture(string key) { _key = key; _stretch = true; }
    public Picture(string key, int dx, int dy) { _key = key; _dx = dx; _dy = dy; }
    public Picture(Texture2D tex, int dx, int dy) { _tex = tex; _dx = dx; _dy = dy; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        float a = gfx.Hovered == Owner ? gfx.Pressed ? PressAlpha : HoverAlpha : 1f;
        var c = Tint * a;
        if (_stretch) gfx.Sb.Draw(gfx.Tex(_key!), r, c);
        else gfx.Sb.Draw(_tex ?? gfx.Tex(_key!), new Vector2(r.X + _dx, r.Y + _dy), c);
    }
}

// A show of numbered frames (an enhance burst): stem + index + ".png", advanced by the frame time from the start value, the last
// frame held until total seconds, then done runs once. The frames sit on the Owner rect, which is a point; a centre show ignores
// their origins and draws each one around its own middle.
public sealed class FrameShow : Component, IDrawable
{
    private readonly string _stem;
    private readonly int _frames, _originX, _originY;
    private readonly float _frameTime, _total;
    private readonly float[]? _frameTimes; // each frame's own time, when the show's WZ gives them different delays
    private readonly bool _center;
    private readonly Action _done;
    private float _time;
    private bool _finished;

    // On the frames' own WZ origin (a burst drawn where the official client puts it).
    public FrameShow(string stem, int frames, int originX, int originY, float start, float frameTime, float total, Action done)
    {
        _stem = stem; _frames = frames; _originX = originX; _originY = originY;
        _time = start; _frameTime = frameTime; _total = total; _done = done;
    }

    // Around each frame's middle, each frame held for its own delay (frameMs, one per frame): the total is their sum.
    public FrameShow(string stem, int frames, float start, int[] frameMs, Action done)
    {
        _stem = stem; _frames = frames; _center = true;
        _frameTimes = new float[frames];
        float total = 0;
        for (int i = 0; i < frames; i++) { _frameTimes[i] = frameMs[i] / 1000f; total += _frameTimes[i]; }
        _time = start; _total = total; _done = done;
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
        int frame = Index();
        var tex = gfx.Tex($"{_stem}{frame}.png");
        gfx.Sb.Draw(tex, _center
            ? new Vector2(r.X - tex.Width / 2, r.Y - tex.Height / 2)
            : new Vector2(r.X - _originX, r.Y - _originY), Color.White);
    }

    // The frame on show at _time: the last one is held until the total.
    private int Index()
    {
        if (_frameTimes is null) return Math.Min((int)(_time / _frameTime), _frames - 1);
        float t = _time;
        int frame = 0;
        while (frame < _frames - 1 && t >= _frameTimes[frame]) { t -= _frameTimes[frame]; frame++; }
        return frame;
    }
}

// Baked-text sizes a live label or Text can ask for. SmallBold = 12px bold
// (values), ItemName = 14px bold (the equip name).
public enum LabelFont { Small, Mid, Large, SmallBold, ItemName }

// Live baked text at a rect offset (UiText caches by string, so steady
// text costs one lookup; changing text adds entries like the old draws).
public sealed class LiveLabel : Component, IDrawable
{
    private readonly Func<string> _text;
    private readonly int _dx, _dy;
    private readonly Color _color;
    private readonly LabelFont _font;
    public LiveLabel(Func<string> text, int dx, int dy, Color color, LabelFont font = LabelFont.Small) { _text = text; _dx = dx; _dy = dy; _color = color; _font = font; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var tex = _font switch
        {
            LabelFont.Large => gfx.Ui.GetLarge(_text()),
            LabelFont.Mid => gfx.Ui.GetMid(_text()),
            _ => gfx.Ui.GetSmall(_text()),
        };
        gfx.Sb.Draw(tex, new Vector2(r.X + _dx, r.Y + _dy), _color);
    }
}

// Plate level digits: WZ levelPos stepping (matches DrawPlate).
public sealed class PlateLevel : Component, IDrawable
{
    private readonly Func<int> _level;
    public PlateLevel(Func<int> level) => _level = level;
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int x = r.X + 28; // WZ levelPos; digits step 10 (numInterval)
        foreach (char ch in _level().ToString())
        {
            gfx.Sb.Draw(gfx.Tex($"ui/hud_lv{ch}.png"), new Vector2(x, r.Y + 11), Color.White);
            x += 10;
        }
    }
}

// Centered art-digit number (was DrawBarNumber). "/" and "," are 12px small
// text (font:number is Arial 12); the digit art has neither character.
public sealed class BarNumber : Component, IDrawable
{
    private readonly Func<string> _text;
    private readonly int _centerDx, _dy;
    public BarNumber(Func<string> text, int centerDx, int dy) { _text = text; _centerDx = centerDx; _dy = dy; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        string text = _text();
        int dh = gfx.Tex("ui/hud_num0.png").Height;
        int w = 0;
        foreach (char ch in text) w += ch is '/' or ',' ? gfx.Ui.GetSmall(ch.ToString()).Width : gfx.Tex($"ui/hud_num{ch}.png").Width;
        int x = r.X + _centerDx - w / 2;
        foreach (char ch in text)
        {
            if (ch is '/' or ',')
            {
                var s = gfx.Ui.GetSmall(ch.ToString());
                gfx.Sb.Draw(s, new Vector2(x, r.Y + _dy + (dh - s.Height) / 2), Color.White);
                x += s.Width;
            }
            else
            {
                var d = gfx.Tex($"ui/hud_num{ch}.png");
                gfx.Sb.Draw(d, new Vector2(x, r.Y + _dy), Color.White);
                x += d.Width;
            }
        }
    }
}

// Boss HP bar (WZ MobGage, T-20261220213444): the icon frame and the family icon on the
// left, the 20px bar band (left end / stretched middle / right end) with the background
// strip Gage/<hpTagBgcolor>/0 inside and the fill strip Gage/<hpTagColor>/1 clipped to the
// HP share, and the HP percent in the pink MobGage digits under the icon. hpTagColor as
// the fill and hpTagBgcolor as the background are inferred from the names and the reference
// art (unverified), as are the strip heights inside the band (bg at +6, fill at +5). MobGage
// has no % glyph, so the percent sign is the project font's. Positions and the middle width
// come from layouts/hud-layout.json (Layout.Boss*); the boss name is not drawn (the
// reference bar has none).
public sealed class BossBar : Component, IDrawable
{
    private readonly Func<(MobData Data, long Hp, long MaxHp)?> _boss;
    public BossBar(Func<(MobData Data, long Hp, long MaxHp)?> boss) => _boss = boss;

    // The per-mob pieces this bar draws (icon + colour strips), under the same
    // conditions Draw uses. ApplySpawn loads exactly these, so live play (no
    // load-on-read) has them cached before the first bar frame (T-20261221230603).
    public static List<string> BossBarTextures(MobData data)
    {
        var paths = new List<string>();
        if (data.GageIcon != "") paths.Add(data.GageIcon);
        if (data.HpTagBgcolor > 0) paths.Add($"ui/mobgage/gage_{data.HpTagBgcolor}_bg.png");
        if (data.HpTagColor > 0) paths.Add($"ui/mobgage/gage_{data.HpTagColor}_fill.png");
        return paths;
    }
    public void Draw(UiGfx gfx)
    {
        var b = _boss();
        if (b == null) return;
        var data = b.Value.Data;
        var (iconX, iconY) = Layout.BossIcon;
        var (barX, barY) = Layout.BossBar;
        int w = Layout.BossW;
        gfx.Sb.Draw(gfx.Tex("ui/mobgage/frame.png"), new Vector2(iconX, iconY), Color.White);
        if (data.GageIcon != "") // the 25x25 icon centred in the 35x37 frame
            gfx.Sb.Draw(gfx.Tex(data.GageIcon), new Vector2(iconX + 5, iconY + 6), Color.White);
        gfx.Sb.Draw(gfx.Tex("ui/mobgage/left.png"), new Vector2(barX, barY), Color.White);
        gfx.Sb.Draw(gfx.Tex("ui/mobgage/mid.png"), new Rectangle(barX + 3, barY, w, 20), Color.White);
        gfx.Sb.Draw(gfx.Tex("ui/mobgage/right.png"), new Vector2(barX + 3 + w, barY), Color.White);
        // A colour code of 0 (missing in the mob data) skips its strip: indexing
        // gage_0_* would throw and take the whole frame's HUD draw with it.
        if (data.HpTagBgcolor > 0)
        {
            var bg = gfx.Tex($"ui/mobgage/gage_{data.HpTagBgcolor}_bg.png");
            gfx.Sb.Draw(bg, new Rectangle(barX + 3, barY + 6, w, bg.Height), Color.White);
        }
        if (data.HpTagColor > 0)
        {
            var fill = gfx.Tex($"ui/mobgage/gage_{data.HpTagColor}_fill.png");
            int fw = Math.Max(1, Math.Min(w, SceneMath.BarWidth(w, b.Value.Hp, b.Value.MaxHp)));
            gfx.Sb.Draw(fill, new Rectangle(barX + 3, barY + 5, fw, fill.Height), Color.White);
        }
        int pct = Math.Clamp((int)Math.Round(100.0 * b.Value.Hp / Math.Max(1, b.Value.MaxHp)), 0, 100);
        var (pctX, pctY) = Layout.BossPct;
        int x = pctX;
        foreach (char c in pct.ToString())
        {
            var d = gfx.Tex($"ui/mobgage/number_{c}.png");
            gfx.Sb.Draw(d, new Vector2(x, pctY), Color.White);
            x += d.Width;
        }
        gfx.Sb.Draw(gfx.Ui.GetSmall("%"), new Vector2(x + 1, pctY + 1), Color.White);
    }
}

// The two boxes of a boss battle map (T-20261221183116): the death count (UIWindow2.img/DeathCountInfo, two digits) and the room's time left (Map.wz
// Obj/etc.img/timer2: "Time Left: MM min SS sec"; under 10 minutes the tens of the minutes are not drawn, as in the video). The spots come from
// layouts/hud-layout.json (Layout.BossTimer*, BossDeath*); BossDeathDx/Dy stand for the WZ origins of the death digits, which the png does not carry.
public sealed class BossRoomBoxes : Component, IDrawable
{
    private readonly Func<(int LeftMs, int Deaths)?> _room;
    public BossRoomBoxes(Func<(int LeftMs, int Deaths)?> room) => _room = room;

    public void Draw(UiGfx gfx)
    {
        if (_room() is not { } room) return;
        var (x, y) = Layout.BossDeath;
        gfx.Sb.Draw(gfx.Tex("ui/deathcount/backgrd.png"), new Vector2(x, y), Color.White);
        int[] deaths = { room.Deaths / 10, room.Deaths % 10 };
        for (int i = 0; i < deaths.Length; i++)
        {
            int d = deaths[i];
            var at = new Vector2(x + Layout.BossDeathX[i] + Layout.BossDeathDx[d], y + Layout.BossDeathY + Layout.BossDeathDy[d]);
            gfx.Sb.Draw(gfx.Tex($"ui/deathcount/number_{d}.png"), at, Color.White);
        }
        (x, y) = Layout.BossTimer;
        gfx.Sb.Draw(gfx.Tex("ui/bosstimer/backgrnd.png"), new Vector2(x, y), Color.White);
        int sec = room.LeftMs / 1000;
        int[] time = { sec / 600, sec / 60 % 10, sec % 60 / 10, sec % 10 };
        for (int i = sec < 600 ? 1 : 0; i < time.Length; i++)
            gfx.Sb.Draw(gfx.Tex($"ui/bosstimer/number_{time[i]}.png"), new Vector2(x + Layout.BossTimerX[i], y + Layout.BossTimerY), Color.White);
    }
}

// A prompt in a frame, centred over the field (UI/UIWindow.img/FloatNotice/0: a left end, a middle that repeats, a right end): a boss's warning, or any other
// prompt. text is asked every draw (null: no frame). The spot comes from layouts/hud-layout.json (Layout.Notice: the middle x and the top; NoticeTextY).
public sealed class FloatNotice : Component, IDrawable
{
    private readonly Func<string?> _text;
    public FloatNotice(Func<string?> text) => _text = text;

    public void Draw(UiGfx gfx)
    {
        if (_text() is not { } text) return;
        var words = gfx.Ui.GetSmallTight(text);
        var left = gfx.Tex("ui/floatnotice/0.png");
        var middle = gfx.Tex("ui/floatnotice/1.png");
        var right = gfx.Tex("ui/floatnotice/2.png");
        var (centre, y) = Layout.Notice;
        int x = centre - (left.Width + words.Width + right.Width) / 2, from = x + left.Width;
        gfx.Sb.Draw(left, new Vector2(x, y), Color.White);
        for (int at = 0; at < words.Width; at += middle.Width)
            gfx.Sb.Draw(middle, new Vector2(from + at, y), new Rectangle(0, 0, Math.Min(middle.Width, words.Width - at), middle.Height), Color.White);
        gfx.Sb.Draw(right, new Vector2(from + words.Width, y), Color.White);
        gfx.Sb.Draw(words, new Vector2(from, y + Layout.NoticeTextY), Color.White);
    }
}

// An item cell: a Button marker (the click closure does the work).
// Silent: the grab cursor alone answers hovers (LegacyId stays "").
public sealed class Slot : Button
{
}

// Baked small text at a rect offset (matches the HUD label rows).
public sealed class Label : Component, IDrawable
{
    private readonly string _text;
    private readonly int _dx, _dy;
    private readonly int _px;
    public Color Tint = Color.White;
    public Label(string text, int dx, int dy, int px = 0) { _text = text; _dx = dx; _dy = dy; _px = px; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var text = _px > 0 ? gfx.Ui.GetSized(_text, _px) : gfx.Ui.GetSmall(_text);
        gfx.Sb.Draw(text, new Vector2(r.X + _dx, r.Y + _dy), Tint);
    }
}

// Live text centered on cx (matches DrawTextCentered/DrawSmallCentered).
public sealed class CenterText : Component, IDrawable
{
    private readonly Func<string> _text;
    private readonly int _cx, _y;
    private readonly Color _color;
    private readonly bool _small;
    public CenterText(Func<string> text, int cx, int y, Color color, bool small = false) { _text = text; _cx = cx; _y = y; _color = color; _small = small; }
    public void Draw(UiGfx gfx)
    {
        var t = _small ? gfx.Ui.GetSmall(_text()) : gfx.Ui.Get(_text());
        gfx.Sb.Draw(t, new Vector2(_cx - t.Width / 2, _y), _color);
    }
}

// Rounded fill over the owner's rect, with optional button colors.
public sealed class Round : Component, IDrawable
{
    private readonly int _radius;
    private readonly Color _color;
    private readonly Color? _hover, _pressed;
    public Round(int radius, Color color, Color? hover = null, Color? pressed = null)
    {
        _radius = radius;
        _color = color;
        _hover = hover;
        _pressed = pressed;
    }
    public void Draw(UiGfx gfx)
    {
        var color = gfx.Hovered == Owner ? (gfx.Pressed ? _pressed : _hover) ?? _color : _color;
        Fill(gfx, Owner.Get<Rect>()!.Screen, _radius, color);
    }
    public static void Fill(UiGfx gfx, Rectangle r, int radius, Color color)
    {
        for (int y = 0; y < r.Height; y++)
        {
            int d = y < radius ? radius - y : y >= r.Height - radius ? y - (r.Height - radius - 1) : 0;
            int inset = d == 0 ? 0 : radius - (int)Math.Sqrt(radius * radius - d * d);
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X + inset, r.Y + y, r.Width - inset * 2, 1), color);
        }
    }
}

// Where a tip goes: its top left corner sits on the cursor's bottom right
// corner, so the pointer never covers it. Near the right or bottom edge the tip
// flips to the other side of the cursor first. The cursor art is 24x28 with its
// hotspot at (0,3) (ui/cursor.json), so the corner is 24 right and 25 down.
// The HUD tip layer owns one, and a window with its own tip layer adds one too,
// so every tip of the game lands the same way.
public sealed class TipAnchor : Component
{
    public Rectangle At(UiGfx gfx, int w, int h, bool above = false)
    {
        var m = gfx.Mouse;
        int x = m.X + 24;
        if (x + w > MushTownGame.GameWidth) x = m.X - w;
        int y = above || m.Y + 25 + h > MushTownGame.GameHeight ? m.Y - h - 6 : m.Y + 25;
        x = Math.Clamp(x, 0, Math.Max(0, MushTownGame.GameWidth - w));
        y = Math.Clamp(y, 0, Math.Max(0, MushTownGame.GameHeight - h));
        return new Rectangle(x, y, w, h);
    }
}

// The dark rounded tip next to the cursor: the official shows one over the
// HP/MP/EXP bars and over the quick menu icons. The component carries only the
// text; the game draws it after every HUD layer, so a tip on a box deep in the
// tree still shows above the bars.
public sealed class HoverTip : Component
{
    private readonly Func<string> _text;
    private readonly bool _above; // the bottom line of the screen puts its tip over the cursor
    private readonly int _wrapW; // 0 = never wraps (one line); a longer text wraps at this width
    public HoverTip(Func<string> text, bool above = false, int wrapW = 0) { _text = text; _above = above; _wrapW = wrapW; }

    public void DrawAt(UiGfx gfx, TipAnchor anchor)
    {
        string text = _text();
        if (text == "") return; // a tip that has nothing to say now (a disabled-only tip such as the MAX button) draws no box
        var rows = gfx.Ui.Wrap(text, _wrapW > 0 ? _wrapW : 10000).Select(gfx.Ui.GetSmall).ToList(); // 10000 = wider than any one-line tip
        int step = rows[0].Height + 2;
        int w = rows.Max(r => r.Width) + 12, h = rows.Count * step + 4;
        var box = anchor.At(gfx, w, h, _above);
        DrawBox(gfx, box);
        for (int i = 0; i < rows.Count; i++)
            Text.Draw(gfx.Sb, gfx.Ui, rows[i], new Rectangle(box.X + 6, box.Y + 2 + i * step, w - 12, step), Color.White);
    }

    // The dark rounded box of a tip: the 1px edge, then the rounded fill inside it (the V Matrix node tip draws the same box).
    public static void DrawBox(UiGfx gfx, Rectangle box)
    {
        Round.Fill(gfx, box, 5, new Color(105, 110, 120));
        Round.Fill(gfx, new Rectangle(box.X + 1, box.Y + 1, box.Width - 2, box.Height - 2), 4, new Color(40, 44, 52, 235));
    }
}

// The item tooltip of one cell: the game draws the box of whichever cell the
// mouse is on, so a bag slot and a quickslot share the same component. The cell
// says which item it holds (0 = empty, no tip) and, for a piece of equipment, which piece
// (null = no piece: a shop shelf, a cash item; the tip then shows the item alone).
public sealed class ItemTip : Component
{
    private readonly Func<int> _id;
    public Func<EquipPiece?>? Piece { get; }
    public ItemTip(Func<int> id, Func<EquipPiece?>? piece = null)
    {
        _id = id;
        Piece = piece;
    }
    public int Id() => _id();
}

// The Arcane Symbol tooltip of one card's icon: the window draws the box of whichever card the mouse is on (EquipTip.DrawSymbol).
public sealed class SymbolTip : Component
{
    public SymbolTip(ArcaneSymbolSlot symbol) { Symbol = symbol; }
    public ArcaneSymbolSlot Symbol { get; }
}

// Fullscreen dim (matches DrawDim). Needs no rect.
public sealed class Dim : Component, IDrawable
{
    private readonly int _alpha;
    public Dim(int alpha) { _alpha = alpha; }
    public void Draw(UiGfx gfx) =>
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight), new Color(0, 0, 0, _alpha));
}

// Bridge: runs Menu draws inside the tree (game art the tree does not
// own yet — the chars dolls now; gone when the sim phase owns the doll).
public sealed class Invoke : Component, IDrawable
{
    private readonly Action<UiGfx> _draw;
    public Invoke(Action<UiGfx> draw) { _draw = draw; }
    public void Draw(UiGfx gfx) => _draw(gfx);
}

// 2px box border (was DrawBoxBorder).
public static class Border
{
    public static void Draw(UiGfx gfx, Rectangle r, Color color)
    {
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Y, r.Width, 2), color);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Y + r.Height - 2, r.Width, 2), color);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Y, 2, r.Height), color);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X + r.Width - 2, r.Y, 2, r.Height), color);
    }
}

// Right-aligned live text at a body offset (meso coin total, stat
// combat power). The bake picks the font (Meso vs Small).
public sealed class RightLabel : Component, IDrawable
{
    private readonly Func<UiText, string, Texture2D> _bake;
    private readonly Func<string> _text;
    private readonly int _dx, _dy;
    private readonly Func<Color> _color;
    public RightLabel(Func<UiText, string, Texture2D> bake, Func<string> text, int dx, int dy, Func<Color> color)
    {
        _bake = bake; _text = text; _dx = dx; _dy = dy; _color = color;
    }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var t = _bake(gfx.Ui, _text());
        gfx.Sb.Draw(t, new Vector2(r.X + _dx - t.Width, r.Y + _dy), _color());
    }
}

// One inventory item object: its icon is centered in its own box. The cell
// object owns the click; this child only draws the item (empty reads live).
// scale = a whole multiple of the native size (the official itemIconScale):
// it never stretches the art, while fill and maxSize do, so a caller uses one
// of the two.
public sealed class InvItem : Component, IDrawable
{
    private readonly Func<string> _image;
    private readonly int _maxSize;
    private readonly bool _fill;
    private readonly int _scale;
    private readonly Func<UiGfx, string, Texture2D>? _paint;
    public InvItem(Func<string> image, int maxSize = 0, bool fill = false, int scale = 1, Func<UiGfx, string, Texture2D>? paint = null)
    {
        _image = image; _maxSize = maxSize; _fill = fill; _scale = scale; _paint = paint;
    }
    public void Draw(UiGfx gfx)
    {
        string image = _image();
        if (image == "") return;
        var r = Owner.Get<Rect>()!.Screen;
        var icon = _paint != null ? _paint(gfx, image) : gfx.Tex(image);
        int w = icon.Width * _scale, h = icon.Height * _scale;
        if (_fill)
        {
            float scale = MathF.Min((float)r.Width / w, (float)r.Height / h);
            w = Math.Max(1, (int)(w * scale));
            h = Math.Max(1, (int)(h * scale));
        }
        else if (_maxSize > 0 && (w > _maxSize || h > _maxSize))
        {
            float scale = MathF.Min((float)_maxSize / w, (float)_maxSize / h);
            w = Math.Max(1, (int)(w * scale));
            h = Math.Max(1, (int)(h * scale));
        }
        gfx.Sb.Draw(icon, new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h), Color.White);
    }
}

// One official inventory number: the 6x8 slot digits (white used / dark
// total) or the 8x11 item-count digits (black outline). No font shadow.
public sealed class InvNumber : Component, IDrawable
{
    private readonly Func<int> _value;
    private readonly bool _rightAlign;
    private readonly string _prefix;
    private readonly bool _zero;
    public InvNumber(Func<int> value, bool rightAlign, string prefix = "ui/inv_num", bool zero = false)
    {
        _value = value; _rightAlign = rightAlign; _prefix = prefix; _zero = zero;
    }
    public void Draw(UiGfx gfx)
    {
        int n = _value();
        if (n <= 0 && !_zero) return;
        var r = Owner.Get<Rect>()!.Screen;
        string text = n.ToString();
        int w = 0;
        foreach (char ch in text) w += gfx.Tex($"{_prefix}{ch}.png").Width;
        int x = _rightAlign ? r.Right - w : r.X;
        foreach (char ch in text)
        {
            var digit = gfx.Tex($"{_prefix}{ch}.png");
            gfx.Sb.Draw(digit, new Vector2(x, r.Y), Color.White);
            x += digit.Width;
        }
    }
}

// Plain body fill under the title strip (shop + talk bodies follow
// the content height, so they take no fixed rounded backing).
public sealed class Fill : Component, IDrawable
{
    private readonly Color _color;
    private readonly int _top;
    public Fill(Color color, int top) { _color = color; _top = top; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Y + _top, r.Width, r.Height - _top), _color);
    }
}

// Live text in a live color (quest rows answer to select/done, talk
// entries to offer/ready; both change without a scene rebuild).
public sealed class LiveTint : Component, IDrawable
{
    private readonly Func<(string Text, Color Ink)> _row;
    private readonly int _dx, _dy;
    private readonly bool _underline;
    private readonly int _px;
    private readonly Func<bool>? _highlight;
    private readonly string? _arrowTex;
    public LiveTint(Func<(string Text, Color Ink)> row, int dx, int dy, bool underline = false, int px = 0, Func<bool>? highlight = null, string? arrowTex = null)
    { _row = row; _dx = dx; _dy = dy; _underline = underline; _px = px; _highlight = highlight; _arrowTex = arrowTex; }
    internal static (int ArrowX, int TextX) OptionDrawXs(int rectX, int dx, int arrowW, bool hasArrow) =>
        hasArrow ? (rectX + dx, rectX + dx + arrowW + 3) : (rectX + dx, rectX + dx);

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var (text, ink) = _row();
        var t = _px > 0 ? gfx.Ui.GetSized(text, _px) : gfx.Ui.GetSmall(text);
        int y = r.Y + _dy;
        bool active = gfx.Hovered == Owner || (_highlight?.Invoke() ?? false);
        Texture2D? arrow = _arrowTex != null ? gfx.Tex(_arrowTex) : null;
        var (arrowX, x) = OptionDrawXs(r.X, _dx, arrow?.Width ?? 0, arrow != null);
        if (active && arrow != null)
            gfx.Sb.Draw(arrow, new Vector2(arrowX, y + (gfx.Ui.SmallInk.Height - arrow.Height) / 2), Color.White);
        gfx.Sb.Draw(t, new Vector2(x, y), ink);
        if (_underline && active)
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(x, y + gfx.Ui.SmallInk.Top + gfx.Ui.SmallInk.Height + 1, t.Width, 1), ink);
    }
}

// How a destroyed piece's trace draws its item icon: the WZ has no trace item art, so the original icon is recoloured to a pale
// periwinkle (the shape and the light/dark detail kept) and made about 70% see-through (the user's rule, matching the official
// slot). Each source icon is recoloured once and cached. The batch blends straight alpha (BlendState.NonPremultiplied), so the
// recoloured pixels keep a straight colour with its alpha (the batch multiplies it once).
public static class TraceIcon
{
    private static readonly Dictionary<(GraphicsDevice Device, string Image), Texture2D> Cache = new();

    public static Texture2D Get(UiGfx gfx, string image)
    {
        var device = gfx.Sb.GraphicsDevice;
        var key = (device, image);
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var src = gfx.Tex(image);
        int w = src.Width, h = src.Height;
        var px = new Color[w * h];
        src.GetData(px);
        var outPx = new Color[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            int a = c.A;
            if (a == 0) continue; // transparent stays transparent
            // The loaded pixels are premultiplied: put the straight colour back before reading its brightness.
            float r = Math.Min(255f, c.R * 255f / a), g = Math.Min(255f, c.G * 255f / a), b = Math.Min(255f, c.B * 255f / a);
            float lum = Math.Clamp((0.299f * r + 0.587f * g + 0.114f * b) / 255f, 0f, 1f);
            // Light periwinkle with the source's own light/dark detail kept but lifted (a dark icon still reads pale blue), then
            // about 70% opacity. Straight alpha, not premultiplied: the NonPremultiplied batch multiplies it once.
            float t = 0.66f + 0.34f * lum;
            int nr = (int)MathF.Round(68 + (195 - 68) * t);
            int ng = (int)MathF.Round(88 + (212 - 88) * t);
            int nb = (int)MathF.Round(162 + (255 - 162) * t);
            int na = (int)(a * 0.72f);
            outPx[i] = new Color((byte)nr, (byte)ng, (byte)nb, (byte)na);
        }
        var tex = new Texture2D(device, w, h);
        tex.SetData(outPx);
        Cache[key] = tex;
        return tex;
    }

    public static void Clear(GraphicsDevice? device)
    {
        if (device == null) return;
        foreach (var key in Cache.Keys.Where(k => ReferenceEquals(k.Device, device)).ToList())
        {
            var tex = Cache[key];
            if (!tex.IsDisposed && tex.GraphicsDevice != null) tex.Dispose();
            Cache.Remove(key);
        }
    }
}

// The double chevron the Trace Restoration page draws under the recipient slot (the WZ has no chevron art). Two downward chevrons,
// each a pair of thick diagonal lines, centred in the owner's box.
public sealed class DoubleChevron : Component, IDrawable
{
    private readonly int _gap;
    private readonly Color _color;
    public DoubleChevron(int gap, Color color) { _gap = gap; _color = color; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int half = Math.Max(4, r.Width / 2), thick = Math.Max(3, r.Width / 10);
        int step = Math.Max(4, (r.Height - _gap) / 2); // the two chevrons split the box height, one gap between them
        for (int row = 0; row < 2; row++)
        {
            int top = r.Y + row * (step + _gap);
            for (int i = 0; i <= step; i++) // the two arms start at the outer top and meet at the centre, so each chevron points down
            {
                int xo = half * i / step;
                gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X + r.Width / 2 - half + xo, top + i, thick, thick), _color);
                gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X + r.Width / 2 + half - xo, top + i, thick, thick), _color);
            }
        }
    }
}

// The white down arrow the empty recipient slot draws (the WZ has no arrow art): a shaft with a two-arm head, centred in the
// owner's box.
public sealed class DownArrow : Component, IDrawable
{
    private readonly Color _color;
    public DownArrow(Color color) { _color = color; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int thick = Math.Max(3, r.Width / 9);
        int cx = r.X + r.Width / 2, top = r.Y + r.Height / 12, bottom = r.Y + r.Height * 11 / 12;
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx - thick / 2, top, thick, bottom - top), _color); // the shaft
        int half = r.Width * 7 / 16, rise = r.Height * 5 / 12;
        for (int i = 0; i <= rise; i++) // two arms from the tip up to the sides
        {
            int xo = half * i / rise;
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx - xo - thick / 2, bottom - i, thick, thick), _color);
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx + xo - thick / 2, bottom - i, thick, thick), _color);
        }
    }
}

// The scroll bar of the chat log (UI/StatusBar3.img/chat/ingame/view/
// scroll): the track (base_t/base_c/base_b) and the thumb. The up and the
// down arrow art of this WZ is empty, so there is nothing to draw there.
// The position is 0 at the top of the track and 1 at the bottom.
// The art names are the chat ones: the component lives with the chat.
public sealed class ChatScrollBar : Component, IDrawable
{
    private readonly Func<float> _position;
    private readonly Func<bool> _enabled; // the disabled bar has no thumb
    public ChatScrollBar(Func<float> position, Func<bool> enabled) { _position = position; _enabled = enabled; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        bool on = _enabled();
        string stem = on ? "ui/chat_scroll" : "ui/chat_scroll_off";
        var top = gfx.Tex(stem + "_base_t.png");
        var mid = gfx.Tex(stem + "_base_c.png");
        var bot = gfx.Tex(stem + "_base_b.png");
        gfx.Sb.Draw(top, new Vector2(r.X, r.Y), Color.White);
        gfx.Sb.Draw(mid, new Rectangle(r.X, r.Y + top.Height, r.Width, r.Height - top.Height - bot.Height), Color.White);
        gfx.Sb.Draw(bot, new Vector2(r.X, r.Bottom - bot.Height), Color.White);
        if (!on) return;
        string thumb = gfx.Hovered == Owner ? gfx.Pressed ? "ui/chat_scroll_thumb2.png" : "ui/chat_scroll_thumb1.png" : "ui/chat_scroll_thumb0.png";
        var t = gfx.Tex(thumb);
        int y = r.Y + (int)((r.Height - t.Height) * _position());
        gfx.Sb.Draw(t, new Vector2(r.X, y), Color.White);
    }
}
