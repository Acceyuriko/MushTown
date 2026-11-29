using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class JobSkillsTests
{
    [TestMethod]
    public void Hero_OwnsEveryWarriorLineSkill_IncludingEndure()
    {
        var all = new[]
        {
            SkillData.SlashBlast, SkillData.IronBody, SkillData.WarLeap, SkillData.WarriorMastery, SkillData.LeapAttack, SkillData.GuardianArmor,
            SkillData.Brandish, SkillData.WeaponMastery, SkillData.SpiritBlade, SkillData.ComboAttack, SkillData.FlashBlade, SkillData.AgileArms, SkillData.FinalAttack, SkillData.PhysicalTraining,
            SkillData.IntrepidSlash, SkillData.BeamBlade, SkillData.Rush, SkillData.ScarringSword, SkillData.ComboSynergy, SkillData.SelfRecovery, SkillData.ChanceAttack, SkillData.Endure,
        };

        Assert.AreEqual(all.Length, JobSkills.Pages(StatTables.Hero).Sum(p => p.Length));
        foreach (int id in all) Assert.IsTrue(JobSkills.Has(StatTables.Hero, id), $"Hero lacks {id}");
        Assert.IsTrue(JobSkills.Has(StatTables.Hero, SkillData.Endure));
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
    public void FirePoison_OwnsTheFirstFourPages_NotEndureNorAnyWarriorSkill()
    {
        Assert.AreEqual(5, JobSkills.Pages(StatTables.FirePoisonMage).Length);
        Assert.AreEqual(6, JobSkills.Pages(StatTables.FirePoisonMage)[0].Length);
        Assert.AreEqual(9, JobSkills.Pages(StatTables.FirePoisonMage)[1].Length); // the 2nd job: five passives, Meditation, Flame Orb, Poison Breath, Ignite
        Assert.AreEqual(10, JobSkills.Pages(StatTables.FirePoisonMage)[2].Length); // the 3rd job: five passives, Explosion, Poison Mist, Elemental Adaptation, Teleport Mastery, Creeping Toxin
        Assert.AreEqual(10, JobSkills.Pages(StatTables.FirePoisonMage)[3].Length); // the 4th job: Infinity, Arcane Aim, Buff Mastery, Fervent Drain, Mist Eruption, Flame Sweep, Flame Haze, Meteor Shower, Ifrit, its passive
        Assert.IsTrue(JobSkills.Has(StatTables.FirePoisonMage, WzSkillData.Ignite)); // Ignite is on page II, Teleport Mastery on page III
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[1].Contains(WzSkillData.Ignite));
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[2].Contains(WzSkillData.TeleportMastery));
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[3].Contains(WzSkillData.Infinity));
        Assert.AreEqual(0, JobSkills.Pages(StatTables.FirePoisonMage)[4].Length); // page V: no skills yet
        foreach (int id in JobSkills.Pages(StatTables.Hero).SelectMany(p => p))
            Assert.IsFalse(JobSkills.Has(StatTables.FirePoisonMage, id), $"Fire/Poison owns {id}");
        Assert.IsFalse(JobSkills.Has(StatTables.FirePoisonMage, SkillData.Endure));
    }

    private static SkillData Def(int id, int maxLevel, int mp = 10) =>
        new() { SkillId = id, MaxLevel = maxLevel, Kind = SkillData.KindActive, Mp = mp };

    [TestMethod]
    public void Level_IsMaxForOwnJob_ZeroForAnotherJob()
    {
        var endure = Def(SkillData.Endure, 30);
        var brandish = Def(SkillData.Brandish, 20);
        Assert.AreEqual(30, JobSkills.Level(StatTables.Hero, endure));
        Assert.AreEqual(20, JobSkills.Level(StatTables.Hero, brandish));
        Assert.AreEqual(0, JobSkills.Level(StatTables.FirePoisonMage, endure));
        Assert.AreEqual(0, JobSkills.Level(StatTables.FirePoisonMage, brandish));
    }

    // The client casts through Progression.CanCast with this level: level 0 never casts.
    [TestMethod]
    public void FirePoison_CannotCastHeroSkills_HeroCan()
    {
        var brandish = Def(SkillData.Brandish, 20);
        var rich = new CharaSlot { Level = 200, Mp = 1000 };
        Assert.IsFalse(Progression.CanCast(rich, brandish, JobSkills.Level(StatTables.FirePoisonMage, brandish), 0));
        Assert.IsTrue(Progression.CanCast(rich, brandish, JobSkills.Level(StatTables.Hero, brandish), 0));
    }

    // RefreshStats (client, needs the game) adds Endure as HpPct x level. Here that one record is built the same
    // way on top of Vitals + the default passives: Fire/Poison stays at the test values, Hero gains HP.
    [TestMethod]
    public void MaxHp_FirePoisonHasNoEndureRecord_HeroDoes()
    {
        var endure = Def(SkillData.Endure, 30);
        endure.HpPct = 1;
        StatModifier Record(int job) => new(StatKey.MAX_HP, StatValueType.PERCENT, endure.HpPct * JobSkills.Level(job, endure), StatSource.Skill);
        var mage = StatAggregator.Aggregate(StatTables.Vitals(StatTables.FirePoisonMage, 200).Concat(DefaultPassives.All).Append(Record(StatTables.FirePoisonMage)));
        var hero = StatAggregator.Aggregate(StatTables.Vitals(StatTables.Hero, 200).Concat(DefaultPassives.All));
        var heroEndure = StatAggregator.Aggregate(StatTables.Vitals(StatTables.Hero, 200).Concat(DefaultPassives.All).Append(Record(StatTables.Hero)));
        Assert.AreEqual(20_611, mage.IntValue(StatKey.MAX_HP));
        Assert.IsTrue(heroEndure.IntValue(StatKey.MAX_HP) > hero.IntValue(StatKey.MAX_HP));
    }
}
