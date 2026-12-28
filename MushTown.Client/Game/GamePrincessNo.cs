using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// Princess No Eight Trigrams rendering, dynamic platform sync (NH0..NH4),
// Space/Interact hold-to-dispel input, and progress bar/notice display (PNO-3).
public partial class MushTownGame
{
    private PrincessNoData.TrigramTable? _pnoTrigrams;
    private ushort _pnoTrigramStates;
    private int _pnoHolderId = -1; // -1 = nobody (local single-player id is 0)
    private int _pnoHoldIndex = -1;
    private int _pnoHoldMs;
    private int _pnoHoldNeedMs = 3000;
    private bool _pnoHoldingSent;
    private string? _pnoNotice;
    private float _pnoNoticeLeftMs;

    private PrincessNoData.TrigramTable LoadPrincessNoTrigrams()
    {
        if (_pnoTrigrams != null) return _pnoTrigrams;
        var table = LoadJson<PrincessNoData.TrigramTable>(Path.Combine(_assetsDir, "pno", "trigrams.json"));
        foreach (var t in table.Trigrams)
            foreach (var seq in t.States.Values)
                foreach (var f in seq.Frames)
                    if (f.Image != "") LoadTexture(f.Image);
        return _pnoTrigrams = table;
    }

    private void ClearPrincessNoTrigramState()
    {
        if (_pnoHoldingSent)
            _mapSession.Local?.SetPnoHold(_mapSession.Id, 0, false);
        _pnoTrigramStates = 0;
        _pnoHolderId = -1;
        _pnoHoldIndex = -1;
        _pnoHoldMs = 0;
        _pnoHoldingSent = false;
        _pnoNotice = null;
        _pnoNoticeLeftMs = 0f;
    }

    private void ApplyPnoTrigram(PnoTrigramEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        _pnoTrigramStates = e.States;
        _pnoHolderId = e.HolderId;
        _pnoHoldIndex = e.HoldIndex;
        _pnoHoldMs = e.HoldMs;
        _pnoHoldNeedMs = Math.Max(1, e.HoldNeedMs);

        byte mask = PrincessNoData.TrigramPlatformMask(e.States);
        _mapSession.SetPnoPlatforms(mask);
        if (_mover.Ground != null && _mapSession.IsPlatformSegment(_mover.Ground))
            _mover.Ground = null; // platform vanished under feet: fall naturally

        if (e.NoticeIndex >= 0)
        {
            var table = LoadPrincessNoTrigrams();
            string? msg = e.NoticeIndex == 3
                ? PrincessNoData.TrigramDispelledNotice
                : e.NoticeIndex < table.WeatherMessages.Count ? table.WeatherMessages[e.NoticeIndex] : null;
            if (!string.IsNullOrEmpty(msg))
            {
                _pnoNotice = msg;
                _pnoNoticeLeftMs = Math.Max(2500f, table.WeatherDurationMs);
            }
        }
    }

    private void StepPrincessNoTrigrams(float dtMs, bool allowInput)
    {
        if (_pnoNoticeLeftMs > 0f)
        {
            _pnoNoticeLeftMs = Math.Max(0f, _pnoNoticeLeftMs - dtMs);
            if (_pnoNoticeLeftMs <= 0f) _pnoNotice = null;
        }
        if (_mapSession.Id != PrincessNoData.BattleMap)
        {
            if (_pnoHoldingSent)
            {
                _pnoHoldingSent = false;
                _network.SendPnoHold(false);
            }
            return;
        }

        bool wantHold = allowInput
            && !_combat.Death.Dead
            && !CannotAct
            && !_chatWindow.Focused
            && !_hud.Input.Capture
            && _talkNpc == 0
            && _readKeyboard().IsKeyDown(Keys.Space);

        if (wantHold != _pnoHoldingSent)
        {
            _pnoHoldingSent = wantHold;
            if (_network.Client is { Connected: true }) _network.SendPnoHold(wantHold);
            else _mapSession.Local?.SetPnoHold(_mapSession.Id, 0, wantHold);
        }
    }

