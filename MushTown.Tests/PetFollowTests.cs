using MushTown.Shared;

namespace MushTown.Tests;

// Where a pet stands beside the player, how it walks there and when it is put back (PetFollow, T-20261212142742): the sides, the
// 700 px straight line, the slope, the end of the platform, and the safe spot of a new map or a Teleport.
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

    // The user's rule is the straight line between the two feet: 700 px or more puts the pet back, whatever the direction.
    [TestMethod]
    public void TheDistance_IsTheStraightLine_And700PutsThePetBack()
    {
        Assert.IsFalse(PetFollow.Away(0, 0, 699, 0));
        Assert.IsTrue(PetFollow.Away(0, 0, 700, 0));
        Assert.IsTrue(PetFollow.Away(0, 0, -700, 0));
        Assert.IsTrue(PetFollow.Away(0, 0, 0, 700), "the height alone counts");
        Assert.IsFalse(PetFollow.Away(0, 0, 490, 490)); // 693 px
        Assert.IsTrue(PetFollow.Away(0, 0, 500, 500));  // 707 px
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
    // clears, over the edge when his feet are lower, and it waits when the platform is out of reach, not over this column, or when he
    // is on its own floor (a wall, or the same floor cut into pieces).
    [TestMethod]
    public void TheCross_JumpsUpA60PxStep_AndWaitsWhenThePlatformIsOutOfReach()
    {
        var low = Fh(0, 200, 200, 200);
        var step = Fh(0, 140, 200, 140);        // 60 px up, over the same columns
        var tooHigh = Fh(0, 80, 200, 80);       // 120 px up
        var toTheSide = Fh(300, 140, 400, 140); // a step up, but not over this column
        var map = Map(low, step, tooHigh, toTheSide);
        Assert.AreEqual(PetFollow.PetCross.Jump, Move(map, low, step, 90, 200, 120, 140));
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, low, tooHigh, 90, 200, 120, 80), "120 px is over the jump");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, low, toTheSide, 90, 200, 350, 140), "his platform is not over this column");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, low, low, 90, 200, 130, 200), "the same floor: it waits");
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, null, step, 90, 200, 120, 140), "a pet with no ground waits");
        // his feet are lower and the floor below reaches past the edge of this one: over it goes
        var ledge = Fh(0, 140, 100, 140);
        var below = Fh(-100, 200, 200, 200);
        var down = Map(ledge, below);
        Assert.AreEqual(PetFollow.PetCross.Drop, Move(down, ledge, below, 100, 140, 140, 200), "his feet are below: over the edge");
    }

    // Over that edge there is nothing to come down on: it waits at the edge instead of falling into the pit, where the 700 px rule would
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
        Assert.AreEqual(300f, to, "it flies to the column the step reaches");
        float x = 301, y = 200, vy = PetFollow.JumpV0, top = y;
        FootholdItem? ground = null;
        for (int i = 0; i < 200 && ground == null; i++)
        {
            (x, y, vy, ground) = PetFollow.Fly(map, x, y, vy, to, 1f / 60);
            top = Math.Min(top, y);
        }
        Assert.AreSame(step, ground, "the step catches it");
        Assert.AreEqual(140f, y);
        Assert.IsTrue(top <= 140f, $"the feet came over the step's line: {top}");
    }

    // The 1010000 stairs: his floor ends at 309 on a cliff and the second pet stands 1 px past it on the 215 floor, its spot 1 px out
    // again. Aiming the flight at that spot made it jump straight up, come down on the floor it left and jump again, forever (round 2,
    // P0-1). It flies to the column his floor does reach and comes down on his own floor.
    [TestMethod]
    public void TheCross_OfAStepOnePixelPastTheCliff_LandsOnHisFloor()
    {
        var low = Fh(309, 215, 810, 215);
        var cliff = Fh(309, 155, 309, 215);
        var his = Fh(180, 155, 309, 155);
        var map = Map(low, cliff, his);
        var (move, to) = PetFollow.Cross(map, low, his, 310, 215, 270, 155);
        Assert.AreEqual(PetFollow.PetCross.Jump, move, "60 px up, 1 px past his floor");
        Assert.AreEqual(309f, to, "the column his floor reaches, not its own spot");
        float x = 310, y = 215, vy = PetFollow.JumpV0;
        FootholdItem? ground = null;
        for (int i = 0; i < 200 && ground == null; i++) (x, y, vy, ground) = PetFollow.Fly(map, x, y, vy, to, 1f / 60);
        Assert.AreSame(his, ground, "his floor catches it, not the one it took off from");
        Assert.AreEqual(155f, y);
        Assert.IsTrue(x <= 309, $"it came down on his floor: {x}");
    }

    // That 1 px drift is the only way onto his platform: a wall under his edge that rises higher than the jump pins the pet where it
    // took off, and it would come down there and jump again. It waits instead.
    [TestMethod]
    public void TheCross_WaitsWhenAWallUnderHisEdgeIsHigherThanTheJump()
    {
        var low = Fh(300, 200, 500, 200);
        var tall = Fh(300, 40, 300, 200); // 160 px above the floor: the jump does not clear it
        var step = Fh(100, 140, 300, 140);
        var map = Map(low, tall, step);
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, low, step, 301, 200, 280, 140), "the wall is over the jump: it waits");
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

    // A vertical Teleport of 275 px is out of the jump's reach: the pet waits where it stands, and under 700 px the pet is not put beside
    // him either. Both are the rules of R1 and R5; following him up there would need the pet's own teleport (T-20261214104050).
    [TestMethod]
    public void TheCross_OfAVerticalTeleportOverTheJump_Waits_AndThe700RuleLeavesItThere()
    {
        var low = Fh(0, 400, 200, 400);
        var high = Fh(0, 125, 200, 125); // 275 px up
        var map = Map(low, high);
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, low, high, 90, 400, 120, 125), "275 px is over the jump: it waits");
        Assert.IsFalse(PetFollow.Away(90, 400, 120, 125), "and 275 px is under 700: it is not put back beside him");
    }

    // The flight is the exact step of the pull, so its top is JumpUp at any frame rate and not a little under it: a step of 79 or 80 px
    // up is reached and landed on, 82 px is out of reach (a half-step integration only got 76.5 px up at 1/60 s and the pet hopped
    // against a 77..81 px step forever).
    [TestMethod]
    public void TheCross_TakesAStep80PxUp_AndWaitsOnePxHigher()
    {
        foreach (int rise in new[] { 79, 80 })
        {
            var low = Fh(0, 200, 200, 200);
            var up = Fh(0, 200 - rise, 200, 200 - rise);
            var map = Map(low, up);
            Assert.AreEqual(PetFollow.PetCross.Jump, Move(map, low, up, 90, 200, 120, 200 - rise), $"{rise} px up is reachable");
            float x = 90, y = 200, vy = PetFollow.JumpV0, top = y;
            FootholdItem? ground = null;
            for (int i = 0; i < 200 && ground == null; i++)
            {
                (x, y, vy, ground) = PetFollow.Fly(map, x, y, vy, 90, 1f / 60);
                top = Math.Min(top, y);
            }
            Assert.AreSame(up, ground, $"{rise} px up: it lands on the step");
            Assert.AreEqual(200 - rise, (int)y);
            Assert.IsTrue(200 - top >= 80.9f, $"the feet get the whole jump up: {200 - top} px");
        }
        var floor = Fh(0, 200, 200, 200);
        var tooHigh = Fh(0, 118, 200, 118); // 82 px up
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(Map(floor, tooHigh), floor, tooHigh, 90, 200, 120, 118), "82 px is over the jump");
    }

    // The same floor is the floor the walk reaches: a ramp cut into pieces, a second piece of a flat floor and a rise of 1 px all count
    // as his own platform, so a pet beside him on a ramp never steps off it. A wall between them on that same floor stops its walk: the
    // pet stands against the wall and waits, it does not jump or drop.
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
        Assert.AreEqual(PetFollow.PetCross.Wait, Move(map, flat, flat, 10, 200, 85, 200), "the same floor, a wall between them");
    }

    // The jump lifts the feet over a 60 px step and comes down on it, not back on the platform it left.
    [TestMethod]
    public void TheFly_RisesOverTheStep_AndLandsOnThePlatformAbove()
    {
        var low = Fh(0, 200, 200, 200);
        var step = Fh(0, 140, 200, 140);
        var map = Map(low, step);
        float x = 90, y = 200, vy = PetFollow.JumpV0, top = y;
        FootholdItem? ground = null;
        for (int i = 0; i < 200 && ground == null; i++)
        {
            (x, y, vy, ground) = PetFollow.Fly(map, x, y, vy, 90, 1f / 60);
            top = Math.Min(top, y);
        }
        Assert.AreSame(step, ground, "it lands on the step, not back below");
        Assert.AreEqual(140f, y);
        Assert.IsTrue(200 - top >= 60, $"the jump has to clear the step: it rose {200 - top} px");
        Assert.IsTrue(200 - top < 120, $"and not a whole platform more: it rose {200 - top} px");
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
        float x = 100, y = 140, vy = 0;
        FootholdItem? ground = null;
        for (int i = 0; i < 200 && ground == null; i++) (x, y, vy, ground) = PetFollow.Fly(map, x, y, vy, to, 1f / 60);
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
        float x = 100, y = 200, vy = 0;
        for (int i = 0; i < 10; i++) (x, y, vy, _) = PetFollow.Fly(map, x, y, vy, 300, 1f / 60);
        Assert.AreEqual(119f, x, 0.01f, "the feet stop 1 px before the wall");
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
