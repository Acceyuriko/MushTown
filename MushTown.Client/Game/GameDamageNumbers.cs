using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The damage numbers: their pool, their draw by the digits of the number's skin and the loading of a skin.
public partial class MushTownGame
{
    // Pooled spawn: a number is a node now, so a pop puts it back in the tree
    // and a fresh one gets its node once. Tree and list move together here,
    // so a new spawn site cannot leak a node that only the list could reach.
    // Only call this outside the tree step: adding to a node being walked throws.
    private FloatingNumber TakeNumber()
    {
        var n = _numberPool.TryPop(out var p) ? p : new GameObject().Add(new FloatingNumber());
        n.Reset();
        _world.AddChild(n.Owner);
        _numbers.Add(n);
        return n;
    }

    private void DropNumbers() => PoolSweep.DropAll(_numbers, _world, _numberPool);

    // Damage numbers: the digits of the number's skin, rising and fading
    // over FloatingNumber.LifeMs. Every skin lays its digits out by their WZ
    // origins (DrawSkinNumbers). A critical number uses the NoCri sets plus the
    // skin's effect3 prefix.
    private void DrawNumbers()
    {
        if (_numbers.Count == 0) return;
        foreach (var n in _numbers)
        {
            if (!n.Visible) continue; // waiting for its turn in the cast
            var dmg = LoadDmg(n.Skin);
            var tint = new Color(255, 255, 255, n.Alpha);
            float baseY = n.Y - n.Rise - _camera.Y;
            if (dmg.Words.FirstOrDefault(w => w.Name == n.Text) is { } word) // the hurt skin has Miss; the base skin has no words
            {
                var wordTex = _textures[word.Image];
                _spriteBatch.Draw(wordTex, new Vector2(n.X - word.Ox - _camera.X, baseY - word.Oy),
                    null, tint, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
                continue;
            }
            if (!long.TryParse(n.Text, out long damage)) continue;
            DrawSkinNumbers(dmg.Unit != null ? DmgUnit.Format(damage) : n.Text, dmg, n.X, baseY, tint, n.Crit);
        }
    }

    // The WZ holds two sets of digits per style: NoRed1 (big) and NoRed0 (small) for a normal number, NoCri1 (big) and
    // NoCri0 (small) for a critical one. The first character of a number takes the big set; every later character
    // (digits, the dot and the unit letter count too) takes the small set. The user's finding in the WZ, and the same
    // as the reference pictures of the basic skin with units and of the new video.
    internal static IReadOnlyList<DmgDigit> DigitSet(DmgData dmg, bool crit, int index) =>
        index == 0 ? (crit ? dmg.Cri1 : dmg.Red1) : (crit ? dmg.Cri0 : dmg.Digits);

    // Every skin lays its characters out by DamageNumberLayout (steps, overlap, the critical mark in the first cell).
    // A unit skin's "." and K/M/B come from DmgUnit; a critical number takes the small critical letters (CriImages,
    // NoCustom/NoCri0) and CriDotSpace. The mark is drawn before the digits, so the first digit covers it.
    private void DrawSkinNumbers(string text, DmgData dmg, float centerX, float baseY, Color tint, bool crit)
    {
        var textures = new List<Texture2D>();
        var pics = new List<GlyphPic>();
        var unitImages = crit ? dmg.Unit?.CriImages : dmg.Unit?.Images;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            DmgDigit d;
            GlyphKind kind;
            if (c is >= '0' and <= '9') { d = DigitSet(dmg, crit, i)[c - '0']; kind = GlyphKind.Digit; }
            else if (c == '.' && dmg.Unit != null) { d = unitImages![0]; kind = GlyphKind.Dot; }
            else { d = unitImages![c switch { 'K' => 1, 'M' => 2, _ => 3 }]; kind = GlyphKind.Unit; }
            textures.Add(_textures[d.Image]);
            pics.Add(new GlyphPic(kind, textures[^1].Width, d.Ox, d.Oy));
        }
        var star = crit ? dmg.Effect3 : null;
        var layout = DamageNumberLayout.Place(pics, crit ? dmg.Unit?.CriDotSpace ?? 0 : dmg.Unit?.DotSpace ?? 0,
            star is { } e ? new GlyphPic(GlyphKind.Digit, _textures[e.Image].Width, e.Ox, e.Oy) : null);
        var origin = new Vector2(centerX - layout.Width / 2f - _camera.X, baseY);
        if (layout.Star is { } place)
            _spriteBatch.Draw(_textures[star!.Image], origin + new Vector2(place.Left, place.Top), null, tint, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
        for (int i = 0; i < textures.Count; i++)
            _spriteBatch.Draw(textures[i], origin + new Vector2(layout.Places[i].Left, layout.Places[i].Top), null, tint, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
    }

    // One damage skin: ten digits plus their baseline offsets, loaded once
    // per key. Skin 0 keeps the original file name; a new skin is the same
    // file with its key appended.
    private DmgData LoadDmg(int skin)
    {
        if (_dmg.TryGetValue(skin, out var data)) return data;
        string file = skin switch
        {
            FloatingNumber.HurtSkin => "hurtdmg.json",
            FloatingNumber.HealSkin => "healdmg.json",
            0 => "dmg.json",
            _ => $"dmg{skin}.json",
        };
        data = LoadJson<DmgData>(Path.Combine(_assetsDir, "effect", file));
        if (data.Digits.Count != 10 || data.Red1.Count != 10
            || (skin is not (FloatingNumber.HurtSkin or FloatingNumber.HealSkin) && (data.Cri0.Count != 10 || data.Cri1.Count != 10)))
            throw new InvalidDataException($"damage skin {skin} lacks a digit set (normal {data.Digits.Count}/{data.Red1.Count}, critical {data.Cri0.Count}/{data.Cri1.Count}, want 10): run `panel damageskin` again");
        foreach (var d in data.Digits.Concat(data.Red1).Concat(data.Cri0).Concat(data.Cri1)) LoadTexture(d.Image);
        foreach (var w in data.Words) LoadTexture(w.Image);
        if (data.Unit != null)
        {
            if (data.Unit.CriImages.Count != 4)
                throw new InvalidDataException($"damage skin {skin} has no critical unit letters, run `panel damageskin` again");
            foreach (var u in data.Unit.Images.Concat(data.Unit.CriImages)) LoadTexture(u.Image);
        }
        if (data.Effect3 != null) LoadTexture(data.Effect3.Image);
        if (data.Sample != null) LoadTexture(data.Sample.Image);
        _dmg[skin] = data;
        return data;
    }

    // The coupon tooltip's preview picture; a skin without one has no preview.
    internal Texture2D? DamageSample(int skin)
    {
        return LoadDmg(skin).Sample is { } sample ? _textures[sample.Image] : null;
    }
}
