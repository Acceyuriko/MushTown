using MushTown.Shared;

namespace MushTown.Tests;

// Rope Lift (WZ 400001000, C13): where it rises to (RopeLiftRules: the nearest platform above at the caster's x, a wall is no platform, the reach boundary)
// and its cost (SkillCost: WZ cooltime 3 s, no mpCon).
[TestClass]
public class RopeLiftTests
{
    private static FootholdItem Fh(int x1, int y1, int x2, int y2) => new() { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 };

    private static MapData Map(params FootholdItem[] footholds) => new()
    {
        Info = new MapInfo { VrLeft = -5000, VrRight = 5000, VrTop = -5000, VrBottom = 5000 },
        Footholds = footholds.ToList(),
    };

    // The first platform the hook reaches: the lowest one above the feet, not the highest.
    [TestMethod]
    public void Target_TheNearestPlatformAbove()
    {
        var map = Map(Fh(-200, 300, 200, 300), Fh(-200, 200, 200, 200), Fh(-200, 100, 200, 100));
        Assert.AreEqual(200, RopeLiftRules.Target(map, 0, 300, 700)!.Value.Y);
    }

    // Nothing above (only below, or empty sky): no target, so the cast is refused.
    [TestMethod]
    public void Target_NoPlatformAbove_IsNull()
    {
        Assert.IsNull(RopeLiftRules.Target(Map(Fh(-200, 300, 200, 300), Fh(-200, 400, 200, 400)), 0, 300, 700));
        Assert.IsNull(RopeLiftRules.Target(Map(Fh(-200, 300, 200, 300)), 0, 300, 700));
    }

    // A vertical foothold straight up is a wall, not a platform; a real floor above it is the landing.
    [TestMethod]
    public void Target_AWallIsNoPlatform()
    {
        Assert.IsNull(RopeLiftRules.Target(Map(Fh(-200, 300, 200, 300), Fh(0, 300, 0, 100)), 0, 300, 700));
        Assert.AreEqual(100, RopeLiftRules.Target(Map(Fh(-200, 300, 200, 300), Fh(0, 300, 0, 100), Fh(-200, 100, 200, 100)), 0, 300, 700)!.Value.Y);
    }

    // The reach x (700): exactly 700 up is in, 701 is out; under MinStep 10 up counts as already there.
    [TestMethod]
    public void Target_TheReachBoundary()
    {
        Assert.AreEqual(100, RopeLiftRules.Target(Map(Fh(-200, 800, 200, 800), Fh(-200, 100, 200, 100)), 0, 800, 700)!.Value.Y);
        Assert.IsNull(RopeLiftRules.Target(Map(Fh(-200, 801, 200, 801), Fh(-200, 100, 200, 100)), 0, 801, 700));
        Assert.IsNull(RopeLiftRules.Target(Map(Fh(-200, 300, 200, 300), Fh(-200, 295, 200, 295)), 0, 300, 700));
    }

    // The hook goes straight up: a platform above but to the side is no target.
    [TestMethod]
    public void Target_OnlyAtTheCastersX()
    {
        Assert.IsNull(RopeLiftRules.Target(Map(Fh(-200, 300, 200, 300), Fh(250, 100, 400, 100)), 0, 300, 700));
    }

    // The rise time is the speed (750 px/s, the video's 700), floored at 100 ms.
    [TestMethod]
    public void LiftMs_TheVideosSpeedAndNeverZero()
    {
        Assert.AreEqual(100f, RopeLiftRules.LiftMs(0));
        Assert.AreEqual(100f, RopeLiftRules.LiftMs(50)); // 67 ms is under the floor
        Assert.AreEqual(400f, RopeLiftRules.LiftMs(300)); // 300 / 750 s
    }

    // The whole cast is the hook's flight (250 ms) and then the rise.
    [TestMethod]
    public void TotalMs_HookThenRise()
    {
        Assert.AreEqual(650f, RopeLiftRules.TotalMs(215, -85));
    }

    // The hook flies first: the feet stay, the hook goes from the hand (its own chain ending there) up to the target and ends on it.
    [TestMethod]
    public void At_TheHookFliesFirstAndTheFeetStay()
    {
        var first = RopeLiftRules.At(215, -85, 0);
        Assert.AreEqual(215 - RopeLiftRules.HandDy - RopeLiftRules.HookChain, first.HookY);
        Assert.AreEqual(215f, first.FeetY);
        Assert.IsFalse(first.Lifting);
        var mid = RopeLiftRules.At(215, -85, 125);
        Assert.AreEqual(-85f + (95f + 85f) / 2, mid.HookY); // half the way from 95 to -85
        Assert.AreEqual(215f, mid.FeetY);
    }

