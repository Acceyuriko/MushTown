using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// Where the nine meteors of Meteor Shower land (MeteorLayout): on the mobs in the cast box, the nearest to the caster first, then at random places of the box at the caster's feet;
// a picture sits so that the bottom middle of its impact frame is on the target.
[TestClass]
public class MeteorLayoutTests
{
    // The box lt(-400,-350) rb(400,250), as 212.img writes it.
    private static WzSkillData Meteor()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.MeteorShower };
        wz.Vectors["lt"] = new[] { -400, -350 };
        wz.Vectors["rb"] = new[] { 400, 250 };
        return wz;
    }

    private static MeteorLayout.Target Mob(float x, float y = 100) => new(x, y, 50);

    // The mobs in the box come first, nearest to the caster first, at most `count` of them; one outside the box (402 px out, or 351 px above the body) gets no meteor.
    [TestMethod]
    public void MobsInTheBox_NearestFirst_ThenRandomPlaces()
    {
        var mobs = new[] { Mob(300), Mob(-100), Mob(402), Mob(50), Mob(0, -500) };
        var targets = MeteorLayout.Targets(Meteor(), 0, 100, true, mobs, 9, new Random(1));
        Assert.AreEqual(9, targets.Count);
        CollectionAssert.AreEqual(new[] { (50f, 100f), (-100f, 100f), (300f, 100f) }, targets.Take(3).ToList());
        Assert.IsTrue(targets.Skip(3).All(t => t.X >= -400 && t.X <= 400 && t.Y == 100)); // the rest land at the caster's feet, inside the box
    }

    // More mobs than meteors: the nearest nine get one each.
    [TestMethod]
    public void MoreMobsThanMeteors_TheNearestGetThem()
    {
        var mobs = Enumerable.Range(0, 12).Select(i => Mob(-380 + i * 60)).ToArray();
        var targets = MeteorLayout.Targets(Meteor(), 0, 100, false, mobs, 9, new Random(1));
        Assert.AreEqual(9, targets.Count);
        Assert.IsTrue(targets.All(t => Math.Abs(t.X) <= 260)); // the nine nearest to x 0 (of -380, -320 ... 280) are within 260 px
    }

    // The anchor puts the bottom middle of the picture on the target. The picture (w 200, h 100, origin 30,70) is drawn with its left edge at anchor - origin; facing right the draw
    // flips it, so the origin x becomes w - x. The middle of that rectangle and its bottom must be the target.
    [TestMethod]
    public void Anchor_PutsTheBottomMiddleOnTheTarget_BothFacings()
    {
        int[] origin = { 30, 70 };
        const int w = 200, h = 100;
        var (lx, ly) = MeteorLayout.Anchor(origin, w, h, 500, 300, false);
        Assert.AreEqual((500f, 300f), (lx - origin[0] + w / 2f, ly - origin[1] + h)); // drawn with the origin on the anchor: left = anchor - origin
        var (rx, ry) = MeteorLayout.Anchor(origin, w, h, 500, 300, true);
        float mirroredOriginX = w - origin[0]; // facing right the draw flips: the origin x becomes w - x
        Assert.AreEqual((500f, 300f), (rx - mirroredOriginX + w / 2f, ry - origin[1] + h));
    }
}
