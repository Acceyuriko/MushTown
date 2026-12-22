namespace MushTown.Shared;

// Why a float ended.
public enum FloatEnd { None, Released, TimedOut, Landed }

// The air moves of one airtime (from leaving the ground to touching ground or grabbing a ladder): what a skill may still
// do up there. Mana Wave (WZ 2001011 and its child 2001012) gives two moves, each once per airtime: a boost (the feet
// shoot up) and a slow fall (a fall that starts from rest, speeds up slowly to a cap, while the Jump key is held, for a few
// seconds). Both reset when the feet touch ground or a ladder. It sits on the player object before the PlayerMover, so its
// cap, its pull and its pose are set before the mover falls. The numbers come from the caller (the skill's WZ data); this
// component only keeps the state. The one `FloatUsed` flag is shared by Mana Wave and Blink: one airtime can use only one
// slow fall (one blocks the other until the feet touch ground or a ladder); a known limit, not split now.
// Blink's float is the hover mode: it holds its height at once (no fall), the normal Left/Right drift moves it slowly, and letting
// the direction key go ends it (the clock or a landing also ends it). Mana Wave's float is the slow-fall mode, unchanged.
// The poses (WZ Character 00002000.img): manaWave is alert frame 2 for 30 ms, then jump; manaWaveFloat is fly frame 0; Blink's hover starts with the steps it is given (alert2) and goes on with its air pose.
public sealed class AirMovement : Component
{
    public const float BoostPoseSeconds = 0.03f; // WZ manaWave step 0: alert, frame 2, delay -30 (30 ms)

    public bool BoostUsed { get; private set; }
    public bool FloatUsed { get; private set; }
    public bool Floating { get; private set; }
    public bool ShowBubble { get; private set; } // the slow fall draws Mana Wave's bubble (Blink's float does not)
    public FloatEnd EndedBy { get; private set; } // how the last float ended (None while one runs or none has)
    public float FloatLeft { get; private set; } // seconds of float still allowed
    public float BoostPoseLeft { get; private set; } // seconds of the boost's alert pose still to show
    private float _cap;  // the fall speed cap while floating, px per second
    private float _pull; // how fast the fall speeds up while floating, px per second squared
    private bool _holdByJump; // true: letting Jump go ends the fall (Mana Wave); false: only the clock or a landing does (Blink)
    private string _action = "fly"; // the air pose while floating
    private bool _hover; // Blink: hold the height at once (no fall) and stop the horizontal drift when no direction is held
    private bool _dirHeld; // a Left/Right key was held during this hover: its release ends the hover (an idle hover runs on the clock)
    private readonly ActionScript _pose = new(); // the steps the float starts with (Blink's hover)

    public int? PoseStepFrame => _pose.Active ? _pose.Current.Frame : null; // the frame of the step on show (null: no step)

    private PlayerMover Mover => Owner.Get<PlayerMover>()!;

    // A boost is possible on the ground or in the air, not on a ladder, once per airtime.
    public bool CanBoost
    {
        get { Refresh(); return !BoostUsed && Mover.Climb == null; }
    }

    // A float is possible in the air only, once per airtime.
    public bool CanFloat
    {
        get { Refresh(); return !FloatUsed && Mover.Ground == null && Mover.Climb == null; }
    }

    // speed: px per second, up. The feet leave the ground now (the mover's own jump does not run that frame). A boost
    // during a slow fall ends it without a reason (Floating false, EndedBy stays None): the Jump key is held for the boost
    // itself, so no release or time limit ended it.
    public void Boost(float speed)
    {
        BoostUsed = true;
        Floating = false;
        _pose.Clear();
        BoostPoseLeft = BoostPoseSeconds;
        Mover.Ground = null;
        Mover.Vy = -speed;
    }

    // seconds: how long it may last; cap: the fastest fall, px per second; pull: how fast the fall speeds up, px per
    // second squared. It starts from rest and ends when the Jump key is let go (holdByJump) or, for Blink's float, only by the
    // clock or a landing. The fall speed is set to 0 at once, also when the character is still rising: a slow fall started on the way up stops the rise on the spot.
    // hover: Blink's float, not a slow fall: the height is held (cap and pull are not used), no direction key stops the
    // horizontal drift, and letting a held direction key go ends it.
    // What the numbers stand on (WZ 2001012: u 25, v 95): the SHAPE (slow first, faster later) is from a video of the real
    // game (BV1qv4y1v7tK, 16:35; logs/T-20261119172545/video_fall_curve.png): a steady speed-up fits it with 0.6 px of
    // error, a constant speed with 2.5 px. The NUMBERS are not proven: the video gives screen y (the camera may move),
    // the data after frame 242 is cut off by the picture, the scale (video px per game px) is only estimated (about 1.17),
    // so the video speed-up is about 31 game px per second squared, not 25 (a 25% gap), and the video never reaches a cap,
    // so v 95 is not seen. u 25 as px/s^2 and v 95 as px/s are assumptions; judge them by feel and change the WZ reading.
    // pose: body steps shown from the start of the float, in the place of action; they are dropped when the float ends.
    public void Float(float seconds, float cap, float pull, string action = "fly", bool holdByJump = true, bool bubble = false, bool hover = false, IReadOnlyList<ActionStep>? pose = null)
    {
        _pose.Start(pose ?? Array.Empty<ActionStep>());
        FloatUsed = true;
        Floating = true;
        EndedBy = FloatEnd.None;
        FloatLeft = seconds;
        _cap = cap;
        _pull = pull;
        _action = action;
        _holdByJump = holdByJump;
        ShowBubble = bubble;
        _hover = hover;
        _dirHeld = false;
        Mover.Vy = 0;
        if (hover) Mover.Vx = 0;
    }

    public override void Update(float dt)
    {
        Refresh();
        if (_pose.Active)
        {
            _pose.Tick(dt * 1000);
            if (_pose.Done) _pose.Clear();
        }
        if (Floating)
        {
            if (_hover)
            {
                if (Mover.Input.Dir == 0) Mover.Vx = 0; // an idle hover does not keep the speed it was cast with
                if (Mover.Input.Dir != 0) _dirHeld = true;
                else if (_dirHeld) End(FloatEnd.Released); // letting a held direction key go ends the hover
                if (Floating)
                {
                    if (FloatLeft <= 0) End(FloatEnd.TimedOut);
                    else FloatLeft -= dt;
                    if (Floating) Mover.Vy = 0; // hold the height: no fall while the hover runs
                }
            }
            else if (_holdByJump && !Mover.Input.JumpHeld) End(FloatEnd.Released);
            else if (FloatLeft <= 0) End(FloatEnd.TimedOut);
            else FloatLeft -= dt;
        }
        Mover.FallCap = Floating ? (_hover ? 0f : _cap) : PlayerMover.MaxFall;
        Mover.FallAccel = Floating ? (_hover ? 0f : _pull) : PlayerMover.Gravity;
        Mover.AirAction = _pose.Active ? _pose.Current.Action : Floating ? _action : BoostPoseLeft > 0 ? "alert" : "jump";
        if (BoostPoseLeft > 0) BoostPoseLeft -= dt;
    }

    // Ground or a ladder under the feet: a new airtime starts.
    private void Refresh()
    {
        if (Mover.Ground == null && Mover.Climb == null) return;
        if (Floating) End(FloatEnd.Landed);
        BoostUsed = false;
        FloatUsed = false;
    }

    private void End(FloatEnd why)
    {
        Floating = false;
        EndedBy = why;
        _pose.Clear();
    }
}
