using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Scene rendering: map layers, actors by feet height, NPCs, the avatar.
public partial class MushTownGame
{
    private void DrawScene()
    {
        LoadMapSpines(); // --shot: loaded here before the first frame; live maps already have it
        // sky colour: only visible where the map's own backgrounds do not reach
        GraphicsDevice.Clear(new Color(120, 170, 210));

        // exported png files carry straight (not premultiplied) alpha
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);

        // The screen shake: the world (map, mobs, characters, parallax backgrounds) is drawn lower by looking from higher up, only while drawing. The follow camera, the mouse and the hit tests never see it.
        int shake = ShakeY;
        _camera.Y -= shake;

        DrawMapBack();

        // Z order (T-20261221230603): skill effects < the Zakum body and arms < the
        // characters (the player, peers, pets) < the drops < the damage numbers.
        // Plain mobs, NPCs and summons keep the actor layer under the effects.
        // Within a bucket: by feet height (lower feet draw in front), then layer.
        int feetX = (int)Math.Floor(_mover.X), feetY = (int)Math.Floor(_mover.Y);
        var draws = new List<(int y, ActorLayer layer, Action draw)>(); // plain mobs, NPCs, summons
        var charDraws = new List<(int y, ActorLayer layer, Action draw)>(); // the player, peers and pets
        var dropDraws = new List<(int y, ActorLayer layer, Action draw)>(); // ground drops and Eye shadows
        var chara = _save?.Slots[_slot];
        charDraws.Add((feetY, ActorLayer.Avatar, () =>
        {
            int centerX = chara != null ? AvatarCenterX(feetX, _mover.FacingRight, chara.Skin) : feetX;
            if (_combat.Death.Dead) DrawDeath(chara);
            else
            {
                DrawFloatBubble(_bubble, _mover.X, _mover.Y, _mover.FacingRight, SkillFx.LocalActor); // behind the avatar
                _effects.DrawBehindFx(SkillFx.LocalActor, _spriteBatch, _camera, _shot.NoFx, _mover.X, _mover.Y, PeerAt);
                DrawAuraBehind(); // the aura layers with WZ z below 0 (Mana Overload's wings), behind the avatar
                DrawAvatarFaded(OwnFaded, feetX, feetY, (x, y) => DrawAvatar(x, y, _mover.Action, _combat.Frame, _mover.FacingRight, chara, tint: HurtTint));
                if (_combat.Fighter.Stunned) DrawStatusHead(PlayerStatus.Stun, centerX, feetY);
                if (_combat.Fighter.Slowed) DrawStatusHead(PlayerStatus.Slow, centerX, feetY);
            }
            if (chara != null)
                DrawName(centerX - _camera.X, feetY + NameDown - _camera.Y, _charaPlate.Name, _charaPlate.Plate);
        }
        ));
        foreach (var r in _remotes.Values.OrderBy(r => r.Id)) // peers draw their synced look, or the plain body until it arrives
        {
            int rx = (int)Math.Floor(r.Death.Dead ? r.Death.X : r.X);
            int ry = (int)Math.Floor(r.Death.Dead ? r.Death.GroundY : r.Y);
            var plate = r.Owner.Get<PlateArt>()!; // spawn always hangs one
            AddPetDraws(charDraws, r.Owner.Get<PeerPets>()!.Views, ry); // his pets follow his feet (T-20261212142743)
            charDraws.Add((ry, ActorLayer.Avatar, () =>
            {
                int centerX;
                if (r.Death.Dead)
                {
                    DrawTomb(r.Death);
                    float bob = MathF.Sin(TimeMs / 400f) * _deathLay.Get("ghostBob", 4);
                    int gy = (int)(r.Death.GroundY - _deathLay.Get("ghostLiftY", 0) + bob);
                    centerX = DrawPeer(rx, gy, "ghoststand", IdleFrame("ghoststand", r.Skin), r.FacingRight,
                        r.Skin, r.Equips, r.CashWorn, r.Hair, r.Face);
                }
                else
                {
                    DrawFloatBubble(r.Bubble, r.X, r.Y, r.FacingRight, r.Id); // behind the avatar
                    _effects.DrawBehindFx(r.Id, _spriteBatch, _camera, _shot.NoFx, _mover.X, _mover.Y, PeerAt);
                    centerX = DrawAvatarFaded(r.Faded, rx, ry, (x, y) => DrawPeer(x, y, Net.ActionName(r.Action), r.Frame, r.FacingRight,
                        r.Skin, r.Equips, r.CashWorn, r.Hair, r.Face));
                    if (r.Stunned) DrawStatusHead(PlayerStatus.Stun, centerX, ry);
                    if (r.Slowed) DrawStatusHead(PlayerStatus.Slow, centerX, ry);
                }
                int hpPct = PartyHpOf(r.Id);
                if (hpPct >= 0)
                    DrawPartyHeadHp(centerX - _camera.X, ry - _camera.Y, hpPct);
                if (plate.HasName)
                    DrawName(centerX - _camera.X, ry + NameDown - _camera.Y, plate.Name, plate.Plate);
            }
            ));
        }
        var frontMobs = new List<int>(); // the Zakum body, arms and summons: drawn after the skill effects (below)
        foreach (int uid in _mobs.Keys.OrderBy(u => u))
        {
            var m = _mobs[uid];
            if (ZakumFrontLayer(m.Mob)) frontMobs.Add(uid);
            else draws.Add(((int)Math.Floor(m.Y), ActorLayer.Mob, () => DrawMob(uid, m)));
        }
        AddPetDraws(charDraws, _pets, feetY); // ours; the pets of each peer are added with him above
        foreach (int uid in _drops.Keys.OrderBy(u => u))
        {
            var d = _drops[uid];
            dropDraws.Add(((int)Math.Floor(d.Y), ActorLayer.Drop, () => DrawDrop(d)));
        }
        foreach (var s in _sacrificeShadows)
            dropDraws.Add(((int)Math.Floor(s.Y), ActorLayer.Drop, () => DrawSacrificeShadow(s)));
        foreach (var t in _eyeThrows)
            dropDraws.Add(((int)Math.Floor(t.Y), ActorLayer.Drop, () => DrawEyeThrow(t)));
        foreach (var a in _mapSession.NpcArts)
            draws.Add((a.Spawn.Cy, ActorLayer.Npc, () => DrawNpc(a)));
        foreach (var s in _effects.Summons)
            draws.Add((ActorOrder.Line(s.Y), ActorLayer.Summon, () => _effects.DrawSummon(_spriteBatch, _camera, s)));
        foreach (var draw in ActorOrder.BackToFront(draws))
            draw();

