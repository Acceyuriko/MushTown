namespace MushTown.Shared;

// Where a pet stands beside its owner and how it gets there (T-20261212142742, the user's rules of 2026-12-12): up to three pets
// stand beside the player's feet on the platform he walks on, a straight line of 400 px to him puts a pet back beside him, and a
// player on a rope or ladder carries his pets on his back, all three on his own spot. A pet that cannot walk to its spot jumps up or
// drops off the edge to his platform (T-20261212142949). Its jump is the player's own jump, it can jump diagonally, and when it cannot
// land on the player's platform it jumps anyway and tries again after every landing (T-20261214230020). Pure numbers in, numbers out,
// plus a Random for the turn gap: the client asks every frame and draws the answer, and the tests drive the same code headless.
public static class PetFollow
{
    // The user's rule: the straight line from the pet's feet to the player's feet. Not the path and not the platform.
    public const int TeleportDist = 400; // the user cut it down on 2026-12-16 (too wide before). The pets other players see run this same rule on their own screen
    public const int SideGap = 40;   // how far the first pet stands from the player's feet
    public const int SideStep = 36;  // a second pet on the same side stands this much further out (a pet is about 46 px wide, so the two do not cover each other)
    public const float WalkSpeed = 160f; // px per second: a little more than the player's own walk (PlayerMover.WalkSpeed 140), so it catches up
    // A pet that stands turns on the spot now and then (T-20261214104049: stand1 is that turn animation, not a standing loop): this long
    // between two turns, picked again after each one. The gap runs from the end of the last turn (its last frame played) to the start of
    // the next one, not from one turn start to the next. 未核实: the WZ has no field for the gap, and no field says a pet turns by itself.
    public const int TurnMinMs = 2500;
    public const int TurnMaxMs = 6000;
    // The pets of one player do not start together (T-20261221002830): a pet waits its own random time before it turns to the player's
    // new facing, and before it jumps or steps off an edge. The waits keep a pet's turns and jumps out of step with the other two;
    // they are drawn once for each turn or crossing and then counted down, never re-rolled every frame. 未核实: the WZ has no field for either.
    public const int TurnReactMinMs = 0;
    public const int TurnReactMaxMs = 600;
    public const int CrossPauseMinMs = 0;
    public const int CrossPauseMaxMs = 500;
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

    // The wait before a standing pet turns to the player's new facing, and before a stuck pet jumps or steps off an edge.
    public static int TurnReaction(Random rng) => rng.Next(TurnReactMinMs, TurnReactMaxMs + 1);
    public static int CrossPause(Random rng) => rng.Next(CrossPauseMinMs, CrossPauseMaxMs + 1);

    // A pet's own random source: the piece's Uid keeps our three apart; a peer pet (Uid 0) also mixes in its owner's player id, so
    // two players with the same pet and index do not move as one. The same pet always gets the same schedule, so the tests and shots
    // repeat; ownerId 0 is our own pets (and the cash shop preview).
    public static Random PetRandom(int uid, int itemId, int index, int ownerId) =>
        new(unchecked(uid * 31 + itemId * 17 + index * 7919 + ownerId * 104729));

    // Whether the straight line is 400 px (TeleportDist) or more: the pet is put back beside the player.
    public static bool Away(float x, float y, float ownerX, float ownerY)
    {
        float dx = ownerX - x, dy = ownerY - y;
        return dx * dx + dy * dy >= (float)TeleportDist * TeleportDist;
    }

    // The ground another player stands on, read from his State (T-20261212142743): a pet that follows a player on another screen has only his
    // feet to go by, not his mover. His feet are on a foothold when that foothold's line at his column is within a pixel of his height; in the
    // air (a jump, a fall, a hop) there is no ground, as it is for the mover himself, and a pet then waits and walks to the ground under its spot.
    public static FootholdItem? OwnerGround(MapData map, float x, float y)
    {
        int col = (int)Math.Floor(x);
        var ground = SceneMath.GroundBelow(map.Footholds, col, (int)Math.Floor(y) - 1);
        return ground != null && Math.Abs(SceneMath.FootholdY(ground, col) - y) <= 1f ? ground : null;
    }

