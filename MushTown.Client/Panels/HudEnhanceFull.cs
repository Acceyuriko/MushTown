using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Draws the full-screen show of a high-star attempt (EnhanceFullShow holds the clock, the phase and which pictures belong to it). Order, back to front:
// the black layer (the WZ gradient shader is a plain black of one alpha; its two blurs are not done), the back effect frames, the background disc,
// the item icon (3x, only until a destroy breaks it), the front effect frames and the info bar. Everything sits on the screen centre; the effect frames
// are cut to their pixels, so each one is placed by its own origin. Update steps the clock and loads the frames that are about to show (a frame
// is a full-screen texture, 4 MB: 250 of them are not held at once; a one-time layer (start, end) holds only its current frame, a loop layer keeps every frame it has loaded until its set ends, and all are dropped at the end:
// at most about 165 MB at once, in the success loop).
public sealed class EnhanceFullLayer : Component, IDrawable
{
    private const string Dir = "ui/enchfull/";
    private readonly EnhanceFullShow _show;
    private readonly (int X, int Y) _anchor;
    private readonly string _icon; // texture key of the piece's icon
    private readonly Action<string> _load, _unload;
    private readonly EnhanceFullSfx? _sfx; // the show's sounds (null for a posed shot layer): its phase switch rides this clock
    private readonly HashSet<string> _held = new();

    public EnhanceFullLayer(EnhanceFullShow show, (int X, int Y) anchor, string icon, Action<string> load, Action<string> unload, EnhanceFullSfx? sfx = null)
    {
        _show = show;
        _anchor = anchor;
        _icon = icon;
        _load = load;
        _unload = unload;
        _sfx = sfx;
    }

    public override void Update(float dt)
    {
        _show.Advance(dt);
        _sfx?.Tick(); // a click moved the phase on: switch the loop and the result one-shot
        if (_show.Phase == EnhanceFullPhase.Closed) return;
        string set = _show.SetName;
        var wanted = new List<string> { Dir + set + "_bg.png" };
        if (_show.InfoBar is { } bar) wanted.Add(Dir + bar.Stem + ".png");
        foreach (var (clip, index, _) in _show.Layers()) wanted.Add($"{Dir}{set}_{clip}_{index}.png");
        // A one-time frame (start, end) goes as the next one shows; a loop frame of this set stays (the second round decodes nothing). When the set changes
        // (the result starts) the wait set goes whole.
        foreach (string held in _held.Where(h => !wanted.Contains(h) && !h.StartsWith($"{Dir}{set}_loop_")).ToList()) Drop(held);
        foreach (string image in wanted) Hold(image);
    }

    // Frees every picture the show loaded (the show is over).
    public void Release()
    {
        foreach (string held in _held.ToList()) Drop(held);
    }

    private void Hold(string image)
    {
        if (_held.Add(image)) _load(image);
    }

    private void Drop(string image)
    {
        _held.Remove(image);
        _unload(image);
    }

    public void Draw(UiGfx gfx)
    {
        var sb = gfx.Sb;
        var data = _show.Data;
        sb.Draw(gfx.Pixel, new Rectangle(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight), new Color(0, 0, 0, data.GradientAlpha));
        var set = _show.Set;
        var layers = _show.Layers();
        foreach (var layer in layers.Where(l => l.Clip.EndsWith("_back"))) Frame(gfx, layer);
        Pic(gfx, set.Background);
        if (!(_show.Phase == EnhanceFullPhase.Result && _show.Result == EnhanceFullData.Destroy))
        {
            var icon = gfx.Tex(_icon);
            sb.Draw(icon, new Vector2(_anchor.X + data.IconX, _anchor.Y + data.IconY - icon.Height * data.IconScale), null, Color.White, 0f, Vector2.Zero, data.IconScale, SpriteEffects.None, 0f);
        }
        foreach (var layer in layers.Where(l => l.Clip.EndsWith("_front"))) Frame(gfx, layer);
        if (_show.InfoBar is not { } bar) return;
        Pic(gfx, bar);
        if (bar != set.InfoBlank) return;
        var box = gfx.Tex(Dir + bar.Stem + ".png");
        var at = new Rectangle(_anchor.X - bar.OriginX, _anchor.Y - bar.OriginY, box.Width, box.Height);
        Text.Draw(sb, gfx.Ui, gfx.Ui.GetMid("Equip item destroyed..."), at, Color.White, TextLine.Middle, TextAlign.Center, gfx.Ui.MidInk);
    }

    private void Frame(UiGfx gfx, (string Clip, int Index, EnhanceFxFrame Frame) layer) =>
        gfx.Sb.Draw(gfx.Tex($"{Dir}{_show.SetName}_{layer.Clip}_{layer.Index}.png"), new Vector2(_anchor.X - layer.Frame.OriginX, _anchor.Y - layer.Frame.OriginY), Color.White);

    private void Pic(UiGfx gfx, EnhanceFullPic pic) =>
        gfx.Sb.Draw(gfx.Tex(Dir + pic.Stem + ".png"), new Vector2(_anchor.X - pic.OriginX, _anchor.Y - pic.OriginY), Color.White);
}
