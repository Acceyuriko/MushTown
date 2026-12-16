using MushTown.Shared;

namespace MushTown.Tests;

// Where a pet stands beside the player, how it walks there and when it is put back (PetFollow, T-20261212142742): the sides, the
// 400 px straight line, the slope, the end of the platform, and the safe spot of a new map or a Teleport.
[TestClass]
public class PetFollowTests
{
    private static FootholdItem Fh(int x1, int y1, int x2, int y2) => new() { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 };

    private static MapData Map(params FootholdItem[] footholds) => new()
    {
        Info = new MapInfo { VrLeft = -1000, VrRight = 2000, VrTop = -2000, VrBottom = 2000 },
        Footholds = footholds.ToList(),
    };

    // Only the decision of Cross, for the cases that do not care where the pet flies to.
    private static PetFollow.PetCross Move(MapData map, FootholdItem? ground, FootholdItem? his, float x, float y, float ownerX, float ownerY)
        => PetFollow.Cross(map, ground, his, x, y, ownerX, ownerY).Cross;

    // A jump flown with the pet's own air rules (PetFollow.Fly) until it lands: its landing x and feet, the ground, and the highest
    // point its feet reach. dt is the caller's frame (1/30 s, 1/60 s); the air rounds it to its fixed steps.
    private static (float X, float Y, FootholdItem? Ground, float Top) Jump(MapData map, float x, float y, int dir, float dt = 1f / 60f)
    {
        float vx = dir * PetFollow.WalkSpeed, vy = PetFollow.JumpV0, rest = 0f, top = y;
        FootholdItem? ground = null;
        for (int i = 0; i < 600 && ground == null; i++)
        {
            (x, y, vx, vy, ground) = PetFollow.Fly(map, x, y, vx, vy, dir, dt, ref rest);
            top = Math.Min(top, y);
        }
        return (x, y, ground, top);
    }

    [TestMethod]
    public void TheSpots_SitOnBothSides_AndTheThirdGoesOutAgain()
    {
        Assert.AreEqual(-1, PetFollow.Side(0));
        Assert.AreEqual(1, PetFollow.Side(1));
        Assert.AreEqual(-1, PetFollow.Side(2));
        Assert.AreEqual(960f, PetFollow.SpotX(1000, 0));
        Assert.AreEqual(1040f, PetFollow.SpotX(1000, 1));
        Assert.AreEqual(924f, PetFollow.SpotX(1000, 2));
    }

    // A standing pet turns on the spot now and then (T-20261214104049: stand1 is that turn, not a standing loop). The gap is 2.5 to 6 s,
    // both ends included, and it moves from one turn to the next. 未核实: the WZ has no field for the gap (no source for the two numbers).
    [TestMethod]
    public void TheTurnGapOfAStandingPet_Is2s5To6s_AndItMoves()
    {
        var rng = new Random(1);
        int min = int.MaxValue, max = int.MinValue;
        for (int i = 0; i < 1000; i++)
        {
            int ms = PetFollow.TurnInterval(rng);
            Assert.IsTrue(ms >= 2500 && ms <= 6000, $"{ms} ms is outside the 2.5 to 6 s between two turns");
            min = Math.Min(min, ms);
            max = Math.Max(max, ms);
        }
        Assert.IsTrue(max - min > 1000, $"the gap is not one number: {min}..{max}");
    }

    // The user's rule is the straight line between the two feet: 400 px or more puts the pet back, whatever the direction (the user cut the old, wider
    // range down to 400 on 2026-12-16).
    [TestMethod]
    public void TheDistance_IsTheStraightLine_And400PutsThePetBack()
    {
        Assert.AreEqual(400, PetFollow.TeleportDist);
        Assert.IsFalse(PetFollow.Away(0, 0, 399, 0));
        Assert.IsTrue(PetFollow.Away(0, 0, 400, 0));
        Assert.IsTrue(PetFollow.Away(0, 0, -400, 0));
        Assert.IsTrue(PetFollow.Away(0, 0, 0, 400), "the height alone counts");
        Assert.IsFalse(PetFollow.Away(0, 0, 280, 280)); // 396 px
        Assert.IsTrue(PetFollow.Away(0, 0, 290, 290));  // 410 px
    }

