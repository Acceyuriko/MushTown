using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Chaos Papulatus (220080300) room mechanism rendering & client state (CPAP-2):
// 6 ceiling cranes, 4 clipped/blocking laser pairs, alarm banner + 6s potion cooldown override, and explosion flash.
public partial class MushTownGame
{
    private PapulatusRoomEvent? _cpapRoom;
    private const string CraneMiddle = "papulatus/crane_middle/0.png";
    private string[]? _cpapImages;
    private Dictionary<string, UiFrame> _cpapClock = null!;
    private UiFramesData _cpapGateOpen = null!;
    private UiFramesData _cpapGateBlocked = null!;
    private UiFramesData? _cpapTweezerIdleBack;
    private UiFramesData? _cpapTweezerHoldFront;
    private UiFramesData? _cpapTweezerHoldBack;
    private readonly int[] _cpapHoldAt = new int[PapulatusData.Cranes.Length];
    private readonly Dictionary<(int type, string part), UiFramesData> _cpapLasers = new();
    private PapulatusRoomEvent? _cpapClosingLaser;
    private int _cpapLaserAt;
    private readonly int[] _cpapBlockedAt = new int[2];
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

    private (int X, int Y)? PapulatusHeldFeet(int id)
    {
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { } room) return null;
        int i = Array.IndexOf(room.CraneHolders, id);
        return i < 0 ? null : PapulatusData.Cranes[i].HeldFeet(room.CraneYs[i]);
    }

    internal bool IsGrabbedByPapulatusCrane => !_combat.Death.Dead && PapulatusHeldFeet(LocalPlayerId) != null;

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
        if (_cpapClosingLaser != null && TimeMs - _cpapLaserAt >= _cpapLasers[(0, "deactivate")].Frames.Sum(f => f.Delay))
            _cpapClosingLaser = null;
        if (_cpapTpFxMs > 0) _cpapTpFxMs = Math.Max(0, _cpapTpFxMs - (int)dtMs);
        if (_combat.Death.Dead || PapulatusHeldFeet(LocalPlayerId) is not { } feet) return;
        (_mover.X, _mover.Y) = feet;
        _mover.Vx = 0;
        _mover.Vy = 0;
        _mover.Ground = null;
        _mover.Climb = null;
    }

    private void ClearPapulatusRoom()
    {
        _cpapRoom = null;
        _cpapClosingLaser = null;
        _lastBombResult = 0;
        _cpapTpFxMs = 0;
    }

    private void ApplyPapulatusRoom(PapulatusRoomEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        int now = (int)TimeMs;
        for (int i = 0; i < e.CraneHolders.Length; i++)
            if (e.CraneHolders[i] >= 0 && (_cpapRoom is not { } previous || previous.CraneHolders[i] != e.CraneHolders[i]))
                _cpapHoldAt[i] = now;
        if (_cpapRoom?.LaserPair != e.LaserPair)
        {
            _cpapClosingLaser = e.LaserPair < 0 && _cpapRoom is { LaserPair: >= 0 } old ? old : null;
            _cpapLaserAt = now;
        }
        if (_cpapRoom?.LaserBlock0 != e.LaserBlock0) _cpapBlockedAt[0] = now;
        if (_cpapRoom?.LaserBlock1 != e.LaserBlock1) _cpapBlockedAt[1] = now;
        _cpapRoom = e;
        UpdatePapulatusCraneHold();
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

    internal string[] PapulatusImages()
    {
        if (_cpapImages != null) return _cpapImages;
        var paths = new List<string> { CraneMiddle };
        UiFramesData Sequence(string key)
        {
            var seq = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "papulatus", $"{key}.json"));
            paths.AddRange(seq.Frames.Select(f => f.Image));
            return seq;
        }

        _cpapClock = LoadJson<Dictionary<string, UiFrame>>(Path.Combine(_assetsDir, "papulatus", "clock.json"));
        paths.AddRange(_cpapClock.Values.Select(f => f.Image));
        _cpapGateOpen = Sequence("gate_1");
        _cpapGateBlocked = Sequence("gate_2");
        _cpapTweezerIdleBack = Sequence("crane_tweezer_idle_back");
        _cpapTweezerHoldFront = Sequence("crane_tweezer_hold_front");
        _cpapTweezerHoldBack = Sequence("crane_tweezer_hold_back");
        for (int t = 0; t < 2; t++)
            foreach (string part in new[] { "activate", "repeat_back", "repeat", "repeat_front", "deactivate", "blocked" })
                _cpapLasers[(t, part)] = Sequence($"laser_type_{t}_{part}");

        void Folder(string key, params (string sub, List<string> frames)[] groups)
        {
            var counts = LoadJson<Dictionary<string, int>>(Path.Combine(_assetsDir, "papulatus", $"{key}.json"));
            foreach (var (sub, frames) in groups)
            {
                for (int i = 0; i < counts[sub]; i++)
                    frames.Add($"papulatus/{key}/{sub}/{i}.png");
                paths.AddRange(frames);
            }
        }

        Folder("skill_176_41_screen", ("screen", _cpapExplosionFrames));
        Folder("skill_241_3", ("affected", _cpapCurseIcons), ("num", _cpapCurseDigits));
        Folder("skill_241_11", ("loop", _cpapBombLoopFrames));
        Folder("skill_241_4", ("back", _cpapTpBackFrames), ("front", _cpapTpFrontFrames), ("special", _cpapTpSpecialFrames));
        return _cpapImages = paths.Distinct().ToArray();
    }

    // Hold closes once, then repeats from WZ repeatFrame=7. A negative repeat stops at the end.
    internal static UiFrame? PapulatusFrame(UiFramesData seq, int ms, int repeat)
    {
        int total = seq.Frames.Sum(f => f.Delay);
        if (ms >= total)
        {
            if (repeat < 0) return null;
            int intro = seq.Frames.Take(repeat).Sum(f => f.Delay);
            ms = intro + (ms - intro) % (total - intro);
        }
        foreach (var frame in seq.Frames)
        {
            if (ms < frame.Delay) return frame;
            ms -= frame.Delay;
        }
        return null;
    }

    private PapulatusRoomEvent? PapulatusRoulette =>
        _mapSession.Id == PapulatusData.BattleMap && _cpapRoom is { RouletteLeftMs: > 0, RoulettePcts.Length: PapulatusData.RouletteSectorCount }
            ? _cpapRoom : null;

    private void DrawClockPart(string key, int x, int y, float angle = 0)
    {
        var f = _cpapClock[key];
        _spriteBatch.Draw(_textures[f.Image], new Vector2(x, y), null, Color.White, angle, new Vector2(f.Ox, f.Oy), 1f, SpriteEffects.None, 0);
    }

    internal static (float Hour, float Minute) PapulatusAngles(int minutes) =>
        (MathF.Tau * minutes / PapulatusData.RouletteTotalMinutes, MathF.Tau * (minutes % 60) / 60);

    private void DrawPapulatusClock(PapulatusRoomEvent room)
    {
        // Align the identical base on heal/backgrnd (row 277) with map clock/0 (Y = -10).
        int x = PapulatusData.ClockAnchorX + Layout.PapulatusClock.X - _camera.X;
        int y = PapulatusData.ClockAnchorY + Layout.PapulatusClock.Y - _camera.Y;
        // The layer origins are relative to backgrnd. The centre of layer:cover is the hand pivot.
        var cover = _cpapClock["heal/layer:cover"];
        var cap = _textures[cover.Image];
        int cx = x - cover.Ox + cap.Width / 2, cy = y - cover.Oy + cap.Height / 2;
        DrawClockPart("heal/backgrnd", x, y);
        int sec = (room.RouletteLeftMs + 999) / 1000;
        var d = Layout.PapulatusHealDigits;
        DrawClockPart($"heal/num/{sec / 10}", x + d[0], y + d[2]);
        DrawClockPart($"heal/num/{sec % 10}", x + d[1], y + d[2]);
        int active = PapulatusData.RouletteSectorOf(room.RouletteMinutes);
        for (int i = 0; i < PapulatusData.RouletteSectorCount; i++)
        {
            bool blocked = (room.RouletteSealedMask & (1 << i)) != 0;
            string key = blocked ? "blocked" : Array.IndexOf(PapulatusData.RouletteHealPool, room.RoulettePcts![i]).ToString();
            DrawClockPart($"heal/timeArea/{i}/{key}", cx, cy);
        }
        DrawClockPart($"heal/timeArea/{active}/focused", cx, cy);
        DrawClockPart("heal/layer:sec", x, y);
        DrawClockPart("heal/layer:gradation", x, y);
        var (hour, minute) = PapulatusAngles(room.RouletteMinutes);
        DrawClockPart("heal/hand/min", cx, cy, minute);
        DrawClockPart("heal/hand/hour", cx, cy, hour);
        DrawClockPart("heal/layer:cover", x, y);
    }

    internal UiFrame? PapulatusGateFrame()
    {
        if (PapulatusRoulette is not { } room) return null;
        // Only show the up arrow when the sector under the red hand can still be sealed.
        int sector = PapulatusData.RouletteSectorOf(room.RouletteMinutes);
        var gate = (room.RouletteSealedMask & (1 << sector)) == 0 ? _cpapGateOpen : _cpapGateBlocked;
        return PapulatusFrame(gate, (int)TimeMs, 0);
    }

    private void DrawPapulatusCranes(bool front)
    {
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { } room) return;
        for (int i = 0; i < PapulatusData.Cranes.Length; i++)
        {
            var spec = PapulatusData.Cranes[i];
            var (x, y) = spec.Head(room.CraneYs[i]);
            if (!front)
            {
                var middle = _textures[CraneMiddle];
                int rodX = x - middle.Width / 2 - _camera.X;
                for (int ry = spec.Y; ry < y; ry += middle.Height)
                {
                    int drawH = Math.Min(middle.Height, y - ry);
                    _spriteBatch.Draw(middle, new Rectangle(rodX, ry - _camera.Y, middle.Width, drawH),
                        new Rectangle(0, 0, middle.Width, drawH), Color.White);
                }
            }
            if (room.CraneHolders[i] >= 0)
            {
                var seq = front ? _cpapTweezerHoldFront : _cpapTweezerHoldBack;
                var frame = PapulatusFrame(seq!, (int)TimeMs - _cpapHoldAt[i], 7)!;
                DrawTexture(frame.Image, x - frame.Ox, y - frame.Oy, false);
            }
            else if (!front)
                DrawFrameAt(_cpapTweezerIdleBack!, x, y, (int)TimeMs);
        }
    }

    private void DrawPapulatusMechanisms()
    {
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { } room) return;
        int ms = (int)TimeMs;
        var laser = _cpapClosingLaser ?? room;
        if (laser.LaserPair >= 0)
        {
            var pair = PapulatusData.LaserPairs[laser.LaserPair];
            DrawLaserRay(PapulatusData.LaserObjs[pair.Obj0], laser.LaserAngle0, laser.LaserLen0, laser.LaserBlock0 >= 0, 0, ms);
            DrawLaserRay(PapulatusData.LaserObjs[pair.Obj1], laser.LaserAngle1, laser.LaserLen1, laser.LaserBlock1 >= 0, 1, ms);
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

    private void DrawLaserRay(PapulatusData.LaserObjSpec obj, float angleDeg, float len, bool blocked, int type, int ms)
    {
        float rad = angleDeg * MathF.PI / 180f;
        var origin = new Vector2(obj.X - _camera.X, obj.Y - _camera.Y);
        int age = ms - _cpapLaserAt;
        void DrawPart(string key, int elapsed, bool loop, bool beam, Vector2 at)
        {
            var seq = _cpapLasers[(type, key)];
            if (PapulatusFrame(seq, elapsed, loop ? 0 : -1) is not { } frame) return;
            var tex = _textures[frame.Image];
            var pivot = new Vector2(frame.Ox - seq.OffX, frame.Oy - seq.OffY);
            int width = beam ? Math.Min(tex.Width, (int)Math.Round(pivot.X + len)) : tex.Width;
            _spriteBatch.Draw(tex, at, new Rectangle(0, 0, width, tex.Height), Color.White, rad, pivot, 1f, SpriteEffects.None, 0f);
        }

        if (_cpapClosingLaser != null)
        {
            DrawPart("deactivate", age, false, true, origin);
            return;
        }
        int activateMs = _cpapLasers[(type, "activate")].Frames.Sum(f => f.Delay);
        if (age < activateMs)
            DrawPart("activate", age, false, true, origin);
        else
        {
            int repeat = age - activateMs;
            DrawPart("repeat_back", repeat, true, false, origin);
            DrawPart("repeat", repeat, true, true, origin);
            DrawPart("repeat_front", repeat, true, false, origin);
        }
        if (blocked)
        {
            var segment = PapulatusData.LaserWorldSegment(obj, angleDeg, len);
            DrawPart("blocked", ms - _cpapBlockedAt[type], true, false, new Vector2(segment.EndX - _camera.X, segment.EndY - _camera.Y));
        }
    }

    private bool PosePapulatusP2Shot(string name)
    {
        if (!name.StartsWith("cpap2-", StringComparison.Ordinal)
            && !name.StartsWith("cpap3-", StringComparison.Ordinal)
            && !name.StartsWith("cpap4-", StringComparison.Ordinal)
            && !name.StartsWith("cpap5-", StringComparison.Ordinal)) return false;
        if (_mapSession.Id != PapulatusData.BattleMap) return false;
        if (name.StartsWith("cpap3-balls", StringComparison.Ordinal))
        {
            _mover.X = -420;
            _mover.Y = PapulatusData.GroundY;
            int x = -290;
            foreach (int id in PapulatusData.ConsumeItemIds)
            {
                ApplyDropSpawn(id, x, _mover.Y, x, _mover.Y, "use", DropKind.Item, id, 1, 0, animate: false);
                x += 72;
            }
            SnapCamera();
            return true;
        }
        if (name.Contains("alarm", StringComparison.Ordinal))
        {
            bool phase2 = name.Contains("-p2", StringComparison.Ordinal);
            bool finish = name.Contains("finish", StringComparison.Ordinal);
            int mob = phase2 ? PapulatusData.Phase2Mob : PapulatusData.Phase1Mob;
            long hp = phase2 ? PapulatusData.Phase2MaxHp : PapulatusData.Phase1MaxHp;
            ApplySpawnFull(902, mob, phase2 ? 80 : 0, phase2 ? -30 : PapulatusData.GroundY, hp, hp, false,
                PapulatusData.AlarmAction(mob, finish), finish ? 600 : 6000);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, mob, phase2 ? 2 : 1, LeftMs: PapulatusData.TimeLimitMs,
                Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);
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
                AlarmLeftMs: finish ? 0 : 24_000,
                ExplosionMs: 0);
            SnapCamera();
            if (finish) return true;
            _clientHazards.Add(new ClientHazard { Uid = 6001, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_60", X = -360, Y = PapulatusData.GroundY, CurrentY = -60, FallSpeed = 320f, ElapsedMs = 1100 });
            _clientHazards.Add(new ClientHazard { Uid = 6002, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_61", X = 180, Y = PapulatusData.GroundY, CurrentY = -120, FallSpeed = 320f, ElapsedMs = 950 });
            _clientHazards.Add(new ClientHazard { Uid = 6003, Map = _mapSession.Id, Kind = Net.HazardAtom, ArtKey = "atom_60", X = 420, Y = PapulatusData.GroundY, CurrentY = 20, FallSpeed = 320f, ElapsedMs = 1350 });
            return true;
        }
        if (name.Contains("-p2", StringComparison.Ordinal))
        {
            ApplySpawnFull(930, PapulatusData.Phase2Mob, 80, -30, PapulatusData.Phase2MaxHp, PapulatusData.Phase2MaxHp * 3 / 4, false, "fly", 0);
            ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.Phase2Mob, 2, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);
            ApplySpawnFull(931, PapulatusData.MirrorImageMob, -360, -80, 100_000_000L, 100_000_000L, true, "fly", 0);
            ApplySpawnFull(932, PapulatusData.MirrorImageMob, -160, -140, 100_000_000L, 100_000_000L, true, "fly", 0);
            ApplySpawnFull(933, PapulatusData.MirrorImageMob, 280, -90, 100_000_000L, 100_000_000L, false, "fly", 0);
            ApplySpawnFull(934, PapulatusData.MirrorImageMob, 420, -20, 100_000_000L, 100_000_000L, false, "fly", 0);
            _cpapLaserAt = name.Contains("activate", StringComparison.Ordinal) ? -200 : -600;
            _mover.X = name.Contains("pair", StringComparison.Ordinal) ? 30 : -260;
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
            int darkstarUid = 920;
            foreach (var (id, x, y) in PapulatusData.DarkstarSpawns)
            {
                long hp = LoadMob(id).MaxHp;
                ApplySpawnFull(darkstarUid++, id, x, y, hp, hp, x < 0, "stand", 0);
            }
            bool outset = name.Contains("open", StringComparison.Ordinal);
            bool sealedSector = name.Contains("sealed", StringComparison.Ordinal);
            bool right = name.Contains("right", StringComparison.Ordinal);
            (_mover.X, _mover.Y) = outset ? (0, PapulatusData.GroundY) : right ? (325, -8) : (PapulatusData.TimeGateX, PapulatusData.TimeGateY);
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
                RouletteLeftMs: outset ? 60_000 : sealedSector ? 7_000 : 45_000,
                RouletteMinutes: outset ? (short)0 : (short)150,
                RouletteSealedMask: outset ? (byte)0 : sealedSector ? (byte)0b00_1011 : (byte)0b00_1001,
                RoulettePcts: new byte[] { 100, 10, 1, 0, 100, 1 });
            SnapCamera();
            return true;
        }
        ApplySpawnFull(902, PapulatusData.Phase1Mob, PapulatusData.OrbSpawnX, PapulatusData.GroundY, PapulatusData.Phase1MaxHp, PapulatusData.Phase1MaxHp, false, "stand", 0);
        ApplyBossStateCore(new BossStateEvent(_mapSession.Id, PapulatusData.Phase1Mob, 1, LeftMs: PapulatusData.TimeLimitMs, Deaths: PapulatusData.MaxDeaths, BossFlags: PapulatusData.FlagReactorHidden), trustEvent: true);

        if (name.Contains("hold", StringComparison.Ordinal))
        {
            ApplyPapulatusRoom(new PapulatusRoomEvent(_mapSession.Id,
                new short[] { 190, 260, 120, 90, 300, 210 }, new[] { -1, -1, -1, -1, LocalPlayerId, -1 },
                -1, 0, 0, 0, 0, -1, -1, 0, 0));
            _cpapHoldAt[4] = -900;
        }
        else if (name.Contains("laser", StringComparison.Ordinal))
        {
            _cpapLaserAt = name.Contains("activate", StringComparison.Ordinal) ? -200 : -600;
            _mover.X = name.Contains("pair", StringComparison.Ordinal) ? 30 : -260;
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
            if (name.Contains("close", StringComparison.Ordinal))
            {
                ApplyPapulatusRoom(_cpapRoom.Value with { LaserPair = -1 });
                _cpapLaserAt = -200;
            }
        }
        else if (name.StartsWith("cpap3-timers", StringComparison.Ordinal))
        {
            _mover.X = name.Contains("right", StringComparison.Ordinal) ? 510 : -240;
            _mover.Y = PapulatusData.GroundY;
            PoseTimerMobs();
        }
        else if (name.StartsWith("cpap3-cracks", StringComparison.Ordinal))
        {
            _mover.X = -446;
            _mover.Y = -11;
            int uid = 910;
            foreach (var (x, y) in PapulatusData.CrackSpawnPoints)
                ApplySpawnFull(uid++, PapulatusData.CrackInTimeMob, x, y, 1_000_000_000L, 1_000_000_000L, false, "stand", 0);
        }
        else if (name.Contains("p1-skills", StringComparison.Ordinal))
        {
            _mover.X = -180;
            _mover.Y = PapulatusData.GroundY;
            foreach (int cx in new[] { -600, -200, 200, 600 })
                ApplyAreaWarning(new AreaWarningEvent(902, "attack1", cx, PapulatusData.GroundY));
            ApplySpawnFull(910, PapulatusData.CrackInTimeMob, -562, PapulatusData.GroundY, 1_000_000_000L, 1_000_000_000L, false, "stand", 0);
            ApplySpawnFull(911, PapulatusData.CrackInTimeMob, 662, PapulatusData.GroundY, 1_000_000_000L, 1_000_000_000L, false, "stand", 0);
            PoseTimerMobs();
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

    private void PoseTimerMobs()
    {
        int uid = 912;
        foreach (var (mobId, x, y) in PapulatusData.CurseTimerLandings(_mapSession.Map.Footholds))
        {
            long hp = mobId == PapulatusData.CurseTimerMobA ? 1_079_850L : 8_098_875L;
            ApplySpawnFull(uid++, mobId, x, y, hp, hp, false, "stand", 0);
        }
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
