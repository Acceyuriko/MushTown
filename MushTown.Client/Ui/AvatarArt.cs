using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The one avatar drawing: plain body parts plus worn gear and the current
// hair / face, sorted back to front, then drawn flipped or not. The world
// (the player, the peers) and the menus (the chars shelf, the create page)
// call it, so a part fix lands here once.
public partial class MushTownGame
{
    private CharaData Body(string action, int skin) => _charas[(skin, action)];

    internal List<int> Delays(string action, int skin) => _delays[(skin, action)];

    // The delays of the frames one doll runs: the body's, or its hair's where the hair has more of its own (in the air).
    internal List<int> Delays(string action, int skin, int hair)
    {
        if (action == "jump") GetHairArt(hair, action);
        return _hairDelays.GetValueOrDefault((hair.ToString("D8"), action)) ?? Delays(action, skin);
    }

    // The live frame for an action and skin: AvatarPreview uses this so a
    // panel doll breathes like the world doll.
    internal int IdleFrame(string action, int skin) =>
        Idle.Frame(action, Delays(action, skin), TimeMs);

    private static string BodyImgId(int skin) => CharaSlot.BodyId(skin).ToString("D8");
    private static string HeadImgId(int skin) => CharaSlot.HeadId(skin).ToString("D8");
    private static string DefaultHairImg() => ItemData.DefaultHair.ToString("D8");
    private static string DefaultFaceImg() => ItemData.DefaultFace.ToString("D8");

    // The parts of one frame: the plain body, the worn gear, then the cash
    // appearance of a body part instead of its gear, and finally the current
    // hair and face. An unknown id draws nothing.
    private List<CharaPart> MergeParts(string action, int frame, int skin, List<int>? worn, List<int>? cashWorn,
        int hair, int face)
    {
        var gearParts = new List<CharaPart>();
        // `frame` may run past the body's frames (a hair with more of them): the body, the gear and the face repeat theirs.
        var bodyFrames = Body(action, skin).Frames;
        int bodyFrame = frame % bodyFrames.Count;
        // A cash item replaces the gear of the same slot (Ma and MaPn share
        // the top area; every other slot is a plain name match).
        bool hasHat = false;
        var cashSlots = new List<string>();
        if (cashWorn != null)
            foreach (int id in cashWorn)
                if (_items.TryGetValue(id, out var d) && d.Slot != null)
                    cashSlots.Add(d.Slot);
        if (worn != null)
            foreach (int id in worn)
            {
                if (!_items.TryGetValue(id, out var d) || d.Slot == null) continue;
                if (cashSlots.Any(slot => Progression.SameBodyArea(slot, d.Slot))) continue;
                if (d.Slot == "Cp") hasHat = true;
                AppendGear(gearParts, id, action, bodyFrame);
            }
        // Cash: one piece per slot, even when a broken save holds two.
        var cashDrawn = new List<string>();
        if (cashWorn != null)
            foreach (int id in cashWorn)
            {
                if (!_items.TryGetValue(id, out var d) || d.Slot == null) continue;
                if (cashDrawn.Any(slot => Progression.SameBodyArea(slot, d.Slot))) continue;
                cashDrawn.Add(d.Slot);
                if (d.Slot == "Cp") hasHat = id != ItemData.TransparentHat;
                AppendGear(gearParts, id, action, bodyFrame);
            }
        var hairData = GetHairArt(hair, action);
        var faceData = GetFaceArt(face, action);
        return AvatarMerge.Parts(bodyFrames[bodyFrame].Parts, gearParts,
            hairData?.Frames[frame % hairData.Frames.Count].Parts, faceData?.Frames[bodyFrame].Parts,
            DefaultHairImg(), DefaultFaceImg(), hasHat);
    }

    // Whether one gear draws in this action: back-facing climbs drop face/eye gear,
    // and the ghost pose keeps only head slots (hat, face/eye accessory, earrings).
    private bool GearDrawnInAction(int id, string action)
    {
        if (action is "ladder" or "rope" && _items.TryGetValue(id, out var data) && data.Slot is "Af" or "Ay") return false;
        if (action == "ghoststand" && !(_items.TryGetValue(id, out var worn) && worn.Slot is "Cp" or "Af" or "Ay" or "Ae")) return false;
        return true;
    }

    private void AppendGear(List<CharaPart> parts, int id, string action, int frame)
    {
        if (!GearDrawnInAction(id, action)) return;
        if (GetGearArt(id, action) == null && action is "alert" or "ghoststand" or "sit")
            GetGearArt(id, "stand1");
        AddGearParts(parts, id, action, frame, _gear);
    }