    private void DrawPrincessNoTrigrams()
    {
        if (_mapSession.Id != PrincessNoData.BattleMap) return;
        var table = LoadPrincessNoTrigrams();
        int nowMs = (int)TimeMs;

        for (int i = 0; i < table.Trigrams.Count; i++)
        {
            var t = table.Trigrams[i];
            byte state = PrincessNoData.UnpackTrigramState(_pnoTrigramStates, t.Index);
            string key = state switch
            {
                PrincessNoData.TrigramStopable => "Stopable",
                PrincessNoData.TrigramActive => "Active",
                _ => "Inactive",
            };
            if (t.States.TryGetValue(key, out var seq))
                DrawFrameAt(seq, t.PosX, t.PosY, nowMs, loop: true);

            if (state == PrincessNoData.TrigramStopable)
            {
                int sx = t.PosX - _camera.X;
                int sy = t.PosY - 110 - _camera.Y;
                var hintTex = _ui.GetSized("Hold SPACE (3s)", 12);
                _spriteBatch.Draw(hintTex, new Vector2(sx - hintTex.Width / 2 + 1, sy + 1), Color.Black);
                _spriteBatch.Draw(hintTex, new Vector2(sx - hintTex.Width / 2, sy), new Color(255, 240, 140));

                if (_pnoHolderId >= 0 && _pnoHoldIndex == t.Index && _pnoHoldMs > 0)
                {
                    int barW = 92;
                    int barH = 10;
                    int bx = sx - barW / 2;
                    int by = sy + hintTex.Height + 4;
                    float ratio = Math.Clamp(_pnoHoldMs / (float)_pnoHoldNeedMs, 0f, 1f);
                    _spriteBatch.Draw(_pixel, new Rectangle(bx - 1, by - 1, barW + 2, barH + 2), Color.Black * 0.85f);
                    _spriteBatch.Draw(_pixel, new Rectangle(bx, by, barW, barH), new Color(40, 44, 56));
                    _spriteBatch.Draw(_pixel, new Rectangle(bx, by, (int)(barW * ratio), barH), new Color(92, 224, 128));
                }
            }
        }
    }