        _effects.DrawZones(_spriteBatch, _camera, _shot.NoFx); // the mist rings the caster and lies over the actors (the reference shows them through it)
        DrawMapFront();
        _effects.DrawFx(_spriteBatch, _camera, _shot.NoFx, DrawAuras, _mover.X, _mover.Y, PeerAt);
        _effects.DrawHaze(_spriteBatch, _camera, _shot.NoFx); // the haze is a skill effect too: the front layer draws after it
        // The arms (8800103..8800110) draw before the body (8800102), so the arm roots
        // hide behind it (T-20261222174839), and the summons (8800111..8800116) draw over the body — the same order every frame, spawn fade
        // included; inside one rank the mobs keep uid order.
        var front = frontMobs.OrderBy(u => ZakumFrontRank(_mobs[u].Mob)).ThenBy(u => u).ToList();
        foreach (int uid in front)
            DrawMobPicture(_mobs[uid]); // the Zakum group: over the effects, under the characters
        // Their own spine_effects lie over all of the pictures (T-20261222220524): the arms' ground circles and clap lines cross behind the body otherwise.
        foreach (int uid in front)
            DrawSpineEffect(_mobs[uid]);
        foreach (var a in _areaWarnings) DrawAreaWarning(a); // the body's box and rocks: over the body, under the characters
        foreach (int uid in front)
            DrawMobOverlay(uid, _mobs[uid]); // and the HP bars, DoT icons, marks and bind auras stay over the effects
        foreach (var draw in ActorOrder.BackToFront(charDraws)) draw(); // the player, peers and pets
        foreach (var draw in ActorOrder.BackToFront(dropDraws)) draw(); // ground drops and the Eye shadow, topmost under the numbers
        DrawNumbers();