    [TestMethod]
    public void TheWalk_MovesAtTheWalkSpeed_AndStopsOnTheSpot()
    {
        Assert.AreEqual(16f, PetFollow.StepX(0, 100, 0.1f)); // 160 px per second
        Assert.AreEqual(-16f, PetFollow.StepX(0, -100, 0.1f));
        Assert.AreEqual(5f, PetFollow.StepX(0, 5, 0.1f), "the last step lands on the spot, not past it");
        Assert.AreEqual(5f, PetFollow.StepX(5, 5, 0.1f));
    }

    [TestMethod]
    public void TheWalk_FollowsTheSlopeOfThePlatform()
    {
        var ground = Fh(0, 100, 200, 140); // 20 px down per 100 px
        var map = Map(ground);
        var (x, y, kept) = PetFollow.Walk(map, 10, 100, ground, 60, 1f);
        Assert.AreEqual(60f, x);
        Assert.AreEqual(SceneMath.FootholdY(ground, 60), y, "the feet ride the slope at the new x");
        Assert.AreEqual(112, (int)y);
        Assert.AreSame(ground, kept);
    }

    [TestMethod]
    public void TheWalk_WaitsOnTheEdgeOfItsPlatform()
    {
        var ground = Fh(0, 100, 100, 100); // a floor 0..100 with nothing beyond
        var map = Map(ground);
        var (x, y, kept) = PetFollow.Walk(map, 50, 100, ground, 300, 1f); // the spot is far past the end
        Assert.AreEqual(100f, x, "the pet stops on the platform's last column");
        Assert.AreEqual(100f, y);
        Assert.AreSame(ground, kept);
    }

    // A wall ahead stops the walk 1 px before it, like the player, and holds it there frame after frame: the wall it already stands
    // against is still a wall (taken for none, the next step walks through it). The end cap a pet is put on does not trap it, and a
    // 1 px seam in the floor is no wall (PlayerMover.WalkStepUp).
    [TestMethod]
    public void TheWalk_StopsBeforeAWall_EveryFrame_AndNotOnItsOwnEndCap()
    {
        var floor = Fh(0, 200, 300, 200);
        var fence = Fh(200, 120, 200, 200); // a wall standing on the floor at x=200
        var map = Map(floor, fence);
        var (x, y, kept) = PetFollow.Walk(map, 100, 200, floor, 260, 1f);
        Assert.AreEqual(199f, x, "it stops 1 px before the wall");
        Assert.AreEqual(200f, y);
        Assert.AreSame(floor, kept);
        float fx = 190; // and it stays there: 30 frames of 1/60 s, each one asked to walk on
        for (int i = 0; i < 30; i++)
        {
            (fx, y, kept) = PetFollow.Walk(map, fx, y, kept, 260, 1f / 60);
            Assert.IsTrue(fx <= 199f, $"frame {i}: {fx} is past the wall at 200");
        }
        Assert.AreEqual(199f, fx, "it still stands against the wall");
        var seam = Fh(150, 199, 150, 200); // a 1 px step in the floor
        Assert.AreEqual(200f, PetFollow.Walk(Map(floor, seam), 100, 200, floor, 200, 1f).X, "a 1 px seam does not stop the walk");
        var cap = Fh(0, 120, 0, 200); // the end cap of the platform it stands on
        var (cx, _, _) = PetFollow.Walk(Map(floor, cap), 0, 200, floor, 60, 1f);
        Assert.AreEqual(60f, cx, "it walks off the column the end cap stands on");
    }

    [TestMethod]
    public void TheWalk_ChangesToTheNextPieceOfTheSameFloor()
    {
        var map = Map(Fh(0, 100, 100, 100), Fh(100, 100, 200, 100)); // the export cuts a floor into pieces: one floor, two footholds
        var (x, y, ground) = PetFollow.Walk(map, 90, 100, map.Footholds[0], 150, 1f);
        Assert.AreEqual(150f, x);
        Assert.AreEqual(100f, y);
        Assert.AreSame(map.Footholds[1], ground);
    }

