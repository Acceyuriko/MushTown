using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class JobSkillsTests
{
    // The Hero has no skills (the warrior line was deleted): five empty pages, and no skill is the Hero's.
    [TestMethod]
    public void Hero_OwnsNoSkill()
    {
        var pages = JobSkills.Pages(StatTables.Hero);
        Assert.AreEqual(5, pages.Length);
        Assert.IsTrue(pages.All(p => p.Length == 0));
        foreach (int id in JobSkills.Pages(StatTables.FirePoisonMage).SelectMany(p => p))
            Assert.IsFalse(JobSkills.Has(StatTables.Hero, id), $"Hero owns {id}");
    }

    // Meteor Shower's passive (WZ 2120013, invisible) is the same skill as the active: the skill window lists only the active, and the passive stays the job's skill (it still works).
    [TestMethod]
    public void MeteorPassive_InvisibleInWz_NotListedInTheWindow_StillOwned()
    {
        var wz = new Dictionary<int, WzSkillData>
        {
            [WzSkillData.MeteorShower] = new() { SkillId = WzSkillData.MeteorShower },
            [WzSkillData.MeteorPassive] = new() { SkillId = WzSkillData.MeteorPassive, Invisible = true },
        };
        var listed = JobSkills.Listed(StatTables.FirePoisonMage, 3, wz).ToList();
        Assert.IsTrue(listed.Contains(WzSkillData.MeteorShower));
        Assert.IsFalse(listed.Contains(WzSkillData.MeteorPassive));
        Assert.AreEqual(JobSkills.Pages(StatTables.FirePoisonMage)[3].Length - 1, listed.Count); // only that one is hidden
        Assert.IsTrue(JobSkills.Has(StatTables.FirePoisonMage, WzSkillData.MeteorPassive));
    }

    [TestMethod]
    public void FirePoison_OwnsTheFirstFourPages()
    {
        Assert.AreEqual(5, JobSkills.Pages(StatTables.FirePoisonMage).Length);
        for (int page = 0; page < 4; page++)
            Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[page].Length > 0, $"page {page} has no skill"); // the skill files fill the pages: no count is fixed here
        Assert.IsTrue(JobSkills.Has(StatTables.FirePoisonMage, WzSkillData.Ignite)); // Ignite is on page II, Teleport Mastery on page III
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[1].Contains(WzSkillData.Ignite));
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[2].Contains(WzSkillData.TeleportMastery));
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[3].Contains(WzSkillData.Infinity));
    }

    private static SkillData Def(int id, int maxLevel, int mp = 10) =>
        new() { SkillId = id, MaxLevel = maxLevel, Kind = SkillData.KindActive, Mp = mp };

    [TestMethod]
    public void Level_IsMaxForOwnJob_ZeroForAnotherJob()
    {
        var flameOrb = Def(WzSkillData.FlameOrb, 30);
        var other = Def(9000001, 20); // a skill no job owns
        Assert.AreEqual(30, JobSkills.Level(StatTables.FirePoisonMage, flameOrb));
        Assert.AreEqual(0, JobSkills.Level(StatTables.Hero, flameOrb));
        Assert.AreEqual(0, JobSkills.Level(StatTables.FirePoisonMage, other));
    }

    // The client casts through Progression.CanCast with this level: level 0 never casts.
    [TestMethod]
    public void OtherJob_CannotCast_OwnJobCan()
    {
        var flameOrb = Def(WzSkillData.FlameOrb, 30);
        var rich = new CharaSlot { Level = 200, Mp = 1000 };
        Assert.IsFalse(Progression.CanCast(rich, flameOrb, JobSkills.Level(StatTables.Hero, flameOrb), 0));
        Assert.IsTrue(Progression.CanCast(rich, flameOrb, JobSkills.Level(StatTables.FirePoisonMage, flameOrb), 0));
    }
}