    // One step toward toX: at most WalkSpeed * dt, and it stops on the spot (no step past it, so a settled pet does not shake).
    public static float StepX(float x, float toX, float dt)
    {
        float d = toX - x, most = WalkSpeed * dt;
        return Math.Abs(d) <= most ? toX : x + Math.Sign(d) * most;
    }

    // A pet that cannot reach its spot on the platform it stands on crosses to the player's own platform (T-20261212142949): it jumps
    // up toward it or steps off the edge when his feet are lower (T-20261214230020: the jump is the player's own jump, and a jump that
    // cannot land on his platform is still tried, again and again). Take-off, gravity, air drift, fall cap and wall step are the ones
    // in PlayerMover, so the high point is the player's normal jump (JumpV0² / 2 Gravity = 75.1 px). The walk speed stays the pet's
    // own 160, a little above the player's 140, and the air's cap is that same walk speed. 未核实: the WZ has no pet jump figure; the
    // user's rule is that the pet jumps as the player does.
    public const float JumpV0 = PlayerMover.JumpV0;
    public const float Gravity = PlayerMover.Gravity;
    public const float JumpUp = JumpV0 * JumpV0 / (2 * Gravity); // 75.1 px, at any frame rate
    private const float AirStep = 1f / 240f; // 未核实: the 240 is ours, not the WZ's; fixed steps make 1/30 s and 1/60 s land on the same x