    [TestMethod]
    public void TheWalk_WithoutGroundDoesNotMove()
    {
        var map = Map(Fh(0, 100, 100, 100));
        var (x, y, ground) = PetFollow.Walk(map, 40, 100, null, 300, 1f);
        Assert.AreEqual(40f, x, "a pet with no ground stays where it is");
        Assert.AreEqual(100f, y);
        Assert.IsNull(ground);
    }

    [TestMethod]
    public void TheSafePlace_OfAPlayerInTheAir_IsTheGroundUnderTheSpot()
    {
        var ground = Fh(0, 100, 100, 100);
        var (x, y, kept) = PetFollow.Place(Map(ground), 40, 90, 0, null);
        Assert.AreEqual(0f, x);
        Assert.AreEqual(100f, y, "the pet stands on the ground under the spot");
        Assert.AreSame(ground, kept);
    }

    // A new map, a Teleport, a respawn and the moment a pet is equipped: the pet lands on the ground the player stands on.
    [TestMethod]
    public void TheSafePlace_IsOnThePlayersGround()
    {
        var slope = Fh(-800, 40, -200, -8);
        var floor = Fh(-1000, 300, 1000, 300);
        var map = Map(slope, floor);
        var (x, y, ground) = PetFollow.Place(map, -600, -4, 1, slope);
        Assert.AreEqual(-560f, x);
        Assert.AreEqual(SceneMath.FootholdY(slope, -560), y);
        Assert.AreSame(slope, ground);
        // a player in the air has no ground of his own: the pet takes the one under the spot
        (x, y, ground) = PetFollow.Place(map, -600, 200, 0, null);
        Assert.AreEqual(-640f, x);
        Assert.AreEqual(300f, y);
        Assert.AreSame(floor, ground);
        Assert.AreEqual(200f, PetFollow.Place(Map(), -600, 200, 0, null).Y, "nothing below: it stands at his height");
    }

