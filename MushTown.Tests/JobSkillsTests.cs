using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class JobSkillsTests
{
    // A job with no skills (an id with no row) has five empty pages, and no skill of another job is its own.
    [TestMethod]
    public void JobWithNoSkills_HasFiveEmptyPages()
    {
        var pages = JobSkills.Pages(999);
        Assert.AreEqual(5, pages.Length);
        Assert.IsTrue(pages.All(p => p.Length == 0));
        foreach (int id in JobSkills.Pages(StatTables.FirePoisonMage).SelectMany(p => p))
            Assert.IsFalse(JobSkills.Has(999, id), $"job 999 owns {id}");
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
        var listed = JobSkills.Listed(StatTables.FirePoisonMage, 3, wz, _ => 1).ToList();
        Assert.IsTrue(listed.Contains(WzSkillData.MeteorShower));
        Assert.IsFalse(listed.Contains(WzSkillData.MeteorPassive));
        Assert.AreEqual(JobSkills.Pages(StatTables.FirePoisonMage)[3].Length - 1, listed.Count); // only that one is hidden
        Assert.IsTrue(JobSkills.Has(StatTables.FirePoisonMage, WzSkillData.MeteorPassive));
    }

    // The page V (index 4) is the job's V skills (the four of the job in slot order, then the two every mage has, then the five common-node V skills of C7, the two of C8, the two of C9 and Erda Shower of C10,
    // then Decent Combat Orders of C12 and Rope Lift of C13); all have an effect (none is NoEffectYet):
    // DoT Punisher and Poison Chain are plain, Poison Nova is clouds that Mist Eruption may blow up, Elemental Fury needs Ifrit, Mana Overload is a toggle, Ethereal Form an invincible timed buff; Decent Sharp
    // Eyes, Decent Hyper Body, Decent Advanced Blessing and Decent Speed Infusion are always-on passives, Arcane Overdrive a staged timed buff, Blink a random teleport/float, Maple World Goddess's Blessing a timed buff;
    // Erda Nova is a box damage skill whose server file binds (its own status, not a stun), Will of Erda a timed status-immune buff, Erda Shower a box damage skill whose server file cuts its own cooldown,
    // Decent Combat Orders an always-on passive whose +1 skill level reaches the 4th-job skills (C12), Rope Lift a key cast that rises to a platform above (C13).
    [TestMethod]
    public void PageV_IsTheJobVSkills_AllHaveAnEffect()
    {
        CollectionAssert.AreEqual(new[]
        {
            WzSkillData.DotPunisher, WzSkillData.PoisonNova, WzSkillData.ElementalFury, WzSkillData.PoisonChain, WzSkillData.ManaOverload, WzSkillData.EtherealForm,
            WzSkillData.SharpEyes, WzSkillData.HyperBody, WzSkillData.AdvancedBlessing, WzSkillData.SpeedInfusion, WzSkillData.ArcaneOverdrive,
            WzSkillData.Blink, WzSkillData.MapleWorldGoddessBlessing, WzSkillData.ErdaNova, WzSkillData.WillOfErda, WzSkillData.ErdaShower,
            WzSkillData.DecentCombatOrders, WzSkillData.RopeLift,
        }, JobSkills.Pages(StatTables.FirePoisonMage)[4]);
        var registry = SkillRegistry.Default;
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.DotPunisher)!.Traits);
        Assert.AreEqual(SkillTraits.NeedsIfrit | SkillTraits.SummonDamage, registry.Find(WzSkillData.ElementalFury)!.Traits);
        Assert.AreEqual(SkillTraits.Clouds | SkillTraits.Detonable, registry.Find(WzSkillData.PoisonNova)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.PoisonChain)!.Traits);
        Assert.AreEqual(SkillTraits.Toggle, registry.Find(WzSkillData.ManaOverload)!.Traits);
        Assert.AreEqual(SkillTraits.TimedBuff | SkillTraits.Invincible, registry.Find(WzSkillData.EtherealForm)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.SharpEyes)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.HyperBody)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.AdvancedBlessing)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.SpeedInfusion)!.Traits);
        Assert.AreEqual(SkillTraits.TimedBuff, registry.Find(WzSkillData.ArcaneOverdrive)!.Traits);
        Assert.AreEqual(SkillTraits.Blink, registry.Find(WzSkillData.Blink)!.Traits);
        Assert.AreEqual(SkillTraits.TimedBuff, registry.Find(WzSkillData.MapleWorldGoddessBlessing)!.Traits);
        Assert.AreEqual(SkillTraits.Bind, registry.Find(WzSkillData.ErdaNova)!.Traits);
        Assert.AreEqual(SkillTraits.TimedBuff | SkillTraits.StatusImmune, registry.Find(WzSkillData.WillOfErda)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.ErdaShower)!.Traits);
        Assert.AreEqual(SkillTraits.None, registry.Find(WzSkillData.DecentCombatOrders)!.Traits);
        Assert.AreEqual(SkillTraits.RopeLift, registry.Find(WzSkillData.RopeLift)!.Traits);
    }

    // A V skill whose node is at level 0 is not listed in the skill window; at level 1 it is. A skill that is no V skill is listed whatever the level function says.
    [TestMethod]
    public void Listed_HidesAVSkillAtLevel0()
    {
        var wz = new Dictionary<int, WzSkillData>
        {
            [WzSkillData.DotPunisher] = new() { SkillId = WzSkillData.DotPunisher, VSkill = true },
            [WzSkillData.PoisonNova] = new() { SkillId = WzSkillData.PoisonNova, VSkill = true },
            [WzSkillData.ElementalFury] = new() { SkillId = WzSkillData.ElementalFury, VSkill = true },
            [WzSkillData.PoisonChain] = new() { SkillId = WzSkillData.PoisonChain, VSkill = true },
            [WzSkillData.ManaOverload] = new() { SkillId = WzSkillData.ManaOverload, VSkill = true },
            [WzSkillData.EtherealForm] = new() { SkillId = WzSkillData.EtherealForm, VSkill = true },
            [WzSkillData.SharpEyes] = new() { SkillId = WzSkillData.SharpEyes, VSkill = true },
            [WzSkillData.HyperBody] = new() { SkillId = WzSkillData.HyperBody, VSkill = true },
            [WzSkillData.AdvancedBlessing] = new() { SkillId = WzSkillData.AdvancedBlessing, VSkill = true },
            [WzSkillData.SpeedInfusion] = new() { SkillId = WzSkillData.SpeedInfusion, VSkill = true },
            [WzSkillData.ArcaneOverdrive] = new() { SkillId = WzSkillData.ArcaneOverdrive, VSkill = true },
            [WzSkillData.Blink] = new() { SkillId = WzSkillData.Blink, VSkill = true },
            [WzSkillData.MapleWorldGoddessBlessing] = new() { SkillId = WzSkillData.MapleWorldGoddessBlessing, VSkill = true },
            [WzSkillData.ErdaNova] = new() { SkillId = WzSkillData.ErdaNova, VSkill = true },
            [WzSkillData.WillOfErda] = new() { SkillId = WzSkillData.WillOfErda, VSkill = true },
            [WzSkillData.ErdaShower] = new() { SkillId = WzSkillData.ErdaShower, VSkill = true },
            [WzSkillData.DecentCombatOrders] = new() { SkillId = WzSkillData.DecentCombatOrders, VSkill = true },
            [WzSkillData.RopeLift] = new() { SkillId = WzSkillData.RopeLift, VSkill = true },
            [WzSkillData.MeteorShower] = new() { SkillId = WzSkillData.MeteorShower },
        };
        CollectionAssert.AreEqual(new[]
        {
            WzSkillData.PoisonNova, WzSkillData.ElementalFury, WzSkillData.PoisonChain, WzSkillData.ManaOverload, WzSkillData.EtherealForm,
            WzSkillData.SharpEyes, WzSkillData.HyperBody, WzSkillData.AdvancedBlessing, WzSkillData.SpeedInfusion, WzSkillData.ArcaneOverdrive,
            WzSkillData.Blink, WzSkillData.MapleWorldGoddessBlessing, WzSkillData.ErdaNova, WzSkillData.WillOfErda, WzSkillData.ErdaShower,
            WzSkillData.DecentCombatOrders, WzSkillData.RopeLift,
        }, JobSkills.Listed(StatTables.FirePoisonMage, 4, wz, v => v.SkillId == WzSkillData.DotPunisher ? 0 : 1).ToArray());
        Assert.AreEqual(18, JobSkills.Listed(StatTables.FirePoisonMage, 4, wz, _ => 1).Count());
        Assert.IsTrue(JobSkills.Listed(StatTables.FirePoisonMage, 3, wz, _ => 0).Contains(WzSkillData.MeteorShower), "a skill of another page is not a V skill: the level does not hide it");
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

    // The skill of the test: 10 MP at every level, 30 levels.
    private static WzSkillData Def(int id)
    {
        var skill = new WzSkillData { SkillId = id, MaxLevel = 30, Kind = WzSkillData.KindActive };
        skill.Common["mpCon"] = SkillFormula.Levels("10", 30);
        return skill;
    }

    // Every skill of the job stands at its max level (no skill points); a skill of another job is not learned (the client's WzLv).
    private static int Level(int job, WzSkillData skill) => JobSkills.Has(job, skill.SkillId) ? skill.MaxLevel : 0;

    [TestMethod]
    public void Level_IsMaxForOwnJob_ZeroForAnotherJob()
    {
        var flameOrb = Def(WzSkillData.FlameOrb);
        var other = Def(9000001); // a skill no job owns
        Assert.AreEqual(30, Level(StatTables.FirePoisonMage, flameOrb));
        Assert.AreEqual(0, Level(999, flameOrb));
        Assert.AreEqual(0, Level(StatTables.FirePoisonMage, other));
    }

    // The client casts through SkillCost.Pay with this level: level 0 never casts.
    [TestMethod]
    public void OtherJob_CannotCast_OwnJobCan()
    {
        var flameOrb = Def(WzSkillData.FlameOrb);
        var rich = new CharaSlot { Level = 200, Mp = 1000 };
        var cost = new SkillCost();
        Assert.IsFalse(cost.Pay(rich, flameOrb, Level(999, flameOrb), new Dictionary<int, float>()));
        Assert.IsTrue(cost.Pay(rich, flameOrb, Level(StatTables.FirePoisonMage, flameOrb), new Dictionary<int, float>()));
    }
}
