using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Build the server keeps must be resent at an Arcane Overdrive stage drop, not only at the cast: the count of running timed buffs stays 1 while its final damage falls, so the old count-only trigger missed the drop. The
// resend decision (MushTownGame.BuildNeedsSend) now also compares the Build's final damage %.
[TestClass]
public class BuildSyncTests
{
    // The final damage % the Build carries for Arcane Overdrive at level 30, at an age of the buff: 3 stages (21%), then 14% after 10 s, then 7% after 20 s (one stage every WZ y).
    private static int ArcanePct(float elapsedMs)
    {
        var wz = new WzSkillData { SkillId = WzSkillData.ArcaneOverdrive, MaxLevel = 30, Kind = WzSkillData.KindBuff, VSkill = true, NotIncBuffDuration = true };
        foreach (var (field, formula) in new[] { ("x", "3"), ("y", "10"), ("z", "2+d(x/6)") }) wz.Common[field] = SkillFormula.Levels(formula, wz.MaxLevel);
        var def = SkillRegistry.Default.Find(WzSkillData.ArcaneOverdrive)!;
        return (int)Math.Round((def.TimedStats(wz, 30, elapsedMs).Single().Value - 1) * 100);
    }

    // The stage drop with the buff count unchanged must resend: 21 -> 14 -> 7 %.
    [TestMethod]
    public void BuildNeedsSend_ResendsWhenAStageDrops_EvenWithTheSameBuffCount()
    {
        int p0 = ArcanePct(0), p1 = ArcanePct(10000), p2 = ArcanePct(20000);
        Assert.AreEqual(21, p0);
        Assert.AreEqual(14, p1);
        Assert.AreEqual(7, p2);
        // 0 Arcane Aim stacks, one running timed buff (Arcane Overdrive), the same toggles: only the final damage falls.
        Assert.IsFalse(MushTownGame.BuildNeedsSend(0, 0, 1, 1, true, p0, p0), "nothing changed: no resend");
        Assert.IsTrue(MushTownGame.BuildNeedsSend(0, 0, 1, 1, true, p1, p0), "stage 3 -> 2 resends");
        Assert.IsTrue(MushTownGame.BuildNeedsSend(0, 0, 1, 1, true, p2, p1), "stage 2 -> 1 resends");
    }

    // The other triggers still resend the Build, and a step with nothing changed does not.
    [TestMethod]
    public void BuildNeedsSend_StillTracksStacksBuffsAndToggles()
    {
        Assert.IsFalse(MushTownGame.BuildNeedsSend(0, 0, 1, 1, true, 14, 14));
        Assert.IsTrue(MushTownGame.BuildNeedsSend(1, 0, 1, 1, true, 14, 14), "a new Arcane Aim stack");
        Assert.IsTrue(MushTownGame.BuildNeedsSend(0, 0, 2, 1, true, 14, 14), "a new timed buff");
        Assert.IsTrue(MushTownGame.BuildNeedsSend(0, 0, 1, 1, false, 14, 14), "a toggle changed");
    }
    [TestMethod]
    public void BuildNeedsSend_ResendsFractionalChange()
    {
        Assert.IsTrue(MushTownGame.BuildNeedsSend(0, 0, 1, 1, true, 14.1, 14.2));
    }
}
