using MushTown.Shared;

namespace MushTown.Client;

// One pet beside the player (T-20261212142742): the Pet page box it comes from, the art of its kind, its feet and the frame that plays.
// The game keeps one view per equipped pet (GamePets.SyncPets) and the tree steps it: the walk after the player, the turn, the back of
// a climbing player and the frame all happen here, so the draw after the step reads the place it has walked to. The rules themselves
// are PetFollow's (shared, tested headless).
public sealed class PetView : Component
{
    // The three actions a pet needs: its standing loop, its walk and the pose it wears on the back of a climbing player.
    public static readonly string[] Actions = { "stand1", "move", "hang" };

    public required MushTownGame Game { get; init; }
    public required int Slot { get; init; } // the Pet page box it comes from (which piece it shows)
    public int Index; // its place among the equipped pets this frame (0..2): which side it stands on and how high it rides
    public int Uid; // the pet piece it shows (a take-off or a swap makes a new view)
    public int ItemId;
    public PetArt Data = null!;

    public float X, Y; // the feet
    public FootholdItem? Ground;
    public bool OnBack; // on the back of a climbing player this frame: the scene draws it in front of him
    public bool FacingRight;
    public string Action = "stand1";
    public int Frame;
    public float Timer;

    private readonly Dictionary<string, List<int>> _delays = new();

    public PetArtFrame Now => Data.Actions[Action][Frame];

    public override void Update(float dt)
    {
        var owner = Game.OwnerNow;
        if (owner.OnRope)
        {
            // The pet does not climb (the user's rule): it rides on the player's back, its feet on the player's own feet line and each
            // further pet 8 px higher, so the three are stacked on his 19 px wide body and their hang art covers it.
            Ground = null;
            OnBack = true;
            X = owner.X;
            Y = PetFollow.BackY(owner.Y, Index);
            FacingRight = owner.FacingRight;
            Play("hang", dt);
            return;
        }
        OnBack = false;
        if (Ground == null || PetFollow.Away(X, Y, owner.X, owner.Y)) Place(owner); // no ground yet, or a straight line of 700 px: back beside him
        float from = X;
        (X, Y, Ground) = PetFollow.Walk(Game.GameMap, X, Y, Ground, PetFollow.SpotX(owner.X, Index), dt);
        bool walked = X != from;
        FacingRight = walked ? X > from : owner.FacingRight; // a pet that stands looks the way the player does
        Play(walked ? "move" : "stand1", dt);
    }

    // Beside the player at once: on his ground (the safe landing of a new map, his Teleport, a respawn, and the moment the pet is equipped).
    // A pet with no ground is put there every frame, so the standing loop keeps playing instead of being held on its first frame.
    internal void Place(PetOwner owner)
    {
        (X, Y, Ground) = PetFollow.Place(Game.GameMap, owner.X, owner.Y, Index, owner.Ground);
        FacingRight = owner.FacingRight;
        Play("stand1", 0f);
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
