using MushTown.Shared;

namespace MushTown.Client;

// Rope Lift (WZ 400001000): the client cast and the rise over frames. The rules are RopeLiftRules; the cost and the cooldown are SkillCost (WZ cooltime 3 s,
// no mpCon). The feet rise straight up to the nearest platform above and land there; the key again while rising cancels (they fall). A hit, death, a map
// change and the cash shop cancel it. The pose while rising is the climb pose ("rope").
public partial class MushTownGame
{
    private bool _ropeLift;
    private float _ropeX, _ropeStartY, _ropeTargetY;
    private float _ropeElapsed, _ropeDuration;
    private FootholdItem? _ropeGround;

    // The key: no platform above -> a notice, nothing paid; otherwise pay (the cooldown) and start the rise. The key again while rising cancels.
    private void CastRopeLift(WzSkillData wz)
    {
        if (_ropeLift) { CancelRopeLift(); return; } // the key again while rising: cancel, the feet fall
        int lv = WzLv(wz);
        if (lv <= 0) return;
        var land = RopeLiftRules.Target(_map, _mover.X, _mover.Y, (int)wz.Value("x", lv));
        if (land is not { } to) { SkillNotice($"{wz.Name}: no platform above to lift to."); return; }
        if (!TryPayWzSkill(wz)) return;
        _ropeLift = true;
        _mover.Climb = null; // the rise is no climb: a cancel must not pull the feet back to the ladder
        _mover.ClimbMoving = false;
        _ropeX = _mover.X;
        _ropeStartY = _mover.Y;
        _ropeTargetY = to.Y;
        _ropeGround = to.Ground;
        _ropeElapsed = 0;
        _ropeDuration = RopeLiftRules.LiftMs((int)(_ropeStartY - _ropeTargetY));
        _mover.Ground = null;
        _mover.Vx = 0;
        _mover.Vy = 0;
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_net != null && _net.Connected) _net.SendSkillCast(wz.SkillId, 0);
    }

    // The rise of one frame: the feet straight up to the target over _ropeDuration, then land. Runs after the mover step, before the pose is read, so the
    // drawn place is the risen one. A hit, death, map change and the cash shop cancel it themselves (CancelRopeLift).
    private void UpdateRopeLift(float dt)
    {
        if (!_ropeLift) return;
        _ropeElapsed += dt * 1000f;
        float t = Math.Clamp(_ropeElapsed / _ropeDuration, 0f, 1f);
        _mover.X = _ropeX;
        _mover.Y = _ropeStartY + (_ropeTargetY - _ropeStartY) * t;
        _mover.Ground = null;
        _mover.Vx = 0;
        _mover.Vy = 0;
        _mover.Action = "rope";
        if (t < 1f) return;
        _mover.Land(_ropeX, _ropeTargetY, _ropeGround!);
        _ropeLift = false;
        _ropeGround = null;
    }

    // Stop the rise where it is and let go: the feet fall (no ground, no speed). Also called by a hit, a map change and the cash shop.
    private void CancelRopeLift()
    {
        if (!_ropeLift) return;
        _ropeLift = false;
        _ropeGround = null;
        _mover.Ground = null;
        _mover.Vx = 0;
        _mover.Vy = 0;
    }
}
