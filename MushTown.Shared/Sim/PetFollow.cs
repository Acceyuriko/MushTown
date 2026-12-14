namespace MushTown.Shared;

// Where a pet stands beside its owner and how it gets there (T-20261212142742, the user's rules of 2026-12-12): up to three pets
// stand beside the player's feet on the platform he walks on, a straight line of 700 px to him puts a pet back beside him, and a
// player on a rope or ladder carries his pets on his back, all three on his own spot. A pet that cannot walk to its spot jumps up or
// drops off the edge to his platform (T-20261212142949). Pure numbers in, numbers out, plus a Random for the turn gap: the client asks
// every frame and draws the answer, and the tests drive the same code headless.
public static class PetFollow
{
    // The user's rule: the straight line from the pet's feet to the player's feet. Not the path and not the platform.
    public const int TeleportDist = 700;
    public const int SideGap = 40;   // how far the first pet stands from the player's feet
    public const int SideStep = 36;  // a second pet on the same side stands this much further out (a pet is about 46 px wide, so the two do not cover each other)
    public const float WalkSpeed = 160f; // px per second: a little more than the player's own walk (PlayerMover.WalkSpeed 140), so it catches up
    // A pet that stands turns on the spot now and then (T-20261214104049: stand1 is that turn animation, not a standing loop): this long
    // between two turns, picked again after each one. The gap runs from the end of the last turn (its last frame played) to the start of
    // the next one, not from one turn start to the next. 未核实: the WZ has no field for the gap, and no field says a pet turns by itself.
    public const int TurnMinMs = 2500;
    public const int TurnMaxMs = 6000;
    // Most exported pet frames carry their own delay in ms (5002561 180, 5002562/63 210); the six pets 5002197/98/99 and 5002665/66/67
    // carry none, and their frames play at this fixed step. 未核实: no source for the 100; by eye.
    public const int FrameMs = 100;

    // The side pet `index` walks on (its place among the pets, in the order they went on, not its Pet page box): the first on the left,
    // the second on the right, the third on the left again.
    public static int Side(int index) => index % 2 == 0 ? -1 : 1;

    // The x a pet stands at when it is beside the player.
    public static float SpotX(float ownerX, int index) => ownerX + Side(index) * (SideGap + index / 2 * SideStep);

    // The gap to the next turn of a standing pet, both ends included (Random.Next does not reach its upper bound).
    public static int TurnInterval(Random rng) => rng.Next(TurnMinMs, TurnMaxMs + 1);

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

    // A pet that cannot reach its spot on the platform it stands on crosses to the player's own platform (T-20261212142949): it jumps
    // up a step with its own reach (81 px, a little above the player's 75.1 px), or it steps off the edge when his feet are lower.
    // 未核实: the WZ has no jump figure for a pet (jump is one frame and no number); the gravity is the player's and the take-off is
    // a little faster, so a 60 px step is always cleared and the arc looks like his. 81 px up, 0.6 s in the air.
    public const float JumpV0 = -540f;                           // take-off velocity, px per second
    public const float Gravity = PlayerMover.Gravity;            // pull-down on the fall: the player's gravity, not a second number
    public const float JumpUp = JumpV0 * JumpV0 / (2 * Gravity); // how high the feet get: 81 px, at any frame rate

    // What a stuck pet does next: jump up to the player's platform, step off the edge, or wait where it is.
    public enum PetCross { Wait, Jump, Drop }

    // The line a platform runs at another column: walking from `col` along the platform whose line is `line` there, one column at a
    // time (the same step the walk takes). Null when the platform ends before the walk gets there: a gap, a wall, another platform.
    private static int? LineAt(MapData map, int col, int line, int to)
    {
        int dir = Math.Sign(to - col);
        for (int c = col; c != to; c += dir)
        {
            var step = SceneMath.StepTo(map.Footholds, c + dir, line);
            if (step == null) return null;
            line = SceneMath.FootholdY(step, c + dir);
        }
        return line;
    }

    // Whether the player's feet are on the pet's own platform: walking from its column toward his, one column at a time at the pet's
    // own line, the floor holds all the way and ends at his height. A ramp, a slope or a floor cut into pieces says yes; a platform
    // above or below him says no.
    private static bool OnItsPlatform(MapData map, FootholdItem ground, float x, float ownerX, float ownerY)
    {
        int from = (int)Math.Floor(x);
        var line = LineAt(map, from, SceneMath.FootholdY(ground, from), (int)Math.Floor(ownerX));
        // The 2 px is no height tolerance standing in for the walk: LineAt has already walked every column from here to him, and only the
        // rounding of the two end columns is left to absorb (a ramp's line is rounded to whole px).
        return line != null && Math.Abs(line.Value - ownerY) <= 2;
    }

    // The last column the platform reaches from `col` in `dir`, one column at a time (the same step the walk takes): a gap, a wall or
    // the end of its pieces stops it there.
    private static int LineEnd(MapData map, int col, int line, int dir)
    {
        for (; ; col += dir)
        {
            var step = SceneMath.StepTo(map.Footholds, col + dir, line);
            if (step == null) return col;
            line = SceneMath.FootholdY(step, col + dir);
        }
    }

    // The two ends of its own platform: the last column it reaches walking left and walking right.
    private static (int Left, int Right) Ends(MapData map, FootholdItem ground, float x)
    {
        int col = (int)Math.Floor(x), line = SceneMath.FootholdY(ground, col);
        return (LineEnd(map, col, line, -1), LineEnd(map, col, line, 1));
    }

