using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// One attempt's result show in the enhancement window: what the window keeps while the show plays. The page shows the piece as it was before the attempt
// (Piece is a copy of it, Meso the purse before), and the show runs on its clock (Ms). When the clock passes Show.TotalMs the window drops this and rebuilds
// from the real state. Item and Summary anchors are page-local (the WZ itemIcon origin and the star strip centre), Text is where the banner word sits.
public sealed class EnhanceFxPlay
{
    public readonly EnhanceFxShow? Show; // null = the full-screen show plays over the window: the window only keeps the piece and the purse as they were
    public readonly EquipPiece? Piece;
    public readonly long Meso;
    public readonly long Power; // the Combat Power number the Flame page shows while the show plays: the one at its start (the live one is already the new roll's)
    public readonly List<(int Ms, string Key)> Cues; // the show's sounds, fired by their ms (empty for the full-screen show)
    public readonly EnhanceSfx Sfx; // fires Cues on the show clock; it lives here so a window rebuild keeps its cursor (no replay)
    public float Ms;

    public EnhanceFxPlay(EnhanceFxShow? show, EquipPiece? before, long meso, float startMs = 0, List<(int Ms, string Key)>? cues = null, long power = 0)
    {
        Show = show;
        Piece = before == null ? null : new EquipPiece { Uid = before.Uid, ItemId = before.ItemId, Enhance = before.Enhance?.Clone() };
        Meso = meso;
        Power = power;
        Cues = cues ?? new List<(int Ms, string Key)>();
        Sfx = new EnhanceSfx(Cues);
        Ms = startMs;
    }
}

// Draws the three layers of a show at the page's anchors: each layer's current frame, its origin on the anchor, no scaling. The clock is advanced here
// (a shot sets Ms and never updates); at the end done runs once.
public sealed class EnhanceFxLayer : Component, IDrawable
{
    private readonly EnhanceFxPlay _play;
    private readonly (int X, int Y) _item, _summary, _text;
    private readonly Action<string> _playSfx;
    private readonly Action _done;
    private bool _finished;

    public EnhanceFxLayer(EnhanceFxPlay play, (int X, int Y) item, (int X, int Y) summary, (int X, int Y) text, Action<string> playSfx, Action done)
    {
        _play = play;
        _item = item;
        _summary = summary;
        _text = text;
        _playSfx = playSfx;
        _done = done;
    }

    public override void Update(float dt)
    {
        _play.Ms += dt * 1000f;
        _play.Sfx.Tick(_play.Ms, _playSfx); // the try at the click, then each result layer where it starts
        if (_finished || _play.Ms < _play.Show!.TotalMs) return;
        _finished = true;
        _done();
    }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        Layer(gfx, r, _play.Show!.Item, _item);
        Layer(gfx, r, _play.Show.Summary, _summary);
        Layer(gfx, r, _play.Show.Text, _text);
    }

    private void Layer(UiGfx gfx, Rectangle page, EnhanceFxClip clip, (int X, int Y) anchor)
    {
        if (clip.Frame((int)_play.Ms) is not { } hit) return;
        var (index, frame) = hit;
        gfx.Sb.Draw(gfx.Tex($"ui/enchfx/{clip.Stem}_{index}.png"), new Vector2(page.X + anchor.X - frame.OriginX, page.Y + anchor.Y - frame.OriginY), Color.White);
    }
}
