using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class HurtTests
{
    [TestMethod]
    public void SecondHurtInsideTheWindowDoesNoDamage()
    {
        var chara = new CharaSlot { Hp = 100 };
        var guard = new HurtGuard();

        Assert.AreEqual(10L, guard.Apply(chara, 10));
        Assert.AreEqual(90L, chara.Hp);

        Assert.AreEqual(0L, guard.Apply(chara, 10));
        Assert.AreEqual(90L, chara.Hp, "the second touch inside the window must not change HP");

        for (int i = 0; i < HurtGuard.HurtFrames; i++) guard.Tick();
        Assert.IsFalse(guard.Invincible);
        Assert.AreEqual(10L, guard.Apply(chara, 10));
        Assert.AreEqual(80L, chara.Hp);
    }

    [TestMethod]
    public void ZeroKnockbackChanceNeverPushes()
    {
        for (int roll = 0; roll < 100; roll++)
            Assert.IsFalse(HurtGuard.KnocksBack(0, roll));
    }

    [TestMethod]
    public void HundredKnockbackChanceAlwaysPushes()
    {
        for (int roll = 0; roll < 100; roll++)
            Assert.IsTrue(HurtGuard.KnocksBack(100, roll));
    }

    [TestMethod]
    public void KnockDirectionFollowsTheSourceNotTheFacing()
    {
        Assert.AreEqual(1, HurtGuard.KnockDir(200, 150)); // source on the left: pushed right
        Assert.AreEqual(-1, HurtGuard.KnockDir(200, 250)); // source on the right: pushed left
    }

    [TestMethod]
    public void FacingTheSourceStillGetsPushedAway()
    {
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = 0, VrTop = 0, VrRight = 1000, VrBottom = 600 },
            Footholds = new List<FootholdItem> { new() { X1 = 0, Y1 = 300, X2 = 1000, Y2 = 300 } },
        };
        var m = new PlayerMover { Map = map, X = 500, Y = 300, FacingRight = true };
        m.Ground = map.Footholds[0];
        m.Knock(HurtGuard.KnockDir(m.X, 600)); // the mob is on the right, and so is the facing
        m.Input = new PlayerInput { Walk = PlayerMover.WalkSpeed, Jump = PlayerMover.JumpV0 };
        for (int i = 0; i < 120 && m.Ground == null; i++) m.Update(1f / 60f);
        Assert.IsTrue(m.X < 500, "moved away from the mob");
    }

    [TestMethod]
    public void HurtStateAndInvincibilityShareOneSixtyFrameTimer()
    {
        var chara = new CharaSlot { Hp = 100 };
        var guard = new HurtGuard();
        Assert.IsFalse(guard.Invincible);
        guard.Apply(chara, 10);
        Assert.AreEqual(60, HurtGuard.HurtFrames);
        Assert.AreEqual(60, guard.LeftFrames);
        for (int i = 0; i < 59; i++) guard.Tick();
        Assert.IsTrue(guard.Invincible, "frame 59: still hurt");
        Assert.AreEqual(0L, guard.Apply(chara, 10));
        Assert.AreEqual(1, guard.LeftFrames, "a blocked touch does not restart the state");
        guard.Tick();
        Assert.IsFalse(guard.Invincible, "frame 60: over");
    }

    // A dodge starts the same invincible window as a hit, but shows no hit pose.
    [TestMethod]
    public void Dodge_GivesTheInvincibleWindowWithoutTheHitShown()
    {
        var chara = new CharaSlot { Hp = 100 };
        var guard = new HurtGuard();
        guard.Dodge();
        Assert.IsTrue(guard.Invincible);
        Assert.IsFalse(guard.HitShown);
        Assert.AreEqual(0L, guard.Apply(chara, 10)); // a touch inside the window does no damage
        Assert.AreEqual(100L, chara.Hp);
        for (int i = 0; i < HurtGuard.HurtFrames; i++) guard.Tick();
        Assert.IsFalse(guard.Invincible);
        Assert.AreEqual(10L, guard.Apply(chara, 10)); // after the same 60 frames a hit lands, and it shows
        Assert.IsTrue(guard.HitShown);
        guard.Clear();
        Assert.IsFalse(guard.Invincible);
    }

    // T-20261220213450: the time after a revive in a boss room is active invincibility: no touch, no status, gone after 2 s. Not the see-through buff.
    [TestMethod]
    public void ReviveInvincibility_IsActive_AndRunsOut()
    {
        var chara = new CharaSlot { Level = 200, Hp = 100, Mp = 100 };
        var fighter = new Fighter { ReviveInvincibleMs = 2000 };
        Assert.IsTrue(fighter.Invincible);
        Assert.IsFalse(fighter.BuffInvincible);
        Assert.IsFalse(fighter.TryApplyStatus(0, 10_000, chara, null, 0, 0, out int ms));
        Assert.AreEqual(0, ms);
        Assert.IsFalse(new HurtGuard().CanBeHit(false, fighter.Invincible));

        fighter.Tick(1999);
        Assert.IsTrue(fighter.Invincible);
        fighter.Tick(1);
        Assert.IsFalse(fighter.Invincible);
        Assert.IsTrue(fighter.TryApplyStatus(0, 10_000, chara, null, 0, 0, out _));

        fighter.ReviveInvincibleMs = 2000;
        fighter.Reset(); // another character enters the game
        Assert.IsFalse(fighter.Invincible);
    }

    // T-20261222220531: a skill's active invincibility (Ethereal Form, the see-through buff) stops a status too.
    [TestMethod]
    public void SkillInvincibility_StopsAStatus()
    {
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var ethereal = new WzSkillData { SkillId = WzSkillData.EtherealForm, MaxLevel = 30, Kind = WzSkillData.KindBuff, VSkill = true, NotIncBuffDuration = true };
        ethereal.Common["hpCon"] = SkillFormula.Levels("1000", 30);
        ethereal.Common["time"] = SkillFormula.Levels("3", 30);
        var fighter = new Fighter();
        fighter.TryCastTimedBuff(new SkillCost(), chara, ethereal, 30);
        Assert.IsTrue(fighter.Invincible);
        Assert.IsFalse(fighter.TryApplyStatus(0, Fighter.SlowMs, chara, null, 0, 0, out _));
        fighter.Tick(3000);
        Assert.IsTrue(fighter.TryApplyStatus(0, Fighter.SlowMs, chara, null, 0, 0, out int ms));
        Assert.AreEqual(4000, ms);
    }
}