    // What a stuck pet does next: jump up to the player's platform, try that jump when it cannot land there (it jumps all the same and
    // tries again after every landing), step off the edge, or wait where it is.
    public enum PetCross { Wait, Jump, TryJump, Drop }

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
    // above or below him says no. The floor line does not see walls (StepTo follows floors only); the caller checks StopBeforeWall where
    // a wall changes the wait or the jump.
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
            // its own floor is at its feet, so only a line strictly below them is a landing; falling into a pit would end at the 400 px rule
            var g = SceneMath.GroundBelow(map.Footholds, end, (int)Math.Ceiling(y) + 1);
            return SceneMath.StopBeforeWall(map.Footholds, x, end, y, PlayerMover.WalkStepUp) == end && g != null && SceneMath.FootholdY(g, end) >= y + 2;
        }
        bool leftOk = CanDrop(left), rightOk = CanDrop(right);
        if (leftOk && rightOk) return x - left <= right - x ? left : right;
        return leftOk ? left : rightOk ? right : null;
    }

    // The move of a pet that cannot walk any further on its own platform, and the x it flies to. His feet are on that same platform and
    // the walk reaches him without a wall -> it waits (the end of a shared floor, or a wall so low it is a seam). A wall between them on
    // that floor is not a wait: the jump judge below decides. His feet are lower -> over an edge it goes, and To is that edge: it walks
    // there and comes down from the column whose floor was checked. Higher -> it jumps toward him (To is his x): Jump when the flight
    // lands on his platform and the walk from the landing reaches him, TryJump when it does not. The judge runs the very flight the pet
    // will fly, with the same take-off and the same air, so a Jump always lands on his platform and can walk to him; a TryJump is only
    // an attempt, and after the landing the pet walks or jumps toward him again. A pet does not stop because an attempt failed: the user's
    // rule is that trying again is what it does.
    public static (PetCross Cross, float To) Cross(MapData map, FootholdItem? ground, FootholdItem? his, float x, float y, float ownerX, float ownerY)
    {
        if (ground == null || his == null) return (PetCross.Wait, x);
        if (OnItsPlatform(map, ground, x, ownerX, ownerY)
            && SceneMath.StopBeforeWall(map.Footholds, x, ownerX, y, PlayerMover.WalkStepUp) == ownerX)
            return (PetCross.Wait, x);
        if (ownerY > y + 2)
        {
            var edge = DropEnd(map, ground, x, y);
            return edge == null ? (PetCross.Wait, x) : (PetCross.Drop, edge.Value);
        }
        if (y - ownerY > JumpUp) return (PetCross.TryJump, ownerX);
        int dir = Math.Sign(ownerX - x);
        var (landingX, landed) = Landing(map, x, y, dir, y + 2);
        if (landed == null || !OnItsPlatform(map, landed, landingX, ownerX, ownerY)) return (PetCross.TryJump, ownerX);
        int landingY = SceneMath.FootholdY(landed, (int)Math.Floor(landingX));
        return SceneMath.StopBeforeWall(map.Footholds, landingX, ownerX, landingY, PlayerMover.WalkStepUp) == ownerX
            ? (PetCross.Jump, ownerX)
            : (PetCross.TryJump, ownerX);
    }

    // The first landing of a jump from (x, y), with the pet holding dir toward him the whole way: the flight PetView flies, one fixed
    // air step at a time, until the feet come down on a platform. lowest is the height past which a pet that hits nothing has fallen
    // below the step it started on; then there is no landing. The landing x is the feet's x on that step.
    private static (float X, FootholdItem? Ground) Landing(MapData map, float x, float y, int dir, float lowest)
    {
        float vx = dir * WalkSpeed, vy = JumpV0, rest = 0f;
        while (y <= lowest)
        {
            var (nx, ny, nvx, nvy, g) = Fly(map, x, y, vx, vy, dir, AirStep, ref rest);
            x = nx;
            y = ny;
            vx = nvx;
            vy = nvy;
            if (g != null) return (x, g);
        }
        return (x, null);
    }

    // One step of a pet in the air, with the player's own air rules (PlayerMover.Update): weak drift toward dir up to the pet's walk
    // speed 160 (the air's cap is the pet's own walk speed), no Vr clamp (the pet's walk does not clamp one either), a wall ahead
    // stops the drift and kills vx, and the feet land as the player's do (a platform catches them only on the way down, never pushes
    // them up through its line). The vertical move is the exact step of a constant pull, so the top is the player's JumpV0² / 2
    // Gravity = 75.1 px. The air runs in fixed AirStep steps and the seconds left over wait in rest for the next call, so any frame
    // rate runs the same steps and lands on the same x. The ground it lands on is returned with a vy of 0; null while it flies.
    public static (float X, float Y, float Vx, float Vy, FootholdItem? Ground) Fly(MapData map, float x, float y, float vx, float vy, int dir, float dt, ref float rest)
    {
        int steps = (int)((rest + dt + AirStep * 1e-3f) / AirStep);
        rest += dt - steps * AirStep;
        if (rest < 0f) rest = 0f;
        for (int i = 0; i < steps; i++)
        {
            vx = Math.Clamp(vx + dir * PlayerMover.AirAccel * AirStep, -WalkSpeed, WalkSpeed);
            float rawX = x + vx * AirStep;
            float nx = SceneMath.StopBeforeWall(map.Footholds, x, rawX, y, PlayerMover.WalkStepUp);
            if (nx != rawX) vx = 0f; // hit a wall: momentum dies here, as it does for the player
            float nvy = Math.Min(vy + Gravity * AirStep, PlayerMover.MaxFall);
            float ny = y + (vy + nvy) * 0.5f * AirStep;
            if (nvy > 0)
            {
                int ix = (int)Math.Floor(nx);
                var g = SceneMath.GroundBelow(map.Footholds, ix, (int)Math.Ceiling(y));
                // A one-way platform catches the feet only on the way down through its line: a pet that steps off the edge falls past
                // the platform it stood on (its feet start exactly on that line), and a lower one catches it.
                if (g != null && y < SceneMath.FootholdY(g, ix) && ny >= SceneMath.FootholdY(g, ix))
                {
                    rest = 0f;
                    return (nx, SceneMath.FootholdY(g, ix), vx, 0f, g);
                }
            }
            x = nx;
            y = ny;
            vy = nvy;
        }
        return (x, y, vx, vy, null);
    }

    // One step of the walk toward the pet's spot on its own platform: the feet follow the slope at every pixel column, and the pet
    // stops on the last column of its platform instead of walking off it (PetView asks Cross there: up toward him, down an edge, or
    // waits). A wall ahead stops it 1 px before the wall, as it stops the player, and a 1 px seam in the floor is no wall
    // (PlayerMover.WalkStepUp, the rule both use).
    public static (float X, float Y, FootholdItem? Ground) Walk(MapData map, float x, float y, FootholdItem? ground, float toX, float dt)
    {
        if (ground == null) return (x, y, null);
        // always the wall, even when it is the column the pet already stands on: the next step would walk through it otherwise
        float nx = SceneMath.StopBeforeWall(map.Footholds, x, StepX(x, toX, dt), y, PlayerMover.WalkStepUp);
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

    // The safe place for a pet that has to be put beside its owner again (a new map, the player's respawn, the 400 px rule, the moment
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
