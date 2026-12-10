using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Draws the full-screen keep/replace screen of a Bright Cube reset (PotentialChoiceShow holds the clock, the two rolls and what
// belongs to which card). Order, back to front: the black layer (the WZ gradient shader is a plain black of one alpha), the flip
// bursts behind the cards, the rank-up burst behind the new card, the two cards with their grade bar, their three lines and their
// Combat Power change, the outline of the card under the mouse, then the effect frames of the front layer, and finally the item
// over its frame and the two bars (they stay readable while a burst plays over the cards). Every effect frame is placed by its own
// origin on the top left corner of the card it plays over (the WZ draws the card silhouette inside the frame at that corner).
public sealed class PotentialChoiceLayer : Component, IDrawable
{
    private readonly PotentialChoiceShow _show;
    private readonly PanelLayout _lay;
    private readonly string _icon; // texture key of the piece's icon
    private readonly EnhanceSfx _sfx;
    private readonly Action<string> _play;
    private readonly Action<string> _load, _unload; // the pictures are read the first time they draw and dropped at the end (--shot only skips the preload: gfx.Tex reads them from the disk then)
    private readonly HashSet<string> _held = new();

    private string Dir => _show.Data.Dir;

    public PotentialChoiceLayer(PotentialChoiceShow show, PanelLayout lay, string icon, Action<string> play, Action<string> load, Action<string> unload)
    {
        _show = show;
        _lay = lay;
        _icon = icon;
        _play = play;
        _load = load;
        _unload = unload;
        _sfx = new EnhanceSfx(show.Cues());
    }

    // Frees every picture the screen loaded (it is over).
    public void Release()
    {
        foreach (string key in _held) _unload(key);
        _held.Clear();
    }

    // The texture of one of the screen's pictures, read the first time it is drawn.
    private Texture2D Art(UiGfx gfx, string key)
    {
        if (_held.Add(key)) _load(key);
        return gfx.Tex(key);
    }

    public override void Update(float dt)
    {
        _show.Advance(dt);
        _sfx.Tick(_show.Ms, _play);
    }

    public Rectangle BeforeRect() => CardRect(0);

    public Rectangle AfterRect() => CardRect(1);

    private Rectangle CardRect(int index)
    {
        var d = _show.Data;
        int left = _lay.Get("fullAnchorX", 683) - (d.CardW + d.CardGap / 2);
        int top = _lay.Get("fullAnchorY", 384) + d.CardTop;
        return new Rectangle(left + index * (d.CardW + d.CardGap), top, d.CardW, d.CardH);
    }

    public void Draw(UiGfx gfx)
    {
        var d = _show.Data;
        int ax = _lay.Get("fullAnchorX", 683), ay = _lay.Get("fullAnchorY", 384);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight), new Color(0, 0, 0, d.GradientAlpha));
        var before = BeforeRect();
        var after = AfterRect();
        foreach (var card in new[] { before, after }) Effect(gfx, "flip", 0, card);
        if (_show.RankPlaying) Effect(gfx, _show.RankClip, _show.FlipMs, after);
        if (_show.CardsVisible)
        {
            Card(gfx, before, d.Before, _show.Before, _show.BeforeLines, 0);
            Card(gfx, after, d.After, _show.After, _show.AfterLines, _show.CombatPowerChange);
            var mouse = gfx.Mouse;
            if (before.Contains(mouse)) Over(gfx, d.Over, before);
            else if (after.Contains(mouse)) Over(gfx, d.Over, after);
        }
        foreach (var card in new[] { before, after }) Effect(gfx, "flip", 0, card, front: true);
        if (_show.RankPlaying) Effect(gfx, _show.RankClip, _show.FlipMs, after, front: true);
        Pic(gfx, d.ItemFrame, ax, ay);
        var icon = gfx.Tex(_icon);
        float scale = d.IconScale;
        gfx.Sb.Draw(icon, new Vector2(ax - d.ItemFrame.OriginX + (d.ItemFrame.W - icon.Width * scale) / 2,
            ay - d.ItemFrame.OriginY + (d.ItemFrame.H - icon.Height * scale) / 2), null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        Pic(gfx, d.InfoTop, ax, ay);
        Pic(gfx, d.InfoBtm, ax, ay);
    }

    // One picture at the point its origin means: the anchor is where that spot of the picture sits.
    private void Pic(UiGfx gfx, PotentialChoicePic pic, int x, int y) =>
        gfx.Sb.Draw(Art(gfx, Dir + pic.Stem + ".png"), new Vector2(x - pic.OriginX, y - pic.OriginY), Color.White);

    // The outline of the card under the mouse, 7 px out of it on every side (the WZ layer's own origin). It fades in with the cards.
    private void Over(UiGfx gfx, PotentialChoicePic over, Rectangle card) =>
        gfx.Sb.Draw(Art(gfx, Dir + over.Stem + ".png"), new Vector2(card.X - over.OriginX, card.Y - over.OriginY), Color.White * _show.CardAlpha);

    // One card: its art, the grade bar over it, the three lines with their own grade badges and the Combat Power change in the box.
    private void Card(UiGfx gfx, Rectangle card, PotentialChoicePic art, PotentialGrade grade, List<EnhanceLine> lines, long combatPowerChange)
    {
        var d = _show.Data;
        float alpha = _show.CardAlpha;
        Color ink = Color.White * alpha;
        gfx.Sb.Draw(Art(gfx, Dir + art.Stem + ".png"), new Vector2(card.X, card.Y), ink);
        if (d.Title.TryGetValue((int)grade, out var title))
            gfx.Sb.Draw(Art(gfx, Dir + title.Stem + ".png"), new Vector2(card.X - title.OriginX, card.Y - title.OriginY), ink);
        for (int i = 0; i < lines.Count; i++)
        {
            int y = card.Y + d.RowTop + i * d.RowStep;
            gfx.Sb.Draw(gfx.Tex($"{d.BadgeStem}{lines[i].Tier - d.BadgeFirst}.png"), new Vector2(card.X + d.RowLeft, y + _lay.Get("choiceIconDy", 2)), ink);
            var text = gfx.Ui.GetSmall(EnhanceText.Name(lines[i]) + " " + EnhanceText.Amount(lines[i]));
            // A flame card (no grade) colors each line by its tier (T4..T7 = the potential grade colors); a potential card's lines stay white.
            gfx.Sb.Draw(text, new Vector2(card.X + d.RowLeft + _lay.Get("choiceTextGap", 16), y), grade == PotentialGrade.None ? PotentialInk.OfFlameTier(lines[i].Tier, Color.White) * alpha : ink);
        }
        string change = (combatPowerChange >= 0 ? "+" : "") + combatPowerChange.ToString("#,##0");
        var number = gfx.Ui.GetSmall(change);
        gfx.Sb.Draw(number, new Vector2(card.X + d.DiffX - number.Width / 2, card.Y + d.DiffY + _lay.Get("choiceDiffDy", -6)),
            combatPowerChange > 0 ? EnhanceWindow.Gold * alpha : ink);
    }

    // The frame of one effect clip that shows now, on the card's top left corner (the card's art is the silhouette the frame holds).
    private void Effect(UiGfx gfx, string clip, int startMs, Rectangle card, bool front = false)
    {
        int ms = (int)_show.Ms - startMs;
        if (_show.Data.Frame(clip + (front ? "_front" : "_back"), ms) is not { } shown) return;
        string stem = $"{Dir}{clip}{(front ? "_front" : "_back")}_{shown.Index}";
        gfx.Sb.Draw(Art(gfx, stem + ".png"), new Vector2(card.X - shown.Frame.OriginX, card.Y - shown.Frame.OriginY), Color.White);
    }
}