    // Unknown ids or !HasArt items are skipped so the body keeps its beginner
    // part; a known HasArt item missing a regular action file fails loud on
    // first read in GetGearArt.
    internal static void AddGearParts(List<CharaPart> parts, int id, string action, int frame,
        IReadOnlyDictionary<(string, string), CharaData> gear)
    {
        string imgId = id.ToString("D8");
        if (!gear.TryGetValue((imgId, action), out var art))
        {
            // Older gear exports have no alert or ghoststand frames: keep the
            // standing gear on during those poses instead of dropping it.
            if (action is not ("alert" or "ghoststand" or "sit")) return;
            if (!gear.TryGetValue((imgId, "stand1"), out art)) return;
        }
        if (frame >= art.Frames.Count) return;
        parts.AddRange(art.Frames[frame].Parts);
    }

    private int DrawAvatar(int feetX, int feetY, string action, int frame, bool facingRight, CharaSlot? chara = null,
        float scale = 1f, Color? tint = null)
        => DrawAvatar(feetX, feetY, action, frame, facingRight,
            chara?.Skin ?? 0, chara?.WornIds(), chara?.CashWorn,
            chara?.Hair ?? ItemData.DefaultHair, chara?.Face ?? ItemData.DefaultFace, scale, tint);

    // Remote peers have no CharaSlot: their five look fields come straight
    // from PeerArt, and a missing id just draws no part for it.
    private int DrawAvatar(int feetX, int feetY, string action, int frame, bool facingRight,
        int skin, List<int>? worn, List<int>? cashWorn, int hair, int face, float scale = 1f, Color? tint = null)
    {
        var parts = MergeParts(action, frame, skin, worn, cashWorn, hair, face);
        DrawParts(feetX, feetY, parts, facingRight, scale, tint);
        return AvatarCenterX(feetX, facingRight, skin);
    }

    // A peer: its real look once every part is up, otherwise a plain body (the body bake carries the default hair and
    // face) until the background loader finishes. The fallback body is the local player's skin, which LoadWorldAssets
    // already loaded for every action, so it is up even before a peer of another skin has any art: a peer's own skin body
    // is not preloaded any more. The name/HP anchor uses the skin actually drawn, so it stays on the doll during the swap.
    // A --shot loads on read, so it always draws the real look.
    private int DrawPeer(int feetX, int feetY, string action, int frame, bool facingRight,
        int skin, List<int>? worn, List<int>? cashWorn, int hair, int face)
    {
        var parts = MergeParts(action, frame, skin, worn, cashWorn, hair, face);
        int drawnSkin = skin;
        if (_resources.Loader != null && !parts.All(p => _textures.ContainsKey(p.Image)))
        {
            drawnSkin = Chara?.Skin ?? 0;
            var plain = Body(action, drawnSkin).Frames;
            DrawParts(feetX, feetY, plain[frame % plain.Count].Parts, facingRight, 1f, null);
        }
        else
            DrawParts(feetX, feetY, parts, facingRight, 1f, null);
        return AvatarCenterX(feetX, facingRight, drawnSkin);
    }

    private void DrawParts(int feetX, int feetY, IReadOnlyList<CharaPart> parts, bool facingRight, float scale, Color? tint)
    {
        foreach (var part in parts)
        {
            // Async-loaded equip actions may still be uploading for 1-2 frames in live play; --shot stays strict.
            if (_resources.Loader != null && !_textures.ContainsKey(part.Image)) continue;
            int dx = (int)MathF.Round(part.X * scale);
            int dy = (int)MathF.Round(part.Y * scale);
            if (facingRight)
            {
                var tex = _textures[part.Image];
                int x = (int)MathF.Round(feetX - (part.X + tex.Width) * scale);
                DrawTexture(part.Image, x, feetY + dy, true, scale, tint);
            }
            else
            {
                DrawTexture(part.Image, feetX + dx, feetY + dy, false, scale, tint);
            }
        }
    }

    // The name tag's horizontal anchor: the standing body's center. The stand
    // and walk frames shift the body art by a few pixels, and the tag must not
    // follow that shift. Facing mirrors the offset around the feet.
    private int AvatarCenterX(int feetX, bool facingRight, int skin)
    {
        string bodyImg = BodyImgId(skin);
        CharaPart body = Body("stand1", skin).Frames[0].Parts
            .First(p => p.Img == bodyImg && p.Image.EndsWith("_body.png"));
        int w = _textures[body.Image].Width;
        return facingRight ? SceneMath.FlipDrawX(feetX, body.X, w) + w / 2 : feetX + body.X + w / 2;
    }

