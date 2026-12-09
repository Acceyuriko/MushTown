using MushTown.Shared;

namespace MushTown.Tests;

// The numbers behind the Hyper Stats window (T-20261209142849): the cost table, the points a level has earned, and the spend,
// refund, cap and reset of one character. What a term does to the stats is T-20261114000518.
[TestClass]
public class HyperStatTests
{
    // A character of that level (and purse) with no hyper levels yet.
    private static CharaSlot Chara(int level, long mesos = 0)
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Level = level;
        chara.Mesos = mesos;
        return chara;
    }

    [TestMethod]
    public void Cost_IsTheFifteenOfficialSteps()
    {
        CollectionAssert.AreEqual(new[] { 1, 2, 4, 8, 10, 15, 20, 25, 30, 35, 50, 65, 80, 95, 110 }, HyperStat.Cost);
        Assert.AreEqual(15, HyperStat.MaxLevel);
        Assert.AreEqual(HyperStat.Cost.Length, HyperStat.MaxLevel);
    }

    [TestMethod]
    public void CostTo_FifteenLevelsCost550()
    {
        Assert.AreEqual(0, HyperStat.CostTo(0));
        Assert.AreEqual(1, HyperStat.CostTo(1));
        Assert.AreEqual(3, HyperStat.CostTo(2));
        Assert.AreEqual(150, HyperStat.CostTo(10));
        Assert.AreEqual(550, HyperStat.CostTo(15));
        Assert.AreEqual(550, HyperStat.CostTo(20), "a level past the cap costs no more");
    }

    [TestMethod]
    public void Points_FollowTheLevelBands()
    {
        Assert.AreEqual(0, HyperStat.Points(139), "below 140 there are no hyper points");
        Assert.AreEqual(3, HyperStat.Points(140));
        Assert.AreEqual(330, HyperStat.Points(199));
        Assert.AreEqual(339, HyperStat.Points(200), "a level 200 character has 339 points");
        Assert.AreEqual(420, HyperStat.Points(209));
        Assert.AreEqual(430, HyperStat.Points(210));
        Assert.AreEqual(894, HyperStat.Points(250));
    }

    [TestMethod]
    public void NoTerms_AllPointsAreInHand()
    {
        var chara = Chara(200);
        Assert.IsNull(chara.Hyper);
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[0]));
        Assert.AreEqual(0, HyperStat.Spent(chara));
        Assert.AreEqual(339, HyperStat.Left(chara));
    }

    [TestMethod]
    public void Up_SpendsTheStepAndDownGivesItBack()
    {
        var chara = Chara(200);
        int id = HyperStat.Terms[3];
        Assert.IsTrue(HyperStat.CanUp(chara, id));
        Assert.AreEqual(1, HyperStat.Up(chara, id));
        Assert.AreEqual(1, HyperStat.Spent(chara));
        Assert.AreEqual(338, HyperStat.Left(chara));
        Assert.AreEqual(2, HyperStat.Up(chara, id));
        Assert.AreEqual(3, HyperStat.Spent(chara));
        Assert.AreEqual(1, HyperStat.Down(chara, id));
        Assert.AreEqual(1, HyperStat.Spent(chara));
        Assert.AreEqual(0, HyperStat.Down(chara, id));
        Assert.AreEqual(0, HyperStat.Down(chara, id), "level 0 stays 0");
        Assert.AreEqual(339, HyperStat.Left(chara));
        Assert.IsNull(chara.Hyper, "a term back at 0 is not saved");
    }

    [TestMethod]
    public void CanUp_NeedsThePoints()
    {
        var chara = Chara(140); // 3 points
        int id = HyperStat.Terms[5];
        HyperStat.Up(chara, id);
        HyperStat.Up(chara, id); // 1 + 2 = 3 points: nothing left
        Assert.AreEqual(2, HyperStat.LevelOf(chara, id));
        Assert.AreEqual(0, HyperStat.Left(chara));
        Assert.IsFalse(HyperStat.CanUp(chara, id), "the next step costs 4 and there are 0");
        Assert.IsFalse(HyperStat.CanUp(chara, HyperStat.Terms[6]), "a fresh term costs 1 too");
        Assert.AreEqual(2, HyperStat.Up(chara, id), "the plus does nothing without the points");
    }

    [TestMethod]
    public void Up_StopsAtFifteenLevels()
    {
        var chara = Chara(250); // 894 points
        int id = HyperStat.Terms[2];
        for (int i = 0; i < 20; i++) HyperStat.Up(chara, id);
        Assert.AreEqual(15, HyperStat.LevelOf(chara, id));
        Assert.AreEqual(550, HyperStat.Spent(chara));
        Assert.AreEqual(344, HyperStat.Left(chara));
        Assert.IsFalse(HyperStat.CanUp(chara, id));
    }

    [TestMethod]
    public void MaxTo_IsWhatThePointsInHandCover()
    {
        var chara = Chara(200); // 339 points
        int id = HyperStat.Terms[6];
        Assert.AreEqual(10, HyperStat.SetLevel(chara, id, 10)); // 150 points
        Assert.AreEqual(189, HyperStat.Left(chara));
        Assert.AreEqual(12, HyperStat.MaxTo(chara, id), "the term's own 150 points come back first: 339 buys 12 levels");
        int other = HyperStat.Terms[7];
        Assert.AreEqual(10, HyperStat.MaxTo(chara, other), "with 189 in hand a fresh term reaches 10");
    }

    [TestMethod]
    public void SetLevel_ClampsToTheCapAndThePoints()
    {
        var rich = Chara(250);
        Assert.AreEqual(15, HyperStat.SetLevel(rich, HyperStat.Terms[0], 99), "no term goes past 15");
        var poor = Chara(140); // 3 points
        Assert.AreEqual(2, HyperStat.SetLevel(poor, HyperStat.Terms[1], 15), "a target past the points stops at what they cover");
        Assert.AreEqual(0, HyperStat.SetLevel(poor, HyperStat.Terms[1], -5), "a target below 0 goes to 0");
    }

    [TestMethod]
    public void Reset_PaysTenMillionAndClears()
    {
        var chara = Chara(200, 20_000_000);
        HyperStat.SetLevel(chara, HyperStat.Terms[0], 5);
        HyperStat.SetLevel(chara, HyperStat.Terms[9], 3);
        Assert.IsTrue(HyperStat.CanReset(chara));
        Assert.IsTrue(HyperStat.Reset(chara));
        Assert.AreEqual(10_000_000L, chara.Mesos);
        Assert.IsNull(chara.Hyper);
        Assert.AreEqual(339, HyperStat.Left(chara));
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[0]));
    }

    [TestMethod]
    public void Reset_WithoutTheMesos_KeepsTheLevels()
    {
        var chara = Chara(200, HyperStat.ResetMesos - 1);
        HyperStat.SetLevel(chara, HyperStat.Terms[0], 5);
        Assert.IsFalse(HyperStat.CanReset(chara));
        Assert.IsFalse(HyperStat.Reset(chara));
        Assert.AreEqual(HyperStat.ResetMesos - 1, chara.Mesos);
        Assert.AreEqual(5, HyperStat.LevelOf(chara, HyperStat.Terms[0]));
    }
}