    // A pet that cannot walk any further on its platform crosses to the player's own platform (T-20261212142949): up a step the jump
    // clears, over the edge when his feet are lower, and it tries the jump toward his platform even when it cannot land there
    // (T-20261214230020). It waits when it has no ground or he has none (he is in the air), when he is on its own floor and the walk
    // reaches him (a floor cut into pieces, no wall), and when his feet are below it and neither end of its platform has a floor to
    // drop onto (the edge looks out on a pit); a wall on its floor is jumped at, as the test below shows.
    [TestMethod]
    public void TheCross_JumpsUpA60PxStep_TriesWhatItCannotReach_AndWaitsOnItsOwnFloor()
    {
        var low = Fh(0, 200, 200, 200);
        var step = Fh(0, 140, 200, 140);        // 60 px up, over the same columns
        var tooHigh = Fh(0, 80, 200, 80);       // 120 px up
        var toTheSide = Fh(300, 140, 400, 140); // a step up, but not over this column
        var map = Map(low, step, tooHigh, toTheSide);
        Assert.AreEqual(PetFollow.PetCross.Jump, Move(map, low, step, 90, 200, 120, 140));
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, low, tooHigh, 90, 200, 120, 80), "120 px is over the jump: it tries");
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(Map(low, toTheSide), low, toTheSide, 90, 200, 350, 140),
            "his platform is not over this column: it tries toward it");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, low, low, 90, 200, 130, 200), "the same floor: it waits");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, null, step, 90, 200, 120, 140), "a pet with no ground waits");
        // his feet are lower and the floor below reaches past the edge of this one: over it goes
        var ledge = Fh(0, 140, 100, 140);
        var below = Fh(-100, 200, 200, 200);
        var down = Map(ledge, below);
        Assert.AreEqual(PetFollow.PetCross.Drop, Move(down, ledge, below, 100, 140, 140, 200), "his feet are below: over the edge");
    }

    // The pet's jump is the player's own jump: the constants of PlayerMover, so the high point is his 75.1 px and not the old 81 px.
    [TestMethod]
    public void TheJump_IsThePlayersNormalJump_AndItsTopIs75Px1()
    {
        Assert.AreEqual(PlayerMover.JumpV0, PetFollow.JumpV0, "the player's take-off speed");
        Assert.AreEqual(PlayerMover.Gravity, PetFollow.Gravity, "the player's gravity");
        Assert.AreEqual(75.111f, PetFollow.JumpUp, 0.001f, "520² / (2 * 1800)");
        var low = Fh(0, 200, 200, 200);
        var (_, _, ground, top) = Jump(Map(low), 90, 200, 0);
        Assert.AreSame(low, ground);
        // The top is read at the frame's edge, a little under the exact top between two frames of the flight.
        Assert.AreEqual(PetFollow.JumpUp, 200 - top, 0.05f, "the feet rise the player's normal jump, not 81 px");
    }

    // A diagonal jump: his platform is above and to the right, the pet takes off at its walk speed toward him and comes down on his
    // platform, not back on its own. The judge must say Jump here, and the flight it judged lands there.
    [TestMethod]
    public void TheCross_JumpsDiagonally_AndLandsOnHisPlatform()
    {
        var low = Fh(0, 200, 100, 200);
        var his = Fh(160, 140, 400, 140); // 60 px up, 60 px to the right of the edge
        var map = Map(low, his);
        var (move, to) = PetFollow.Cross(map, low, his, 100, 200, 220, 140);
        Assert.AreEqual(PetFollow.PetCross.Jump, move);
        Assert.AreEqual(220f, to, "it heads for his x");
        var (x, y, ground, top) = Jump(map, 100, 200, 1);
        Assert.AreSame(his, ground, "his platform catches it");
        Assert.AreEqual(140f, y);
        Assert.IsTrue(x > 160f, $"it came down to the right of the take-off: {x}");
        Assert.AreEqual(PetFollow.JumpUp, 200 - top, 0.05f);
    }

    // The same step height and the same horizontal distance at 1/30 s and 1/60 s: the fixed air step runs the same steps, so the two
    // frame rates land on the very same x, and both land on his platform. The judge says Jump for that jump.
    [TestMethod]
    public void TheJump_LandsOnTheSameXAt1Over30And1Over60()
    {
        var low = Fh(0, 200, 100, 200);
        var his = Fh(160, 140, 400, 140);
        var map = Map(low, his);
        Assert.AreEqual(PetFollow.PetCross.Jump, Move(map, low, his, 100, 200, 220, 140));
        var (x30, y30, g30, _) = Jump(map, 100, 200, 1, 1f / 30f);
        var (x60, y60, g60, _) = Jump(map, 100, 200, 1, 1f / 60f);
        Assert.AreEqual(x30, x60, 1e-4f, "the landing x is the same at both frame rates");
        Assert.AreEqual(y30, y60);
        Assert.AreSame(his, g30);
        Assert.AreSame(his, g60, "both land on his platform");
    }

    // The user's rule (T-20261214230020): when the jump cannot land on his platform the pet jumps anyway, comes down on its own floor,
    // walks back to its spot and tries again, without the owner moving. A 275 px step is out of the 75.1 px jump; the pet is not put
    // beside him either (275 px is under the 400 px rule).
    [TestMethod]
    public void TheCross_KeepsTryingAfterEveryLanding_WithoutTheOwnerMoving()
    {
        var low = Fh(0, 400, 200, 400);
        var high = Fh(0, 125, 200, 125); // 275 px up
        var map = Map(low, high);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, low, high, 80, 400, 120, 125));
        var (x1, y1, g1, _) = Jump(map, 80, 400, 1);
        Assert.AreSame(low, g1, "the first try lands back on its own floor");
        Assert.AreEqual(400f, y1);
        float wx = x1, wy = y1;
        var wg = g1;
        for (int i = 0; i < 120 && wx != 80; i++) (wx, wy, wg) = PetFollow.Walk(map, wx, wy, wg, 80, 1f / 60);
        Assert.AreEqual(80f, wx, "it walks back to its spot");
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, wg, high, wx, wy, 120, 125), "at its spot it tries again, with him still there");
        var (_, y2, g2, _) = Jump(map, wx, wy, 1);
        Assert.AreSame(low, g2, "the second try lands back on its own floor again");
        Assert.AreEqual(400f, y2);
        Assert.IsFalse(PetFollow.Away(80, 400, 120, 125), "275 px is under 400: it is not put back beside him");
    }

    // The three kinds of a jump that cannot land on his platform: a vertical step too high, his platform not over the pet's column,
    // and an intermediate platform that catches it on the way (1010000's cases in the live test). Each one is TryJump, and the flight
    // that the judge saw is the one that lands back below, not on his platform.
    [TestMethod]
    public void TheCross_TriesTheJump_WhenItIsTooHigh_ToTheSide_OrCaughtByAStep()
    {
        // too high: 180 px, more than the 75.1 px jump
        var low = Fh(0, 200, 400, 200);
        var high = Fh(0, 20, 400, 20);
        var tooHigh = Map(low, high);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(tooHigh, low, high, 100, 200, 120, 20));
        var (_, _, back, _) = Jump(tooHigh, 100, 200, 1);
        Assert.AreSame(low, back);
        // to the side: his platform is 400..600 at 140, the pet's column 100 is not under it (300 px right)
        var side = Fh(400, 140, 600, 140);
        var toTheSide = Map(low, side);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(toTheSide, low, side, 100, 200, 450, 140));
        var (sideX, _, sideGround, _) = Jump(toTheSide, 100, 200, 1);
        Assert.AreSame(low, sideGround, "it lands back on its own long floor");
        Assert.IsTrue(sideX < 400f, "it never reaches his platform's column");
        // an intermediate platform: 60 px above the pet, his 200 px above the pet
        var mid = Fh(0, 140, 400, 140);
        var top = Fh(0, 0, 400, 0);
        var stepped = Map(low, mid, top);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(stepped, low, top, 100, 200, 120, 0));
        var (_, midY, midGround, _) = Jump(stepped, 100, 200, 1);
        Assert.AreSame(mid, midGround, "the intermediate platform catches it, not his");
        Assert.AreEqual(140f, midY);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(stepped, midGround, top, 100, 140, 120, 0),
            "from the intermediate platform it still cannot land on his, so it tries again");
    }

    // Over that edge there is nothing to come down on: it waits at the edge instead of falling into the pit, where the 400 px rule would
    // put it back beside the player, which is the placing the ticket takes out. The floor below covers the middle of the ledge only, so
    // neither end has a landing.
    [TestMethod]
    public void TheCross_WaitsWhenTheEdgeLooksOutOnAPit()
    {
        var ledge = Fh(0, 140, 100, 140);
        var floor = Fh(20, 200, 80, 200);
        var map = Map(ledge, floor);
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, ledge, floor, 100, 140, 40, 200), "the edge looks out on a pit");
    }

    // A stair's cliff: the pet on the floor below stops 1 px before the wall that holds the step's edge up, so its own column is 1 px
    // past the step's last one. The step is still reachable: the jump rises over the wall's top, drifts that 1 px and comes down on it.
    [TestMethod]
    public void TheCross_TakesAStepUp_WhenItsEdgeStandsOnePixelPastThePet()
    {
        var low = Fh(300, 200, 500, 200);   // the floor it stands on, from the foot of the cliff
        var cliff = Fh(300, 140, 300, 200); // the step's edge, a wall down to that floor
        var step = Fh(100, 140, 300, 140);  // the step above, ending on the cliff
        var map = Map(low, cliff, step);
        Assert.AreEqual(301f, PetFollow.Walk(map, 380, 200, low, 240, 1f).X, "it stops 1 px before the cliff");
        var (move, to) = PetFollow.Cross(map, low, step, 301, 200, 280, 140);
        Assert.AreEqual(PetFollow.PetCross.Jump, move, "the step is 60 px up, 1 px past its column");
        Assert.AreEqual(280f, to, "it heads for his x");
        var (x, y, ground, top) = Jump(map, 301, 200, -1);
        Assert.AreSame(step, ground, "the step catches it");
        Assert.AreEqual(140f, y);
        Assert.IsTrue(top <= 140f, $"the feet came over the step's line: {top}");
        Assert.IsTrue(x <= 300f, $"it came down on the step: {x}");
    }

    // The 1010000 stairs: his floor ends at 309 on a cliff and the second pet stands 1 px past it on the 215 floor, its spot 1 px out
    // again. The judge flies the pet's own jump: it heads for his x, rises over the cliff's top and comes down on his own floor. The old
    // judge aimed at its own spot and made it hop forever (round 2, P0-1).
    [TestMethod]
    public void TheCross_OfAStepOnePixelPastTheCliff_LandsOnHisFloor()
    {
        var low = Fh(309, 215, 810, 215);
        var cliff = Fh(309, 155, 309, 215);
        var his = Fh(180, 155, 309, 155);
        var map = Map(low, cliff, his);
        var (move, to) = PetFollow.Cross(map, low, his, 310, 215, 270, 155);
        Assert.AreEqual(PetFollow.PetCross.Jump, move, "60 px up, 1 px past his floor");
        Assert.AreEqual(270f, to, "it heads for his x");
        var (x, y, ground, _) = Jump(map, 310, 215, -1);
        Assert.AreSame(his, ground, "his floor catches it, not the one it took off from");
        Assert.AreEqual(155f, y);
        Assert.IsTrue(x <= 309, $"it came down on his floor: {x}");
    }

    // A wall under his edge that rises higher than the jump pins the pet where it took off: the jump comes back down on its own floor
    // and it tries again (T-20261214230020). It no longer waits for a situation to change. The step ends at 299, short of the wall at
    // 300, so the pet's feet, held against the wall at column 300, do not come down on the step's line.
    [TestMethod]
    public void TheCross_TriesWhenAWallUnderHisEdgeIsHigherThanTheJump()
    {
        var low = Fh(300, 200, 500, 200);
        var tall = Fh(300, 40, 300, 200); // 160 px above the floor: the jump does not clear it
        var step = Fh(100, 140, 299, 140);
        var map = Map(low, tall, step);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, low, step, 301, 200, 280, 140), "the wall is over the jump: it still tries");
        var (_, _, ground, _) = Jump(map, 301, 200, -1);
        Assert.AreSame(low, ground, "the wall holds it and it lands back on its own floor");
    }

    // The end it drops from is one it can walk to and that has a floor under it: a fence in the middle of its own platform rules out the
    // nearer end, so it takes the other one (round 2, P1-3). With no fence it takes the nearer one, and with neither end usable it waits.
    [TestMethod]
    public void TheCross_DropsOffTheNearerEndItCanWalkTo_AndWaitsWhenNeitherEndHasAFloor()
    {
        var ledge = Fh(0, 140, 200, 140);
        var fence = Fh(50, 100, 50, 140);    // between the pet and the nearer end
        var floor = Fh(-300, 200, 300, 200); // under both ends
        var (move, to) = PetFollow.Cross(Map(ledge, fence, floor), ledge, floor, 60, 140, 150, 200);
        Assert.AreEqual(PetFollow.PetCross.Drop, move);
        Assert.AreEqual(200f, to, "the fence rules out the left end: over the right one");
        var bare = Map(ledge, floor);
        (move, to) = PetFollow.Cross(bare, ledge, floor, 60, 140, 150, 200);
        Assert.AreEqual(PetFollow.PetCross.Drop, move);
        Assert.AreEqual(0f, to, "with the fence gone the left end is the nearer one");
        var pit = Map(ledge, Fh(20, 200, 80, 200)); // under the middle only
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(pit, ledge, pit.Footholds[1], 60, 140, 40, 200), "neither end has a floor");
    }

    // A vertical Teleport of 275 px is out of the jump's reach: the pet still jumps toward his platform, and under 400 px the pet is not
    // put beside him either. It keeps trying (T-20261214230020); following him up there would need the pet's own teleport (T-20261214104050).
    [TestMethod]
    public void TheCross_OfAVerticalTeleportOverTheJump_Tries_AndThe400RuleLeavesItThere()
    {
        var low = Fh(0, 400, 200, 400);
        var high = Fh(0, 125, 200, 125); // 275 px up
        var map = Map(low, high);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, low, high, 90, 400, 120, 125), "275 px is over the jump: it tries");
        Assert.IsFalse(PetFollow.Away(90, 400, 120, 125), "and 275 px is under 400: it is not put back beside him");
    }

    // The jump's top is the player's normal jump, 75.1 px: a 75 px step is reached and landed on, a 76 px step is out of reach, and
    // the pet still tries it and comes down on its own floor (T-20261214230020). The 75.1 px comes from the player's own take-off
    // and gravity, not the old pet 81 px.
    [TestMethod]
    public void TheCross_TakesAStep75PxUp_AndTriesOnePxHigher()
    {
        var low = Fh(0, 200, 200, 200);
        var up = Fh(0, 125, 200, 125); // 75 px up
        Assert.AreEqual(PetFollow.PetCross.Jump, Move(Map(low, up), low, up, 90, 200, 120, 125), "75 px up is reachable");
        var (x, y, ground, top) = Jump(Map(low, up), 90, 200, 1);
        Assert.AreSame(up, ground, "75 px up: it lands on the step");
        Assert.AreEqual(125f, y);
        Assert.IsTrue(x > 90f, "it drifts toward him while it flies");
        Assert.AreEqual(PetFollow.JumpUp, 200 - top, 0.05f, "the feet get the player's whole jump up");
        var tooHigh = Fh(0, 124, 200, 124); // 76 px up
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(Map(low, tooHigh), low, tooHigh, 90, 200, 120, 124),
            "76 px is over the jump: it tries");
        var (_, backY, back, _) = Jump(Map(low, tooHigh), 90, 200, 1);
        Assert.AreSame(low, back, "the try lands back on its own floor");
        Assert.AreEqual(200f, backY);
    }

    // The same floor is the floor the walk reaches: a ramp cut into pieces, a second piece of a flat floor and a rise of 1 px all count
    // as his own platform, so a pet beside him on a ramp never steps off it. A wall between them on that same floor stops the walk and
    // the jump judge sends it trying toward him (T-20261214230020): the pet stands against the wall and jumps, it does not wait.
    [TestMethod]
    public void TheCross_CountsARampAndAPieceOfTheSameFloor_AsHisOwnPlatform()
    {
        var ramp = Fh(0, 200, 90, 260);   // 60 px down over 90 px
        var next = Fh(90, 260, 180, 320); // the ramp goes on in a second piece
        var flat = Fh(0, 200, 90, 200);
        var flat2 = Fh(90, 200, 180, 200);
        var fence = Fh(45, 120, 45, 200); // a wall standing on the flat floor, between the pet and the player
        var map = Map(ramp, next, flat, flat2, fence);
        Assert.AreEqual(44f, PetFollow.Walk(map, 10, 200, flat, 85, 1f).X, "the fence stops its walk 1 px before it");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, ramp, next, 60, 240, 110, 273), "his own ramp, 50 px on");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, flat, flat2, 60, 200, 110, 200), "the same flat floor, next piece");
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, flat, flat, 10, 200, 85, 200), "the same floor, a wall between them: it tries");
    }

    // A wall on its own floor: it jumps toward him, the wall stops the jump and it lands back on that floor, then it tries the same jump
    // again with him still there (T-20261214230020). It does not wait at the wall.
    [TestMethod]
    public void TheCross_AgainstAWallOnItsOwnFloor_JumpsTowardHim_AndTriesAgainAfterLanding()
    {
        var floor = Fh(0, 200, 200, 200);
        var fence = Fh(80, 120, 80, 200); // a wall standing on the floor, between the pet and the player
        var map = Map(floor, fence);
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, floor, floor, 40, 200, 120, 200), "the same floor, a wall between them");
        var (x, y, ground, _) = Jump(map, 40, 200, 1); // the pet's jump toward him, to the right
        Assert.AreSame(floor, ground, "the wall stops it and it lands back on its own floor");
        Assert.AreEqual(200f, y);
        Assert.IsTrue(x > 40f, $"it jumps toward him before the wall: {x}");
        Assert.IsTrue(x < 80f, $"the wall holds it: {x}");
        Assert.AreEqual(PetFollow.PetCross.TryJump, Move(map, ground, floor, x, y, 120, 200),
            "at its landing it tries the jump again, with him still there");
    }

    // The jump lifts the feet over a 60 px step and comes down on it, not back on the platform it left.
    [TestMethod]
    public void TheFly_RisesOverTheStep_AndLandsOnThePlatformAbove()
    {
        var low = Fh(0, 200, 200, 200);
        var step = Fh(0, 140, 200, 140);
        var map = Map(low, step);
        var (_, y, ground, top) = Jump(map, 90, 200, 0);
        Assert.AreSame(step, ground, "it lands on the step, not back below");
        Assert.AreEqual(140f, y);
        Assert.AreEqual(PetFollow.JumpUp, 200 - top, 0.05f, "it rises the player's normal jump");
    }

    // Off the edge it falls: the feet only go down, and the lower floor catches it under that same column. It does not drift toward its
    // spot on the way down, so the column whose floor was checked is the column it comes down in.
    [TestMethod]
    public void TheFly_DropsOffTheEdge_AndLandsOnTheFloorBelow()
    {
        var ledge = Fh(0, 140, 100, 140);
        var floor = Fh(-200, 200, 200, 200);
        var map = Map(ledge, floor);
        var (move, to) = PetFollow.Cross(map, ledge, floor, 100, 140, 140, 200);
        Assert.AreEqual(PetFollow.PetCross.Drop, move);
        Assert.AreEqual(100f, to, "it drops off the edge it stands on");
        float x = 100, y = 140, vx = 0, vy = 0, rest = 0;
        FootholdItem? ground = null;
        for (int i = 0; i < 200 && ground == null; i++)
            (x, y, vx, vy, ground) = PetFollow.Fly(map, x, y, vx, vy, 0, 1f / 60, ref rest);
        Assert.AreSame(floor, ground, "the floor below catches it");
        Assert.AreEqual(200f, y);
        Assert.AreEqual(100f, x, "straight down from the edge");
    }

    // A wall ahead of a pet in the air stops the drift: it never passes through one.
    [TestMethod]
    public void TheFly_StopsTheDriftAtAWall()
    {
        var wall = Fh(120, 0, 120, 300);
        var map = Map(wall);
        float x = 100, y = 200, vx = PetFollow.WalkSpeed, vy = 0, rest = 0;
        for (int i = 0; i < 10; i++) (x, y, vx, vy, _) = PetFollow.Fly(map, x, y, vx, vy, 1, 1f / 60, ref rest);
        // The feet stop where the last fixed air step leaves them, so the spot depends on the step's size; they never pass through the
        // wall.
        Assert.IsTrue(x < 120f, $"the feet stop before the wall: {x}");
        Assert.IsTrue(x >= 119f, $"the feet come right up to the wall: {x}");
    }

    // The player stands at the end of his platform, so the spot of his first pet is past the edge: it is pulled back to the edge of his own
    // platform, so the pet starts beside him and not on another platform it would have to climb to at once.
    [TestMethod]
    public void TheSafePlace_AtTheEndOfThePlatform_IsTheEdgeOfIt()
    {
        var ledge = Fh(0, 100, 200, 100);
        var floor = Fh(-500, 300, 500, 300);
        var (x, y, ground) = PetFollow.Place(Map(ledge, floor), 0, 100, 0, ledge);
        Assert.AreEqual(0f, x, "the first pet's spot is 40 px out: it stands on the platform's edge");
        Assert.AreSame(ledge, ground, "on the player's own platform, not on the floor below it");
        Assert.AreEqual(100f, y, "so its feet are at his height, not 200 px lower");
        (x, y, ground) = PetFollow.Place(Map(ledge, floor), 200, 100, 1, ledge);
        Assert.AreEqual(200f, x, "the second pet's spot is past the other end: pulled back the same way");
        Assert.AreSame(ledge, ground);
        Assert.AreEqual(100f, y);
    }
}
