using MushTown.Shared;

namespace MushTown.Client.Tests;

// The art a cast plays after its cast effect (Mana Overload's swirl and wings, T-20261201161943): which layers, in front or behind, and the lead-in each waits.
[TestClass]
public class AfterLayersTests
{
    private static WzArt Art(int lead) => new() { LeadMs = lead, Delays = new[] { 90 }, Origins = new[] { new[] { 0, 0 } }, Frames = { "x.png" } };

    // afterFx is in front and afterFx0 behind the avatar, each keeps its own lead-in; the cast layers (effect, effect0) are not among them (SpawnCastFx plays those itself).
    [TestMethod]
    public void AfterLayers_FrontAndBehind_EachWithItsLeadIn()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.ManaOverload };
        wz.Art["effect0"] = Art(0);
        wz.Art["afterFx"] = Art(1000);
        wz.Art["afterFx0"] = Art(1540);
        var layers = MushTownGame.AfterLayers(wz);
        CollectionAssert.AreEqual(new[] { (false, 1000), (true, 1540) }, layers.Select(l => (l.Behind, l.Art.LeadMs)).ToArray());
    }

    // A skill with neither plays nothing after its cast effect (a hit-landing special of a damage skill is Art["special"], not one of these).
    [TestMethod]
    public void AfterLayers_ASkillWithoutThem_HasNone()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.EnergyBolt };
        wz.Art["special"] = Art(0);
        wz.Art["effect0"] = Art(0);
        Assert.AreEqual(0, MushTownGame.AfterLayers(wz).Count);
    }
}
