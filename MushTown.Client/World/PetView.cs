using MushTown.Shared;

namespace MushTown.Client;

// One pet beside the player (T-20261212142742): the Pet page box it comes from, the art of its kind, its feet and the frame that plays.
// The game keeps one view per equipped pet (GamePets.SyncPets) and the tree steps it: the walk after the player, the jump up to his
// platform (the player's own jump, diagonal, tried again after every landing when it cannot land there) and the drop off an edge
// (T-20261212142949, T-20261214230020), the turn, the back of a climbing player and the frame all happen here, so the draw after the
// step reads the place it has walked to. The rules themselves are PetFollow's (shared, tested headless).
internal sealed class PetView : Component
{
    // The five actions a pet needs: its standing loop, the turn it makes on the spot, its walk, its one air frame and the pose on the
    // back of a climbing player.
    public static readonly string[] Actions = { "stand0", "stand1", "move", "jump", "hang" };
    // The frame of stand1 whose art shows the back of the pet's head on all nine pets: the mirror is safe to swap there, the flip is not seen.
    internal const int TurnFlipFrame = 3;

    // The player it follows and the map it walks: the world's (GamePets) or the cash shop preview's own (T-20261212200505).
    public required Func<PetOwner> Master { get; init; }
    public required Func<MapData> Map { get; init; }
    public required PetTeleportFx Teleport { get; init; }
    public required int Slot { get; init; } // the Pet page box it comes from (which piece it shows)
    public int Index; // its place among the equipped pets this frame (0..2): which side it stands on
    public int Uid; // the pet piece it shows (a take-off or a swap makes a new view)
    public int ItemId;
    public int RandomOwnerId; // the other player's id, for the random seed only; 0 for our own pets and the cash shop preview
    public PetArt Data = null!;
    public int GearId; // the pet equipment it wears (0 = none): GamePets.SyncPets follows the Pet page, so a wear or a take-off shows at once
    public PetArt? Gear; // that equipment's frames on this pet: the same five actions, frame for frame, each with its own origin

    public float X, Y; // the feet
    public FootholdItem? Ground;
    public bool OnBack; // on the back of a climbing player this frame: the scene draws it in front of him
    public bool FacingRight;
    public string Action = "stand0";
    public int Frame;
    public float Timer;
    public double NextPickupMs; // the earliest shared-clock ms this pet may try again; 0 = ready (a new view is usable at once)

    private readonly Dictionary<string, List<int>> _delays = new();
    private Random _rng = null!;
    private float _turnLeft;  // ms of the turn animation left; 0 = not turning
    private float _untilTurn; // ms of standing left before it turns on its own
    private float _faceWait = -1f; // ms left before it starts turning to the player's new facing; -1 = not waiting
    private float _crossWait = -1f; // ms left before it jumps or steps off an edge; -1 = not waiting
    private bool _turnFacesRight; // the way it looks when the turn is over, kept from the frame the turn began
    private bool _air;        // in the air by its own jump or a drop off an edge: the fly step runs and Ground is null
    private float _vx;        // px per second, positive right: only read while it is in the air
    private float _vy;        // px per second, positive falls: only read while it is in the air
    private int _airDir;      // the direction it holds in the air (the player holds his): 0 for a drop
    private float _airTime;   // seconds of air left over from the last frame for the fixed air step
    private float? _cross;    // the edge a dropping pet walks to and falls from; null otherwise (its spot)

    public PetArtFrame Now => Data.Actions[Action][Frame];

    public override void Update(float dt)
    {
        var owner = Master();
        if (owner.OnRope)
        {
            // The pet does not climb (the user's rule): it rides on the player's own spot, so the three are one pile there and the hang art
            // of the one drawn last covers the others (only that one shows, which is what the user asked for). Going onto him is a
            // teleport like the 400 px recall (T-20261214104050); staying on his back while he climbs is not, so only the first frame starts it.
            if (!OnBack) Teleport.Start();
            Ground = null;
            OnBack = true;
            X = owner.X;
            Y = owner.Y;
            FacingRight = owner.FacingRight;
            _turnLeft = 0f;
            _faceWait = -1f;
            _crossWait = -1f;
            _air = false;
            _vx = 0f;
            _vy = 0f;
            _airDir = 0;
            _airTime = 0f;
            Play("hang", dt);
            return;
        }
        bool wasOnBack = OnBack;
        OnBack = false;
        bool away = PetFollow.Away(X, Y, owner.X, owner.Y);
        // no ground yet, or a straight line of 400 px: back beside him. Coming off the rope is a teleport too; having no ground is not.
        if ((!_air && Ground == null) || away) Place(owner, wasOnBack || away);
        if (_air)
        {
            (X, Y, _vx, _vy, Ground) = PetFollow.Fly(Map(), X, Y, _vx, _vy, _airDir, dt, ref _airTime);
            if (Ground == null) Play("jump", 0f);     // the only air art there is: one frame, held until it comes down
            else { _air = false; _cross = null; _crossWait = -1f; _vx = 0f; _airDir = 0; _airTime = 0f; } // it lands: the next step walks to its spot (Stand re-arms the turn gap)
            return;
        }
        // A dropping pet goes to the edge its drop was judged at; a walking one goes to its spot.
        float to = _cross ?? PetFollow.SpotX(owner.X, Index);
        float from = X;
        (X, Y, Ground) = PetFollow.Walk(Map(), X, Y, Ground, to, dt);
        if (X != from)
        {
            FacingRight = X > from; // a pet on the move looks the way it walks
            _turnLeft = 0f;         // a walk breaks the turn off
            _faceWait = -1f;
            _crossWait = -1f;       // and any edge wait: it is walking again
            Play("move", dt);
            return;
        }
        Cross(owner, dt); // stuck: it jumps toward his platform, goes over the edge, or waits where it stands
        if (_air) return;
        Stand(owner.FacingRight, dt);
    }

