using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Death: HP 0 starts it (Die), the popup's button ends it (Revive). On a boss battle map the server counts the death and the popup is the WZ one for what is
// left (UIWindow2.img/Revive): OK revives on the map, or with no count left goes to the lobby; the server can also send everyone there (LeaveBossBattle).
// What follows the character (Ifrit, the toggle skills, the timed buffs) is hidden while he is dead: its time runs on (the toggles
// hold still: UpdateWorld) and it is back when he is; the buff bar still shows all three with their time (Ifrit's look is gone but its icon stays: HiddenSummons); a totem on the map is taken away for good. The dead
// character is the same doll in the ghoststand pose (the ghost body, the head,
// face, hair and gear on top) standing in front of a falling tombstone; the
// name tag and the party bar stay as they are. The keys, swings and windows
// are blocked in Update while DeathState.Dead is set.
public partial class MushTownGame
{
    private static readonly PanelLayout _deathLay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-death.json"));
    private const int TombFallFrames = 12; // Tomb.img/fall: 0-11 fall, 12-18 land, 19 rests
    private const int TombRestFrame = 19;
    internal const float DeathAutoReviveMs = 30_000f;

    private UiFramesData _deathTomb = new();
    private GameObject _deathTown = null!, _deathExist = null!, _deathBanish = null!; // the three popups; SyncDeathPopup shows one
    private int _deathsAtDeath; // the boss room's death count as told when HP hit 0: the popup waits for the count of this death (int.MaxValue: none told, any count will do)
    private bool _bossLeaveDue; // the server sent us out of the boss room (BossLeaveEvent): done at the end of the frame's world step
    private int _bossLeaveTargetMap; // 0 = lobby, >0 = reward map (e.g. Gollux 863010700)
    private float _deathAutoReviveMs; // countdown left before auto-revive (ms), reset to 30s on Die(), 0 on StandUp()

    private string DeathTimerText() => $"Auto revive in {Math.Max(0, (int)MathF.Ceiling(_deathAutoReviveMs / 1000f))}s";

