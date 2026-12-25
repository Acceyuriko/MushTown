using MushTown.Shared;

namespace MushTown.Tests;

// T-20261224201227: the character's hit box, and the clocks of the Poison and the Blindness.
[TestClass]
public class HurtBoxTests
{
    [TestMethod]
    public void CharaBox_Standing29By50_Prone56By25_OverTheFeet()
    {
        Assert.AreEqual(new CharaBox(85.5f, 150, 114.5f, 200), CharaBox.At(100, 200));
        Assert.AreEqual(new CharaBox(72, 175, 128, 200), CharaBox.At(100, 200, prone: true));
    }

    [TestMethod]
    public void CharaBox_MeetsARectangleAndACircle_EdgesCount()
    {
        var box = CharaBox.At(0, 0); // x -14.5..14.5, y -50..0
        Assert.IsTrue(box.Meets(14.5f, -100, 40, 100) && box.Meets(-40, -100, -14.5f, 100) && box.Meets(-5, 0, 5, 9) && box.Meets(-5, -60, 5, -50));
        Assert.IsFalse(box.Meets(15, -100, 40, 100) || box.Meets(-40, -100, -15, 100) || box.Meets(-5, 1, 5, 9) || box.Meets(-5, -60, 5, -51));
        Assert.IsTrue(box.MeetsCircle(24.5f, -25, 10), "its side");
        Assert.IsFalse(box.MeetsCircle(25, -25, 10));
        Assert.IsTrue(box.MeetsCircle(14.5f + 6, 8, 10), "its corner: 6 and 8 make 10");
        Assert.IsFalse(box.MeetsCircle(14.5f + 7, 8, 10));
    }

    // MobSkill 125/32: 5 s, one bite of HP each second it has run.
    [TestMethod]
    public void Poison_TakesFiveTimes_OncePerSecond()
    {
        var fighter = new Fighter();
        fighter.SetStatus(PlayerStatus.Poison, Fighter.PoisonMs);
        var due = new List<int>();
        for (int at = 16; at < 7000; at += 16)
        {
            fighter.Tick(16);
            if (fighter.PoisonDue > 0) due.Add(at);
            Assert.IsTrue(fighter.PoisonDue <= 1);
        }
        CollectionAssert.AreEqual(new[] { 1008, 2000, 3008, 4000, 5008 }, due);
        Assert.IsFalse(fighter.Poisoned);
    }

    [TestMethod]
    public void Blind_RunsItsTime_AndDeathTakesBothOff()
    {
        var fighter = new Fighter();
        fighter.SetStatus(PlayerStatus.Blind, Fighter.BlindMs);
        fighter.Tick(1000);
        Assert.AreEqual((true, 1000f), (fighter.Blinded, fighter.BlindAgeMs));
        fighter.Tick(2000);
        Assert.IsFalse(fighter.Blinded);

        fighter.SetStatus(PlayerStatus.Blind, Fighter.BlindMs);
        fighter.SetStatus(PlayerStatus.Poison, Fighter.PoisonMs);
        fighter.ClearStatuses();
        Assert.IsFalse(fighter.Blinded || fighter.Poisoned);
    }
}
