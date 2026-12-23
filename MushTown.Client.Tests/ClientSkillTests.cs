using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client.Tests;

// The table of the client views (R9): found by [ClientSkill], one per id, and every one has a [Skill] class.
[TestClass]
public class ClientSkillTests
{
    [ClientSkill(9990001)]
    private sealed class FakeA : MushTown.Skills.SkillView
    {
    }

    [ClientSkill(9990001)]
    private sealed class FakeSameId : MushTown.Skills.SkillView
    {
    }

    // Every [ClientSkill] has a [Skill] with the same id (the rule of the registry's consistency tests).
    [TestMethod]
    public void ClientSkills_EveryClientSkillHasASkillClass()
    {
        CollectionAssert.AreEqual(Array.Empty<int>(), ClientSkills.Default.Ids.Where(id => SkillRegistry.Default.Find(id) == null).ToArray());
    }

    [TestMethod]
    public void ClientSkills_TwoClassesWithOneId_Throw()
    {
        var ex = Assert.ThrowsException<InvalidDataException>(() => ClientSkills.From(new[] { typeof(FakeA), typeof(FakeSameId) }));
        StringAssert.Contains(ex.Message, "9990001");
    }

    // These three skills must have a view (a new view needs no change here), what each view does, and the plain view for a skill with no view of its own.
    [TestMethod]
    public void ClientSkills_TheViewsBehave_AndOtherSkillsGetThePlainOne()
    {
        CollectionAssert.Contains(ClientSkills.Default.Ids.ToArray(), WzSkillData.TeleportMastery);
        CollectionAssert.Contains(ClientSkills.Default.Ids.ToArray(), WzSkillData.MeteorShower);
        CollectionAssert.Contains(ClientSkills.Default.Ids.ToArray(), WzSkillData.FlameHaze);
        Assert.IsFalse(ClientSkills.Default.For(WzSkillData.TeleportMastery).ShowsCastFx);
        Assert.IsTrue(ClientSkills.Default.For(WzSkillData.MeteorShower).ShowsCastFx);
        Assert.AreSame(MushTown.Skills.SkillView.Plain, ClientSkills.Default.For(WzSkillData.Ifrit));
        Assert.IsTrue(MushTown.Skills.SkillView.Plain.ShowsCastFx);
        Assert.IsFalse(MushTown.Skills.SkillView.Plain.Landed(null!, 0, 0, SkillFx.LocalActor)); // the plain view takes no landing: the game plays the plain special
    }
}
