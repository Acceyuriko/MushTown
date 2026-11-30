using MushTown.Shared;

namespace MushTown.Tests;

// Cost: what a cast pays (MP and cooldown), read from the WZ skill.
[TestClass]
public class SkillCastTests
{
    private const int TestSkill = 9000001; // a test-only skill

    // 20 levels, 10 MP, a 1 s cooltime (WZ cooltime is seconds).
    private static WzSkillData Active()
    {
        var skill = new WzSkillData { SkillId = TestSkill, Name = "Test Skill", MaxLevel = 20, Kind = WzSkillData.KindActive };
        skill.Common["mpCon"] = SkillFormula.Levels("10", 20);
        skill.Common["cooltime"] = SkillFormula.Levels("1", 20);
        return skill;
    }

    // Pay gates: no chara, unlearned, too dry, cooling. Pays MP
    // and sets the cooldown only when all pass.
    [TestMethod]
    public void Pay_GatesAndPays()
    {
        var skill = Active();
        var cost = new SkillCost();
        var cd = new Dictionary<int, float>();
        Assert.IsFalse(cost.Pay(null, skill, 1, cd));
        Assert.IsFalse(cost.Pay(new CharaSlot { Level = 5, Mp = 10 }, skill, 0, cd)); // unlearned
        var dry = new CharaSlot { Level = 5, Mp = 9 };
        Assert.IsFalse(cost.Pay(dry, skill, 1, cd)); // too dry
        Assert.AreEqual(9, dry.Mp); // failed pays spend nothing
        cd[TestSkill] = 500;
        Assert.IsFalse(cost.Pay(new CharaSlot { Level = 5, Mp = 10 }, skill, 1, cd)); // cooling
        cd.Clear();
        var chara = new CharaSlot { Level = 5, Mp = 10 };
        Assert.IsTrue(cost.Pay(chara, skill, 1, cd));
        Assert.AreEqual(0, chara.Mp);
        Assert.AreEqual(1000, cd[TestSkill]);
        cd.Clear();
        Assert.IsTrue(cost.Pay(new CharaSlot { Level = 1, Mp = 10 }, skill, 1, cd)); // a Lv.1 character casts too: the character level does not matter
    }
}