    // The end a dropping pet goes over: one it can walk to, and that has a floor to come down on under that very column, the nearer of
    // the two. Null when neither end works: a wall in the way, or the edge looks out on a pit.
    private static float? DropEnd(MapData map, FootholdItem ground, float x, float y)
    {
        var (left, right) = Ends(map, ground, x);
        bool CanDrop(int end)
        {
            // its own floor is at its feet, so only a line strictly below them is a landing; falling into a pit would end at the 700 px rule
            var g = SceneMath.GroundBelow(map.Footholds, end, (int)Math.Ceiling(y) + 1);
            return SceneMath.StopBeforeWall(map.Footholds, x, end, y, 1) == end && g != null && SceneMath.FootholdY(g, end) >= y + 2;
        }
        bool leftOk = CanDrop(left), rightOk = CanDrop(right);
        if (leftOk && rightOk) return x - left <= right - x ? left : right;
        return leftOk ? left : rightOk ? right : null;
    }

    // The move of a pet that cannot walk any further on its own platform, and the x it flies to. His feet are on that same platform ->
    // it is a wall or the end of a shared floor, and it waits. His feet are lower -> over an edge it goes, and To is that edge: it walks
    // there and comes down from the column whose floor was checked. Higher -> a jump, and To is the column it has to reach, its own or
    // the one 1 px toward him (a stair's cliff stops the pet 1 px before the wall that holds his platform's edge up, and the drift of the
    // jump carries it over that pixel). The judge and the flight use that one column, so a pet never judges a jump it then comes down
    // from and jumps again: 1010000, his floor ends at 309, its spot is past that, and aiming at the spot made it hop in place forever.
    // Wait leaves To at the feet. The 1 px back from the jump's top keeps a step of 80 px (the tallest the exported maps have) reachable.
    public static (PetCross Cross, float To) Cross(MapData map, FootholdItem? ground, FootholdItem? his, float x, float y, float ownerX, float ownerY)
    {
        if (ground == null || his == null) return (PetCross.Wait, x);
        if (OnItsPlatform(map, ground, x, ownerX, ownerY)) return (PetCross.Wait, x);
        if (ownerY > y + 2)
        {
            var edge = DropEnd(map, ground, x, y);
            return edge == null ? (PetCross.Wait, x) : (PetCross.Drop, edge.Value);
        }
        int col = (int)Math.Floor(x), hisCol = (int)Math.Floor(ownerX), hisLine = SceneMath.FootholdY(his, hisCol), to = col;
        var line = LineAt(map, hisCol, hisLine, col);
        if (line == null)
        {
            to = col + Math.Sign(hisCol - col);
            line = LineAt(map, hisCol, hisLine, to);
        }
        // and no wall taller than the jump stands in the way of that 1 px: pinned against one, it would come down where it left and jump again
        bool open = SceneMath.StopBeforeWall(map.Footholds, x, to, y, (int)JumpUp) == to;
        return line != null && y - line.Value <= JumpUp - 1 && open ? (PetCross.Jump, to) : (PetCross.Wait, x);
    }

    // One step of a pet in the air: toward toX at the walk speed, gravity pulls it down, a wall ahead stops the drift, and it lands
    // like the player does (a platform catches it only on the way down, never pushes it up through the line). The ground it lands on
    // is returned with a vy of 0; null while it still flies.
    public static (float X, float Y, float Vy, FootholdItem? Ground) Fly(MapData map, float x, float y, float vy, float toX, float dt)
    {
        float nx = SceneMath.StopBeforeWall(map.Footholds, x, StepX(x, toX, dt), y);
        float ny = y + vy * dt + Gravity * dt * dt / 2f; // the exact step of a constant pull: the top is JumpUp at every frame rate
        vy += Gravity * dt;
        if (vy > 0)
        {
            int ix = (int)Math.Floor(nx);
            var g = SceneMath.GroundBelow(map.Footholds, ix, (int)Math.Ceiling(y));
            // A one-way platform catches the feet only on the way down through its line: a pet that steps off the edge falls past the
            // platform it stood on (its feet start exactly on that line), and a lower one catches it.
            if (g != null && y < SceneMath.FootholdY(g, ix) && ny >= SceneMath.FootholdY(g, ix)) return (nx, SceneMath.FootholdY(g, ix), 0f, g);
        }
        return (nx, ny, vy, null);
    }

    // One step of the walk toward the pet's spot on its own platform: the feet follow the slope at every pixel column, and the pet
    // stops on the last column of its platform instead of walking off it (PetView asks Cross there: up a step, down an edge, or waits).
    // A wall ahead stops it 1 px before the wall, as it stops the player, and a 1 px seam in the floor is no wall (PlayerMover.WalkStepUp).
    public static (float X, float Y, FootholdItem? Ground) Walk(MapData map, float x, float y, FootholdItem? ground, float toX, float dt)
    {
        if (ground == null) return (x, y, null);
        // always the wall, even when it is the column the pet already stands on: the next step would walk through it otherwise
        float nx = SceneMath.StopBeforeWall(map.Footholds, x, StepX(x, toX, dt), y, 1);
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

    // The safe place for a pet that has to be put beside its owner again (a new map, the player's respawn, the 700 px rule, the moment
    // a pet is equipped): its spot, on the ground the owner stands on. A spot past the end of his platform is pulled back to that end,
    // so the pet starts on his own platform rather than on another one; only a player in the air has no ground of his own, and then the
    // pet takes the ground under the spot.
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
