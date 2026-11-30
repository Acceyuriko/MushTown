using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// Flame Haze's special (FlameHazeFx): after the hit the mob is wrapped in fire bursts for 10 s: the first two at `start` (1200 ms), then two every 1380 ms up to
// 10000 ms; each burst is a random one of the four WZ groups at a random spot of the mob body and plays once (16 frames of 90 ms) then fades. The art here is
// dummy (16 frames of 90 ms per group): only the times, the count and the randomness are looked at.
[TestClass]
public class FlameHazeFxTests
{
    private static WzSkillData Haze()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.FlameHaze };
        for (int g = 0; g < WzSkillData.FlameHazeGroups; g++)
            wz.Art[$"special{g}"] = new WzArt
            {
                Frames = Enumerable.Range(0, 16).Select(i => $"g{g}_{i}").ToList(),
                Origins = Enumerable.Range(0, 16).Select(_ => new[] { 0, 0 }).ToArray(),
                Delays = Enumerable.Range(0, 16).Select(_ => 90).ToArray(),
            };
        return wz;
    }

    // The mob body box: middle x 100, feet y 300, half width 40, body height 120.
    private static FlameHazeFx Start(WzSkillData wz)
    {
        var fx = new GameObject().Add(new FlameHazeFx());
        fx.Start(wz, 100, 300, 40, 120, new Random());
        return fx;
    }

    private static void Step(FlameHazeFx fx, int ms, int stepMs = 1)
    {
        for (int done = 0; done < ms; done += stepMs) fx.Update(stepMs / 1000f);
    }

    // The first two bursts at 1200 ms, two more at 2580 ms (the first pair is still playing, its 16 frames + fade last 1980 ms, longer than the 1380 ms interval).
    [TestMethod]
    public void TwoBurstsAtTheStart_ThenTwoEveryInterval()
    {
        var fx = Start(Haze());
        Step(fx, 1199);
        Assert.AreEqual(0, fx.Bursts.Count); // nothing before `start`
        Step(fx, 1);
        Assert.AreEqual(2, fx.Bursts.Count); // count = 2 at 1200 ms
        Step(fx, 1379);
        Assert.AreEqual(2, fx.Bursts.Count); // still the first pair at 2579 ms
        Step(fx, 1);
        Assert.AreEqual(4, fx.Bursts.Count); // the second pair at 2580 ms, the first still alive
    }

    // Every burst is a group 0..3 at a random spot inside the mob body box.
    [TestMethod]
    public void EveryBurstIsAGroupOfTheFour_InsideTheBodyBox()
    {
        var fx = Start(Haze());
        Step(fx, 2580, stepMs: 10);
        Assert.AreEqual(4, fx.Bursts.Count);
        foreach (var b in fx.Bursts)
        {
            Assert.IsTrue(b.Group >= 0 && b.Group < WzSkillData.FlameHazeGroups);
            Assert.IsTrue(b.X >= 100 - 40 && b.X <= 100 + 40);
            Assert.IsTrue(b.Y >= 300 - 120 && b.Y <= 300);
        }
    }

    // The groups really do vary (four are all but sure over the 14 bursts of one hit).
    [TestMethod]
    public void TheGroupsVary()
    {
        var fx = Start(Haze());
        var groups = new HashSet<int>();
        for (int ms = 0; ms < 12000; ms += 10)
        {
            fx.Update(0.01f);
            foreach (var b in fx.Bursts) groups.Add(b.Group);
        }
        Assert.IsTrue(groups.Count >= 2);
    }

    // The last burst starts at 9480 ms and is over by 9480 + 1440 + 540; the effect ends and takes itself away after that (no burst after 10000 ms).
    [TestMethod]
    public void EndsAfterTheLastBurstAndStopsAtTheDuration()
    {
        var fx = Start(Haze());
        Step(fx, 9500, stepMs: 10);
        Assert.AreEqual(4, fx.Bursts.Count); // the 8100 pair still plays with the last pair (9480 ms)
        Step(fx, 1000, stepMs: 10); // past `duration`: the 8100 pair has faded, no new pair comes
        Assert.AreEqual(2, fx.Bursts.Count);
        Step(fx, 2000, stepMs: 10);
        Assert.AreEqual(0, fx.Bursts.Count); // every burst played out and faded
        Assert.IsTrue(fx.Owner.Dead);
    }
}