    // Then the hook stays on the target and the feet rise straight up to it; the end holds.
    [TestMethod]
    public void At_ThenTheFeetRiseToTheTargetAndStayThere()
    {
        var start = RopeLiftRules.At(215, -85, 250);
        Assert.IsTrue(start.Lifting);
        Assert.AreEqual(-85f, start.HookY);
        Assert.AreEqual(215f, start.FeetY);
        Assert.AreEqual(65f, RopeLiftRules.At(215, -85, 450).FeetY); // half of the 400 ms
        Assert.AreEqual(-85f, RopeLiftRules.At(215, -85, 650).FeetY);
        Assert.AreEqual(-85f, RopeLiftRules.At(215, -85, 9999).FeetY);
    }

    // A platform just above the head: the hook never starts above the target.
    [TestMethod]
    public void At_ANearTargetDoesNotStartTheHookAboveIt()
    {
        Assert.AreEqual(150f, RopeLiftRules.At(215, 150, 0).HookY);
    }

    // A chain shorter than one link has none; a chain of a few links is links only, from the hook down.
    [TestMethod]
    public void Chain_ShortHasNoneAndMediumIsLinksOnly()
    {
        var none = RopeLiftRules.Chain(100, 110);
        Assert.AreEqual(0, none.Links.Count);
        Assert.IsNull(none.Tail);
        var medium = RopeLiftRules.Chain(100, 160); // 60 px: under the tail's 64
        CollectionAssert.AreEqual(new[] { 100, 121, 140 }, medium.Links); // 21 apart, the last one pulled up so it ends on the hand
        Assert.IsNull(medium.Tail);
    }

    // A long chain ends in the three-link tail at the hand, and the links end where the tail begins.
    [TestMethod]
    public void Chain_LongEndsInTheTailAtTheHand()
    {
        var (links, tail) = RopeLiftRules.Chain(100, 300);
        Assert.AreEqual(300 - RopeLiftRules.TailH, tail);
        Assert.AreEqual(100, links[0]);
        Assert.AreEqual(tail - RopeLiftRules.LinkH, links[^1]);
        for (int i = 1; i < links.Count; i++) Assert.IsTrue(links[i] - links[i - 1] <= RopeLiftRules.LinkStep); // no gap: the links are at most a step apart
    }

    // A cancel in the hook flight leaves the feet at the ground height with no ground and no speed (CancelRopeLift): the feet land again on that ground (a floor lower down is not
    // reached), also on a slope.
    [TestMethod]
    public void CancelDuringTheHookFlight_TheFeetLandBackOnTheSameGround()
    {
        var map = Map(Fh(0, 300, 1000, 300), Fh(0, 500, 1000, 500), Fh(2000, 300, 2100, 310));
        foreach (var (x, y) in new[] { (100f, 300f), (2050f, 305f) })
        {
            var m = new PlayerMover { Map = map, X = x, Y = y, Ground = null, Vx = 0, Vy = 0 };
            for (int i = 0; i < 60; i++) m.Update(1f / 60f);
            Assert.IsNotNull(m.Ground);
            Assert.AreEqual(y, m.Y);
        }
    }

    // The cast pays WZ cooltime 3 s and no MP (no mpCon); the cooldown refuses the next cast.
    [TestMethod]
    public void Cast_PaysTheCooldownNotMp()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.RopeLift, MaxLevel = 30, Kind = WzSkillData.KindActive };
        wz.Common["x"] = SkillFormula.Levels("700", 30);
        wz.Common["cooltime"] = SkillFormula.Levels("3", 30);
        var chara = new CharaSlot { Level = 200, Mp = 1000 };
        var cooldowns = new Dictionary<int, float>();
        Assert.IsTrue(new SkillCost().Pay(chara, wz, 1, cooldowns));
        Assert.AreEqual(1000, chara.Mp); // no mpCon: no MP paid
        Assert.AreEqual(3000f, cooldowns[WzSkillData.RopeLift]);
        Assert.IsFalse(new SkillCost().Pay(chara, wz, 1, cooldowns)); // cooling
    }
}