    // Does this hair or face coupon have exported doll parts?
    internal bool HasLookBust(int cosmetic)
    {
        if (cosmetic == 0) return false;
        if (ItemData.IsSkinItem(cosmetic)) return true;
        return (GetHairArt(cosmetic, "stand1")?.Frames[0].Parts.Count ?? 0) > 0
            || (GetFaceArt(cosmetic, "stand1")?.Frames[0].Parts.Count ?? 0) > 0;
    }

    private List<CharaPart> LookBustParts(int cosmetic)
    {
        bool skinItem = ItemData.IsSkinItem(cosmetic);
        int skin = skinItem ? cosmetic - ItemData.DefaultSkinItem : Chara?.Skin ?? 0;
        string bodyImg = BodyImgId(skin), headImg = HeadImgId(skin);
        var stand = Body("stand1", skin).Frames[0].Parts;
        var bodyParts = stand.Where(p => p.Img == bodyImg || p.Img == headImg).ToList();
        return AvatarMerge.Parts(bodyParts, Array.Empty<CharaPart>(),
            skinItem ? null : GetHairArt(cosmetic, "stand1")?.Frames[0].Parts,
            GetFaceArt(skinItem ? ItemData.DefaultFace : cosmetic, "stand1")?.Frames[0].Parts,
            DefaultHairImg(), DefaultFaceImg());
    }

    // Hair and face coupons use the current skin. Skin items use their own body and head, shrunk
    // to the box and cropped at the chest, with the head in the middle of the
    // box. A hair coupon drops the face, a face coupon drops the hair (each
    // coupon previews its own part).
    internal void DrawLookBust(UiGfx gfx, Rectangle box, int cosmetic)
    {
        var parts = LookBustParts(cosmetic);
        foreach (var p in parts) LoadTexture(p.Image);
        // The head keeps 65% of the box and sits in the middle; the chest
        // shows under it and the box crops whatever hangs past the bottom.
        var head = parts.Single(p => p.Image.EndsWith("_head.png"));
        var headTex = _textures[head.Image];
        float headH = headTex.Height;
        float scale = Math.Min(1f, box.Height * 0.65f / headH);
        float ox = box.X + box.Width / 2f - (head.X + headTex.Width / 2f) * scale;
        float oy = box.Y + (box.Height - headH * scale) / 2f - head.Y * scale;
        foreach (var p in parts)
        {
            var tex = _textures[p.Image];
            float dx = ox + p.X * scale, dy = oy + p.Y * scale;
            float cut = Math.Max(0, dy + tex.Height * scale - box.Bottom); // the box cuts the bust
            if (cut >= tex.Height * scale) continue;
            var src = new Rectangle(0, 0, tex.Width, (int)MathF.Round(tex.Height - cut / scale));
            gfx.Sb.Draw(tex, new Vector2(dx, dy), src, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }

    // The same drawing on a UI spot: the world draw adds the camera, so park
    // it for the call (the menus draw at screen pixels).
    internal void DrawAvatarOnScreen(int feetX, int feetY, string action, int frame, bool facingRight, CharaSlot? chara = null,
        float scale = 1f)
    {
        int camX = _camera.X, camY = _camera.Y;
        _camera.X = 0;
        _camera.Y = 0;
        DrawAvatar(feetX, feetY, action, frame, facingRight, chara, scale);
        _camera.X = camX;
        _camera.Y = camY;
    }
}

// One doll in a UI tree: the owner rect's top-left is its feet. The frame is
// read every draw, so a walk cycle shows without a rebuild. The character is
// optional: without one the doll draws the default skin 0 beginner.
public sealed class AvatarPreview : Component, IDrawable
{
    private readonly MushTownGame _game;
    private readonly string _action;
    private readonly Func<int>? _frame;
    private readonly bool _faceRight;
    private readonly Func<CharaSlot?>? _chara;
    private readonly float _scale;

    public AvatarPreview(MushTownGame game, string action, bool faceRight, Func<int>? frame = null, Func<CharaSlot?>? chara = null,
        float scale = 1f)
    {
        _game = game; _action = action; _frame = frame; _faceRight = faceRight; _chara = chara; _scale = scale;
    }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var chara = _chara?.Invoke();
        int frame = _frame?.Invoke() ?? _game.IdleFrame(_action, chara?.Skin ?? 0);
        _game.DrawAvatarOnScreen(r.X, r.Y, _action, frame, _faceRight, chara, _scale);
    }
}