    // It cannot walk any further on its own platform: jump toward the player's, or go over the edge when his feet are lower (PetFollow.Cross
    // decides; his own floor with no wall between, no ground or no drop edge means it waits where it is; a platform or a wall it cannot get
    // past is still tried, and tried again after every landing). A drop keeps the edge to walk to; a jump keeps its direction for the whole
    // flight, as the player holds his direction button, and takes off at its walk speed, as the player takes off at his.
    private void Cross(PetOwner owner, float dt)
    {
        var (move, to) = PetFollow.Cross(Map(), Ground, owner.Ground, X, Y, owner.X, owner.Y);
        if (move == PetFollow.PetCross.Wait) { _cross = null; _crossWait = -1f; return; }
        _cross = move == PetFollow.PetCross.Drop ? to : null;
        if (move == PetFollow.PetCross.Drop && X != to) { _crossWait = -1f; return; } // walk to the edge first
        if (_crossWait < 0f) { _crossWait = PetFollow.CrossPause(_rng); return; } // wait its own turn before it leaves
        _crossWait -= dt * 1000f;
        if (_crossWait > 0f) return;
        _crossWait = -1f;
        _air = true;
        _airDir = move == PetFollow.PetCross.Drop ? 0 : Math.Sign(to - X);
        _vx = _airDir * PetFollow.WalkSpeed;
        _vy = move == PetFollow.PetCross.Drop ? 0f : PetFollow.JumpV0; // a drop starts from rest: gravity does the rest
        _airTime = 0f;
        Ground = null;
        // it looks the way it jumps; a drop keeps the way it walked to the edge (its spot is the edge by then, not a direction)
        if (_airDir != 0) FacingRight = _airDir > 0;
        _turnLeft = 0f;
        _faceWait = -1f; // the standing turn's wait does not carry into the air
        Play("jump", 0f);
    }

    // Standing still: the standing loop (stand0), and now and then a turn on the spot (stand1). A standing pet looks the way the player
    // does, but not at once: when the two disagree it waits its own random time (T-20261221002830), then plays the turn, and swaps its
    // mirror on the back-of-the-head frame.
    private void Stand(bool ownerFacesRight, float dt)
    {
        if (Action != "stand0" && Action != "stand1") _untilTurn = PetFollow.TurnInterval(_rng); // it just stopped: a whole gap before it turns
        if (_turnLeft > 0)
        {
            Play("stand1", dt);
            if (Frame >= TurnFlipFrame) FacingRight = _turnFacesRight;
            _turnLeft -= dt * 1000f;
            if (_turnLeft > 0) return;
            _untilTurn = PetFollow.TurnInterval(_rng);
            Play("stand0", 0f); // the turn played through: the standing loop starts again
            return;
        }
        if (FacingRight != ownerFacesRight)
        {
            if (_faceWait < 0f) _faceWait = PetFollow.TurnReaction(_rng);
            _faceWait -= dt * 1000f;
            if (_faceWait > 0f) { Play("stand0", dt); return; }
        }
        _faceWait = -1f;
        if (FacingRight != ownerFacesRight || (_untilTurn -= dt * 1000f) <= 0)
        {
            _turnFacesRight = ownerFacesRight; // fixed here: the player may turn again while the turn plays, and the mirror swaps once
            Play("stand1", 0f);
            _turnLeft = Delays("stand1").Sum();
            return;
        }
        Play("stand0", dt);
    }

    // Beside the player at once: on his ground (the safe landing of a new map, a respawn, the 400 px recall, the moment a pet is equipped,
    // and the moment it comes off the rope). teleport starts the Teleport effect at its feet (T-20261214104050); any other placement stops
    // a burst still playing: being equipped and having no ground yet are no teleport. A pet with no ground is put there every frame, so the
    // standing loop keeps playing instead of being held on its first frame.
    internal void Place(PetOwner owner, bool teleport)
    {
        _rng ??= PetFollow.PetRandom(Uid, ItemId, Index, RandomOwnerId);
        if (teleport) Teleport.Start();
        else Teleport.Stop();
        (X, Y, Ground) = PetFollow.Place(Map(), owner.X, owner.Y, Index, owner.Ground);
        FacingRight = owner.FacingRight;
        _turnLeft = 0f;
        _faceWait = -1f;
        _crossWait = -1f;
        _untilTurn = PetFollow.TurnInterval(_rng);
        _air = false;
        _vx = 0f;
        _vy = 0f;
        _airDir = 0;
        _airTime = 0f;
        _cross = null;
        Play("stand0", 0f);
    }

    private void Play(string action, float dt)
    {
        if (action != Action) { Action = action; Frame = 0; Timer = 0; }
        (Frame, Timer) = SceneMath.AdvanceFrame(Frame, Timer, dt * 1000f, Delays(action));
    }

    // The frame delays of one action: the exported delay of each frame, and PetFollow.FrameMs where the pet's export has none (built once per action).
    private List<int> Delays(string action) =>
        _delays.TryGetValue(action, out var d) ? d
            : _delays[action] = Data.Actions[action].Select(f => f.Delay ?? PetFollow.FrameMs).ToList();
}
