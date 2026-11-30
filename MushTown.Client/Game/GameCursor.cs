using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The mouse cursor: the OS cursor is built from the WZ art at the scene zoom (rebuilt when the window size changes), and its state (normal, hover blink, pressed hand, item grab) follows the mouse.
public partial class MushTownGame
{
    private MouseCursor _cursorNormal = null!; // scaled state 0 (never overwritten: release restores it)
    private MouseCursor _cursorAnim = null!; // latest anim frame (kept alive while shown)
    private CursorData _cursorHot = null!; // unscaled hotspot (SyncCursor scales it with the pixels)
    private readonly CursorSet _hoverSet = new(); // WZ state 1 (button hover blink)
    private readonly CursorSet _clickSet = new(); // WZ state 12 (pressed hand)
    private readonly CursorSet _itemSet = new(); // WZ state 5 (inventory grab)
    private Texture2D? _cursorTex; // scaled cursor pixels (the _textures source stays 24x28)
    private int _cursorH; // backbuffer height the OS cursor was last built for (0 = not built)
    private readonly CursorAnim _cursor = new(); // the brain: state + frame (the OS hands stay below)
    private bool _hoverGrab; // the mouse sits on something a click can pick up (no sfx: the cursor alone answers)
    private bool _hoverNpc; // the mouse sits on a world NPC: the same hover cursor, no button id and no sfx

    // One animated cursor set: WZ frames plus their scaled textures.
    private sealed class CursorSet
    {
        public CursorAnimData Data = new();
        public readonly List<Texture2D> Tex = new();
        public readonly List<Point> Hot = new();
    }

    private void LoadCursorSet(CursorSet set, string stem)
    {
        set.Data = LoadJson<CursorAnimData>(Path.Combine(_assetsDir, "ui", $"cursor_{stem}.json"));
        if (set.Data.Frames.Count == 0)
            throw new InvalidDataException($"cursor_{stem}.json has no frames: re-export");
        foreach (var f in set.Data.Frames) LoadTexture(f.Image);
    }

    // The OS cursor matches the scene zoom: same scale as the 1366x768 blit,
    // rebuilt when the window size changes. Bilinear sampling, like the blit.
    private void SyncCursor()
    {
        int screenH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        if (screenH == _cursorH) return;
        _cursorH = screenH;
        int screenW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var (_, _, _, h) = SceneMath.BlitRect(screenW, screenH, GameWidth, GameHeight);
        float s = (float)h / GameHeight;
        _cursorTex?.Dispose();
        _cursorTex = ScaleCursor(_textures["ui/cursor.png"], s);
        _cursorNormal = MouseCursor.FromTexture2D(_cursorTex, (int)Math.Round(_cursorHot.X * s), (int)Math.Round(_cursorHot.Y * s));
        BuildCursorSet(_hoverSet, s);
        BuildCursorSet(_clickSet, s);
        BuildCursorSet(_itemSet, s);
        ApplyCursor(); // a resize mid-press re-applies the current frame at the new zoom
    }

    private void BuildCursorSet(CursorSet set, float s)
    {
        foreach (var t in set.Tex) t.Dispose();
        set.Tex.Clear();
        set.Hot.Clear();
        foreach (var f in set.Data.Frames)
        {
            set.Tex.Add(ScaleCursor(_textures[f.Image], s));
            set.Hot.Add(new Point((int)Math.Round(f.X * s), (int)Math.Round(f.Y * s)));
        }
    }

    // One cursor texture at scene zoom (bilinear, like the blit).
    private Texture2D ScaleCursor(Texture2D src, float s)
    {
        var px = new Color[src.Width * src.Height];
        src.GetData(px);
        int w = (int)Math.Round(src.Width * s), h = (int)Math.Round(src.Height * s);
        var scaled = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                scaled[y * w + x] = Bilinear(px, src.Width, src.Height, x / s, y / s);
        var tex = new Texture2D(GraphicsDevice, w, h);
        tex.SetData(scaled);
        return tex;
    }

    // Bilinear sample of a pixel grid at (fx, fy); edges clamp to the border.
    // x0/y0 stay in range: x tops at round(sw*s)-1, so fx = x/s < sw (same for y).
    private static Color Bilinear(Color[] px, int sw, int sh, float fx, float fy)
    {
        int x0 = (int)fx, y0 = (int)fy;
        int x1 = Math.Min(x0 + 1, sw - 1), y1 = Math.Min(y0 + 1, sh - 1);
        float tx = fx - x0, ty = fy - y0;
        Color a = px[y0 * sw + x0], b = px[y0 * sw + x1], c = px[y1 * sw + x0], d = px[y1 * sw + x1];
        byte mix(byte v0, byte v1, byte v2, byte v3) => (byte)(v0 + (v1 - v0) * tx + (v2 - v0) * ty + (v0 - v1 - v2 + v3) * tx * ty);
        return new Color(mix(a.R, b.R, c.R, d.R), mix(a.G, b.G, c.G, d.G), mix(a.B, b.B, c.B, d.B), mix(a.A, b.A, c.A, d.A));
    }

    // Cursor states: pressed shows the click hand (state 12, static); a press
    // on an item freezes the grab on frame 0. Hover shows the blink (state 1)
    // over buttons, the grab (state 5) over inventory slots and over the things
    // a click can pick up. Something in hand (an item, or a target a click
    // picked up) keeps the grab anywhere.
    private void SyncCursorState(float dtMs)
    {
        bool pressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
        int want = CursorAnim.Select(_hoverId, _hoverGrab, CursorFree, pressed, _hoverNpc);
        if (_cursor.Tick(want, CursorData(want), dtMs)) ApplyCursor();
    }

    private CursorAnimData? CursorData(int state) => state switch
    {
        1 => _hoverSet.Data,
        2 => _clickSet.Data,
        3 => _itemSet.Data,
        _ => null,
    };

    private CursorSet CurSet() => _cursor.State == 1 ? _hoverSet : _cursor.State == 2 ? _clickSet : _itemSet;

    private void ApplyCursor()
    {
        if (_cursor.State == 0) { Mouse.SetCursor(_cursorNormal); return; }
        var set = CurSet();
        int frame = _cursor.State == 4 ? 0 : _cursor.Frame;
        var hot = set.Hot[frame];
        _cursorAnim = MouseCursor.FromTexture2D(set.Tex[frame], hot.X, hot.Y);
        Mouse.SetCursor(_cursorAnim);
    }
}
