using MushTown.Shared;

namespace MushTown.Tests;

// T-20261211095050: the Cooldown Reduction seconds (StatKey.CDR_SECONDS) cut every cooldown a cast starts (SkillCost.CutMs, through SkillCost.Cooldown).
// The rule is the local WZ's (UI.wz Stat/14): the percent cut first, then the seconds; the seconds that take the cooldown below 10 s count 0.5 s each (未核实: the reading of
// "5% per second below 10 seconds"); never below 5 s; a cooldown of 5 s or less is left as it is (未核实: judged on the value after the percent cut, not on the base cooldown).
[TestClass]
public class CooldownReductionTests
{
    private static WzSkillData Active(int id, int cooltimeSec, int kind = WzSkillData.KindActive)
    {
        var skill = new WzSkillData { SkillId = id, Name = "Test", MaxLevel = 20, Kind = kind };
        skill.Common["mpCon"] = SkillFormula.Levels("0", 20);
        skill.Common["cooltime"] = SkillFormula.Levels(cooltimeSec.ToString(), 20);
        return skill;
    }

    [TestMethod]
    public void CutMs_60sCut2s_Is58s()
    {
        Assert.AreEqual(58_000f, SkillCost.CutMs(60_000f, 2));
        Assert.AreEqual(57_000f, SkillCost.CutMs(60_000f, 3));
    }

    // The reading of the 5%: the whole seconds cut one for one down to 10 s, every second left takes 0.5 s (5% of 10 s). 12 s cut 3: 2 s to reach 10 s, then 1 s counts 0.5 s: 9.5 s.
    [TestMethod]
    public void CutMs_12sCut3s_Is9500_WholeSecondsToTenThenHalfEach()
    {
        Assert.AreEqual(9_500f, SkillCost.CutMs(12_000f, 3));
        Assert.AreEqual(10_000f, SkillCost.CutMs(11_000f, 1));
        Assert.AreEqual(9_000f, SkillCost.CutMs(10_000f, 2));
    }

    [TestMethod]
    public void CutMs_NeverBelow5s()
    {
        Assert.AreEqual(7_000f, SkillCost.CutMs(8_000f, 2));
        Assert.AreEqual(5_000f, SkillCost.CutMs(8_000f, 6));
        Assert.AreEqual(5_000f, SkillCost.CutMs(8_000f, 100));
        Assert.AreEqual(5_000f, SkillCost.CutMs(60_000f, 100));
    }

    [TestMethod]
    public void CutMs_5sOrLess_AndNoCut_AreLeftAsTheyAre()
    {
        foreach (float ms in new[] { 480f, 4_000f, 5_000f }) Assert.AreEqual(ms, SkillCost.CutMs(ms, 3), ms.ToString());
        Assert.AreEqual(60_000f, SkillCost.CutMs(60_000f, 0));
        Assert.AreEqual(0f, SkillCost.CutMs(0f, 3));
    }

    [TestMethod]
    public void Pay_CutsTheCooldown_PercentFirstThenSeconds()
    {
        var skill = Active(9000001, 60);
        var chara = new CharaSlot { Level = 5, Mp = 10 };
        var cd = new Dictionary<int, float>();
        Assert.IsTrue(new SkillCost().Pay(chara, skill, 1, cd, skip: new CooldownSkip(0, null, 2)));
        Assert.AreEqual(58_000f, cd[9000001]);

        // coolTimeR 50 first (60 s becomes 30 s), then 2 s: 28 s. Seconds first would give 29 s.
        var cut = default(PassiveValues).With(SkillBoost.Of(9000001, SkillBoost.CoolTimeR), 50);
        cd.Clear();
        Assert.IsTrue(new SkillCost().Pay(chara, skill, 1, cd, passives: cut, skip: new CooldownSkip(0, null, 2)));
        Assert.AreEqual(28_000f, cd[9000001]);
    }

    // The two cooldown paths that do not go through Pay start their cooldown with the same cut: a toggle and the shield's last layer.
    [TestMethod]
    public void ToggleAndShield_StartTheCutCooldown()
    {
        var chara = new CharaSlot { Level = 5, Mp = 1000 };
        var toggle = new Fighter();
        Assert.IsTrue(toggle.Toggle(chara, Active(9000002, 60), 1, skip: new CooldownSkip(0, null, 2)));
        Assert.AreEqual(58_000f, toggle.Cooldowns[9000002]);

        var wz = Active(WzSkillData.ElementalAdaptation, 60, WzSkillData.KindBuff);
        wz.Common["x"] = SkillFormula.Levels("10", 20);
        var shield = new Fighter { StatusShield = 1 };
        Assert.IsTrue(shield.TryBlockStatus(chara, wz, 1, 100, skip: new CooldownSkip(0, null, 2)));
        Assert.AreEqual(58_000f, shield.Cooldowns[WzSkillData.ElementalAdaptation]);

        // coolTimeR comes in too: 60 s becomes 30 s before the 2 s cut, as Pay does it.
        var cut = default(PassiveValues).With(SkillBoost.Of(9000002, SkillBoost.CoolTimeR), 50);
        var cooled = new Fighter();
        Assert.IsTrue(cooled.Toggle(chara, Active(9000002, 60), 1, passives: cut, skip: new CooldownSkip(0, null, 2)));
        Assert.AreEqual(28_000f, cooled.Cooldowns[9000002]);
        var shieldCut = new Fighter { StatusShield = 1 };
        var shieldPassives = default(PassiveValues).With(SkillBoost.Of(WzSkillData.ElementalAdaptation, SkillBoost.CoolTimeR), 50);
        Assert.IsTrue(shieldCut.TryBlockStatus(chara, wz, 1, 100, passives: shieldPassives, skip: new CooldownSkip(0, null, 2)));
        Assert.AreEqual(28_000f, shieldCut.Cooldowns[WzSkillData.ElementalAdaptation]);
    }
}
