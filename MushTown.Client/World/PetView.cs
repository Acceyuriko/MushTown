using MushTown.Shared;

namespace MushTown.Client;

// One pet beside the player (T-20261212142742): the Pet page box it comes from, the art of its kind, its feet and the frame that plays.
// The game keeps one view per equipped pet (GamePets.SyncPets) and the tree steps it: the walk after the player, the turn, the back of
// a climbing player and the frame all happen here, so the draw after the step reads the place it has walked to. The rules themselves
// are PetFollow's (shared, tested headless).
public sealed class PetView : Component
{
    // The four actions a pet needs: its standing loop, the turn it makes on the spot, its walk and the pose on the back of a climbing player.
    public static readonly string[] Actions = { "stand0", "stand1", "move", "hang" };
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
            Play("hang", dt);
            return;
        }
        OnBack = false;
        if (Ground == null || PetFollow.Away(X, Y, owner.X, owner.Y)) Place(owner); // no ground yet, or a straight line of 700 px: back beside him
        float from = X;
        (X, Y, Ground) = PetFollow.Walk(Game.GameMap, X, Y, Ground, PetFollow.SpotX(owner.X, Index), dt);
        if (X != from)
        {
            FacingRight = X > from; // a pet on the move looks the way it walks
            _turnLeft = 0f;         // a walk breaks the turn off
            Play("move", dt);
            return;
        }
        Stand(owner.FacingRight, dt);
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