        _spriteBatch.End();
        _camera.Y += shake;
    }

    // The pixels the world is drawn lower now (the screen shake; 0 with it switched off). The UI pieces that hang on a place in the world (chat and NPC bubbles, quest marks) add it too.
    private readonly ScreenShake _shake = new();
    private int ShakeY => _shakeOn ? _shake.Offset : 0;

    // The feet of a peer by id, for the effects that follow their caster (SkillEffects.FxAnchorAt): null when that actor has no position here.
    private (float X, float Y)? PeerAt(int id) => _remotes.TryGetValue(id, out var peer) ? (peer.X, peer.Y) : null;

    // The red HP bar over a party member's head: the UIParty party gauge.
    // screenX is the peer's center, feetY its feet in screen pixels.
    private void DrawPartyHeadHp(int screenX, int feetY, int pct)
    {
        var graduation = _textures["ui/party_head_graduation.png"];
        var bar = _textures["ui/party_head_bar.png"];
        var gauge = _textures["ui/party_head_gauge.png"];
        int x = screenX - graduation.Width / 2;
        int y = feetY - PartyWindow._lay.Get("headUp", 86) - graduation.Height;
        PartyGauge.Draw(_spriteBatch, graduation, bar, gauge, x, y, pct);
    }

    // One NPC: its stand frame on its origin-anchored feet, name tag under the
    // feet. The quest balloon and the speech bubble are components (NpcQuestMark,
    // NpcBalloon), not drawn here.
    private void DrawNpc(NpcArt a)
    {
        var n = a.Spawn;
        // The frame comes from the same component the world map tip uses.
        var (top, image) = NpcFrame(a);
        DrawTexture(image, top.X, top.Y, n.FacingRight);
        var tag = _ui.GetSmall(_npcs[n.NpcId].Name);
        // The tag hangs under the middle of the first frame, not under the spawn point
        // (a flipped draw mirrors the picture around the origin, so the two are not the
        // same spot) and not under the playing frame (that one shakes the tag).
        int cx = NpcAnchor(a).CenterX - _camera.X;
        int tagY = n.Cy - _camera.Y + _balloonLay.Get("npcNameDown", 2); // the name sits under the feet
        int padX = _balloonLay.Get("npcNamePadX", 3);
        DrawTag(new Rectangle(cx - tag.Width / 2 - padX, tagY, tag.Width + padX * 2, _balloonLay.Get("npcNameH", 16)), tag);
    }

    // The map without any characters: the chars screen reuses this as its backdrop.
    private void DrawMapBack()
    {
        foreach (var item in _mapSession.Map.Backs) { if (!item.Front) DrawBack(item); }

        // layers are drawn 0 first; inside one layer objects come before tiles
        foreach (int layer in _mapSession.Layers)
        {
            foreach (var item in _mapSession.Map.Objs)
            {
                if (item.Layer != layer) continue;
                if (item.Spine != null)
                    _mapSpines!.Draw(_spriteBatch, item.Spine, item.X, item.Y, item.Flip, MapSpineTime, _camera.X, _camera.Y);
                else DrawTexture(item.Image, item.X, item.Y, item.Flip);
            }
            foreach (var item in _mapSession.Map.Tiles) { if (item.Layer == layer) DrawTexture(item.Image, item.X, item.Y, false); }
        }

        // live portals shimmer over the tiles, behind the characters
        foreach (var p in _mapSession.Portals)
        {
            if (p.Portal.Frames.Count == 0) continue;
            var f = p.Portal.Frames[p.Frame];
            DrawTexture(f.Image, p.Portal.X + f.Dx, p.Portal.Y + f.Dy, false);
        }

        // reactors (the altar) stand on the ground behind the characters, over the tiles
        foreach (var r in _mapSession.Reactors)
        {
            if (r.Reactor.Frames.Count == 0) continue;
            var f = r.Reactor.Frames[r.Frame];
            DrawTexture(f.Image, r.Reactor.X + f.Dx, r.Reactor.Y + f.Dy, r.Reactor.Flip);
        }
    }

    // Front backgrounds cover the scene (and the chars-screen avatars too).
    private void DrawMapFront()
    {
        foreach (var item in _mapSession.Map.Backs) { if (item.Front) DrawBack(item); }
    }

    // The plain-body parts and the doll drawing live in Ui/AvatarArt.cs:
    // the world and the menus share them.

    // One background: parallax on the axes that do not scroll, then tile it over the
    // camera rect.
    private void DrawBack(BackItem b)
    {
        if (b.Spine != null)
        {
            var bounds = _mapSpines!.Bounds(b.Spine);
            if (b.Flip) bounds = new Rectangle(-bounds.Right, bounds.Top, bounds.Width, bounds.Height);
            var (spineX, spineY, tileCx, tileCy, tileLeft, tileRight, tileTop, tileBottom) =
                SceneMath.BackLayout(b, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                    _camera.X, _camera.Y, GameWidth, GameHeight, _timeMs);
            _mapSpines.DrawTiled(_spriteBatch, b.Spine, spineX, spineY, b.Flip, MapSpineTime, _camera.X, _camera.Y,
                tileLeft, tileRight, tileCx, tileTop, tileBottom, tileCy);
            return;
        }
        var tex = _textures[b.Image];
        var (x, y, cx, cy, left, right, top, bottom) =
            SceneMath.BackLayout(b, tex.Width, tex.Height, _camera.X, _camera.Y, GameWidth, GameHeight, _timeMs);

        for (int j = top; j < bottom; j++)
            for (int i = left; i < right; i++)
                DrawTexture(b.Image, x + i * cx, y + j * cy, b.Flip);
    }

    private double MapSpineTime => _shot.Path != null ? _shot.MapMs : _timeMs - _mapSpineStartMs;

    // Ethereal Form: the whole avatar is see-through, about 40% opaque (FadeAlpha, by eye from the KMS video 99p1TAzs_4c). The parts of an avatar are separate sprites, so each one drawn at 40% would show through where
    // they overlap: the avatar is drawn opaque alone onto a clear target (FadeBlend keeps the alpha right) and the target is laid on the scene once at FadeAlpha. The name tag is not part of it and stays opaque.
    // Returns the centre x of the avatar, like DrawAvatar. `draw` gets the feet to draw at.
    private int DrawAvatarFaded(bool faded, int feetX, int feetY, Func<int, int, int> draw)
    {
        if (!faded) return draw(feetX, feetY);
        _spriteBatch.End();
        GraphicsDevice.SetRenderTarget(_presenter.Fade);
        GraphicsDevice.Clear(Color.Transparent);
        int camX = _camera.X, camY = _camera.Y;
        _camera.X = 0;
        _camera.Y = 0;
        _spriteBatch.Begin(blendState: FadeBlend);
        int centerX = draw(FadeFeetX, FadeFeetY) + feetX - FadeFeetX;
        _spriteBatch.End();
        _camera.X = camX;
        _camera.Y = camY;
        GraphicsDevice.SetRenderTarget(_presenter.Scene);
        _spriteBatch.Begin(blendState: BlendState.AlphaBlend);
        _spriteBatch.Draw(_presenter.Fade, new Vector2(feetX - FadeFeetX - camX, feetY - FadeFeetY - camY), Color.White * FadeAlpha);
        _spriteBatch.End();
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        return centerX;
    }

    private const float FadeAlpha = 0.4f; // about, by eye
    private const int FadeW = 400, FadeH = 340, FadeFeetX = 200, FadeFeetY = 250; // the target of DrawAvatarFaded: room for the widest pose and a raised staff round the feet
    // The exported sprites carry straight alpha: colour by alpha as NonPremultiplied does, but the alpha channel as it is, so the target holds premultiplied colour that AlphaBlend lays on the scene
    private static readonly BlendState FadeBlend = new()
    {
        ColorSourceBlend = Blend.SourceAlpha,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.InverseSourceAlpha,
    };

    private void DrawTexture(string image, int worldX, int worldY, bool flip, float scale = 1f, Color? tint = null)
    {
        if (!_textures.TryGet(image, out var texture)) return; // a background load that is not up yet draws nothing this frame
        _spriteBatch.Draw(texture, new Vector2(worldX - _camera.X, worldY - _camera.Y), null, tint ?? Color.White,
            0f, Vector2.Zero, scale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    // A shot has no OS cursor in its pixels: draw the same art the live cursor
    // would show at the hovered point. The state comes from the same hover
    // answer and the same Select call as the live cursor.
    private void DrawShotCursor(int mx, int my)
    {
        var (id, grab, npc) = HudHover(mx, my);
        int want = CursorAnim.Select(id, grab, CursorFree, false, npc);
        if (want == 0)
        {
            _spriteBatch.Draw(_textures["ui/cursor.png"], new Vector2(mx - _cursorHot.X, my - _cursorHot.Y), Color.White);
            return;
        }
        var set = CursorData(want);
        if (set == null) return;
        var f = set.Frames[0];
        _spriteBatch.Draw(_textures[f.Image], new Vector2(mx - f.X, my - f.Y), Color.White);
    }

    // A texture that LoadTexture has loaded (the minimap hover boxes read the dot sizes).
    internal Texture2D Texture(string image) => _textures[image];

    // Keep the existing call sites; the resource component owns the cache and loader.
    internal void LoadTexture(string image) => _resources.Load(image);

    internal void SubmitTexture(string image) => _resources.Submit(image);
}
