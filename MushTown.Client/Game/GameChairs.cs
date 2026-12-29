using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Chair sitting state machine, 10s HP/MP recovery, dual-layer (z < 0 / z >= 0) rendering, and peer chair sync (T-20261227160007).
// CRA chairs carry no per-frame delay in WZ (default 150ms exported); orientation is kept unflipped matching official chairs [未核实].
public partial class MushTownGame
{
    internal const float ChairRecoveryIntervalMs = 10_000f;

    private int _chairId;
    private float _chairElapsedMs;
    private float _chairRecoverMs;
    private readonly Dictionary<int, int> _peerChairs = new(); // chairId received before peer's first State

    internal int ChairId => _chairId;

    internal bool CanSitNow() =>
        !_combat.Death.Dead
        && _mover.Ground != null
        && _mover.Climb == null
        && !CannotAct
        && !_combat.Fighter.Sealed
        && _combat.Fighter.AttackLock <= 0
        && !_ropeLift
        && !_air.Floating
        && !_cashShopScene
        && !(_mapSession.Map?.Info.NoChair ?? false);

    internal bool SitOnChair(int itemId)
    {
        if (!ItemData.IsChairId(itemId) || !_chairs.ContainsKey(itemId)) return false;
        if (_chairId == itemId)
        {
            StandUpFromChair();
            return false;
        }
        if (!CanSitNow()) return false;
        _chairId = itemId;
        _chairElapsedMs = 0f;
        _chairRecoverMs = 0f;
        _mover.PoseAction = "sit";
        _mover.Action = "sit";
        _network.SendChair(itemId);
        return true;
    }

    internal void StandUpFromChair()
    {
        if (_chairId == 0) return;
        _chairId = 0;
        _chairElapsedMs = 0f;
        _chairRecoverMs = 0f;
        if (_mover.PoseAction == "sit") _mover.PoseAction = null;
        if (_mover.Action == "sit") _mover.Action = "stand1";
        _network.SendChair(0);
    }

    internal void ToggleSitHotkey()
    {
        if (_chairId != 0)
        {
            StandUpFromChair();
            return;
        }
        if (Chara is not { } chara) return;
        Inventory.Ensure(chara);
        for (int i = 0; i < Inventory.Capacity; i++)
        {
            int id = Inventory.SlotId(chara, "setup", i);
            if (ItemData.IsChairId(id) && _chairs.ContainsKey(id))
            {
                SitOnChair(id);
                return;
            }
        }
    }

    internal void StepChair(float dtMs, int dirNow, bool down, bool freshAlt, bool freshUp)
    {
        if (_chairId == 0) return;
        if (!CanSitNow() || dirNow != 0 || down || freshAlt || freshUp)
        {
            StandUpFromChair();
            return;
        }
        _mover.PoseAction = "sit";
        _chairElapsedMs += dtMs;
        _chairRecoverMs += dtMs;
        if (_chairRecoverMs < ChairRecoveryIntervalMs) return;

        int ticks = (int)(_chairRecoverMs / ChairRecoveryIntervalMs);
        _chairRecoverMs -= ticks * ChairRecoveryIntervalMs;
        if (InBossField || Chara is not { } chara || !_chairs.TryGetValue(_chairId, out var chair)) return;
        if (chair.RecoveryHp > 0 && chara.Hp < MaxHpNow())
            chara.Hp = Math.Min(MaxHpNow(), chara.Hp + (long)chair.RecoveryHp * ticks);
        if (chair.RecoveryMp > 0 && chara.Mp < MaxMpNow())
            chara.Mp = Math.Min(MaxMpNow(), chara.Mp + (long)chair.RecoveryMp * ticks);
    }

    private void ChairBodyOffset(int chairId, out int dx, out int dy)
    {
        // Verified pixel-by-pixel (.dsh/tickets/.tmp/all-chairs-compare.png): adding chair.BodyRelMoveX/Y
        // on top of feet offset misaligns sit poses. Keep exported JSON fields intact for export tests.
        dx = 0;
        dy = 0;
    }

    private void DrawChairLayer(int chairId, float elapsedMs, int feetX, int feetY, bool front)
    {
        if (chairId == 0 || !_chairs.TryGetValue(chairId, out var chair)) return;
        foreach (var layer in chair.Layers.Where(l => (l.Z >= 0) == front).OrderBy(l => l.Z))
        {
            var frame = ChairFrameAt(layer, elapsedMs);
            if (frame == null) continue;
            DrawTexture(frame.Image, feetX - frame.Ox, feetY - frame.Oy, flip: false);
        }
    }

    internal static ChairFrame? ChairFrameAt(ChairLayer layer, float elapsedMs)
    {
        if (layer.Frames.Count == 0) return null;
        if (layer.Frames.Count == 1) return layer.Frames[0];
        int total = 0;
        foreach (var f in layer.Frames) total += Math.Max(1, f.Delay);
        if (total <= 0) return layer.Frames[0];
        int t = (int)Math.Floor(Math.Max(0f, elapsedMs)) % total;
        foreach (var f in layer.Frames)
        {
            int d = Math.Max(1, f.Delay);
            if (t < d) return f;
            t -= d;
        }
        return layer.Frames[^1];
    }

    private void DrainChairs()
    {
        while (_network.TryTakeChair(out var e))
        {
            if (e.ChairId == 0) _peerChairs.Remove(e.Id);
            else _peerChairs[e.Id] = e.ChairId;
            if (_remotes.TryGetValue(e.Id, out var p))
            {
                p.ChairId = e.ChairId;
                p.ChairElapsedMs = 0f;
            }
        }
    }

    private void PoseChairSitShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        int chairId = name switch
        {
            "chair-vellum" => 3010515,
            "chair-queen" => 3010514,
            "chair-blue" => 3010000,
            "pno5-chair" => PrincessNoData.ChairId,
            _ => 0,
        };
        if (chairId == 0 || !_chairs.ContainsKey(chairId)) return;
        if (_save?.Slots[_slot] is not { } chara) return;
        Inventory.Ensure(chara);
        if (Inventory.Count(chara, "setup", chairId) == 0)
            Inventory.Add(chara, "setup", chairId, 1);
        _chairId = chairId;
        _chairElapsedMs = 0f;
        _mover.PoseAction = "sit";
        _mover.Action = "sit";
    }
}
