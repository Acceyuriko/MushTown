using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Equipment movement effect sync and rendering helpers for the local player and peers.
public partial class MushTownGame
{
    private readonly MoveEffectFx _moveFx = new();
    private (float X, float Y)? _lastOwnMovePos;

    private static bool IsMovingAction(string action) =>
        action is "walk1" or "walk2" or "jump" or "ladder" or "rope" or "fly";

    private List<(int ItemId, MoveEffectDef Def)> ActiveMoveEffects(List<int>? worn, List<int>? cashWorn)
    {
        var result = new List<(int, MoveEffectDef)>();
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
                if (d.MoveEffect != null) result.Add((id, d.MoveEffect));
            }
        var cashSeen = new List<string>();
        if (cashWorn != null)
            foreach (int id in cashWorn)
            {
                if (!_items.TryGetValue(id, out var d) || d.Slot == null) continue;
                if (cashSeen.Any(slot => Progression.SameBodyArea(slot, d.Slot))) continue;
                cashSeen.Add(d.Slot);
                if (d.MoveEffect != null) result.Add((id, d.MoveEffect));
            }
        return result;
    }

    private void SyncMoveEffects()
    {
        var chara = _save?.Slots[_slot];
        if (chara == null || _cashShopScene || _screen != Screen.Game)
        {
            _moveFx.Sync(Array.Empty<(int, MoveEffectDef)>(), false, 0, 0, false, false);
            _lastOwnMovePos = null;
        }
        else
        {
            bool posChanged = _lastOwnMovePos is { } prev && (MathF.Abs(_mover.X - prev.X) > 0.01f || MathF.Abs(_mover.Y - prev.Y) > 0.01f);
            _lastOwnMovePos = (_mover.X, _mover.Y);
            bool moving = IsMovingAction(_mover.Action) || posChanged;
            _moveFx.Sync(ActiveMoveEffects(chara.WornIds(), chara.CashWorn), moving, _mover.X, _mover.Y, _mover.FacingRight, !_combat.Death.Dead);
        }

        foreach (var r in _remotes.Values)
        {
            bool posChanged = r.LastMovePos is { } prev && (MathF.Abs(r.X - prev.X) > 0.01f || MathF.Abs(r.Y - prev.Y) > 0.01f);
            r.LastMovePos = (r.X, r.Y);
            bool moving = IsMovingAction(Net.ActionName(r.Action)) || posChanged;
            r.MoveFx.Sync(ActiveMoveEffects(r.Equips, r.CashWorn), moving, r.X, r.Y, r.FacingRight, !r.Death.Dead);
        }
    }

    private void StageMoveEffectShot(string shotPath)
    {
        string name = Path.GetFileNameWithoutExtension(shotPath) ?? "";
        if (!name.StartsWith("movefx-", StringComparison.Ordinal)) return;
        bool walking = name.StartsWith("movefx-walk", StringComparison.Ordinal);
        var chara = _save?.Slots[_slot];
        if (chara == null) return;
        var active = ActiveMoveEffects(chara.WornIds(), chara.CashWorn);
        foreach (var (_, def) in active)
            foreach (var g in def.Groups)
                foreach (var f in g.Frames)
                    LoadTexture(f.Image);
        if (!walking)
        {
            _mover.Action = "stand1";
            _moveFx.Sync(active, moving: false, _mover.X, _mover.Y, _mover.FacingRight, alive: true);
            _moveFx.Update(0.8f);
            return;
        }
        _mover.Action = "walk1";
        _mover.FacingRight = true;
        if (name.Contains("nofx", StringComparison.Ordinal))
        {
            _mover.X = _mover.X - 60f + 7 * 10f;
            SnapCamera();
            return;
        }
        float startX = _mover.X - 60f;
        for (int i = 0; i < 8; i++)
        {
            _mover.X = startX + i * 10f;
            _moveFx.Sync(active, moving: true, _mover.X, _mover.Y, _mover.FacingRight, alive: true);
            _moveFx.Update(0.1f);
        }
        SnapCamera();
    }

    private void ClearMoveFx()
    {
        _moveFx.Clear();
        _lastOwnMovePos = null;
        foreach (var r in _remotes.Values)
        {
            r.MoveFx.Clear();
            r.LastMovePos = null;
        }
    }

    private void DrawMoveFx(MoveEffectFx fx, bool front)
    {
        if (_shot.NoFx) return;
        fx.Draw(front, (image, worldX, worldY, ox, oy, facingRight, alpha) =>
        {
            if (!_textures.TryGet(image, out var tex)) return;
            var o = new Vector2(facingRight ? tex.Width - ox : ox, oy);
            _spriteBatch.Draw(tex, new Vector2(worldX - _camera.X, worldY - _camera.Y), null,
                new Color((byte)255, (byte)255, (byte)255, alpha), 0f, o, 1f,
                facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        });
    }
}
