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

    // The rise time is the hand-tuned speed, floored at 100 ms.
    [TestMethod]
    public void LiftMs_QuickAndNeverZero()
    {
        Assert.AreEqual(100f, RopeLiftRules.LiftMs(0));
        Assert.AreEqual(100f, RopeLiftRules.LiftMs(50)); // 33 ms is under the floor
        Assert.AreEqual(300f, RopeLiftRules.LiftMs(450)); // 450 / 1500 s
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