    // --shot pose helper for PNO-3 verification screenshots (logs/pno-3/).
    private void PosePrincessNoP3Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("pno3-", StringComparison.Ordinal)) return;
        if (_mapSession.Id != PrincessNoData.BattleMap) return;
        LoadPrincessNoTrigrams();
        int gy = PrincessNoData.BossGroundY;
        _mover.Y = gy;

        switch (name)
        {
            case "pno3-inactive":
                ApplyPnoTrigram(new PnoTrigramEvent(PrincessNoData.BattleMap, 0, -1, -1, 0, 3000, -1));
                _mover.X = -200;
                break;
            case "pno3-stopable-hold":
                {
                    var states = new byte[5];
                    states[0] = PrincessNoData.TrigramStopable;
                    states[1] = PrincessNoData.TrigramStopable;
                    ushort packed = PrincessNoData.PackTrigramStates(states);
                    ApplyPnoTrigram(new PnoTrigramEvent(PrincessNoData.BattleMap, packed, 1, 1, 1500, 3000, 0));
                    var nh1 = PrincessNoData.TrigramPlatforms[1];
                    _mover.X = (nh1.X1 + nh1.X2) / 2f;
                    _mover.Y = nh1.Y;
                    _mover.Ground = _mapSession.Map.Footholds.FirstOrDefault(f => f.Sn == nh1.Sn);
                    break;
                }
            case "pno3-active":
                {
                    var states = new byte[5];
                    states[0] = PrincessNoData.TrigramActive;
                    states[2] = PrincessNoData.TrigramActive;
                    states[4] = PrincessNoData.TrigramActive;
                    ushort packed = PrincessNoData.PackTrigramStates(states);
                    ApplyPnoTrigram(new PnoTrigramEvent(PrincessNoData.BattleMap, packed, -1, -1, 0, 3000, 1));
                    _mover.X = -200;
                    break;
                }
        }
        SnapCamera();
    }

    // --shot pose helper for PNO-4 verification screenshots (logs/pno-4/).
    private void PosePrincessNoP4Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("pno4-", StringComparison.Ordinal)) return;
        if (_mapSession.Id != PrincessNoData.BattleMap) return;
        LoadPrincessNoTrigrams();
        int gy = PrincessNoData.BossGroundY;
        _mover.Y = gy;

        if (name == "pno4-summons")
        {
            var states = new byte[5];
            states[0] = PrincessNoData.TrigramActive;
            states[1] = PrincessNoData.TrigramActive;
            states[2] = PrincessNoData.TrigramActive;
            states[3] = PrincessNoData.TrigramActive;
            ApplyPnoTrigram(new PnoTrigramEvent(PrincessNoData.BattleMap, PrincessNoData.PackTrigramStates(states), -1, -1, 0, 3000, 2));
            _mover.X = -100;
            _mover.FacingRight = true;
            ApplySpawnFull(3001, PrincessNoData.GoldfishMob, -480, gy, 2_000_000_000, 2_000_000_000, true, "attack1", 0);
            ApplySpawnFull(3002, PrincessNoData.RenkaMob, -260, gy, 2_000_000_000, 2_000_000_000, true, "attack1", 0);
            ApplySpawnFull(3003, PrincessNoData.OuraShogunMob, 0, gy, 2_000_000_000, 2_000_000_000, false, "attack1", 0);
            ApplySpawnFull(3004, PrincessNoData.MirokuMob, 420, gy, 2_100_000_000, 2_100_000_000, false, "stand", 0);
            ApplySpawnFull(3005, PrincessNoData.EelMob, -360, gy - 10, 2_000_000_000, 2_000_000_000, true, "fly", 0);
            ApplySpawnFull(3006, PrincessNoData.EelMob, 180, gy - 10, 2_000_000_000, 2_000_000_000, false, "fly", 0);
            ApplySpawnFull(3007, PrincessNoData.EelMob, 290, gy - 10, 2_000_000_000, 2_000_000_000, false, "fly", 0);
            _clientHazards.Add(new ClientHazard
            {
                Uid = 3010,
                Map = _mapSession.Id,
                Kind = Net.HazardOrb,
                ArtKey = PrincessNoData.GoldfishBallArt,
                X = -320,
                Y = gy - 44,
                CurrentY = gy - 44,
                TargetX = 600,
                FallSpeed = PrincessNoData.GoldfishBallSpeedPxPerSec,
                ElapsedMs = 120,
            });
        }
        else if (name == "pno4-sakura")
        {
            var states = new byte[5];
            states[4] = PrincessNoData.TrigramActive;
            ApplyPnoTrigram(new PnoTrigramEvent(PrincessNoData.BattleMap, PrincessNoData.PackTrigramStates(states), -1, -1, 0, 3000, 1));
            _mover.X = -200;
            _mover.FacingRight = true;
            if (_mobs.FirstOrDefault(kv => kv.Value.Mob == PrincessNoData.BossMob) is { Value: not null } bossPair)
            {
                bossPair.Value.X = 120;
                bossPair.Value.Y = gy;
                bossPair.Value.SetAction("skill5");
                bossPair.Value.Update(1.5f);
            }
            _clientHazards.Add(new ClientHazard { Uid = 3020, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_004_screen", X = 0, Y = 0, CurrentY = 0, ElapsedMs = 1000 });
            _clientHazards.Add(new ClientHazard { Uid = 3021, Map = _mapSession.Id, Kind = Net.HazardGround, ArtKey = "pno/fx_004_hit", X = _mover.X, Y = gy, CurrentY = gy, ElapsedMs = 120 });
        }
        SnapCamera();
    }

    // --shot pose helper for PNO-5 verification screenshots (logs/pno-5/).
    private void PosePrincessNoP5Shot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (!name.StartsWith("pno5-", StringComparison.Ordinal)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        chara.Job = StatTables.FirePoisonMage;

        if (name == "pno5-piece-list")
        {
            Inventory.Add(chara, "use", PrincessNoData.PieceCaptivating, 15);
            _showInv = true;
            _invTab = 1;
            OpenCraPiece(PrincessNoData.PieceCaptivating);
        }
        else if (name == "pno5-piece-confirm")
        {
            Inventory.Add(chara, "use", PrincessNoData.PieceCaptivating, 15);
            _showInv = true;
            _invTab = 1;
            OpenCraPiece(PrincessNoData.PieceCaptivating);
            PickCraPiece(PrincessNoData.SecondaryMageRewards[0]);
        }
        else if (name == "pno5-set473")
        {
            chara.Gear ??= new List<EquipPiece>();
            chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Ri" or "Be" or "Sh");
            foreach (int id in PrincessNoData.SengokuEquipIds)
                chara.Gear.Add(chara.NewPiece(id, _items, new Random(42)));
            RefreshStats();
            _showInv = true;
            _invTab = 0;
            Inventory.Add(chara, "use", PrincessNoData.PieceCaptivating, 15);
            CraData.TryExchangePiece(chara, PrincessNoData.PieceCaptivating, PrincessNoData.SecondaryMageRewards[0], _items, new Random(42), out _);
            InvPlaceFirst();
            // Add a spare Kanna's Treasure to bag and hover it to display the full 3/3 Sengoku Treasure Set 473 tooltip.
            Inventory.AddPiece(chara, chara.NewPiece(PrincessNoData.KannaRingId, _items, new Random(43)));
            int cell = chara.GearBag!.FindIndex(p => p?.ItemId == PrincessNoData.KannaRingId);
            if (cell >= 0)
            {
                var rc = InvCell(cell);
                _shot.Hover = (_invPos.X + _invLay.Get("gridX", 28) + rc.X + 12,
                               _invPos.Y + _invLay.Get("gridY", 101) + rc.Y + 12);
            }
        }
        SnapCamera();
    }
}
