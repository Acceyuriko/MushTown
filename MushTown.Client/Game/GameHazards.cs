using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Generic falling obstacle rendering (ObtacleAtom 22/23/24 and DebuffEffect
// CapEffect/DropStone) and CRA-C2+ player status visuals/controls (Seal, Seduce,
// Petrify, 3-stack Burn, Pierre Red/Blue Hat).
public partial class MushTownGame
{
    private sealed class ClientHazard
    {
        public int Uid;
        public int Map;
        public byte Kind;
        public string ArtKey = "";
        public float X;
        public float Y;
        public float CurrentY;
        public float TargetX;
        public float FallSpeed;
        public int WarnMs;
        public float ElapsedMs;
        public bool Ending;
        public float EndMs;
    }

    private readonly List<ClientHazard> _clientHazards = new();
    private readonly Dictionary<string, DebuffEffectData> _debuffArt = new();
    private readonly Dictionary<string, ObtacleAtomData> _atomArt = new();

    private byte OwnStateExtra => (byte)(
        (_combat.Fighter.Sealed ? Net.StateSeal : 0) |
        (_combat.Fighter.Seduced ? Net.StateSeduce : 0) |
        (_combat.Fighter.Petrified ? Net.StatePetrify : 0) |
        ((Math.Clamp(_combat.Fighter.BurnStacks, 0, 3) & Net.StateBurnMask) << Net.StateBurnShift) |
        ((Math.Clamp(_combat.Fighter.PierreHat, 0, 2) & Net.StateHatMask) << Net.StateHatShift) |
        (_combat.Fighter.Pigged ? Net.StatePig : 0));

    private void ClearClientHazards() => _clientHazards.Clear();

    private void ApplyHazardSpawn(HazardSpawnEvent e)
    {
        if (e.Kind == Net.HazardOrb && !e.ArtKey.StartsWith("mobball/", StringComparison.Ordinal))
            GameLog($"hazard orb recv uid={e.Uid} map={e.Map} x={e.X:F0} y={e.Y:F0} endX={e.StartY:F0}");
        if (e.Map != _mapSession.Id) return;
        if (e.Kind == Net.HazardGround && e.ArtKey == "pno/fx_002_attack")
            PlaySfx("pno_002_end");
        _clientHazards.RemoveAll(h => h.Uid == e.Uid);
        _clientHazards.Add(new ClientHazard
        {
            Uid = e.Uid,
            Map = e.Map,
            Kind = e.Kind,
            ArtKey = e.ArtKey,
            X = e.X,
            Y = e.Y,
            CurrentY = e.StartY,
            TargetX = e.Kind == Net.HazardOrb ? e.StartY : e.X,
            FallSpeed = Math.Max(1f, e.FallSpeed),
            WarnMs = Math.Max(0, e.WarnMs),
        });
    }

    private void ApplyHazardClear(HazardClearEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        if (e.Uid == 0)
        {
            _clientHazards.RemoveAll(h => h.Map == e.Map);
            return;
        }
        var h = _clientHazards.FirstOrDefault(x => x.Uid == e.Uid);
        if (h == null) return;
        h.Ending = true;
        h.EndMs = 0;
        h.CurrentY = h.Y;
    }

    private void ApplyPlayerDebuff(PlayerDebuffEvent e)
    {
        if (e.Map != _mapSession.Id || _combat.Death.Dead) return;
        switch (e.Kind)
        {
            case Net.DebuffSeal:
                ApplyPlayerStatus(PlayerStatus.Seal, overrideMs: e.Ms > 0 ? e.Ms : Fighter.SealMs);
                break;
            case Net.DebuffSeduce:
                if (e.Ms == 0) _combat.Fighter.SetSeduce(0, 0);
                else
                {
                    ApplyPlayerStatus(PlayerStatus.Seduce, overrideMs: e.Ms > 0 ? e.Ms : Fighter.SeduceMs);
                    if (_combat.Fighter.Seduced) _combat.Fighter.SetSeduce((int)_combat.Fighter.SeduceLeftMs, e.TargetX);
                }
                break;
            case Net.DebuffPetrify:
                ApplyPlayerStatus(PlayerStatus.Petrify, overrideMs: e.Ms > 0 ? e.Ms : Fighter.PetrifyMs);
                break;
            case Net.DebuffBurnAdd:
                if (_combat.Fighter.Invincible) return;
                if (e.Value > 0)
                    for (int i = 0; i < e.Value; i++) _combat.Fighter.AddBurnStack(e.Ms > 0 ? e.Ms : Fighter.BurnDefaultMs);
                else
                    _combat.Fighter.AddBurnStack(e.Ms > 0 ? e.Ms : Fighter.BurnDefaultMs);
                break;
            case Net.DebuffBurnClear:
                _combat.Fighter.ClearBurn();
                break;
            case Net.DebuffPierreHat:
                if (e.Value == BossRules.HatNone) _combat.Fighter.ClearPierreHat();
                else if (!_combat.Fighter.Invincible && !_combat.Fighter.StatusImmune)
                    _combat.Fighter.SetPierreHat(e.Value, e.Ms > 0 ? e.Ms : Fighter.PierreHatMs);
                break;
            case Net.DebuffPull:
                StartPull(e.TargetX, e.Ms > 0 ? e.Ms : GolluxData.SeducePullMaxMs, counterable: e.Value != 0);
                break;
            case Net.DebuffZombify:
                ApplyPlayerStatus(PlayerStatus.Zombify, overrideMs: e.Ms > 0 ? e.Ms : CygnusData.ZombifyDurationMs);
                break;
            case Net.DebuffPig:
                ApplyPlayerStatus(PlayerStatus.Pig, overrideMs: e.Ms > 0 ? e.Ms : CygnusData.PigDurationMs);
                break;
            case Net.DebuffTornado:
                ApplyPlayerStatus(PlayerStatus.Tornado, overrideMs: e.Ms > 0 ? e.Ms : CygnusData.TornadoDurationMs);
                break;
            case Net.DebuffWeakness:
                ApplyPlayerStatus(PlayerStatus.Weakness, overrideMs: e.Ms > 0 ? e.Ms : PrincessNoData.RenkaWeaknessMs);
                break;
            case Net.DebuffTeleport:
                _mover.X = e.TargetX;
                _mover.Y = e.Value;
                _mover.Vx = 0;
                _mover.Vy = 0;
                _mover.Ground = null;
                _mover.Climb = null;
                TriggerPapulatusTeleportFx();
                break;
        }
    }

    private void StepHazardsAndDebuffs(float dtMs, bool allowInput = true)
    {
        // Burn and Cygnus Black Tornado DoT ticks (never takes the last HP, same rule as Poison).
        for (int i = 0; i < _combat.Fighter.BurnDue; i++) BurnHurts();
        for (int i = 0; i < _combat.Fighter.TornadoDue; i++) TornadoHurts();

        // Petrify: alternating Left/Right presses break free (ignored while typing/modals are open).
        if (allowInput && _combat.Fighter.Petrified && !_combat.Death.Dead)
        {
            if (_hud.Input.Fresh(Keys.Left)) _combat.Fighter.TapPetrify(-1);
            else if (_hud.Input.Fresh(Keys.Right)) _combat.Fighter.TapPetrify(1);
        }

        // Seduce: force-walk toward targetX while active.
        if (_combat.Fighter.Seduced && !_combat.Death.Dead && !_combat.Fighter.Invincible)
        {
            float dx = _combat.Fighter.SeduceTargetX - _mover.X;
            if (Math.Abs(dx) > 2f)
            {
                float step = 140f * (dtMs / 1000f);
                float nextX = Math.Abs(dx) <= step ? _combat.Fighter.SeduceTargetX : _mover.X + Math.Sign(dx) * step;
                if (_mover.Ground is { } g)
                    nextX = Math.Clamp(nextX, Math.Min(g.X1, g.X2), Math.Max(g.X1, g.X2));
                else
                    nextX = Math.Clamp(nextX, _mapSession.Map.Info.VrLeft, _mapSession.Map.Info.VrRight);
                _mover.X = nextX;
                _mover.FacingRight = dx > 0f;
                _mover.Action = "walk1";
            }
        }

        for (int i = _clientHazards.Count - 1; i >= 0; i--)
        {
            var h = _clientHazards[i];
            h.ElapsedMs += dtMs;
            if (h.Ending)
            {
                h.EndMs += dtMs;
                if (h.EndMs >= HazardEndMs(h)) _clientHazards.RemoveAt(i);
                continue;
            }
            if (h.Kind == Net.HazardOrb)
            {
                float dx = h.TargetX - h.X;
                float step = h.FallSpeed * (dtMs / 1000f);
                if (Math.Abs(dx) <= step) _clientHazards.RemoveAt(i);
                else h.X += Math.Sign(dx) * step;
                continue;
            }
            if (h.Kind == Net.HazardGround && (h.ArtKey == "vonbon_collapse" || h.ArtKey.StartsWith("pno/fx_", StringComparison.Ordinal)))
            {
                // pno/fx_002_pre is server-owned (cleared via HazardClearEvent) so Bind pauses do not drop the warning early.
                if (h.ArtKey == "pno/fx_002_pre")
                {
                    if (h.ElapsedMs >= 30_000f) _clientHazards.RemoveAt(i);
                    continue;
                }
                int lifeMs = LoadCraStatusArt(h.ArtKey).Frames.Sum(f => f.Delay);
                if (h.ElapsedMs >= lifeMs) _clientHazards.RemoveAt(i);
                continue;
            }
            if (h.Kind == Net.HazardAtom)
            {
                if (h.WarnMs > 0) h.WarnMs = Math.Max(0, h.WarnMs - (int)dtMs);
                else h.CurrentY = Math.Min(h.Y, h.CurrentY + h.FallSpeed * (dtMs / 1000f));
            }
        }
    }

    private void BurnHurts()
    {
        if (_save?.Slots[_slot] is not { } chara || _combat.Death.Dead || _combat.Fighter.Invincible || _combat.Fighter.BurnStacks <= 0) return;
        long dmg = _combat.Fighter.BurnStacks * Fighter.BurnStackDamage;
        long dealt = Progression.ApplyHurt(chara, Math.Min(dmg, chara.Hp - 1));
        if (dealt == 0) return;
        var num = TakeNumber();
        num.Text = dealt.ToString(); num.Skin = FloatingNumber.HurtSkin;
        num.X = _mover.X; num.Y = _mover.Y - 90;
    }

    private DebuffEffectData LoadDebuffArt(string key)
    {
        if (_debuffArt.TryGetValue(key, out var art)) return art;
        art = LoadJson<DebuffEffectData>(Path.Combine(_assetsDir, "effect", $"{key}.json"));
        foreach (var seq in new[] { art.AreaWarning, art.Start, art.Loop, art.End })
            foreach (var f in seq.Frames) LoadTexture(f.Image);
        return _debuffArt[key] = art;
    }

    private ObtacleAtomData LoadAtomArt(string key)
    {
        if (_atomArt.TryGetValue(key, out var art)) return art;
        art = LoadJson<ObtacleAtomData>(Path.Combine(_assetsDir, "effect", $"{key}.json"));
        foreach (var seq in new[] { art.Start, art.Ing, art.End })
            foreach (var f in seq.Frames) LoadTexture(f.Image);
        return _atomArt[key] = art;
    }

    private UiFramesData LoadCraStatusArt(string key) => LoadEffectSheet(key).Raw;

    private int HazardEndMs(ClientHazard h)
    {
        if (h.Kind is Net.HazardGround or Net.HazardOrb) return 0;
        if (h.Kind == Net.HazardDebuff)
        {
            var art = LoadDebuffArt(h.ArtKey);
            return art.Start.Frames.Sum(f => f.Delay) + art.End.Frames.Sum(f => f.Delay);
        }
        return LoadAtomArt(h.ArtKey).End.Frames.Sum(f => f.Delay);
    }

    private void DrawFrameAt(UiFramesData seq, int x, int y, int elapsedMs, bool loop = true, bool flip = false)
    {
        if (seq.Frames.Count == 0) return;
        int total = seq.Frames.Sum(f => f.Delay);
        int age = loop ? elapsedMs % total : Math.Min(elapsedMs, Math.Max(0, total - 1));
        var shown = seq.Frames[^1];
        foreach (var f in seq.Frames)
        {
            if (age < f.Delay) { shown = f; break; }
            age -= f.Delay;
        }
        if (shown.Image == "") return;
        var tex = _textures[shown.Image];
        int drawX = flip ? SceneMath.FlipDrawX(x, -shown.Ox, tex.Width) + seq.OffX : x - shown.Ox + seq.OffX;
        _spriteBatch.Draw(tex, new Vector2(drawX - _camera.X, y - shown.Oy + seq.OffY - _camera.Y), null, Color.White, 0f, Vector2.Zero, 1f,
            flip ? Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally : Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
    }

    // Plays a full-screen WZ effect (e.g. Von Bon 203/1/special 1043x770) centered on 1366x768, loop: false.
    private void DrawFullScreenEffect(UiFramesData seq, int elapsedMs)
    {
        if (seq.Frames.Count == 0) return;
        int total = seq.Frames.Sum(f => f.Delay);
        if (total <= 0 || elapsedMs >= total) return;
        int age = Math.Max(0, elapsedMs);
        var shown = seq.Frames[^1];
        foreach (var f in seq.Frames)
        {
            if (age < f.Delay) { shown = f; break; }
            age -= f.Delay;
        }
        if (shown.Image == "") return;
        var tex = _textures[shown.Image];
        float scale = Math.Max(GameWidth / (float)tex.Width, GameHeight / (float)tex.Height);
        _spriteBatch.Draw(tex, new Vector2(GameWidth / 2f, GameHeight / 2f), null, Color.White, 0f,
            new Vector2(shown.Ox, shown.Oy), scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
    }

    private void DrawClientHazards()
    {
        foreach (var h in _clientHazards)
        {
            if (h.Map != _mapSession.Id) continue;
            if (h.Kind == Net.HazardOrb)
            {
                if (h.ArtKey == PapulatusData.ClockworkOrbArt)
                {
                    var gear = LoadAtomArt("atom_60").Ing;
                    if (gear.Frames.Count > 0)
                    {
                        var f = gear.Frames[(int)(h.ElapsedMs / 80f) % gear.Frames.Count];
                        var tex = _textures[f.Image];
                        _spriteBatch.Draw(tex, new Vector2(h.X - _camera.X, h.Y - _camera.Y + ShakeY), null,
                            Color.White, h.ElapsedMs * 0.008f, new Vector2(tex.Width / 2f, tex.Height / 2f), 0.55f,
                            Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
                    }
                    else
                    {
                        _spriteBatch.Draw(_pixel, new Rectangle((int)(h.X - 10 - _camera.X), (int)(h.Y - 10 - _camera.Y + ShakeY), 20, 20), new Color(255, 190, 60));
                    }
                    continue;
                }
                DrawFrameAt(LoadCraStatusArt(h.ArtKey), (int)h.X, (int)h.Y, (int)h.ElapsedMs, loop: true, flip: h.TargetX > h.X);
                continue;
            }
            if (h.Kind == Net.HazardGround && h.ArtKey is "vonbon_collapse" or "pno/fx_004_screen")
            {
                DrawFullScreenEffect(LoadCraStatusArt(h.ArtKey), (int)h.ElapsedMs);
                continue;
            }
            if (h.Kind == Net.HazardGround)
            {
                bool loop = !h.ArtKey.StartsWith("pno/fx_", StringComparison.Ordinal) || h.ArtKey == "pno/fx_002_pre";
                DrawFrameAt(LoadCraStatusArt(h.ArtKey), (int)h.X, (int)h.Y, (int)h.ElapsedMs, loop: loop);
                continue;
            }
            if (h.Kind == Net.HazardDebuff)
            {
                var art = LoadDebuffArt(h.ArtKey);
                if (h.Ending)
                {
                    int startMs = art.Start.Frames.Sum(f => f.Delay);
                    if (h.EndMs < startMs) DrawFrameAt(art.Start, (int)h.X, (int)h.Y, (int)h.EndMs, loop: false);
                    else DrawFrameAt(art.End, (int)h.X, (int)h.Y, (int)h.EndMs - startMs, loop: false);
                }
                else if (h.ElapsedMs < h.WarnMs || h.WarnMs == 0) DrawFrameAt(art.AreaWarning, (int)h.X, (int)h.Y, (int)h.ElapsedMs, loop: true);
                else
                {
                    int startMs = art.Start.Frames.Sum(f => f.Delay);
                    int post = (int)h.ElapsedMs - h.WarnMs;
                    if (post < startMs) DrawFrameAt(art.Start, (int)h.X, (int)h.Y, post, loop: false);
                    else DrawFrameAt(art.Loop, (int)h.X, (int)h.Y, post - startMs, loop: true);
                }
            }
            else
            {
                var art = LoadAtomArt(h.ArtKey);
                if (h.Ending) DrawFrameAt(art.End, (int)h.X, (int)h.Y, (int)h.EndMs, loop: false);
                else
                {
                    int startMs = art.Start.Frames.Sum(f => f.Delay);
                    if (h.ElapsedMs < startMs) DrawFrameAt(art.Start, (int)h.X, (int)h.CurrentY, (int)h.ElapsedMs, loop: false);
                    else DrawFrameAt(art.Ing, (int)h.X, (int)h.CurrentY, (int)h.ElapsedMs - startMs, loop: true);
                }
            }
        }
    }

    private void DrawCraPlayerStatuses(int centerX, int feetY, bool sealed_, bool seduced, bool petrified, int burnStacks, int pierreHat)
    {
        int headUp = _buffLay.Get("statusHeadUp", 68);
        if (sealed_) DrawFrameAt(LoadCraStatusArt("seal"), centerX, feetY - headUp, (int)TimeMs);
        if (seduced) DrawFrameAt(LoadCraStatusArt("seduce"), centerX, feetY - headUp, (int)TimeMs);
        if (petrified)
        {
            DrawFrameAt(LoadCraStatusArt("petrify"), centerX, feetY, (int)TimeMs);
            int keyUp = _buffLay.Get("petrifyPromptUp", 84);
            DrawFrameAt(LoadCraStatusArt("petrify_key_l"), centerX, feetY - keyUp, (int)TimeMs);
            DrawFrameAt(LoadCraStatusArt("petrify_key_r"), centerX, feetY - keyUp, (int)TimeMs);
        }
        if (burnStacks > 0)
        {
            int idx = Math.Clamp(burnStacks - 1, 0, 2);
            DrawFrameAt(LoadCraStatusArt($"burn_{idx}"), centerX, feetY, (int)TimeMs);
        }
        if (pierreHat is BossRules.HatRed or BossRules.HatBlue)
        {
            string hatKey = pierreHat == BossRules.HatRed ? "hat_red" : "hat_blue";
            int hatUp = _buffLay.Get("pierreHatUp", 52);
            DrawFrameAt(LoadCraStatusArt(hatKey), centerX, feetY - hatUp, 0);
        }
    }

    private void TornadoHurts()
    {
        if (_save?.Slots[_slot] is not { } chara || _combat.Death.Dead || _combat.Fighter.Invincible || !_combat.Fighter.Tornadoed) return;
        long cap = Math.Max(0, chara.Hp - 1);
        if (cap <= 0) return;
        long dealt = Progression.ApplyHurt(chara, Math.Min(CygnusData.TornadoTickDamage, cap));
        var num = TakeNumber();
        num.Text = dealt.ToString();
        num.Skin = FloatingNumber.HurtSkin;
        num.X = _mover.X;
        num.Y = _mover.Y - 90;
    }

    private void DrawCygnusPlayerStatuses(int centerX, int feetY, bool zombified, bool tornadoed)
    {
        int headUp = _buffLay.Get("statusHeadUp", 68);
        if (zombified) DrawFrameAt(LoadCraStatusArt("cygnus_zombie"), centerX, feetY - headUp, (int)TimeMs);
        if (tornadoed) DrawFrameAt(LoadCraStatusArt("cygnus_tornado"), centerX, feetY, (int)TimeMs);
    }

    private void DrawCygnusPigMorph(int x, int y, string action, bool facingRight, int elapsedMs)
    {
        string key = action switch
        {
            "walk1" or "walk2" => "cygnus_pig_walk",
            "jump" => "cygnus_pig_jump",
            _ => "cygnus_pig_stand",
        };
        DrawFrameAt(LoadCraStatusArt(key), x, y, elapsedMs, loop: true, flip: facingRight);
    }

    // --shot pose helper for PNO-2 verification screenshots (logs/pno-2/).
    private void PosePrincessNoShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("pno2-", StringComparison.Ordinal)) return;
        if (_mapSession.Id != PrincessNoData.BattleMap) return;
        var bossPair = _mobs.FirstOrDefault(kv => kv.Value.Mob == PrincessNoData.BossMob);
        if (bossPair.Value == null) return;
        var boss = bossPair.Value;
        int gy = PrincessNoData.BossGroundY;
        _mover.Y = gy;
        boss.X = 120;
        boss.Y = gy;
        boss.FacingRight = false;

        switch (name)
        {
            case "pno2-000-flame":
                _mover.X = -160;
                _mover.FacingRight = true;
                boss.SetAction("skill1");
                boss.Update(1.5f);
                _clientHazards.Add(new ClientHazard { Uid = 2001, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_000_hit", X = _mover.X, Y = gy, CurrentY = gy, ElapsedMs = 180 });
                break;
            case "pno2-001-water":
                _mover.X = -120;
                _mover.FacingRight = true;
                boss.SetAction("skill2");
                boss.Update(1.4f);
                _clientHazards.Add(new ClientHazard { Uid = 2002, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_001_hit", X = _mover.X, Y = gy, CurrentY = gy, ElapsedMs = 180 });
                break;
            case "pno2-002-purple":
                _mover.X = -220;
                _mover.FacingRight = true;
                boss.SetAction("skill3");
                boss.Update(1.0f);
                _clientHazards.Add(new ClientHazard { Uid = 2003, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_002_pre", X = -220, Y = gy, CurrentY = gy, WarnMs = 1500, ElapsedMs = 600 });
                _clientHazards.Add(new ClientHazard { Uid = 2004, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_002_attack", X = -40, Y = gy, CurrentY = gy, ElapsedMs = 180 });
                break;
            case "pno2-003-teleport":
                _mover.X = -320;
                _mover.FacingRight = true;
                boss.X = -200;
                boss.SetAction("skillAfter4");
                boss.Update(0.75f);
                _clientHazards.Add(new ClientHazard { Uid = 2005, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_003_hit", X = _mover.X, Y = gy, CurrentY = gy, ElapsedMs = 120 });
                break;
        }
        SnapCamera();
    }

    // --shot pose helper for CYG-2 verification screenshots (logs/T-20261227202139/).
    private void PoseCygnusC2Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cyg2-", StringComparison.Ordinal) && !name.StartsWith("cyg3-", StringComparison.Ordinal) && !name.StartsWith("cyg4-", StringComparison.Ordinal)) return;
        if (_mapSession.Id is not (CygnusData.BattleMap or CygnusData.BanishMap)) return;

        int gy = _mapSession.Id == CygnusData.BanishMap ? CygnusData.BanishGroundY : CygnusData.BossGroundY;
        _mover.Y = gy;
        if (name == "cyg2-attacks")
        {
            _mover.X = -460;
            _mover.FacingRight = true;
            _clientHazards.Add(new ClientHazard { Uid = 1201, Map = _mapSession.Id, Kind = Net.HazardOrb, ArtKey = "cygnus_ball", X = -220, Y = gy - 90, CurrentY = gy - 90, TargetX = -900, FallSpeed = CygnusData.DarkBallSpeedPxPerSec, ElapsedMs = 120 });
            _clientHazards.Add(new ClientHazard { Uid = 1202, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "cygnus_fire", X = -640, Y = gy, CurrentY = gy, WarnMs = CygnusData.PhoenixFireDurationMs, ElapsedMs = 300 });
            _clientHazards.Add(new ClientHazard { Uid = 1203, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "cygnus_fire", X = -240, Y = gy, CurrentY = gy, WarnMs = CygnusData.PhoenixFireDurationMs, ElapsedMs = 500 });
            if (_mobs.FirstOrDefault(kv => kv.Value.Mob == CygnusData.BossMob) is { Value: not null } bossPair)
            {
                bossPair.Value.SetAction("attack5");
                bossPair.Value.Update(0.5f);
                foreach (int ax in new[] { -820, -580, -340, -100, 140 })
                    ApplyAreaWarning(new AreaWarningEvent(bossPair.Key, "attack5", ax, gy));
                foreach (var w in _areaWarnings) w.Update(2.1f);
            }
            ApplyGolluxBomb(new GolluxBombEvent(_mapSession.Id, 9000));
            SnapCamera();
        }
        else if (name == "cyg2-pig")
        {
            _mover.X = -420;
            _mover.FacingRight = true;
            _combat.Fighter.SetStatus(PlayerStatus.Pig, CygnusData.PigDurationMs);
            _combat.Fighter.SetStatus(PlayerStatus.Zombify, CygnusData.ZombifyDurationMs);
            SnapCamera();
        }
        else if (name == "cyg2-statuses-tornado")
        {
            _mover.X = -420;
            _mover.FacingRight = true;
            _combat.Fighter.SetStatus(PlayerStatus.Zombify, CygnusData.ZombifyDurationMs);
            _combat.Fighter.SetStatus(PlayerStatus.Tornado, CygnusData.TornadoDurationMs);
            SnapCamera();
        }
        else if (name == "cyg2-banish")
        {
            _mover.X = -520;
            _mover.FacingRight = false;
            _bossFlags = CygnusData.FlagBanishLocked;
            int n = CygnusData.BanishKnightIds.Length;
            float span = CygnusData.BanishRightX - CygnusData.BanishLeftX;
            for (int i = 0; i < n; i++)
            {
                int mobId = CygnusData.BanishKnightIds[i];
                float kx = CygnusData.BanishLeftX + span * (i + 0.5f) / n;
                ApplySpawnFull(1300 + i, mobId, kx, gy, LoadMob(mobId).MaxHp, LoadMob(mobId).MaxHp, i < n / 2, "stand", 0);
            }
            SnapCamera();
        }
        else if (name == "cyg3-summons")
        {
            _mover.X = -520;
            _mover.FacingRight = true;
            _bossFlags = CygnusData.FlagShinsooShield | CygnusData.FlagMihileReflect;
            ApplySpawnFull(1401, CygnusData.ShinsooMob, -200, gy, CygnusData.ShinsooMaxHp, CygnusData.ShinsooMaxHp, false, "stand", 0);
            ApplySpawnFull(1402, CygnusData.GroupMihileMob, -360, gy, CygnusData.GroupKnightMaxHp, CygnusData.GroupKnightMaxHp, true, "stand", 0);
            ApplySpawnFull(1403, 8850006, -680, gy, CygnusData.GroupKnightMaxHp, CygnusData.GroupKnightMaxHp, true, "stand", 0);
            ApplySpawnFull(1404, 8610023, -840, gy, LoadMob(8610023).MaxHp, LoadMob(8610023).MaxHp, true, "stand", 0);
            SnapCamera();
        }
        else if (name == "cyg4-exchange" && Chara != null)
        {
            Inventory.Ensure(Chara);
            Chara.Job = StatTables.FirePoisonMage;
            Inventory.Add(Chara, "use", CygnusData.PieceDarkness, 10);
            Inventory.Add(Chara, "use", CygnusData.PieceRuin, 15);
            _showInv = true;
            _invTab = 1; // USE tab
            OpenCraPiece(CygnusData.PieceDarkness);
            SnapCamera();
        }
        else if (name == "cyg4-set26" && Chara != null)
        {
            Inventory.Ensure(Chara);
            Chara.Job = StatTables.FirePoisonMage;
            Chara.Level = 160;
            Chara.Gear ??= new List<EquipPiece>();
            Chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Cp" or "Ma" or "Pn" or "Wp" or "So" or "Gv" or "Sr" or "Sh");
            // Equip Set 26 Dragon Tail Mage 4-piece (Shoes/Gloves/Cape/Shoulder) alongside CRA Set 248 4-piece (Hat/Top/Bottom/Weapon).
            foreach (int id in new[] { 1003798, 1042255, 1062166, 1372177, 1072486, 1082296, 1102276, 1152110 })
                Chara.Gear.Add(Chara.NewPlainPiece(id));
            var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
            equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
            ShowWindow(HotkeyAction.Equip);
            var box = equip.SlotBoxScreen("shoulder");
            _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
            SnapCamera();
        }
    }

    private void PoseCraR5Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("r5-", StringComparison.Ordinal)) return;
        if (name == "r5-queen-turn")
        {
            foreach (var r in _mapSession.Reactors)
                if (r.Reactor.Id == CraData.QueenReactor) { r.SetState(2); r.PlayingHit = false; }
            _mover.X = -220;
            _mover.Y = CraData.QueenGroundY;
            _mover.FacingRight = true;
            SnapCamera();
        }
        else if (name == "r5-vonbon-shield")
        {
            _mover.X = -460;
            _mover.Y = CraData.VonBonGroundY;
            _mover.FacingRight = true;
            ApplySpawnFull(1501, CraData.VonBonBossMob, -60, CraData.VonBonGroundY, 100_000_000_000L, 36_000_000_000L, false, "skillAfter1", 0);
            if (_mobs.TryGetValue(1501, out var vb)) vb.Update(0.5f);
            ApplyBossStateCore(new BossStateEvent(CraData.VonBonMap, CraData.VonBonBossMob, 3, LeftMs: 8 * 60 * 1000, Deaths: 4, BossFlags: CraData.VonBonCollapseFlags(3)), trustEvent: true);
            SnapCamera();
        }
        else if (name == "r5-vonbon-realm")
        {
            _mover.X = -160;
            _mover.Y = CraData.VonBonRealmGroundY;
            _mover.FacingRight = true;
            ApplySpawnFull(1502, CraData.VonBonSoulMob, 40, CraData.VonBonRealmGroundY, 800_000_000L, 640_000_000L, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(CraData.VonBonRealmMap, CraData.VonBonBossMob, 3, LeftMs: 8 * 60 * 1000, Deaths: 4, BossFlags: CraData.VonBonCollapseFlags(3)), trustEvent: true);
            SnapCamera();
        }
        else if (name == "r5-vellum-breath")
        {
            _mover.X = -650;
            _mover.Y = CraData.VellumGroundY;
            _mover.FacingRight = false;
            ApplySpawnFull(1503, CraData.VellumBossMob, CraData.VellumLeftCornerX, CraData.VellumGroundY, CraData.VellumMaxHp, 70_000_000_000L, true, "attack10", 0);
            if (_mobs.TryGetValue(1503, out var vel)) vel.Update(0.4f);
            ApplyBossStateCore(new BossStateEvent(CraData.VellumMap, CraData.VellumBossMob, 4, LeftMs: 12 * 60 * 1000, Deaths: 4, BossFlags: (byte)(CraData.VellumFlagReactorHidden | CraData.VellumFlagDeepBreathWarn)), trustEvent: true);
            SnapCamera();
        }
    }

    // --shot pose helper for CRA-C2 verification screenshots (called once from GameAssets.cs).
    private void PoseCraC2Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (name.Contains("cra-c2-hazards", StringComparison.Ordinal))
        {
            float baseX = _mover.X, gy = _mover.Y;
            _clientHazards.Add(new ClientHazard { Uid = 901, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_cap", X = baseX - 240, Y = gy, CurrentY = gy, WarnMs = 2520, ElapsedMs = 2400 });
            _clientHazards.Add(new ClientHazard { Uid = 902, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_stone", X = baseX + 240, Y = gy, CurrentY = gy, WarnMs = 1560, ElapsedMs = 1545 });
            _clientHazards.Add(new ClientHazard { Uid = 903, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_22", X = baseX - 110, Y = gy, CurrentY = gy - 160, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 904, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_23", X = baseX, Y = gy, CurrentY = gy - 200, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 905, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_24", X = baseX + 110, Y = gy, CurrentY = gy - 140, ElapsedMs = 600 });
        }
        else if (name.Contains("cra-c2-states", StringComparison.Ordinal))
        {
            _combat.Fighter.SetStatus(PlayerStatus.Seal, 5000);
            _combat.Fighter.AddBurnStack(10000);
            _combat.Fighter.AddBurnStack(10000);
            _combat.Fighter.AddBurnStack(10000);
            _combat.Fighter.SetPierreHat(BossRules.HatRed, 10000);
            byte extra = (byte)(Net.StateSeduce | Net.StatePetrify | (2 << Net.StateHatShift));
            ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, _mover.X + 150, _mover.Y, Net.ActStand, 0, false, Extra: extra));
        }
    }

    private void PoseCraC4Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cra-c4-", StringComparison.Ordinal)) return;
        ClearMobs();
        _clientHazards.Clear();
        float gy = CraData.PierreGroundY;
        _mover.X = CraData.PierreSpawnX;
        _mover.Y = gy;
        _mover.FacingRight = true;
        if (name.Contains("purple", StringComparison.Ordinal))
        {
            ApplySpawnFull(701, CraData.PierrePurpleMob, 820, gy, 80_000_000_000, 80_000_000_000, false, "attack2", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierrePurpleMob, 1, LeftMs: CraData.DefaultTimeLimitMs, Deaths: 5), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 911, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_cap", X = 580, Y = gy, CurrentY = gy, WarnMs = CraData.PierreHatWarnMs, ElapsedMs = 2400 });
            _combat.Fighter.SetStatus(PlayerStatus.Stun, 2000);
        }
        else if (name.Contains("red-vanish", StringComparison.Ordinal))
        {
            ApplySpawnFull(708, CraData.PierreRedMob, 780, gy, 80_000_000_000, 48_000_000_000, false, "skill1", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierreRedMob, 1, LeftMs: 18 * 60 * 1000, Deaths: 5), trustEvent: true);
            _combat.Fighter.SetPierreHat(BossRules.HatBlue, 10_000);
        }
        else if (name.Contains("red", StringComparison.Ordinal))
        {
            ApplySpawnFull(702, CraData.PierreRedMob, 640, gy, 80_000_000_000, 48_000_000_000, false, "attack2", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierreRedMob, 1, LeftMs: 18 * 60 * 1000, Deaths: 5), trustEvent: true);
            _combat.Fighter.SetPierreHat(BossRules.HatRed, 10_000);
        }
        else if (name.Contains("blue", StringComparison.Ordinal))
        {
            ApplySpawnFull(703, CraData.PierreBlueMob, 820, gy, 80_000_000_000, 40_000_000_000, false, "move", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierreBlueMob, 1, LeftMs: 16 * 60 * 1000, Deaths: 5), trustEvent: true);
            _combat.Fighter.SetPierreHat(BossRules.HatBlue, 10_000);
            _combat.Fighter.SetStatus(PlayerStatus.Seal, 3000);
            for (int i = 0; i < 8; i++)
                _clientHazards.Add(new ClientHazard { Uid = 920 + i, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pierre_fire", X = 540 + i * 38, Y = gy, CurrentY = gy, WarnMs = 4000, ElapsedMs = 300 + i * 110 });
        }
        else if (name.Contains("split", StringComparison.Ordinal))
        {
            ApplySpawnFull(704, CraData.PierreRedMob, 650, gy, 12_400_000_000, 12_400_000_000, true, "stand", 0);
            ApplySpawnFull(705, CraData.PierreBlueMob, 900, gy, 12_400_000_000, 10_000_000_000, false, "move", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierreRedMob, 2, LeftMs: 12 * 60 * 1000, Deaths: 4), trustEvent: true);
            _combat.Fighter.SetPierreHat(BossRules.HatRed, 10_000);
            _clientHazards.Add(new ClientHazard { Uid = 930, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pierre_fire", X = 1020, Y = gy, CurrentY = gy, WarnMs = 4000, ElapsedMs = 400 });
            _clientHazards.Add(new ClientHazard { Uid = 931, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pierre_fire", X = 1076, Y = gy, CurrentY = gy, WarnMs = 4000, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 932, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_cap", X = 420, Y = gy, CurrentY = gy, WarnMs = CraData.PierreHatWarnMs, ElapsedMs = 2400 });
        }
        else if (name.Contains("chest", StringComparison.Ordinal))
        {
            ApplySpawnFull(706, CraData.PierreChestMob, 760, gy, CraData.PierreChestMaxHp, CraData.PierreChestMaxHp, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierreChestMob, 3, LeftMs: 5 * 60 * 1000, Deaths: 4), trustEvent: true);
        }
        else if (name.Contains("heal", StringComparison.Ordinal))
        {
            ApplySpawnFull(709, CraData.PierreRedMob, 740, gy, 80_000_000_000, 60_000_000_000, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierreRedMob, 1, LeftMs: 17 * 60 * 1000, Deaths: 5), trustEvent: true);
            _combat.Fighter.SetPierreHat(BossRules.HatRed, 10_000);
            ApplyHit(709, -12_345_678, 60_012_345_678, mine: true, exp: 0, skill: 0, crit: false, settle: true);
        }
        else if (name.Contains("petrify", StringComparison.Ordinal))
        {
            ApplySpawnFull(707, CraData.PierrePurpleMob, 820, gy, 80_000_000_000, 60_000_000_000, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.PierrePurpleMob, 1, LeftMs: 17 * 60 * 1000, Deaths: 5), trustEvent: true);
            _combat.Fighter.SetStatus(PlayerStatus.Petrify, Fighter.PetrifyMs);
            _clientHazards.Add(new ClientHazard { Uid = 940, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_cap", X = _mover.X, Y = gy, CurrentY = gy, WarnMs = CraData.PierreHatWarnMs, Ending = true, EndMs = 80 });
        }
    }

    private void PoseCraC3Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cra-c3-", StringComparison.Ordinal)) return;
        ClearMobs();
        _clientHazards.Clear();
        float gy = _mapSession.Id == CraData.VonBonRealmMap ? CraData.VonBonRealmGroundY : CraData.VonBonGroundY;
        _mover.Y = gy;
        if (name.Contains("reactor", StringComparison.Ordinal))
        {
            _mover.X = -260;
            _mover.FacingRight = true;
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, 0, 0, LeftMs: CraData.VonBonTimeLimitMs, Deaths: 5), trustEvent: true);
        }
        else if (name.Contains("orb-right", StringComparison.Ordinal))
        {
            _mover.X = 280;
            _mover.FacingRight = false;
            ApplySpawnFull(805, CraData.VonBonBossMob, -360, gy, 100_000_000_000, 82_000_000_000, true, "attack2", 1400);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VonBonBossMob, 1, LeftMs: 9 * 60 * 1000, Deaths: 5), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 955, Map = _mapSession.Id, Kind = Net.HazardOrb, ArtKey = "vonbon_ball", X = -120, Y = gy - 50, TargetX = 760, FallSpeed = CraData.VonBonBallSpeed, ElapsedMs = 120 });
        }
        else if (name.Contains("crack-ball", StringComparison.Ordinal))
        {
            _mover.X = -460;
            _mover.FacingRight = true;
            ApplySpawnFull(801, CraData.VonBonBossMob, 140, gy, 100_000_000_000, 82_000_000_000, false, "attack2", 1400);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VonBonBossMob, 1, LeftMs: 9 * 60 * 1000, Deaths: 5), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 950, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "vonbon_crack_plus", X = -40, Y = gy, CurrentY = gy, ElapsedMs = 500 });
            _clientHazards.Add(new ClientHazard { Uid = 951, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "vonbon_crack_minus", X = -280, Y = gy, CurrentY = gy, ElapsedMs = 700 });
            _clientHazards.Add(new ClientHazard { Uid = 952, Map = _mapSession.Id, Kind = Net.HazardOrb, ArtKey = "vonbon_ball", X = -120, Y = gy - 50, TargetX = -900, FallSpeed = CraData.VonBonBallSpeed, ElapsedMs = 120 });
        }
        else if (name.Contains("stomp", StringComparison.Ordinal))
        {
            _mover.X = -320;
            _mover.Y = gy - 85; // jumping clear above stomp!
            _mover.FacingRight = true;
            ApplySpawnFull(802, CraData.VonBonBossMob, 40, gy, 100_000_000_000, 65_000_000_000, false, "attack3", 950);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VonBonBossMob, 2, LeftMs: 8 * 60 * 1000, Deaths: 5), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 953, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "vonbon_shadow", X = -420, Y = gy, CurrentY = gy, ElapsedMs = 400 });
        }
        else if (name.Contains("realm", StringComparison.Ordinal))
        {
            _mover.X = -220;
            _mover.FacingRight = true;
            ApplySpawnFull(803, CraData.VonBonSoulMob, 40, gy, 800_000_000, 640_000_000, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VonBonBossMob, 3, LeftMs: 6 * 60 * 1000, Deaths: 4, BossFlags: CraData.VonBonFlagCollapse), trustEvent: true);
        }
        else if (name.Contains("collapse", StringComparison.Ordinal))
        {
            _mover.X = -460;
            _mover.FacingRight = true;
            ApplySpawnFull(806, CraData.VonBonBossMob, -120, gy, 100_000_000_000, 38_000_000_000, false, "skill1", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VonBonBossMob, 3, LeftMs: 6 * 60 * 1000, Deaths: 4, BossFlags: CraData.VonBonCollapseFlags(5)), trustEvent: true);
            if (!name.Contains("gate", StringComparison.Ordinal))
                _clientHazards.Add(new ClientHazard { Uid = 970, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "vonbon_collapse", X = -120, Y = gy, CurrentY = gy, ElapsedMs = 600 });
        }
        else if (name.Contains("tornado", StringComparison.Ordinal))
        {
            _mover.X = -460;
            _mover.FacingRight = true;
            ApplySpawnFull(804, CraData.VonBonBossMob, 20, gy, 100_000_000_000, 9_000_000_000, false, "attack4", 650);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VonBonBossMob, 4, LeftMs: 4 * 60 * 1000, Deaths: 3), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 960, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_22", X = -540, Y = gy, CurrentY = gy - 200, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 961, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_23", X = -310, Y = gy, CurrentY = gy - 290, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 962, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_24", X = -120, Y = gy, CurrentY = gy - 160, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 963, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_22", X = 180, Y = gy, CurrentY = gy - 240, ElapsedMs = 600 });
            _clientHazards.Add(new ClientHazard { Uid = 964, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_23", X = 420, Y = gy, CurrentY = gy - 180, ElapsedMs = 600 });
            _combat.Fighter.SetStatus(PlayerStatus.Slow, 3000);
        }
    }

    private void PoseCraC5Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cra-c5-", StringComparison.Ordinal)) return;
        ClearMobs();
        _clientHazards.Clear();
        float gy = CraData.QueenGroundY;
        _mover.Y = gy;
        if (name.Contains("reactor", StringComparison.Ordinal))
        {
            _mover.X = -220;
            _mover.FacingRight = true;
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, 0, 0, LeftMs: CraData.DefaultTimeLimitMs, Deaths: 5), trustEvent: true);
        }
        else if (name.Contains("wrath", StringComparison.Ordinal))
        {
            _mover.X = -300;
            _mover.FacingRight = true;
            ApplySpawnFull(901, CraData.QueenWrathMob, 160, gy, CraData.QueenMaxHp, 128_000_000_000L, false, "attack2", 1800);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.QueenWrathMob, 1, LeftMs: 18 * 60 * 1000, Deaths: 5, BossFlags: CraData.QueenFlagReactorHidden), trustEvent: true);
            _combat.Fighter.AddBurnStack(10_000);
            _combat.Fighter.AddBurnStack(10_000);
            _combat.Fighter.AddBurnStack(10_000);
        }
        else if (name.Contains("smile", StringComparison.Ordinal))
        {
            _mover.X = -260;
            _mover.FacingRight = true;
            ApplySpawnFull(902, CraData.QueenSmileMob, 160, gy, CraData.QueenMaxHp, 96_000_000_000L, false, "skill2", 1000);
            ApplySpawnFull(903, CraData.QueenMirrorMob, -480, gy, CraData.QueenMirrorMaxHp, CraData.QueenMirrorMaxHp, false, "stand", 0);
            for (int i = 0; i < 6; i++)
                ApplySpawnFull(910 + i, CraData.QueenHeartMob, -360 + i * 140, gy - 120 - (i % 2) * 70, CraData.QueenHeartMaxHp, CraData.QueenHeartMaxHp, false, "fly", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.QueenSmileMob, 1, LeftMs: 16 * 60 * 1000, Deaths: 5, BossFlags: CraData.QueenFlagReactorHidden), trustEvent: true);
            _combat.Fighter.SetSeduce(5000, -480);
        }
        else if (name.Contains("joy", StringComparison.Ordinal))
        {
            _mover.X = -240;
            _mover.FacingRight = true;
            ApplySpawnFull(904, CraData.QueenJoyMob, 200, gy, CraData.QueenMaxHp, 42_000_000_000L, false, "attack2", 900);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.QueenJoyMob, 1, LeftMs: 12 * 60 * 1000, Deaths: 4, BossFlags: CraData.QueenFlagReactorHidden), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 980, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "queen_blackhole", X = -200, Y = gy, CurrentY = gy, WarnMs = 5000, ElapsedMs = 1200 });
        }
        else if (name.Contains("chest", StringComparison.Ordinal))
        {
            _mover.X = -160;
            _mover.FacingRight = true;
            ApplySpawnFull(905, CraData.QueenChestMob, 80, gy, CraData.QueenChestMaxHp, CraData.QueenChestMaxHp, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.QueenChestMob, 2, LeftMs: 5 * 60 * 1000, Deaths: 4, BossFlags: CraData.QueenFlagReactorHidden), trustEvent: true);
        }
    }

    private void PoseCraC6Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cra-c6-", StringComparison.Ordinal)) return;
        ClearMobs();
        _clientHazards.Clear();
        RemoveAreaWarnings(_ => true);
        float gy = CraData.VellumGroundY;
        _mover.Y = gy;
        if (name.Contains("reactor", StringComparison.Ordinal))
        {
            _mover.X = -480;
            _mover.FacingRight = true;
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, 0, 0, LeftMs: CraData.DefaultTimeLimitMs, Deaths: 5), trustEvent: true);
        }
        else if (name.Contains("emerge", StringComparison.Ordinal))
        {
            _mover.X = -560;
            _mover.FacingRight = true;
            ApplySpawnFull(951, CraData.VellumBossMob, -120, gy, CraData.VellumMaxHp, 178_000_000_000L, false, "attack1", 1290);
            ApplySpawnFull(952, CraData.VellumTailMob, -400, gy, CraData.VellumMaxHp, CraData.VellumMaxHp, false, "attack1", 2150);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VellumBossMob, 1, LeftMs: 19 * 60 * 1000, Deaths: 5, BossFlags: CraData.VellumFlagReactorHidden), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 990, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_stone", X = -720, Y = gy, CurrentY = gy, WarnMs = CraData.VellumStoneWarnMs, ElapsedMs = 1500 });
            _clientHazards.Add(new ClientHazard { Uid = 991, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_stone", X = 120, Y = gy, CurrentY = gy, WarnMs = CraData.VellumStoneWarnMs, ElapsedMs = 800 });
        }
        else if (name.Contains("fireball", StringComparison.Ordinal))
        {
            _mover.X = -780;
            _mover.FacingRight = true;
            ApplySpawnFull(953, CraData.VellumBossMob, -180, gy, CraData.VellumMaxHp, 152_000_000_000L, false, "attack3", 1200);
            ApplySpawnFull(954, CraData.VellumTailMob, -520, gy, CraData.VellumMaxHp, CraData.VellumMaxHp, false, "attack1", 2200);
            ApplySpawnFull(955, CraData.VellumTailMob, -980, gy, CraData.VellumMaxHp, CraData.VellumMaxHp, false, "attack1", 1000);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VellumBossMob, 2, LeftMs: 17 * 60 * 1000, Deaths: 5, BossFlags: CraData.VellumFlagReactorHidden), trustEvent: true);
            _clientHazards.Add(new ClientHazard { Uid = 992, Map = _mapSession.Id, Kind = Net.HazardDebuff, ArtKey = "debuff_stone", X = -380, Y = gy, CurrentY = gy, WarnMs = CraData.VellumStoneWarnMs, ElapsedMs = 1520 });
        }
        else if (name.Contains("poison", StringComparison.Ordinal))
        {
            _mover.X = -620;
            _mover.FacingRight = true;
            ApplySpawnFull(956, CraData.VellumBossMob, -160, gy, CraData.VellumMaxHp, 108_000_000_000L, false, "attack14", 1600);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VellumBossMob, 3, LeftMs: 14 * 60 * 1000, Deaths: 4, BossFlags: CraData.VellumFlagReactorHidden), trustEvent: true);
            for (int i = -3; i <= 3; i++)
            {
                float px = -160 + i * 160;
                ApplyAreaWarning(new AreaWarningEvent(956, "attack14", px, gy));
                _clientHazards.Add(new ClientHazard { Uid = 993 + i + 3, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "vellum_poison", X = px, Y = gy, CurrentY = gy, WarnMs = CraData.VellumPoisonDurationMs, ElapsedMs = 600 });
            }
            foreach (var aw in _areaWarnings) aw.Update(1.4f);
        }
        else if (name.Contains("breath", StringComparison.Ordinal))
        {
            _mover.X = -1400; // safely inside 635px safe zone under Vellum at -1710!
            _mover.FacingRight = false;
            ApplySpawnFull(957, CraData.VellumBossMob, CraData.VellumLeftCornerX, gy, CraData.VellumMaxHp, 68_000_000_000L, true, "attack10", 600);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, CraData.VellumBossMob, 4, LeftMs: 11 * 60 * 1000, Deaths: 4, BossFlags: (byte)(CraData.VellumFlagReactorHidden | CraData.VellumFlagDeepBreathWarn)), trustEvent: true);
        }
        SnapCamera();
    }

    private void PoseCraC7Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cra-c7-", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        if (name.Contains("piece2434589", StringComparison.Ordinal))
        {
            Inventory.Add(chara, "use", CygnusData.PieceDarkness, 10);
            _showInv = true;
            _invTab = 1;
            OpenCraPiece(CygnusData.PieceDarkness);
        }
        else if (name.Contains("piece-confirm", StringComparison.Ordinal))
        {
            Inventory.Add(chara, "use", CraData.PieceDestruction, 15);
            _showInv = true;
            _invTab = 1;
            OpenCraPiece(CraData.PieceDestruction);
            PickCraPiece(1372177);
        }
        else if (name.Contains("piece", StringComparison.Ordinal))
        {
            Inventory.Add(chara, "use", CraData.PieceDestruction, 15);
            _showInv = true;
            _invTab = 1;
            OpenCraPiece(CraData.PieceDestruction);
        }
        else if (name.Contains("exchanged", StringComparison.Ordinal))
        {
            Inventory.Add(chara, "use", CraData.PieceDestruction, 15);
            CraData.TryExchangePiece(chara, CraData.PieceDestruction, 1372177, _items, new Random(42), out _);
            _showInv = true;
            _invTab = 0;
            InvPlaceFirst();
            int cell = chara.GearBag!.FindIndex(p => p?.ItemId == 1372177);
            if (cell >= 0)
            {
                var rc = InvCell(cell);
                _shot.Hover = (_invPos.X + _invLay.Get("gridX", 28) + rc.X + 12,
                               _invPos.Y + _invLay.Get("gridY", 101) + rc.Y + 12);
            }
        }
        else if (name.Contains("set248", StringComparison.Ordinal))
        {
            chara.Gear ??= new List<EquipPiece>();
            chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Cp" or "Ma" or "Pn" or "Wp" or "Lc");
            foreach (int id in new[] { 1003798, 1042255, 1062166, 1372177 })
                chara.Gear.Add(chara.NewPlainPiece(id));
            var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
            equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
            ShowWindow(HotkeyAction.Equip);
            var box = equip.SlotBoxScreen("hat");
            _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
        }
    }

    private bool _medalShotPosed;

    private void PoseMedalShot()
    {
        if (_medalShotPosed || _shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("medal-", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        _medalShotPosed = true;
        chara.Gear ??= new List<EquipPiece>();
        chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot == "Me");
        if (_screen == Screen.Chars)
        {
            chara.Gear.Add(chara.NewPlainPiece(1142100)); // Maple Lover (medalTag=34)
            return;
        }
        int localMedal = name.Contains("ied", StringComparison.Ordinal) ? 1142922 : 1142100;
        chara.Gear.Add(chara.NewPlainPiece(localMedal));
        if (name.Contains("peer", StringComparison.Ordinal))
        {
            // Spawn a remote teammate wearing a different medal (1142500 / tag 367) via the real AppearanceEvent + RemoteEvent path.
            _names[99] = new NameEvent(99, "mate", 0);
            var peerLook = new AppearanceEvent(99, chara.Skin, chara.Hair, chara.Face, Array.Empty<int>(), new[] { 1142500 });
            _appearances[99] = peerLook;
            SubmitPeerLook(peerLook);
            ApplyRemote(new RemoteEvent(false, 99, _mapSession.Id, _mover.X + 180, _mover.Y, Net.ActStand, 0, false));
            AddLookTextures(chara.Skin, new List<int> { 1142500 }, new List<int>(), chara.Hair, chara.Face, new[] { "stand1" });
        }
        if (name.Contains("ied", StringComparison.Ordinal))
        {
            var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
            equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
            ShowWindow(HotkeyAction.Equip);
            var box = equip.SlotBoxScreen("medal");
            _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
        }
    }

    private void PoseMedalUiShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("medal-book-", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        chara.Gear ??= new List<EquipPiece>();
        chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot == "Me");
        chara.GearBag?.RemoveAll(p => p != null && _items.TryGetValue(p.ItemId, out var d) && d.Slot == "Me");
        // Collected 3 medals: 1142100 equipped, 1142500 in bag, 1142922 discarded (reissuable!); 1140002 uncollected (dimmed).
        chara.CollectedMedals = new List<int> { 1142100, 1142500, 1142922 };
        chara.Gear.Add(chara.NewPlainPiece(1142100));
        Inventory.AddPiece(chara, chara.NewPlainPiece(1142500));
        var win = (MedalWindow)WindowFor(HotkeyAction.Medals)!;
        win.SelectForShot(name.Contains("owned", StringComparison.Ordinal) ? 1142100 : 1142922);
        ShowWindow(HotkeyAction.Medals);
    }

    private void PoseChairBagShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("setup-chairs", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        var chairIds = _items.Values.Where(d => d.Chair).Select(d => d.ItemId).OrderBy(id => id).ToList();
        foreach (int id in chairIds)
            if (Inventory.Count(chara, "setup", id) == 0)
                Inventory.Add(chara, "setup", id, 1);
        _showInv = true;
        _invTab = 3;
        InvPlaceFirst();
        _invBuilt = false;
        RaisePanel(PanelId(Feature.Inventory));
        int hoverCell = chairIds.IndexOf(3010515);
        if (hoverCell >= 0)
        {
            var grid = InvGridRect();
            var c = InvCell(hoverCell);
            _shot.Hover ??= (_invPos.X + grid.X + c.X + c.Width / 2, _invPos.Y + grid.Y + c.Y + c.Height / 2);
        }
    }

    // --shot pose helper for CPB-2 verification screenshots (logs/cpb-2/).
    private void PosePinkBeanP2Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cpb2-", StringComparison.Ordinal)) return;
        if (_mapSession.Id is not (PinkBeanData.BattleMap or PinkBeanData.BanishMap)) return;

        int gy = _mapSession.Id == PinkBeanData.BanishMap ? PinkBeanData.BanishReturnY : PinkBeanData.BattleGroundY;
        _mover.Y = gy;
        if (name == "cpb2-banish-room")
        {
            _mover.X = -980;
            _mover.FacingRight = false;
            SnapCamera();
            return;
        }

        _mover.X = -180;
        _mover.FacingRight = true;
        var hugin = _mobs.FirstOrDefault(kv => kv.Value.Mob == PinkBeanData.HuginMob);
        var munin = _mobs.FirstOrDefault(kv => kv.Value.Mob == PinkBeanData.MuninMob);
        var ariel = _mobs.FirstOrDefault(kv => kv.Value.Mob == PinkBeanData.ArielMob);
        var rex = _mobs.FirstOrDefault(kv => kv.Value.Mob == PinkBeanData.RexMob);

        if (name is "cpb2-hit-left" or "cpb2-hit-right")
        {
            _mover.X = name == "cpb2-hit-left" ? -480 : 480;
            foreach (var (uid, mob) in _mobs)
            {
                int index = Array.IndexOf(PinkBeanData.StatueIds, mob.Mob);
                if (index >= 0)
                    ApplyHit(uid, (index + 1) * 123, mob.MaxHp * (index + 1) / 6, true, 0, 0, false, true);
            }
            foreach (var number in _numbers) number.Update(FloatingNumber.HoldMs / 1000f);
        }
        else if (name == "cpb2-columns-mist")
        {
            if (hugin.Value != null)
            {
                hugin.Value.SetAction("attack2");
                foreach (int cx in new[] { -435, -259, -83 })
                    ApplyAreaWarning(new AreaWarningEvent(hugin.Key, "attack2", cx, gy));
            }
            if (ariel.Value != null)
            {
                ariel.Value.SetAction("attack1");
                foreach (int cx in new[] { 93, 269, 445 })
                    ApplyAreaWarning(new AreaWarningEvent(ariel.Key, "attack1", cx, gy));
            }
            // Advance warnings to mid-animation so beams/feathers clearly render.
            foreach (var w in _areaWarnings) w.Update(1.9f);
            // Tile Ariel 131/4 green poison mist across 100..550.
            for (int i = 0, x = PinkBeanData.ArielMistLeft + 60; x <= PinkBeanData.ArielMistRight - 30; i++, x += 110)
                _clientHazards.Add(new ClientHazard { Uid = 3100 + i, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "vellum_poison", X = x, Y = gy, CurrentY = gy, WarnMs = PinkBeanData.ArielMistDurationMs, ElapsedMs = 500 });
            if (rex.Value != null)
                _bossFlags |= PinkBeanData.FlagReflectRex;
        }
        else if (name == "cpb2-ariel-pull")
        {
            if (ariel.Value != null)
            {
                ariel.Value.SetAction("attack2");
                foreach (int cx in new[] { -475, -187, 5, 293, 485 })
                    ApplyAreaWarning(new AreaWarningEvent(ariel.Key, "attack2", cx, gy));
            }
            if (munin.Value != null)
            {
                munin.Value.SetAction("attack2");
                _bossFlags |= PinkBeanData.FlagReflectMunin;
            }
            foreach (var w in _areaWarnings) w.Update(1.85f);
            StartPull(PinkBeanData.StatueSpawnX, PinkBeanData.ArielPullDurationMs, counterable: true);
        }
        SnapCamera();
    }

    // --shot pose helper for CPB-3 verification screenshots (logs/cpb-3/).
    private void PosePinkBeanP3Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cpb3-", StringComparison.Ordinal)) return;
        if (_mapSession.Id != PinkBeanData.BattleMap) return;

        ClearMobs();
        _clientHazards.Clear();
        int gy = PinkBeanData.BattleGroundY;
        _mover.X = -260;
        _mover.Y = gy;
        _mover.FacingRight = true;

        long maxHp = name == "cpb3-notes-reflect" ? PinkBeanData.BodyPhaseHps[1] : PinkBeanData.BodyPhaseHps[0];
        long hp = (long)(maxHp * (name == "cpb3-notes-reflect" ? 0.65 : 0.72));
        int stage = name == "cpb3-notes-reflect" ? 2 : 1;
        ApplySpawnFull(801, PinkBeanData.BodyMob, PinkBeanData.StatueSpawnX, gy, maxHp, hp, false, name == "cpb3-notes-reflect" ? "attack3" : "attack1", 0);
        ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PinkBeanData.BodyMob, stage, LeftMs: 24 * 60 * 1000, Deaths: 5, BossFlags: name == "cpb3-notes-reflect" ? PinkBeanData.FlagReflectBody : (byte)0), trustEvent: true);

        if (name == "cpb3-notes-reflect")
        {
            // Spawn 6 visible Chaos Mini Beans (8820107) flanking the ground body.
            int[] xs = { -380, -260, -140, 140, 260, 380 };
            for (int i = 0; i < xs.Length; i++)
                ApplySpawnFull(810 + i, PinkBeanData.ChaosMiniBeanMob, xs[i], gy - (i % 2 == 0 ? 40 : 120), PinkBeanData.MiniBeanMaxHp, PinkBeanData.MiniBeanMaxHp, xs[i] < 0, "fly", 0);
            if (_mobs.TryGetValue(801, out var bodyArt))
            {
                bodyArt.Update(0.5f);
                foreach (int cx in new[] { -475, -235, 5, 245, 485 })
                    ApplyAreaWarning(new AreaWarningEvent(801, "attack3", cx, gy));
                // Advance A3 29-frame warning past 1590ms placeholder into the visible notes phase (~2400ms).
                foreach (var w in _areaWarnings) w.Update(2.4f);
            }
        }
        else if (name == "cpb3-body-bar" && _mobs.TryGetValue(801, out var bodyArt))
        {
            bodyArt.Update(0.8f);
        }
        SnapCamera();
    }

    // --shot pose helper for CPB-4 verification screenshots (logs/cpb-4/).
    private void PosePinkBeanP4Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cpb4-", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        chara.Gear ??= new List<EquipPiece>();

        if (name.Contains("pocket-462", StringComparison.Ordinal))
        {
            chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Po" or "Be" or "Ay");
            foreach (int id in new[] { PinkBeanData.PinkHolyCupId, PinkBeanData.GoldenCloverBeltId, PinkBeanData.BlackBeanMarkId })
                chara.Gear.Add(chara.NewPiece(id, _items, new Random(7)));
            var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
            equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
            ShowWindow(HotkeyAction.Equip);
            var box = equip.SlotBoxScreen("pocket");
            _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
        }
        else if (name.Contains("set119", StringComparison.Ordinal))
        {
            chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Cp" or "MaPn" or "Ma" or "Pn");
            foreach (int id in new[] { PinkBeanData.ChaosHatId, PinkBeanData.ChaosSuitId })
                chara.Gear.Add(chara.NewPlainPiece(id));
            var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
            equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
            ShowWindow(HotkeyAction.Equip);
            var box = equip.SlotBoxScreen("hat");
            _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
        }
    }

    // --shot pose helper for T-20261229115117 (logs/T-20261229115117/multi-slots.jpg).
    private void PoseMultiSlotShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("multi-slots", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        chara.Gear ??= new List<EquipPiece>();
        chara.Gear.RemoveAll(p => EquipSlots.SlotOfPiece(p, _items) is "Ri" or "Pe" or "To");
        int[] rings = { 1113072, 1113073, 1113074, 1113075 };
        int[] pendants = { 1122264, 1122265 };
        int[] totems = { ItemData.StarterTotem1, ItemData.StarterTotem2, ItemData.StarterTotem3 };
        foreach (int id in rings.Concat(pendants).Concat(totems))
        {
            var piece = chara.NewPlainPiece(id);
            Inventory.AddPiece(chara, piece);
            Progression.WearPiece(chara, piece.Uid, _items);
        }
        var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
        equip.ApplyTotemOpen(true);
        equip.Pos = new Microsoft.Xna.Framework.Point(520, 140);
        ShowWindow(HotkeyAction.Equip);
        var box = equip.SlotBoxScreen("ring1");
        _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
    }

    // --shot pose helper for CPAP-1 verification screenshots (logs/cpap-1/).
    private void PosePapulatusShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (PosePapulatusP2Shot(name)) return;
        if (!name.StartsWith("cpap1-", StringComparison.Ordinal)) return;
        if (_mapSession.Id == PapulatusData.LobbyMap && name.Contains("lobby", StringComparison.Ordinal))
        {
            if (name.StartsWith("cpap1-lobby-gate", StringComparison.Ordinal))
            {
                var gate = _mapSession.Map.Portals.Single(p => IsPapulatusEntrance(_mapSession.Id, p));
                (_mover.X, _mover.Y) = (gate.X, gate.Y);
                SnapCamera();
                if (name == "cpap1-lobby-gate-entry") ActivatePortal(gate);
                return;
            }
            _mover.X = -60;
            _mover.Y = -544;
            SnapCamera();
            if (name == "cpap1-lobby-entry") OpenTalk(PapulatusData.LobbyNpc, byMouse: true);
            return;
        }
        if (_mapSession.Id != PapulatusData.BattleMap) return;
        if (name.Contains("orb", StringComparison.Ordinal))
        {
            ApplySpawnFull(901, PapulatusData.OrbMob, PapulatusData.OrbSpawnX, PapulatusData.GroundY, PapulatusData.OrbMaxHp, PapulatusData.OrbMaxHp, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.OrbMob, 0, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);
        }
        else if (name.Contains("p1", StringComparison.Ordinal))
        {
            ApplySpawnFull(902, PapulatusData.Phase1Mob, PapulatusData.OrbSpawnX, PapulatusData.GroundY, PapulatusData.Phase1MaxHp, PapulatusData.Phase1MaxHp, false, "stand", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.Phase1Mob, 1, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);
        }
        _mover.X = -220;
        _mover.Y = PapulatusData.GroundY;
        SnapCamera();
    }
}
