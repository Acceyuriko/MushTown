using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Chaos Papulatus (220080300) room mechanism rendering & client state (CPAP-2):
// 6 ceiling cranes, 4 clipped/blocking laser pairs, alarm banner + 6s potion cooldown override, and explosion flash.
public partial class MushTownGame
{
    private PapulatusRoomEvent? _cpapRoom;
    private bool _cpapArtLoaded;
    private Texture2D? _cpapCraneMiddle;
    private UiFramesData? _cpapTweezerIdleBack;
    private UiFramesData? _cpapTweezerHoldFront;
    private UiFramesData? _cpapTweezerHoldBack;
    private readonly Dictionary<int, UiFramesData> _cpapLaserRepeat = new();
    private readonly Dictionary<int, UiFramesData> _cpapLaserBlocked = new();
    private readonly List<string> _cpapExplosionFrames = new();
    private readonly List<string> _cpapCurseIcons = new();
    private readonly List<string> _cpapCurseDigits = new();
    private readonly List<string> _cpapBombLoopFrames = new();
    private readonly List<string> _cpapTpBackFrames = new();
    private readonly List<string> _cpapTpFrontFrames = new();
    private readonly List<string> _cpapTpSpecialFrames = new();
    private int _cpapTpFxMs;
    private byte _lastBombResult;

    internal void TriggerPapulatusTeleportFx() => _cpapTpFxMs = PapulatusData.TeleportFxMs;

    internal PapulatusRoomEvent? PapulatusRoomState => _cpapRoom;

    private int LocalPlayerId => _network.Client?.PlayerId ?? 0;

    internal bool IsGrabbedByPapulatusCrane =>
        _mapSession.Id == PapulatusData.BattleMap
        && _cpapRoom is { CraneHolders: { } holders }
        && Array.IndexOf(holders, LocalPlayerId) >= 0;

