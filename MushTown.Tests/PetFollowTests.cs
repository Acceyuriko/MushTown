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

    // The back of a climbing player: the numbers are written out one pet at a time, so a change to any of them shows here (a pet squashed
    // onto the one in front, or pushed over the player's head, must fail).
    [TestMethod]
    public void TheBack_KeepsEveryPetOnTheBody_BothWays()
    {
        Assert.AreEqual(484f, PetFollow.BackX(500, true, 0), "facing right, behind him is his left");
        Assert.AreEqual(472f, PetFollow.BackX(500, true, 1));
        Assert.AreEqual(460f, PetFollow.BackX(500, true, 2));
        Assert.AreEqual(88f, PetFollow.BackY(100, 0), "the feet ride above his feet");
        Assert.AreEqual(80f, PetFollow.BackY(100, 1));
        Assert.AreEqual(72f, PetFollow.BackY(100, 2));
        Assert.AreEqual(516f, PetFollow.BackX(500, false, 0), "facing left, behind him is his right");
        Assert.AreEqual(528f, PetFollow.BackX(500, false, 1));
        Assert.AreEqual(540f, PetFollow.BackX(500, false, 2));
        Assert.AreEqual(88f, PetFollow.BackY(100, 0), "the way he faces does not change the height");
        Assert.AreEqual(72f, PetFollow.BackY(100, 2));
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

    // The player stands at the end of his platform, so the spot of his first pet is past the edge: it is pulled back to the edge of his own
    // platform, never dropped onto the floor far below (a pet never jumps between platforms, so it could not walk back).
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
