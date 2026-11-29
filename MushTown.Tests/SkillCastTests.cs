using MushTown.Shared;

namespace MushTown.Tests;

// Probe P1: Cost and Damage read defs live by id; math stays in Progression.
[TestClass]
public class SkillCastTests
{
    private const int TestSkill = 9000001; // a test-only plain skill

    private static SkillData Active(int id = TestSkill) => new()
    {
        SkillId = id,
        Name = "Test Skill",
        MaxLevel = 20,
        Kind = SkillData.KindActive,
        Mp = 10,
        CooldownMs = 1000,
        DmgLo = 100,
        DmgHi = 200,
    };

    private static Dictionary<int, SkillData> Defs(params SkillData[] ss) =>
        ss.ToDictionary(s => s.SkillId);

    // Pay gates: no chara, unlearned, too dry, cooling. Pays MP
    // and sets the cooldown only when all pass.
    [TestMethod]
    public void Pay_GatesAndPays()
    {
        var defs = Defs(Active());
        var cost = new SkillCost(defs);
        var cd = new Dictionary<int, float>();
        Assert.IsFalse(cost.Pay(null, TestSkill, 1, cd));
        Assert.IsFalse(cost.Pay(new CharaSlot { Level = 5, Mp = 10 }, TestSkill, 0, cd)); // unlearned
        var dry = new CharaSlot { Level = 5, Mp = 4 };
        Assert.IsFalse(cost.Pay(dry, TestSkill, 1, cd)); // too dry
        Assert.AreEqual(4, dry.Mp); // failed pays spend nothing
        cd[TestSkill] = 500;
        Assert.IsFalse(cost.Pay(new CharaSlot { Level = 5, Mp = 10 }, TestSkill, 1, cd)); // cooling
        cd.Clear();
        var chara = new CharaSlot { Level = 5, Mp = 10 };
        Assert.IsTrue(cost.Pay(chara, TestSkill, 1, cd));
        Assert.AreEqual(0, chara.Mp);
        Assert.AreEqual(1000, cd[TestSkill]);
    }

    // Pct: the level curve ends (lv1 DmgLo, max DmgHi).
    [TestMethod]
    public void Pct_LevelCurveEnds()
    {
        var dmg = new SkillDamage(Defs(Active()));
        Assert.AreEqual(100, dmg.Pct(TestSkill, 1)); // lv1: DmgLo
        Assert.AreEqual(200, dmg.Pct(TestSkill, 20)); // max: DmgHi
    }
}
