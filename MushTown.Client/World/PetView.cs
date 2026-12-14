using MushTown.Shared;

namespace MushTown.Client;

// One pet beside the player (T-20261212142742): the Pet page box it comes from, the art of its kind, its feet and the frame that plays.
// The game keeps one view per equipped pet (GamePets.SyncPets) and the tree steps it: the walk after the player, the jump up to his
// platform and the drop off an edge (T-20261212142949), the turn, the back of a climbing player and the frame all happen here, so the
// draw after the step reads the place it has walked to. The rules themselves are PetFollow's (shared, tested headless).
public sealed class PetView : Component
{
    // The five actions a pet needs: its standing loop, the turn it makes on the spot, its walk, its one air frame and the pose on the
    // back of a climbing player.
    public static readonly string[] Actions = { "stand0", "stand1", "move", "jump", "hang" };
    // The frame of stand1 whose art shows the back of the pet's head on all nine pets: the mirror is safe to swap there, the flip is not seen.
    internal const int TurnFlipFrame = 3;

    public required MushTownGame Game { get; init; }
    public required int Slot { get; init; } // the Pet page box it comes from (which piece it shows)
    public int Index; // its place among the equipped pets this frame (0..2): which side it stands on
    public int Uid; // the pet piece it shows (a take-off or a swap makes a new view)
    public int ItemId;
    public PetArt Data = null!;

    public float X, Y; // the feet
    public FootholdItem? Ground;
    public bool OnBack; // on the back of a climbing player this frame: the scene draws it in front of him
    public bool FacingRight;
    public string Action = "stand0";
    public int Frame;
    public float Timer;

    private readonly Dictionary<string, List<int>> _delays = new();
    private readonly Random _rng = new();
    private float _turnLeft;  // ms of the turn animation left; 0 = not turning
    private float _untilTurn; // ms of standing left before it turns on its own
    private bool _turnFacesRight; // the way it looks when the turn is over, kept from the frame the turn began
    private bool _air;        // in the air by its own jump or a drop off an edge: the fly step runs and Ground is null
    private float _vy;        // px per second, positive falls: only read while it is in the air
    private float? _cross;    // the x a crossing pet goes to: the edge it walks to and drops from, or the column it jumps to (null: its spot)

    public PetArtFrame Now => Data.Actions[Action][Frame];

    public override void Update(float dt)
    {
        var owner = Game.OwnerNow;
        if (owner.OnRope)
        {
            // The pet does not climb (the user's rule): it rides on the player's own spot, so the three are one pile there and the hang art
            // of the one drawn last covers the others (only that one shows, which is what the user asked for).
            Ground = null;
            OnBack = true;
            X = owner.X;
            Y = owner.Y;
            FacingRight = owner.FacingRight;
            _turnLeft = 0f;
            _air = false;
            Play("hang", dt);
            return;
        }
        OnBack = false;
        if ((!_air && Ground == null) || PetFollow.Away(X, Y, owner.X, owner.Y)) Place(owner); // no ground yet, or a straight line of 700 px: back beside him
        // A crossing pet goes to the column its jump or drop was judged on; a walking one goes to its spot.
        float to = _cross ?? PetFollow.SpotX(owner.X, Index);
        if (_air)
        {
            (X, Y, _vy, Ground) = PetFollow.Fly(Game.GameMap, X, Y, _vy, to, dt);
            if (Ground == null) Play("jump", 0f);     // the only air art there is: one frame, held until it comes down
            else { _air = false; _cross = null; }     // it lands: the next step walks to its spot (Stand re-arms the turn gap)
            return;
        }
        float from = X;
        (X, Y, Ground) = PetFollow.Walk(Game.GameMap, X, Y, Ground, to, dt);
        if (X != from)
        {
            FacingRight = X > from; // a pet on the move looks the way it walks
            _turnLeft = 0f;         // a walk breaks the turn off
            Play("move", dt);
            return;
        }
        Cross(owner); // stuck: up a step to his platform, over the edge, or it waits where it stands
        if (_air) return;
        Stand(owner.FacingRight, dt);
    }

    // It cannot walk any further on its own platform: jump up to the player's, or go over the edge when his feet are lower (PetFollow.Cross
    // decides; a wall or a platform out of reach means it waits where it is). It keeps the x of that decision for the whole crossing: a drop
    // walks to that edge and comes down from it, a jump flies to that column, and the pet lands on the platform the judge looked at.
    private void Cross(PetOwner owner)
    {
        var (move, to) = PetFollow.Cross(Game.GameMap, Ground, owner.Ground, X, Y, owner.X, owner.Y);
        if (move == PetFollow.PetCross.Wait) { _cross = null; return; }
        _cross = to;
        if (move == PetFollow.PetCross.Drop && X != to) return; // walk to the edge first
        _air = true;
        _vy = move == PetFollow.PetCross.Jump ? PetFollow.JumpV0 : 0f; // a drop starts from rest: gravity does the rest
        Ground = null;
        // it looks the way it jumps; a drop keeps the way it walked to the edge (its spot is the edge by then, not a direction)
        if (move == PetFollow.PetCross.Jump) FacingRight = to > X;
        _turnLeft = 0f;
        Play("jump", 0f);
    }

    // Standing still: the standing loop (stand0), and now and then a turn on the spot (stand1). A standing pet looks the way the player
    // does, but not at once: when the two disagree it plays the turn, and swaps its mirror on the back-of-the-head frame.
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
        if (FacingRight != ownerFacesRight || (_untilTurn -= dt * 1000f) <= 0)
        {
            _turnFacesRight = ownerFacesRight; // fixed here: the player may turn again while the turn plays, and the mirror swaps once
            Play("stand1", 0f);
            _turnLeft = Delays("stand1").Sum();
            return;
        }
        Play("stand0", dt);
    }

    // Beside the player at once: on his ground (the safe landing of a new map, his Teleport, a respawn, and the moment the pet is equipped).
    // A pet with no ground is put there every frame, so the standing loop keeps playing instead of being held on its first frame.
    internal void Place(PetOwner owner)
    {
        (X, Y, Ground) = PetFollow.Place(Game.GameMap, owner.X, owner.Y, Index, owner.Ground);
        FacingRight = owner.FacingRight;
        _turnLeft = 0f;
        _untilTurn = PetFollow.TurnInterval(_rng);
        _air = false;
        _vy = 0f;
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
