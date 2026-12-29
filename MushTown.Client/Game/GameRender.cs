using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Scene rendering: map layers, actors by feet height, NPCs, the avatar.
public partial class MushTownGame
{
    private void DrawScene()
    {
        LoadMapSpines(); // --shot: loaded here before the first frame; live maps already have it
        // default clear colour: black so dark boss halls (CRA lobby/arenas) never show a blue edge above the status bar
        GraphicsDevice.Clear(Color.Black);

        // exported png files carry straight (not premultiplied) alpha
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);

        // The screen shake: the world (map, mobs, characters, parallax backgrounds) is drawn lower by looking from higher up, only while drawing. The follow camera, the mouse and the hit tests never see it.
        int shake = ShakeY;
        _camera.Y -= shake;

        DrawMapBack();
        DrawPrincessNoTrigrams();

        // Z order (user 2026-12-24), bottom to top: the characters (the player, peers, pets) < the Zakum body and arms < the small mobs < the players'
        // skill effects (their summons and hit sparks too) < the mobs' skill effects < the drops < the names and damage numbers.
        // One order for every map. NPCs stand under all of it, and under the map front as before; the characters are over the map front.
        // Within a bucket: by feet height (lower feet draw in front), then layer.
        int feetX = (int)Math.Floor(_mover.X), feetY = (int)Math.Floor(_mover.Y);
        var npcDraws = new List<(int y, ActorLayer layer, Action draw)>();
        var behindDraws = new List<(int y, ActorLayer layer, Action draw)>(); // the skill effects that sit behind their own avatar (WZ z below 0)
        var charDraws = new List<(int y, ActorLayer layer, Action draw)>(); // the player, peers and pets
        var summonDraws = new List<(int y, ActorLayer layer, Action draw)>(); // the players' summons
        var mobDraws = new List<(int y, ActorLayer layer, Action draw)>(); // the small mobs
        var onCharDraws = new List<Action>(); // what the mobs' skills put on a character (the status heads): a mob skill effect
        var dropDraws = new List<(int y, ActorLayer layer, Action draw)>(); // ground drops and Eye shadows
        var labels = new List<Action>(); // the names and party HP: over everything but the damage numbers, which follow them
        var chara = _save?.Slots[_slot];
        if (!_combat.Death.Dead)
            behindDraws.Add((feetY, ActorLayer.Avatar, () =>
            {
                if (_chairId != 0) DrawChairLayer(_chairId, _chairElapsedMs, feetX, feetY, front: false);
                DrawFloatBubble(_bubble, _mover.X, _mover.Y, _mover.FacingRight, SkillFx.LocalActor);
                DrawMoveFx(_moveFx, front: false);
                _effects.DrawBehindFx(SkillFx.LocalActor, _spriteBatch, _camera, _shot.NoFx, _mover.X, _mover.Y, PeerAt);
                DrawAuraBehind(); // the aura layers with WZ z below 0 (Mana Overload's wings)
            }
            ));
        charDraws.Add((feetY, ActorLayer.Avatar, () =>
        {
            ChairBodyOffset(_combat.Death.Dead ? 0 : _chairId, out int cdx, out int cdy);
            int charX = feetX + cdx, charY = feetY + cdy;
            int centerX = chara != null ? AvatarCenterX(charX, _mover.FacingRight, chara.Skin) : charX;
            if (_combat.Death.Dead) DrawDeath(chara);
            else
            {
                if (_combat.Fighter.Pigged)
                    DrawCygnusPigMorph(charX, charY, _mover.Action, _mover.FacingRight, (int)TimeMs);
                else
                    DrawAvatarFaded(OwnFaded, charX, charY, (x, y) => DrawAvatar(x, y, _mover.Action, _combat.Frame, _mover.FacingRight, chara, tint: HurtTint));
                if (_chairId != 0) DrawChairLayer(_chairId, _chairElapsedMs, feetX, feetY, front: true);
                DrawMoveFx(_moveFx, front: true);
                var ownHeadDebuffs = CollectHeadDebuffs(_combat.Fighter.Stunned, _combat.Fighter.Reversed, _combat.Fighter.Poisoned, _combat.Fighter.Sealed, _combat.Fighter.Zombified);
                if (ownHeadDebuffs.Count > 0)
                    onCharDraws.Add(() => DrawRotatingHeadDebuff(_combat.Fighter.Stunned, _combat.Fighter.Reversed, _combat.Fighter.Poisoned, _combat.Fighter.Sealed, _combat.Fighter.Zombified, centerX, charY));
                if (_combat.Fighter.Slowed) onCharDraws.Add(() => DrawStatusHead(PlayerStatus.Slow, centerX, charY));
                if (_combat.Fighter.Blinded) onCharDraws.Add(() => DrawStatusHead(PlayerStatus.Blind, centerX, charY, _combat.Fighter.BlindAgeMs));
                if (_combat.Fighter.Seduced || _combat.Fighter.Petrified || _combat.Fighter.BurnStacks > 0 || _combat.Fighter.PierreHat != 0)
                    onCharDraws.Add(() => DrawCraPlayerStatuses(centerX, charY, sealed_: false, _combat.Fighter.Seduced, _combat.Fighter.Petrified, _combat.Fighter.BurnStacks, _combat.Fighter.PierreHat));
                if (_combat.Fighter.Tornadoed)
                    onCharDraws.Add(() => DrawCygnusPlayerStatuses(centerX, charY, zombified: false, _combat.Fighter.Tornadoed));
                if (_golluxBombLeftMs > 0f) onCharDraws.Add(() => DrawGolluxBombIcon(centerX, charY));
            }
            if (chara != null)
                labels.Add(() => DrawName(centerX - _camera.X, feetY + NameDown - _camera.Y, _charaPlate.Name, _charaPlate.Plate, chara.WornIds()));
        }
        ));
        foreach (var r in _remotes.Values.OrderBy(r => r.Id)) // peers draw their synced look, or the plain body until it arrives
        {
            int rx = (int)Math.Floor(r.Death.Dead ? r.Death.X : r.X);
            int ry = (int)Math.Floor(r.Death.Dead ? r.Death.GroundY : r.Y);
            if (!r.Death.Dead && PapulatusHeldFeet(r.Id) is { } feet) (rx, ry) = feet;
            var plate = r.Owner.Get<PlateArt>()!; // spawn always hangs one
            AddPetDraws(charDraws, r.Owner.Get<PeerPets>()!.Views, ry); // his pets follow his feet (T-20261212142743)
            if (!r.Death.Dead)
                behindDraws.Add((ry, ActorLayer.Avatar, () =>
                {
                    if (r.ChairId != 0) DrawChairLayer(r.ChairId, r.ChairElapsedMs, rx, ry, front: false);
                    DrawFloatBubble(r.Bubble, r.X, r.Y, r.FacingRight, r.Id);
                    DrawMoveFx(r.MoveFx, front: false);
                    _effects.DrawBehindFx(r.Id, _spriteBatch, _camera, _shot.NoFx, _mover.X, _mover.Y, PeerAt);
                }
                ));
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
                    ChairBodyOffset(r.ChairId, out int rdx, out int rdy);
                    int px = rx + rdx, py = ry + rdy;
                    if (r.Pigged)
                    {
                        DrawCygnusPigMorph(px, py, Net.ActionName(r.Action), r.FacingRight, (int)TimeMs);
                        centerX = px;
                    }
                    else
                    {
                        centerX = DrawAvatarFaded(r.Faded, px, py, (x, y) => DrawPeer(x, y, Net.ActionName(r.Action), r.Frame, r.FacingRight,
                            r.Skin, r.Equips, r.CashWorn, r.Hair, r.Face));
                    }
                    if (r.ChairId != 0) DrawChairLayer(r.ChairId, r.ChairElapsedMs, rx, ry, front: true);
                    DrawMoveFx(r.MoveFx, front: true);
                    if (r.Stunned || r.Reversed || r.Poisoned || r.Sealed)
                        onCharDraws.Add(() => DrawRotatingHeadDebuff(r.Stunned, r.Reversed, r.Poisoned, r.Sealed, zombified: false, centerX, py));
                    if (r.Slowed) onCharDraws.Add(() => DrawStatusHead(PlayerStatus.Slow, centerX, py));
                    if (r.BlindSince is { } since) onCharDraws.Add(() => DrawStatusHead(PlayerStatus.Blind, centerX, py, _timeMs - since));
                    if (r.Seduced || r.Petrified || r.BurnStacks > 0 || r.PierreHat != 0)
                        onCharDraws.Add(() => DrawCraPlayerStatuses(centerX, py, sealed_: false, r.Seduced, r.Petrified, r.BurnStacks, r.PierreHat));
                }
                int hpPct = PartyHpOf(r.Id);
                if (hpPct >= 0)
                    labels.Add(() => DrawPartyHeadHp(centerX - _camera.X, ry - _camera.Y, hpPct));
                if (plate.HasName)
                    labels.Add(() => DrawName(centerX - _camera.X, ry + NameDown - _camera.Y, plate.Name, plate.Plate, r.Equips));
            }
            ));
        }
        var frontMobs = new List<int>(); // the Zakum body, arms and summons
        var fireMobs = new List<int>(); // Fury's Flame: a mob that is a mob's skill effect (the ground fire)
        foreach (int uid in _mobs.Keys.OrderBy(u => u))
        {
            var m = _mobs[uid];
            if (ZakumFrontLayer(m.Mob)) frontMobs.Add(uid);
            else if (IsGolluxHead(m.Mob)) continue; // drawn in DrawMapBack behind layer-5 stone platforms & cx* portals (original map art order)
            else if (m.Mob == BossFight.FlameMobId) fireMobs.Add(uid);
            else mobDraws.Add(((int)Math.Floor(m.Y), ActorLayer.Mob, () => DrawMobPicture(m)));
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
        {
            npcDraws.Add((a.Spawn.Cy, ActorLayer.Npc, () => DrawNpc(a)));
            labels.Add(() => DrawNpcName(a));
        }
        foreach (var s in _effects.Summons)
            summonDraws.Add((ActorOrder.Line(s.Y), ActorLayer.Summon, () => _effects.DrawSummon(_spriteBatch, _camera, s)));

        foreach (var draw in ActorOrder.BackToFront(npcDraws)) draw();
        DrawMapFront();
        foreach (var draw in ActorOrder.BackToFront(behindDraws)) draw();
        DrawPapulatusCranes(front: false);
        foreach (var draw in ActorOrder.BackToFront(charDraws)) draw(); // the player, peers and pets
        DrawPapulatusCranes(front: true);
        // The mobs, over the characters. The arms (8800103..8800110) draw before the body (8800102), so the arm roots hide behind it
        // (T-20261222174839), and the summons (8800111..8800116) draw over the body — the same order every frame, spawn fade included; inside one
        // rank the mobs keep uid order.
        var front = frontMobs.OrderBy(u => ZakumFrontRank(_mobs[u].Mob)).ThenBy(u => u).ToList();
        foreach (int uid in front)
            DrawMobPicture(_mobs[uid]);
        foreach (var draw in ActorOrder.BackToFront(mobDraws)) draw();
        // the players' skill effects, over every mob
        foreach (var draw in ActorOrder.BackToFront(summonDraws)) draw();
        _effects.DrawZones(_spriteBatch, _camera, _shot.NoFx); // the mist rings the caster and lies over him (the reference shows him through it)
        _effects.DrawFx(_spriteBatch, _camera, _shot.NoFx, DrawAuras, _mover.X, _mover.Y, PeerAt);
        _effects.DrawHaze(_spriteBatch, _camera, _shot.NoFx);
        foreach (int uid in _mobs.Keys.OrderBy(u => u).Except(front).Concat(front))
            DrawMobOverlay(uid, _mobs[uid]); // the HP bars, DoT icons, marks and bind auras stay over the pictures and the players' effects
        if (_mapSession.Id == CygnusData.BattleMap && _bossFlags != 0)
        {
            foreach (var m in _mobs.Values)
            {
                if (m.Mob == CygnusData.BossMob && (_bossFlags & CygnusData.FlagShinsooShield) != 0)
                    DrawFrameAt(LoadCraStatusArt("cygnus_shield"), (int)m.X, (int)m.Y - 40, (int)TimeMs);
                else if (m.Mob == CygnusData.GroupMihileMob && (_bossFlags & CygnusData.FlagMihileReflect) != 0)
                    DrawFrameAt(LoadCraStatusArt("gollux_reflect"), (int)m.X, (int)m.Y - 120, (int)TimeMs);
            }
        }
        if (_mapSession.Id == PinkBeanData.BattleMap && _bossFlags != 0)
        {
            foreach (var m in _mobs.Values)
            {
                byte flag = PinkBeanData.ReflectFlagFor(m.Mob);
                if (flag == 0 || (_bossFlags & flag) == 0) continue;
                int ox = m.Data.TouchBox is { } tb ? (tb.Left + tb.Right) / 2 : 0;
                int oy = m.Data.TouchBox is { } tb2 ? tb2.Top - 24 : -120;
                DrawFrameAt(LoadCraStatusArt("gollux_reflect"), (int)m.X + ox, (int)m.Y + oy, (int)TimeMs);
            }
        }
        // The mobs' skill effects: the ground fire, every spine_effect (their own rigs: the arms' ground circles and clap lines, which lie over
        // all of the pictures, T-20261222220524), the body's box and rocks, and what they put on a character.
        foreach (int uid in fireMobs)
            DrawMobPicture(_mobs[uid]);
        foreach (int uid in _mobs.Keys.OrderBy(u => u).Except(front).Concat(front))
            DrawSpineEffect(_mobs[uid]);
        foreach (int uid in _mobs.Keys.OrderBy(u => u))
            DrawMinionAttack(_mobs[uid]);
        foreach (int uid in _mobs.Keys.OrderBy(u => u))
            DrawMobPower(_mobs[uid]);
        foreach (var a in _areaWarnings) DrawAreaWarning(a);
        DrawClientHazards();
        DrawPapulatusMechanisms();
        foreach (var draw in onCharDraws) draw();
        DrawUserEffects();
        foreach (var draw in ActorOrder.BackToFront(dropDraws)) draw(); // ground drops and the Eye shadow
        foreach (var label in labels) label();
        DrawNumbers();
        DrawBlindness(); // over all of the world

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

    // One NPC: its stand frame on its origin-anchored feet, and its name tag under the
    // feet (DrawNpcName, drawn with the other names). The quest balloon and the speech bubble are components (NpcQuestMark,
    // NpcBalloon), not drawn here.
    private void DrawNpc(NpcArt a)
    {
        var n = a.Spawn;
        // The frame comes from the same component the world map tip uses.
        var (top, image) = NpcFrame(a);
        DrawTexture(image, top.X, top.Y, n.FacingRight);
    }

    private void DrawNpcName(NpcArt a)
    {
        var n = a.Spawn;
        var tag = _ui.GetSmall(_npcs[n.NpcId].Name);
        // The tag hangs under the NPC's spawn anchor n.X, not under the first frame's
        // canvas center (asymmetric canvases like 9390126 shift the tag far off-center).
        int cx = n.X - _camera.X;
        int tagY = n.Cy - _camera.Y + _balloonLay.Get("npcNameDown", 2); // the name sits under the feet
        int padX = _balloonLay.Get("npcNamePadX", 3);
        DrawTag(new Rectangle(cx - tag.Width / 2 - padX, tagY, tag.Width + padX * 2, _balloonLay.Get("npcNameH", 16)), tag);
    }

    // The map without any characters: the chars screen reuses this as its backdrop.
    private void DrawMapBack()
    {
        foreach (var item in _mapSession.Map.Backs) { if (!item.Front) DrawBack(item); }

        // layers are drawn 0 first; inside one layer objects come before tiles
        bool drewGolluxHead = false;
        foreach (int layer in _mapSession.Layers)
        {
            if (!drewGolluxHead && _mapSession.Id == GolluxData.HeadMap && layer >= 5)
            {
                drewGolluxHead = true;
                DrawGolluxHeads();
            }
            foreach (var item in _mapSession.Map.Objs)
            {
                if (item.Layer != layer) continue;
                if (item.Tags == "clock" && PapulatusRoulette is { } roulette)
                {
                    DrawPapulatusClock(roulette);
                    continue;
                }
                // Von Bon's 9 Pt01gate..Pt09gate purple cracks: only the single portal chosen for this Space-Time Collapse shows.
                if (_mapSession.Id == CraData.VonBonMap && item.Image.EndsWith("gate/8.png", StringComparison.Ordinal))
                {
                    int openIdx = CraData.VonBonCollapsePortalIdx(_bossFlags);
                    if (openIdx == 0) continue;
                    int gateIdx = 1 + _mapSession.Map.Objs.Count(o => o.Image.EndsWith("gate/8.png", StringComparison.Ordinal) && o.X < item.X);
                    if (gateIdx != openIdx) continue;
                }
                if (item.Spine != null)
                    _mapSpines!.Draw(_spriteBatch, item.Spine, item.X, item.Y, item.Flip, MapSpineTime, _camera.X, _camera.Y);
                else DrawTexture(item.Image, item.X, item.Y, item.Flip);
            }
            foreach (var item in _mapSession.Map.Tiles) { if (item.Layer == layer) DrawTexture(item.Image, item.X, item.Y, false); }
        }
        if (!drewGolluxHead && _mapSession.Id == GolluxData.HeadMap) DrawGolluxHeads();

        // live portals shimmer over the tiles, behind the characters
        foreach (var p in _mapSession.Portals)
        {
            if (p.Portal.Frames.Count == 0) continue;
            if (p.Portal.Tm == PortalRules.NoTarget && !p.Portal.Return && !ShowScriptPortalArt(_mapSession.Id, p.Portal.Pn)) continue;
            if (_mapSession.Id == GolluxData.HeadMap && !GolluxData.PortalEnabledForPhase(p.Portal.Pn, _bossStage)) continue;
            var f = p.Portal.Frames[p.Frame];
            DrawTexture(f.Image, p.Portal.X + f.Dx, p.Portal.Y + f.Dy, false);
        }

        if (PapulatusGateFrame() is { } gate)
            DrawTexture(gate.Image, PapulatusData.TimeGateArtX - gate.Ox, PapulatusData.TimeGateArtY - gate.Oy, false);

        // reactors (the altar) stand on the ground behind the characters, over the tiles
        foreach (var r in _mapSession.Reactors)
        {
            if (r.Reactor.Frames.Count == 0) continue;
            // Hide Von Bon's Reactor 1058017 / Queen's Reactor 1058019 / Vellum's Reactor 1058021 once the boss has been summoned.
            if ((_mapSession.Id == CraData.VonBonMap && _bossStage > 0 && r.Reactor.Id == CraData.VonBonReactor)
                || (_mapSession.Id == CraData.QueenMap && _bossStage > 0 && r.Reactor.Id == CraData.QueenReactor)
                || (_mapSession.Id == CraData.VellumMap && _bossStage > 0 && r.Reactor.Id == CraData.VellumReactor)
                || (_mapSession.Id == PapulatusData.BattleMap && (_bossFlags & PapulatusData.FlagReactorHidden) != 0 && r.Reactor.Id == PapulatusData.ReactorId)) continue;
            if (r.CurrentFrame is not { } f) continue;
            DrawTexture(f.Image, r.Reactor.X + f.Dx, r.Reactor.Y + f.Dy, r.Reactor.Flip);
        }
    }

    private static bool IsGolluxHead(int mobId) =>
        mobId is GolluxData.P1JawMob or GolluxData.P2EyesMob or GolluxData.P3JewelMob;

    private void DrawGolluxHeads()
    {
        foreach (int uid in _mobs.Keys.OrderBy(u => u))
            if (IsGolluxHead(_mobs[uid].Mob)) DrawMobPicture(_mobs[uid]);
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
