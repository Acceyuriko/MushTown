using MushTown.Shared;

namespace MushTown.Client;

// Rope Lift (WZ 400001000): the client cast, the rise over frames, and the hook and chain. The rules and the timing are RopeLiftRules; the cost and the cooldown are
// SkillCost (WZ cooltime 3 s, no mpCon). Two parts: the hook flies up to the platform (the feet stay, pose alert 2), then the feet rise straight up to it and land
// (pose rope 0); on the landing the body shows the third step of the WZ action (alert 0) unless Left or Right is held. The key again while rising cancels (they fall). A hit, death, a map change and the cash shop cancel it. The hook and chain are a RopeFx, drawn by
// SkillEffects with the players' skill effects; the others get one too from the cast message (the target height rides in it).
public partial class MushTownGame
{
    private bool _ropeLift;
    private RopeFx? _ropeFx; // our own cast: the clock and the place (x, start and target height), the same node as the one that is drawn
    private FootholdItem? _ropeGround;

    // The key: no platform above -> a notice, nothing paid; otherwise pay (the cooldown) and start the cast. The key again while rising cancels.
    private void CastRopeLift(WzSkillData wz)
    {
        if (_ropeLift) { CancelRopeLift(); return; } // the key again while rising: cancel, the feet fall
        int lv = WzLv(wz);
        if (lv <= 0 || _combat.Fighter.Slowed) return; // Slow: no new rise (a rise that runs may still be cancelled above)
        var land = RopeLiftRules.Target(_mapSession.Map, _mover.X, _mover.Y, (int)wz.Value("x", lv));
        if (land is not { } to) { SkillNotice($"{wz.Name}: no platform above to lift to."); return; }
        if (!TryPayWzSkill(wz)) return;
        _ropeLift = true;
        _mover.Climb = null; // the rise is no climb: a cancel must not pull the feet back to the ladder
        _mover.ClimbMoving = false;
        _ropeGround = to.Ground;
        _ropeFx = _effects.TakeRope(_mover.X, _mover.Y, to.Y);
        _mover.Ground = null;
        _mover.Vx = 0;
        _mover.Vy = 0;
        _combat.StartCastPose(new[] { wz.Script[0] }); // the hook throw; UpdateRopeLift names the action of the feet, the landing plays the third step
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, (int)to.Y); // the others need the target height to put the hook there
    }

    // The cast of one frame: the feet where RopeLiftRules.At says (they stay while the hook flies, then rise straight up to the target), then land. Runs after the mover
    // step, before the pose is read, so the drawn place is the risen one. A hit, death, map change and the cash shop cancel it themselves (CancelRopeLift).
    private void UpdateRopeLift(float dt)
    {
        if (!_ropeLift) return;
        var fx = _ropeFx!;
        var at = RopeLiftRules.At(fx.StartY, fx.TargetY, fx.AgeMs);
        _mover.X = fx.X;
        _mover.Y = at.FeetY;
        _mover.Ground = null;
        _mover.Vx = 0;
        _mover.Vy = 0;
        _mover.Action = at.Lifting ? "rope" : "alert";
        if (fx.AgeMs < fx.TotalMs) return;
        _mover.Land(fx.X, fx.TargetY, _ropeGround!);
        _ropeLift = false;
        _ropeGround = null;
        _ropeFx = null;
        if (_dirNow != 0) return; // a held Left or Right walks off at once
        var landing = _wzSkills[WzSkillData.RopeLift].Script[2];
        _combat.StartCastPose(new[] { landing }); // shown in the place of the stand, without a lock: a key covers it
        _mover.Action = landing.Action;
    }

    // Stop the cast where it is and let go: the hook and chain go, the feet fall (no ground, no speed). Also called by a hit, a map change and the cash shop.
    private void CancelRopeLift()
    {
        if (!_ropeLift) return;
        _ropeLift = false;
        _ropeGround = null;
        _ropeFx!.Owner.Dead = true;
        _ropeFx = null;
        _mover.Ground = null;
        _mover.Vx = 0;
        _mover.Vy = 0;
    }
}