    internal bool TryUsePapulatusTimeGate()
    {
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { RouletteLeftMs: > 0 }) return false;
        if (!PapulatusData.IsNearTimeGate(_mover.X, _mover.Y)) return false;
        if (_network.Client is { Connected: true }) _network.SendPapulatusSeal();
        else _mapSession.Local?.TrySealPapulatusSector(_mapSession.Id, 0, _mover.X, _mover.Y);
        return true;
    }

    internal int EffectivePotionCooldownMs(int mapCooldownMs) =>
        _mapSession.Id == PapulatusData.BattleMap && _cpapRoom is { AlarmLeftMs: > 0 }
            ? PapulatusData.AlarmPotionCoolTimeSec * 1000
            : mapCooldownMs;

    private void UpdatePapulatusCraneHold(float dtMs = 0f)
    {
        if (_cpapTpFxMs > 0) _cpapTpFxMs = Math.Max(0, _cpapTpFxMs - (int)dtMs);
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { CraneHolders: { } holders, CraneYs: { } ys }) return;
        int idx = Array.IndexOf(holders, LocalPlayerId);
        if (idx < 0 || idx >= PapulatusData.Cranes.Length) return;
        var spec = PapulatusData.Cranes[idx];
        int offY = idx < ys.Length ? ys[idx] : 0;
        _mover.X = spec.X + PapulatusData.CraneTweezerBaseX;
        _mover.Y = spec.Y + offY + PapulatusData.CraneTweezerBaseY;
        _mover.Vx = 0;
        _mover.Vy = 0;
        _mover.Ground = null;
        _mover.Climb = null;
    }

    private void ApplyPapulatusRoom(PapulatusRoomEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        _cpapRoom = e;
        if (e.BombResult != _lastBombResult)
        {
            _lastBombResult = e.BombResult;
            if (e.BombResult == PapulatusData.BombResultSuccess)
                LogEvent(PapulatusData.BombSuccessMsg);
            else if (e.BombResult == PapulatusData.BombResultFail)
            {
                LogEvent(PapulatusData.BombFailMsg);
                if (!_combat.Death.Dead)
                    _cpapTpFxMs = PapulatusData.TeleportFxMs;
            }
        }
    }

    private void EnsurePapulatusArt()
    {
        if (_cpapArtLoaded) return;
        _cpapArtLoaded = true;
        string midRel = "papulatus/crane_middle/0.png";
        if (File.Exists(Path.Combine(_assetsDir, midRel)))
        {
            LoadTexture(midRel);
            _cpapCraneMiddle = _textures[midRel];
        }
        _cpapTweezerIdleBack = TryLoadPapulatusSeq("crane_tweezer_idle_back.json");
        _cpapTweezerHoldFront = TryLoadPapulatusSeq("crane_tweezer_hold_front.json");
        _cpapTweezerHoldBack = TryLoadPapulatusSeq("crane_tweezer_hold_back.json");
        for (int t = 0; t < 4; t++)
        {
            if (TryLoadPapulatusSeq($"laser_type_{t}_repeat.json") is { } rep) _cpapLaserRepeat[t] = rep;
            if (TryLoadPapulatusSeq($"laser_type_{t}_blocked.json") is { } blk) _cpapLaserBlocked[t] = blk;
        }
        string expMeta = Path.Combine(_assetsDir, "papulatus", "skill_176_41_screen.json");
        if (File.Exists(expMeta))
        {
            var counts = LoadJson<Dictionary<string, int>>(expMeta);
            int n = counts.GetValueOrDefault("screen");
            for (int i = 0; i < n; i++)
            {
                string rel = $"papulatus/skill_176_41_screen/screen/{i}.png";
                if (!File.Exists(Path.Combine(_assetsDir, rel))) break;
                LoadTexture(rel);
                _cpapExplosionFrames.Add(rel);
            }
        }
        string curseMeta = Path.Combine(_assetsDir, "papulatus", "skill_241_3.json");
        if (File.Exists(curseMeta))
        {
            var counts = LoadJson<Dictionary<string, int>>(curseMeta);
            for (int i = 0; i < counts.GetValueOrDefault("affected"); i++)
            {
                string rel = $"papulatus/skill_241_3/affected/{i}.png";
                if (!File.Exists(Path.Combine(_assetsDir, rel))) break;
                LoadTexture(rel);
                _cpapCurseIcons.Add(rel);
            }
            for (int i = 0; i < counts.GetValueOrDefault("num"); i++)
            {
                string rel = $"papulatus/skill_241_3/num/{i}.png";
                if (!File.Exists(Path.Combine(_assetsDir, rel))) break;
                LoadTexture(rel);
                _cpapCurseDigits.Add(rel);
            }
        }
        LoadPapulatusFolderSeq("skill_241_11", "loop", _cpapBombLoopFrames);
        LoadPapulatusFolderSeq("skill_241_4", "back", _cpapTpBackFrames);
        LoadPapulatusFolderSeq("skill_241_4", "front", _cpapTpFrontFrames);
        LoadPapulatusFolderSeq("skill_241_4", "special", _cpapTpSpecialFrames);
    }

    private void LoadPapulatusFolderSeq(string skillFolder, string sub, List<string> target)
    {
        string meta = Path.Combine(_assetsDir, "papulatus", $"{skillFolder}.json");
        if (!File.Exists(meta)) return;
        var counts = LoadJson<Dictionary<string, int>>(meta);
        for (int i = 0; i < counts.GetValueOrDefault(sub); i++)
        {
            string rel = $"papulatus/{skillFolder}/{sub}/{i}.png";
            if (!File.Exists(Path.Combine(_assetsDir, rel))) break;
            LoadTexture(rel);
            target.Add(rel);
        }
    }

    private UiFramesData? TryLoadPapulatusSeq(string fileName)
    {
        string path = Path.Combine(_assetsDir, "papulatus", fileName);
        if (!File.Exists(path)) return null;
        var seq = LoadJson<UiFramesData>(path);
        foreach (var f in seq.Frames) LoadTexture(f.Image);
        return seq.Frames.Count > 0 ? seq : null;
    }

    private void DrawPapulatusMechanisms()
    {
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { } room) return;
        EnsurePapulatusArt();
        int ms = (int)TimeMs;

        // 1. Six ceiling cranes (repeating middle rod + idle/hold tweezer layers)
        for (int i = 0; i < PapulatusData.Cranes.Length; i++)
        {
            var spec = PapulatusData.Cranes[i];
            int offY = i < room.CraneYs.Length ? room.CraneYs[i] : 0;
            bool holding = i < room.CraneHolders.Length && room.CraneHolders[i] >= 0;
            int baseX = spec.X + PapulatusData.CraneTweezerBaseX;
            int headY = spec.Y + offY + PapulatusData.CraneTweezerBaseY;

            if (_cpapCraneMiddle != null && offY > 0)
            {
                int rodH = Math.Max(1, _cpapCraneMiddle.Height);
                int rodX = baseX - _cpapCraneMiddle.Width / 2 - _camera.X;
                for (int ry = spec.Y; ry < headY; ry += rodH)
                {
                    int drawH = Math.Min(rodH, headY - ry);
                    _spriteBatch.Draw(_cpapCraneMiddle, new Rectangle(rodX, ry - _camera.Y + ShakeY, _cpapCraneMiddle.Width, drawH),
                        new Rectangle(0, 0, _cpapCraneMiddle.Width, drawH), Color.White);
                }
            }
            if (holding)
            {
                if (_cpapTweezerHoldBack != null) DrawFrameAt(_cpapTweezerHoldBack, baseX, headY, ms);
                if (_cpapTweezerHoldFront != null) DrawFrameAt(_cpapTweezerHoldFront, baseX, headY, ms);
            }
            else if (_cpapTweezerIdleBack != null)
            {
                DrawFrameAt(_cpapTweezerIdleBack, baseX, headY, ms);
            }
        }

        // 2. Active paired lasers (clipped at blocking player + blocked spark)
        if (room.LaserPair >= 0 && room.LaserPair < PapulatusData.LaserPairs.Length)
        {
            var pair = PapulatusData.LaserPairs[room.LaserPair];
            DrawLaserRay(PapulatusData.LaserObjs[pair.Obj0], room.LaserAngle0, room.LaserLen0, room.LaserBlock0 >= 0, typeIdx: 0, ms);
            DrawLaserRay(PapulatusData.LaserObjs[pair.Obj1], room.LaserAngle1, room.LaserLen1, room.LaserBlock1 >= 0, typeIdx: 1, ms);
        }

        // 3. Crossing explosion full-screen 23-frame effect (alarm countdown banner draws in HudBar.DrawPapulatusHud)
        if (room.ExplosionMs > 0)
        {
            float alpha = Math.Clamp(room.ExplosionMs / 1500f, 0f, 1f) * 0.35f;
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, GameWidth, GameHeight), new Color(255, 240, 200) * alpha);
            if (_cpapExplosionFrames.Count > 0)
            {
                float progress = Math.Clamp(1f - room.ExplosionMs / 1500f, 0f, 0.9999f);
                int fi = (int)(progress * _cpapExplosionFrames.Count);
                var tex = _textures[_cpapExplosionFrames[fi]];
                _spriteBatch.Draw(tex, new Rectangle(0, 0, GameWidth, GameHeight), Color.White);
            }
        }

        // 4. Dual-timer curse overhead clock & digit sprites (skill_241_3)
        if (_cpapCurseIcons.Count > 0)
        {
            if (room.BossCurseMs > 0)
            {
                var bossArt = _mobs.Values.FirstOrDefault(m => m.Mob == PapulatusData.Phase1Mob);
                if (bossArt != null)
                    DrawPapulatusCurseClock((int)bossArt.X, (int)bossArt.Y - 260, (room.BossCurseMs + 999) / 1000, ms);
            }
            if (room.CursePlayerIds != null && room.CursePlayerMs != null)
            {
                int myIdx = Array.IndexOf(room.CursePlayerIds, LocalPlayerId);
                if (myIdx >= 0 && myIdx < room.CursePlayerMs.Length && room.CursePlayerMs[myIdx] > 0)
                    DrawPapulatusCurseClock((int)_mover.X, (int)_mover.Y - 125, (room.CursePlayerMs[myIdx] + 999) / 1000, ms);
            }
        }

        // 5. P2 Bomb DPS check loop (skill_241_11) and fail teleport burst (skill_241_4)
        if (room.BombLeftMs > 0 && _cpapBombLoopFrames.Count > 0)
        {
            var tex = _textures[_cpapBombLoopFrames[(ms / 90) % _cpapBombLoopFrames.Count]];
            _spriteBatch.Draw(tex, new Vector2(_mover.X - _camera.X - tex.Width / 2f, _mover.Y - _camera.Y + ShakeY - tex.Height + 18), Color.White);
        }
        if (_cpapTpFxMs > 0)
        {
            float p = Math.Clamp(1f - _cpapTpFxMs / (float)PapulatusData.TeleportFxMs, 0f, 0.9999f);
            DrawPapulatusCenteredSeq(_cpapTpBackFrames, p, (int)_mover.X, (int)_mover.Y - 40);
            DrawPapulatusCenteredSeq(_cpapTpFrontFrames, p, (int)_mover.X, (int)_mover.Y - 40);
            DrawPapulatusCenteredSeq(_cpapTpSpecialFrames, p, (int)_mover.X, (int)_mover.Y - 60);
        }
    }

    private void DrawPapulatusCenteredSeq(List<string> frames, float progress, int wx, int wy)
    {
        if (frames.Count == 0) return;
        var tex = _textures[frames[(int)(progress * frames.Count)]];
        _spriteBatch.Draw(tex, new Vector2(wx - _camera.X - tex.Width / 2f, wy - _camera.Y + ShakeY - tex.Height / 2f), Color.White);
    }

    private void DrawPapulatusCurseClock(int worldX, int worldY, int seconds, int ms)
    {
        var icon = _textures[_cpapCurseIcons[(ms / 180) % _cpapCurseIcons.Count]];
        int sx = worldX - _camera.X;
        int sy = worldY - _camera.Y + ShakeY;
        _spriteBatch.Draw(icon, new Vector2(sx - icon.Width / 2f, sy - icon.Height / 2f), Color.White);
        if (_cpapCurseDigits.Count < 10) return;
        string digits = Math.Max(0, seconds).ToString();
        int totalW = digits.Sum(ch => _textures[_cpapCurseDigits[ch - '0']].Width);
        int dx = sx - totalW / 2;
        foreach (char ch in digits)
        {
            var d = _textures[_cpapCurseDigits[ch - '0']];
            _spriteBatch.Draw(d, new Vector2(dx, sy + icon.Height / 2f - d.Height / 2f), Color.White);
            dx += d.Width;
        }
    }

    private void DrawLaserRay(PapulatusData.LaserObjSpec obj, float angleDeg, float len, bool blocked, int typeIdx, int ms)
    {
        float rad = angleDeg * MathF.PI / 180f;
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        float startX = obj.X + PapulatusData.LaserLtX * cos - _camera.X;
        float startY = obj.Y + PapulatusData.LaserLtX * sin - _camera.Y + ShakeY;
        float drawLen = Math.Max(4f, len - PapulatusData.LaserLtX);
        Color beamTint = typeIdx == 0 ? new Color(255, 70, 95, 215) : new Color(75, 165, 255, 215);

        if (_cpapLaserRepeat.TryGetValue(typeIdx, out var rep) && rep.Frames.Count > 0)
        {
            var tex = _textures[rep.Frames[(ms / 80) % rep.Frames.Count].Image];
            _spriteBatch.Draw(tex, new Vector2(startX, startY), null, Color.White, rad,
                new Vector2(0, tex.Height / 2f), new Vector2(drawLen / Math.Max(1f, tex.Width), 1f), SpriteEffects.None, 0f);
        }
        else
        {
            _spriteBatch.Draw(_pixel, new Vector2(startX, startY), null, beamTint, rad,
                new Vector2(0, 0.5f), new Vector2(drawLen, 12f), SpriteEffects.None, 0f);
        }

        if (blocked && _cpapLaserBlocked.TryGetValue(typeIdx, out var blk) && blk.Frames.Count > 0)
        {
            int bx = (int)(obj.X + len * cos);
            int by = (int)(obj.Y + len * sin);
            DrawFrameAt(blk, bx, by, ms);
        }
    }

    private bool PosePapulatusP2Shot(string name)
    {
        if (!name.StartsWith("cpap2-", StringComparison.Ordinal)
            && !name.StartsWith("cpap3-", StringComparison.Ordinal)
            && !name.StartsWith("cpap4-", StringComparison.Ordinal)
            && !name.StartsWith("cpap5-", StringComparison.Ordinal)) return false;
        if (_mapSession.Id != PapulatusData.BattleMap) return false;
        if (name.Contains("p2", StringComparison.Ordinal))
        {
            ApplySpawnFull(930, PapulatusData.Phase2Mob, 80, -30, PapulatusData.Phase2MaxHp, PapulatusData.Phase2MaxHp * 3 / 4, false, "fly", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.Phase2Mob, 2, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);
            ApplySpawnFull(931, PapulatusData.MirrorImageMob, -360, -80, 100_000_000L, 100_000_000L, true, "fly", 0);
            ApplySpawnFull(932, PapulatusData.MirrorImageMob, -160, -140, 100_000_000L, 100_000_000L, true, "fly", 0);
            ApplySpawnFull(933, PapulatusData.MirrorImageMob, 280, -90, 100_000_000L, 100_000_000L, false, "fly", 0);
            ApplySpawnFull(934, PapulatusData.MirrorImageMob, 420, -20, 100_000_000L, 100_000_000L, false, "fly", 0);
            _mover.X = -260;
            _mover.Y = PapulatusData.GroundY;
            _clientHazards.Add(new ClientHazard { Uid = 7001, Map = _mapSession.Id, Kind = Net.HazardOrb, ArtKey = PapulatusData.ClockworkOrbArt, X = -40, Y = PapulatusData.GroundY - 36, TargetX = -700, FallSpeed = PapulatusData.P2OrbSpeedPxPerSec, ElapsedMs = 420 });
            _clientHazards.Add(new ClientHazard { Uid = 7002, Map = _mapSession.Id, Kind = Net.HazardOrb, ArtKey = PapulatusData.ClockworkOrbArt, X = 190, Y = PapulatusData.GroundY - 52, TargetX = -650, FallSpeed = PapulatusData.P2OrbSpeedPxPerSec, ElapsedMs = 800 });
            _cpapRoom = new PapulatusRoomEvent(
                _mapSession.Id,
                new short[] { 60, 120, 40, 90, 140, 80 },
                new[] { -1, -1, -1, -1, -1, -1 },
                LaserPair: -1,
                LaserAngle0: 0f, LaserAngle1: 0f,
                LaserLen0: 0f, LaserLen1: 0f,
                LaserBlock0: -1, LaserBlock1: -1,
                AlarmLeftMs: 0,
                ExplosionMs: 0,
                BombLeftMs: 3_200,
                BombResult: PapulatusData.BombResultNone);
            SnapCamera();
            return true;
        }
        if (name.Contains("roulette", StringComparison.Ordinal))
        {
            ApplySpawnFull(902, PapulatusData.Phase1Mob, PapulatusData.OrbSpawnX, PapulatusData.GroundY, PapulatusData.Phase1MaxHp, PapulatusData.Phase1MaxHp / 5, false, "sleep", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.Phase1Mob, 1, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);
            ApplySpawnFull(920, PapulatusData.LowDarkstarMob, -520, PapulatusData.GroundY, 100_000_000L, 100_000_000L, true, "stand", 0);
            ApplySpawnFull(921, PapulatusData.LowDarkstarMob, 240, PapulatusData.GroundY, 100_000_000L, 100_000_000L, false, "stand", 0);
            ApplySpawnFull(922, PapulatusData.HighDarkstarMob, -360, 46, 200_000_000L, 200_000_000L, true, "stand", 0);
            _mover.X = PapulatusData.TimeGateX;
            _mover.Y = PapulatusData.TimeGateY;
            _cpapRoom = new PapulatusRoomEvent(
                _mapSession.Id,
                new short[] { 110, 180, 90, 60, 130, 150 },
                new[] { -1, -1, -1, -1, -1, -1 },
                LaserPair: -1,
                LaserAngle0: 0f, LaserAngle1: 0f,
                LaserLen0: 0f, LaserLen1: 0f,
                LaserBlock0: -1, LaserBlock1: -1,
                AlarmLeftMs: 0,
                ExplosionMs: 0,
                RouletteLeftMs: 45_000,
                RouletteMinutes: 150,
                RouletteSealedMask: 0b00_1001,
                RoulettePcts: new byte[] { 100, 10, 1, 0, 100, 1 });
            SnapCamera();
            return true;
        }
        ApplySpawnFull(902, PapulatusData.Phase1Mob, PapulatusData.OrbSpawnX, PapulatusData.GroundY, PapulatusData.Phase1MaxHp, PapulatusData.Phase1MaxHp, false, "stand", 0);
        ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.Phase1Mob, 1, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);

        if (name.Contains("laser", StringComparison.Ordinal))
        {
            _mover.X = -260;
            _mover.Y = PapulatusData.GroundY;
            var obj0 = PapulatusData.LaserObjs[PapulatusData.LaserPairs[2].Obj0];
            var clip0 = PapulatusData.LaserRayClip(obj0, 0f, new List<(int, float, float)> { (0, _mover.X, _mover.Y) });
            _cpapRoom = new PapulatusRoomEvent(
                _mapSession.Id,
                new short[] { 190, 260, 120, 90, 160, 210 },
                new[] { -1, -1, -1, -1, -1, -1 },
                LaserPair: 2,
                LaserAngle0: 0f,
                LaserAngle1: 215f,
                LaserLen0: clip0.EndLen,
                LaserLen1: PapulatusData.LaserRbX,
                LaserBlock0: clip0.BlockerId,
                LaserBlock1: -1,
                AlarmLeftMs: 0,
                ExplosionMs: 0);
        }
        else if (name.Contains("alarm", StringComparison.Ordinal))
        {
            _mover.X = -180;
            _mover.Y = PapulatusData.GroundY;
            _cpapRoom = new PapulatusRoomEvent(
                _mapSession.Id,
                new short[] { 250, 310, 190, 150, 220, 280 },
                new[] { -1, -1, -1, -1, -1, -1 },
                LaserPair: -1,
                LaserAngle0: 0f, LaserAngle1: 0f,
                LaserLen0: 0f, LaserLen1: 0f,
                LaserBlock0: -1, LaserBlock1: -1,
                AlarmLeftMs: 24_000,
                ExplosionMs: 0);
            _clientHazards.Add(new ClientHazard { Uid = 6001, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_60", X = -360, Y = PapulatusData.GroundY, CurrentY = -60, FallSpeed = 320f, ElapsedMs = 1100 });
            _clientHazards.Add(new ClientHazard { Uid = 6002, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_61", X = 180, Y = PapulatusData.GroundY, CurrentY = -120, FallSpeed = 320f, ElapsedMs = 950 });
            _clientHazards.Add(new ClientHazard { Uid = 6003, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_60", X = 420, Y = PapulatusData.GroundY, CurrentY = 20, FallSpeed = 320f, ElapsedMs = 1350 });
        }
        else if (name.Contains("p1-skills", StringComparison.Ordinal))
        {
            _mover.X = -180;
            _mover.Y = PapulatusData.GroundY;
            foreach (int cx in new[] { -600, -200, 200, 600 })
                ApplyAreaWarning(new AreaWarningEvent(902, "attack1", cx, PapulatusData.GroundY));
            ApplySpawnFull(910, PapulatusData.CrackInTimeMob, -562, PapulatusData.GroundY, 1_000_000_000L, 1_000_000_000L, false, "stand", 0);
            ApplySpawnFull(911, PapulatusData.CrackInTimeMob, 662, PapulatusData.GroundY, 1_000_000_000L, 1_000_000_000L, false, "stand", 0);
            ApplySpawnFull(912, PapulatusData.CurseTimerMobA, -340, PapulatusData.GroundY, 1_079_850L, 1_079_850L, false, "stand", 0);
            ApplySpawnFull(913, PapulatusData.CurseTimerMobB, 340, PapulatusData.GroundY, 8_098_875L, 8_098_875L, false, "stand", 0);
            _cpapRoom = new PapulatusRoomEvent(
                _mapSession.Id,
                new short[6],
                new[] { -1, -1, -1, -1, -1, -1 },
                LaserPair: -1,
                LaserAngle0: 0f, LaserAngle1: 0f,
                LaserLen0: 0f, LaserLen1: 0f,
                LaserBlock0: -1, LaserBlock1: -1,
                AlarmLeftMs: 0,
                ExplosionMs: 0,
                BossCurseMs: 24_000,
                CurseKind: PapulatusData.CurseSeal,
                CursePlayerIds: new[] { 0 },
                CursePlayerMs: new[] { 12_000 });
        }
        SnapCamera();
        return true;
    }

    // --shot pose helper for CPAP-6 (logs/cpap-6/cpap6-mark.jpg): wear 1022277 + 1162025 + 1132272 and hover eye_acc for Set 462 3-piece tooltip.
    private void PosePapulatusMarkShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("cpap6-mark", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        chara.Gear ??= new List<EquipPiece>();
        chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Po" or "Be" or "Ay");
        foreach (int id in new[] { PapulatusData.PapulatusMarkId, PinkBeanData.PinkHolyCupId, PinkBeanData.GoldenCloverBeltId })
            chara.Gear.Add(chara.NewPiece(id, _items, new Random(7)));
        var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
        equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
        ShowWindow(HotkeyAction.Equip);
        var box = equip.SlotBoxScreen("eye_acc");
        _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
    }
}