    private void LoadDeathArt()
    {
        _deathTomb = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "effect", "tomb.json"));
        if (_deathTomb.Frames.Count != TombRestFrame + 1)
            throw new InvalidDataException("tomb.json has the wrong frame count: re-run the export");
        foreach (var f in _deathTomb.Frames) LoadTexture(f.Image);
        foreach (string f in new[] { "wm_pop_top.png", "wm_pop_mid.png", "wm_pop_bottom.png", "wm_pop_yes_n.png", "wm_pop_yes_h.png", "wm_pop_yes_p.png",
            "revive_top.png", "revive_bottom.png", "revive_exist.png", "revive_banish.png", "revive_ok_n.png", "revive_ok_h.png", "revive_ok_p.png",
            "revive_timer_back.png", "revive_timer_fill.png", "revive_timer_edge.png",
            "revive_num_0.png", "revive_num_1.png", "revive_num_2.png", "revive_num_3.png", "revive_num_4.png",
            "revive_num_5.png", "revive_num_6.png", "revive_num_7.png", "revive_num_8.png", "revive_num_9.png" })
            LoadTexture("ui/" + f);
    }

    // HP hit 0: stop where we stand, drop the tombstone, ask for the revive.
    private void Die()
    {
        StandUpFromChair();
        CancelRopeLift(); // a rise stops where it is: the tombstone drops under it
        _combat.Hurt.Clear();
        _combat.Fighter.ClearStatuses();
        _network.SendDied(); // the totems go for good and Ifrit hides: the server tells everyone
        _mapSession.Local?.SetDead(0, true); // the local world too (its gone events are applied by its next tick)
        _deathsAtDeath = _bossRoomNumbers?.Deaths ?? int.MaxValue;
        _mapSession.Local?.CountDeath(_mapSession.Id, 0); // a boss room takes a death count (the server does it on Died)
        ResetMotion();
        var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)_mover.X, (int)_mover.Y);
        _combat.Death.Die(_mover.X, ground != null ? SceneMath.FootholdY(ground, (int)_mover.X) : _mover.Y);
        _deathAutoReviveMs = DeathAutoReviveMs;
        _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0; // the keys are off: end any talk here
        _showShop = false; _shopQtyId = 0; _shopNotice = ""; _shopQtyField.Unfocus(); // and the NPC-bound shop
        LogEvent("you died");
    }

    // The OK button. In a boss room with a death count left he is up again on the spot; anywhere else (and with no count left) in the town the map belongs to.
    private void Revive()
    {
        if (_bossRoomNumbers is { Deaths: > 0 })
        {
            ReviveInRoom();
            return;
        }
        int town = DeathState.ReviveMap(_mapSession.Map.Info); // first: a bad map must leave the character dead, not half healed
        StandUp();
        if (town != _mapSession.Id) TravelTo(town);
        else
        {
            Spawn();
            SnapCamera();
        }
        LogEvent("you are back in town");
    }

    // Alive again with full pools, here and on every screen.
    private void StandUp()
    {
        if (_save?.Slots[_slot] is CharaSlot chara)
        {
            chara.Hp = MaxHpNow();
            chara.Mp = MaxMpNow();
        }
        _combat.Death.Revive();
        _deathAutoReviveMs = 0f;
        _network.SendRevived(); // Ifrit comes back with the time it has left
        _mapSession.Local?.SetDead(0, false);
    }

    // Same map, at the battle map's own revive spot (WZ info/ReviveCurFieldOfNoTransferPoint), with the field's time of active invincibility
    // (ReviveCurFieldOfNoTransferNotDamaged).
    private void ReviveInRoom()
    {
        var info = _mapSession.Map.Info;
        StandUp();
        var fh = SceneMath.GroundBelow(_mapSession.Map.Footholds, info.ReviveX, info.ReviveY);
        if (fh != null)
            StandAt(info.ReviveX, fh);
        else if (SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)_mover.X, (int)_mover.Y - 40) is { } localFh)
            StandAt((int)_mover.X, localFh);
        else
        {
            _mover.Y = _mapSession.Id == CraData.VonBonRealmMap ? CraData.VonBonRealmGroundY : info.SpawnY;
            _mover.Ground = null;
            ResetMotion();
        }
        SnapCamera();
        _combat.Fighter.ReviveInvincibleMs = info.ReviveNotDamagedMs;
        LogEvent("you are back in the fight");
    }

    // The server's word (BossLeaveEvent): the room's time is up, no death count is left, or P3 cleared to the reward map.
    private void LeaveBossBattle()
    {
        int target = _bossLeaveTargetMap;
        _bossLeaveDue = false;
        _bossLeaveTargetMap = 0;
        if (target == GolluxHeadMap)
        {
            int syncedStacks = Math.Max(_bossStacks, GolluxData.BlockReentryStack);
            if (_mapSession.Id != GolluxHeadMap) SwitchMap(GolluxHeadMap, "out00");
            _bossStacks = Math.Max(_bossStacks, syncedStacks);
            _mover.OnTravel();
            ReseedPortalState();
            return;
        }
        if (target == CraData.VonBonMap)
        {
            if (_mapSession.Id != CraData.VonBonMap) TravelTo(CraData.VonBonMap);
            _mover.OnTravel();
            ReseedPortalState();
            return;
        }
        if (target == CygnusData.BanishMap)
        {
            if (_mapSession.Id != CygnusData.BanishMap) TravelTo(CygnusData.BanishMap);
            _mover.OnTravel();
            ReseedPortalState();
            return;
        }
        if (target == PinkBeanData.BanishMap)
        {
            if (_mapSession.Id != PinkBeanData.BanishMap) TravelTo(PinkBeanData.BanishMap);
            _mover.OnTravel();
            ReseedPortalState();
            return;
        }
        if (_combat.Death.Dead) StandUp();
        _heldBy = 0; // the room sends him out: the arm does not keep him
        if (target == GolluxRewardMap)
        {
            _mapSession.Local?.ClearGolluxRoom();
            _mapSession.Local?.ResetMap(GolluxRewardMap); // solo reuses one MobWorld; respawn 9601461 cleanly for each run
            _localGolluxRewardTicket = true;
            _bossRoom = null;
            _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0;
            TravelTo(GolluxRewardMap);
            SaveChara();
            LogEvent("Gollux has been defeated! Break the heart in the Heart of the Giant.");
            return;
        }
        LeaveBossRoom();
        LogEvent("the boss room sent you back to the lobby");
    }

    // The popup root is built once with the HUD: the host switches on with
    // DeathState.Dead, the blocker under the box takes every click.
    private void BuildDeathScene()
    {
        _deathHost.Clear();
        var full = new Rectangle(0, 0, GameWidth, GameHeight);
        var blocker = new GameObject();
        blocker.Add(new Rect(full));
        blocker.Add(new Button { Kind = ButtonKind.Silent, OnClick = () => { } });
        _deathHost.AddChild(blocker);
        int w = _deathLay.Get("popW", 318), h = _deathLay.Get("popH", 160), pad = _deathLay.Get("textPad", 32);
        int px = _deathLay.Get("fontPx", 16), step = _deathLay.Get("textStep", 22);
        var box = new Rectangle((GameWidth - w) / 2, (GameHeight - h) / 2, w, h);
        var lines = _ui!.Wrap("You have died. Return to the nearest town?", w - pad, px);
        int textY = (_deathLay.Get("blueH", 104) - lines.Count * step) / 2 + _deathLay.Get("textDy", 0) - 8; // centered in the blue area above timer
        _deathTown = SysPopUi.BuildOk(box, lines, Revive, textY, step, pad, _deathLay.Get("okY", 115), px, _deathLay);
        var townTimer = new GameObject { NoHit = true };
        townTimer.Add(new Rect(new Rectangle(0, _deathLay.Get("townTimerY", 82), w, _deathLay.Get("townTimerH", 18))));
        townTimer.Add(new Text { Value = DeathTimerText, Ink = new Color(255, 245, 160), Align = TextAlign.Center, Line = TextLine.Middle, Font = LabelFont.Small });
        _deathTown.AddChild(townTimer);
        _deathHost.AddChild(_deathTown);
        _deathHost.AddChild(_deathExist = BuildRevivePopup("ui/revive_exist.png", _deathLay.Get("reviveExistX", 96), _deathLay.Get("reviveExistY", 17)));
        _deathHost.AddChild(_deathBanish = BuildRevivePopup("ui/revive_banish.png", _deathLay.Get("reviveBanishX", 95), _deathLay.Get("reviveBanishY", 10)));
    }

    // A boss room's popup: the WZ UIWindow2.img/Revive window (its top and bottom pieces), one of its two text pictures and its OK button.
    private GameObject BuildRevivePopup(string text, int textX, int textY)
    {
        int w = _deathLay.Get("reviveW", 426), h = _deathLay.Get("reviveH", 219);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle((GameWidth - w) / 2, (GameHeight - h) / 2, w, h)));
        o.Add(new DragHandle());
        void Art(string key, int x, int y)
        {
            var part = new GameObject();
            part.Add(new Rect(new Rectangle(x, y, 0, 0))); // the picture draws at its own size
            part.Add(new Picture(key, 0, 0));
            o.AddChild(part);
        }
        Art("ui/revive_top.png", 0, 0);
        Art("ui/revive_bottom.png", 0, _deathLay.Get("reviveBottomY", 109));
        Art(text, textX, textY);
        var gauge = new GameObject { NoHit = true };
        gauge.Add(new Rect(new Rectangle(0, 0, w, h)));
        gauge.Add(new ReviveTimerGauge(() => _deathAutoReviveMs, DeathAutoReviveMs, _deathLay, key => _textures.TryGet(key, out var t) ? t : null));
        o.AddChild(gauge);
        var ok = new GameObject();
        ok.Add(new Rect(new Rectangle(_deathLay.Get("reviveOkX", 171), _deathLay.Get("reviveOkY", 174), _deathLay.Get("reviveOkW", 84), _deathLay.Get("reviveOkH", 31))));
        ok.Add(new Button { LegacyId = "ui/revive_ok", Kind = ButtonKind.Click, OnClick = Revive }); // a non-empty id is the hover tick
        ok.Add(new Image("ui/revive_ok"));
        o.AddChild(ok);
        return o;
    }

    internal static int ReviveGaugeEdgeY(int fillY, int fillH, int edgeOy) => fillY + fillH - edgeOy;

    // Draws the official WZ autoRevive timer gauge (back + clipped fill + right-edge spark + centered digit sprites)
    // inside the dark-blue trough of UIWindow2.img/Revive. Gracefully falls back to text before re-export.
    private sealed class ReviveTimerGauge : Component, IDrawable
    {
        private readonly Func<float> _leftMs;
        private readonly float _totalMs;
        private readonly PanelLayout _lay;
        private readonly Func<string, Microsoft.Xna.Framework.Graphics.Texture2D?> _texOrNull;

        public ReviveTimerGauge(Func<float> leftMs, float totalMs, PanelLayout lay, Func<string, Microsoft.Xna.Framework.Graphics.Texture2D?> texOrNull)
        {
            _leftMs = leftMs;
            _totalMs = Math.Max(1f, totalMs);
            _lay = lay;
            _texOrNull = texOrNull;
        }

        public void Draw(UiGfx gfx)
        {
            var r = Owner.Get<Rect>()!.Screen;
            float leftMs = Math.Max(0f, _leftMs());
            float ratio = Math.Clamp(leftMs / _totalMs, 0f, 1f);
            int backX = r.X + _lay.Get("reviveGaugeBackX", 26);
            int backY = r.Y + _lay.Get("reviveGaugeBackY", 111);
            int fillX = r.X + _lay.Get("reviveGaugeFillX", 30);
            int fillY = r.Y + _lay.Get("reviveGaugeFillY", 115);
            int fillMaxW = _lay.Get("reviveGaugeFillW", 366);
            int fillH = _lay.Get("reviveGaugeFillH", 12);
            int fillW = (int)MathF.Round(fillMaxW * ratio);

            if (_texOrNull("ui/revive_timer_back.png") is { } back)
                gfx.Sb.Draw(back, new Vector2(backX, backY), Color.White);
            if (fillW > 0 && _texOrNull("ui/revive_timer_fill.png") is { } fill)
                gfx.Sb.Draw(fill, new Rectangle(fillX, fillY, fillW, Math.Min(fillH, fill.Height)),
                    new Rectangle(0, 0, Math.Min(fillW, fill.Width), Math.Min(fillH, fill.Height)), Color.White);
            if (fillW > 0 && fillW < fillMaxW && _texOrNull("ui/revive_timer_edge.png") is { } edge)
            {
                int edgeX = fillX + fillW - _lay.Get("reviveGaugeEdgeOx", 5);
                int edgeY = ReviveGaugeEdgeY(fillY, fillH, _lay.Get("reviveGaugeEdgeOy", 16)); // origin=(5,16) anchors to fill bottom (127-16=111, inside 111..133 trough)
                gfx.Sb.Draw(edge, new Vector2(edgeX, edgeY), Color.White);
            }

            string secs = Math.Max(0, (int)MathF.Ceiling(leftMs / 1000f)).ToString();
            int cx = r.X + _lay.Get("reviveNumCenterX", 213);
            int cy = r.Y + _lay.Get("reviveNumCenterY", 121);
            int gap = _lay.Get("reviveNumGap", 1);
            bool hasDigits = secs.All(c => _texOrNull($"ui/revive_num_{c}.png") != null);
            if (hasDigits)
            {
                int totalW = secs.Sum(c => _texOrNull($"ui/revive_num_{c}.png")!.Width) + Math.Max(0, secs.Length - 1) * gap;
                int x = cx - totalW / 2;
                foreach (char c in secs)
                {
                    var d = _texOrNull($"ui/revive_num_{c}.png")!;
                    gfx.Sb.Draw(d, new Vector2(x, cy - d.Height / 2), Color.White);
                    x += d.Width + gap;
                }
            }
            else
            {
                var label = gfx.Ui.GetSmall($"{secs}s");
                gfx.Sb.Draw(label, new Vector2(cx - label.Width / 2, cy - label.Height / 2), new Color(255, 245, 160));
            }
        }
    }

    // Which popup stands while he is dead: the town one, or in a boss room the one for the count this death left (none until that count is told).
    private void SyncDeathPopup()
    {
        _deathHost.Enabled = _combat.Death.Dead;
        if (!_combat.Death.Dead) return;
        int? left = _bossRoomNumbers is { } room && (room.Deaths == 0 || room.Deaths < _deathsAtDeath) ? room.Deaths : null;
        _deathTown.Enabled = _bossRoomNumbers == null;
        _deathExist.Enabled = left > 0;
        _deathBanish.Enabled = left == 0;
    }

    // The tombstone first, the ghost doll in front of it.
    private void DrawDeath(CharaSlot? chara)
    {
        int x = (int)_combat.Death.X;
        DrawTomb(_combat.Death);
        float bob = MathF.Sin(TimeMs / 400f) * _deathLay.Get("ghostBob", 4);
        int gy = (int)(_combat.Death.GroundY - _deathLay.Get("ghostLiftY", 0) + bob);
        DrawAvatar(x, gy, "ghoststand", IdleFrame("ghoststand", chara?.Skin ?? 0), _mover.FacingRight, chara);
    }

    private void DrawTomb(DeathState death)
    {
        var t = _deathTomb.Frames[TombFrame(death)];
        DrawTexture(t.Image, (int)death.X - t.Ox, (int)death.TombY - t.Oy, false);
    }

    // Falling: the first twelve frames loop. Landed: the dust frames play
    // once, then the tombstone rests.
    private int TombFrame(DeathState death)
    {
        if (!death.Landed) return (int)(death.FallMs / _deathTomb.Frames[0].Delay) % TombFallFrames;
        float ms = death.LandedMs;
        for (int i = TombFallFrames; i < TombRestFrame; i++)
        {
            ms -= _deathTomb.Frames[i].Delay;
            if (ms < 0) return i;
        }
        return TombRestFrame;
    }
}
