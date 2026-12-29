namespace MushTown.Shared;

// The action a mob's art is in and how far it has played, kept by the server so that it knows the box of this moment. It runs the same rules as the views (the client's
// MobArt and GameMobs.ApplyMove): walk and idle by its steps, a flinch at a hit, the actions the world tells, a bind. Only a mob whose data has boxes has one (MobBox.HasBoxes).
public sealed class MobPose : Component
{
    private readonly MobData _data;
    private readonly BossSpineAnimator? _spine;
    private List<MobFrame> _frames = null!; // the frame path's frames of the current action
    private int _frame;
    private float _ms; // into the current frame
    private int _stillSteps; // steps in a row with no change of place
    private bool _bound;
    private float[]? _box;
    private bool _boxStale = true;

    public string Action { get; private set; } = "";

    public MobPose(MobData data, SpineRigData? rig)
    {
        _data = data;
        if (rig != null) _spine = new BossSpineAnimator(rig);
        Play(data.Idle);
    }

    // The box of this moment (MobBox: from the feet, as the art faces left); null: this frame or pose has none.
    public float[]? Box
    {
        get
        {
            if (!_boxStale) return _box;
            _boxStale = false;
            return _box = _spine != null ? _spine.BoundingBox() : MobBox.Of(_frames[_frame]);
        }
    }

    // Two rules the views share (MobArt). A bound mob stands still in its pose; only the Zakum body's explosion, dive and coming down run on (the explosion and the dive have
    // no WZ stopByBind; a jump that had left the ground is still landed, without the hit).
    public static bool RunsOnWhileBound(string action) => action is "attack4" or "attack7" or "attackAfter7" or "attack9" or "skillAfter7";

    // A Spine animation that stays at its last frame until the next thing is told: the body that jumped up or dug down, and an arm that reached out.
    public static bool StaysAtEnd(string? animation) => animation is "03_jump_start" or "05_teleport_down" or "05_Arm_arm_hold";

    // Whether the art of a mob facing this way is mirrored (a Spine mob with noFlip never is).
    public bool Mirrored(bool facingRight) => facingRight && _data.Spine?.NoFlip != true;

    public void Play(string action)
    {
        _boxStale = true;
        if (_spine == null)
        {
            Action = action;
            _frames = FramesOf(action);
            _frame = 0;
            _ms = 0;
            return;
        }
        var map = _data.Spine!.Actions;
        if (!map.TryGetValue(action, out var animation))
        {
            if (action == "hit1") return; // no flinch animation: what plays goes on
            if (action != "move") action = _data.Idle;
            animation = map[_data.Idle];
        }
        Action = action;
        _spine.PlayAnimation(animation, action is "stand" or "move" or "holdStand");
    }

    // A hit that is not a DoT tick: the flinch, which does not cut a summon's own attack.
    public void Flinch()
    {
        if (PapulatusData.IsAlarmPose(_data.MobId, Action)) return;
        if (_spine != null || Action is not ("attack1" or "skill1")) Play("hit1");
    }

    // One step of ms: moved says whether the mob changed its place in it, bound whether a bind is on it.
    public void Step(int ms, bool moved, bool bound)
    {
        SetBound(bound);
        _stillSteps = moved ? 0 : _stillSteps + 1;
        if (!_bound && (Action == _data.Idle || Action == "move")) // walk and idle only take over each other
        {
            string? pose = _stillSteps >= 2 && !_data.Flies ? _data.Idle : _stillSteps == 0 ? "move" : null;
            if (pose != null && pose != Action) Play(pose);
        }
        if (_bound && !RunsOnWhileBound(Action) && !PapulatusData.IsAlarmPose(_data.MobId, Action)) return;
        _boxStale = true;
        if (_spine != null)
        {
            _spine.Update(ms / 1000f);
            if (_spine.Ended && !StaysAtEnd(_spine.AnimationName) && Action != _data.Idle) Play(_data.Idle);
            return;
        }
        _ms += ms;
        while (_ms >= _frames[_frame].Delay)
        {
            _ms -= _frames[_frame].Delay;
            if (++_frame < _frames.Count) continue;
            if (PapulatusData.IsAlarmCast(_data.MobId, Action))
            {
                _frame = PapulatusData.AlarmRepeatFrame;
                continue;
            }
            _frame = 0;
            if (Action is not ("hit1" or "attack1" or "skill1") && !PapulatusData.IsAlarmPose(_data.MobId, Action)) continue;
            Action = _data.Idle; // once
            _frames = FramesOf(Action);
        }
    }

    // Bound: a frame mob freezes on its first hit frame, a Spine mob in the pose it is in (an arm gives up its slam or clap and is at its idle); free again: the idle.
    private void SetBound(bool bound)
    {
        if (_bound == bound) return;
        _bound = bound;
        if (PapulatusData.IsAlarmPose(_data.MobId, Action)) return;
        if (_spine == null) Play(bound ? "hit1" : _data.Idle);
        else if (bound && Action is "skill1" or "skill3") Play(_data.Idle);
    }

    // The action's frames; a flying mob moves in its fly frames, and an action the mob does not have plays the idle's.
    private List<MobFrame> FramesOf(string action) =>
        _data.Actions.FirstOrDefault(a => a.Name == action)?.Frames
        ?? (action == "move" && _data.Flies ? _data.Actions.First(a => a.Name == "fly").Frames : null)
        ?? _data.Actions.FirstOrDefault(a => a.Name == _data.Idle)?.Frames
        ?? _data.Actions[0].Frames;
}
