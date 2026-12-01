using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The looping overlay clips of the character screen (the ghost, the portal, the motes): load, step and draw.
public partial class MushTownGame
{
    private UiClip _ghost = null!;
    private UiClip _portal = null!;
    private UiClip _motes = null!;

    // One looping overlay clip: frames plus their player state.
    private sealed class UiClip
    {
        public UiFramesData Data = new();
        public int Frame;
        public float Timer;
    }

    private UiClip LoadUiClip(string stem)
    {
        var c = new UiClip { Data = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "ui", $"{stem}.json")) };
        if (c.Data.Frames.Count == 0)
            throw new InvalidDataException($"{stem} has no frames");
        foreach (var f in c.Data.Frames)
        {
            if (f.Delay <= 0)
                throw new InvalidDataException($"{stem} has a bad delay");
            LoadTexture(f.Image);
        }
        return c;
    }

    private static void AdvanceClip(UiClip c, float dtMs)
    {
        c.Timer += dtMs;
        if (c.Timer < c.Data.Frames[c.Frame].Delay) return;
        c.Timer -= c.Data.Frames[c.Frame].Delay; // keep the overflow (single step: 100ms+ delays, 16ms ticks)
        c.Frame = (c.Frame + 1) % c.Data.Frames.Count;
    }

    // One overlay frame: the anchor is the slot feet plus the set offset,
    // alpha runs A0->A1 across the frame's delay. Flip mirrors the art
    // around the anchor (ghosts face the shelf middle).
    private void DrawClip(UiClip c, int fx, int fy, bool flip = false)
    {
        var f = c.Data.Frames[c.Frame];
        float k = Math.Clamp(c.Timer / f.Delay, 0f, 1f);
        int a = f.A0 + (int)((f.A1 - f.A0) * k);
        var tex = _textures[f.Image];
        int ox = flip ? tex.Width - f.Ox : f.Ox;
        _spriteBatch.Draw(tex, new Vector2(fx + c.Data.OffX - ox, fy + c.Data.OffY - f.Oy), null,
            new Color(255, 255, 255, a), 0f, Vector2.Zero, 1f,
            flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }
}
