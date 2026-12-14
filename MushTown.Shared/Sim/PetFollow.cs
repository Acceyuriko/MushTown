namespace MushTown.Shared;

// Where a pet stands beside its owner and how it walks there (T-20261212142742, the user's rules of 2026-12-12): up to three pets
// stand beside the player's feet on the platform he walks on, a straight line of 700 px to him puts a pet back beside him, and a
// player on a rope or ladder carries his pets on his back. Pure numbers in, numbers out: the client asks every frame and draws the
// answer, and the tests drive the same code headless.
public static class PetFollow
{
    // The user's rule: the straight line from the pet's feet to the player's feet. Not the path and not the platform.
    public const int TeleportDist = 700;
    public const int SideGap = 40;   // how far the first pet stands from the player's feet
    public const int SideStep = 36;  // a second pet on the same side stands this much further out (a pet is about 46 px wide, so the two do not cover each other)
    public const float WalkSpeed = 160f; // px per second: a little more than the player's own walk (PlayerMover.WalkSpeed 140), so it catches up
    // On the back of a climbing player (T-20261214104048): pet `index` (0..2) rides with its feet on the player's own feet line, each further
    // pet RopeStepY higher, so the three lie on his body instead of hanging off it (his climbing body is 19 px wide, x -8..11). The three
    // overlap on purpose: they are stacked on one spot, and the hang art of each covers the one behind it. 未核实: the official offset is not
    // in the WZ (every pet frame carries z = 0 and no field is relative to the player), so this comes from the hang art (36..52 px above the pet's feet).
    public const int RopeStepY = 8;
    // Most exported pet frames carry their own delay in ms (5002561 180, 5002562/63 210); the six pets 5002197/98/99 and 5002665/66/67
    // carry none, and their frames play at this fixed step. 未核实: no source for the 100; by eye.
    public const int FrameMs = 100;

    // The side pet `index` walks on (its place among the pets, in the order they went on, not its Pet page box): the first on the left,
    // the second on the right, the third on the left again.
    public static int Side(int index) => index % 2 == 0 ? -1 : 1;

    // The x a pet stands at when it is beside the player.
    public static float SpotX(float ownerX, int index) => ownerX + Side(index) * (SideGap + index / 2 * SideStep);

    // The back of a climbing player: the feet of pet `index` ride this high above his feet (the first on the line of his feet). It keeps
    // his x, whichever way he faces: his back is 19 px wide, so any sideways offset would put a pet off his body.
    public static float BackY(float ownerY, int index) => ownerY - index * RopeStepY;

    // Whether the straight line is 700 px or more: the pet is put back beside the player.
    public static bool Away(float x, float y, float ownerX, float ownerY)
    {
        float dx = ownerX - x, dy = ownerY - y;
        return dx * dx + dy * dy >= (float)TeleportDist * TeleportDist;
    }

    // One step toward toX: at most WalkSpeed * dt, and it stops on the spot (no step past it, so a settled pet does not shake).
    public static float StepX(float x, float toX, float dt)
    {
        float d = toX - x, most = WalkSpeed * dt;
        return Math.Abs(d) <= most ? toX : x + Math.Sign(d) * most;
    }

    // One step of the walk toward the pet's spot on its own platform: the feet follow the slope at every pixel column, and the pet
    // stops on the last column of its platform instead of walking off it (a pet never jumps between platforms: T-20261212142949).
    public static (float X, float Y, FootholdItem? Ground) Walk(MapData map, float x, float y, FootholdItem? ground, float toX, float dt)
    {
        float nx = StepX(x, toX, dt);
        if (ground == null) return (x, y, null);
        // the columns from here to there, one by one: a 2.7 px stride would skip the joint pixel of a slope (the mover walks 1 px at a time too)
        int gx = (int)Math.Floor(x), tx = (int)Math.Floor(nx), dir = Math.Sign(tx - gx);
        for (int c = gx; c != tx; c += dir)
        {
            var step = SceneMath.StepTo(map.Footholds, c + dir, SceneMath.FootholdY(ground, c + dir));
            if (step == null) return (c, SceneMath.FootholdY(ground, c), ground); // its platform ends here: it waits on this column
            ground = step;
        }
        return (nx, SceneMath.FootholdY(ground, tx), ground);
    }

    // The safe place for a pet that has to be put beside its owner again (a new map, the player's Teleport, the 700 px rule, the moment
    // a pet is equipped): its spot, on the ground the owner stands on. A spot past the end of his platform is pulled back to that end,
    // so the pet never drops onto another platform below (too far to walk back); only a player in the air has no ground of his own, and
    // then the pet takes the ground under the spot.
    public static (float X, float Y, FootholdItem? Ground) Place(MapData map, float ownerX, float ownerY, int index, FootholdItem? ownerGround)
    {
        float x = SpotX(ownerX, index);
        if (ownerGround != null)
        {
            x = Math.Clamp(x, Math.Min(ownerGround.X1, ownerGround.X2), Math.Max(ownerGround.X1, ownerGround.X2));
            return (x, SceneMath.FootholdY(ownerGround, (int)Math.Floor(x)), ownerGround);
        }
        int col = (int)Math.Floor(x);
        var ground = SceneMath.GroundBelow(map.Footholds, col, (int)Math.Floor(ownerY));
        return ground == null ? (x, ownerY, null) : (x, SceneMath.FootholdY(ground, col), ground);
    }
}
