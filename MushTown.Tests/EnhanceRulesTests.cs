using MushTown.Exporter;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Tests;

// T-20261208161122: which slots take potential, a flame and Star Force (enhance_rules.json and the WZ fields noPotential /
// fixedPotential), and the exporter's price read (a missing price node is not a price of 0).
[TestClass]
public class EnhanceRulesTests
{
    private static ItemData Piece(string slot, int id = 1, int level = 140) => new() { ItemId = id, Slot = slot, ReqLevel = level };

    [TestMethod]
    public void MedalAndPocketTakeNoPotential_BadgeOnlyWhenNamed()
    {
        Assert.IsFalse(Potential.CanRoll(Piece("Me")));
        Assert.IsFalse(Potential.CanRoll(Piece("Po")));
        Assert.IsFalse(Potential.CanRoll(Piece("Ba", 1182274)), "a badge takes none by default");
        Assert.IsTrue(Potential.CanRoll(Piece("Ba", ItemData.StarterBadge)), "Shackles of Resentment 01182306 does");
        Assert.AreEqual(1182306, ItemData.StarterBadge);
        foreach (string slot in new[] { "Cp", "MaPn", "Ma", "Pn", "Gv", "So", "Sr", "Wp", "Si", "Em", "Hc", "Ri", "Sh", "Pe", "Ae", "Af", "Be" })
            Assert.IsTrue(Potential.CanRoll(Piece(slot)), slot);
        foreach (string slot in new[] { "Me", "Po", "Ba" })
            Assert.IsFalse(Potential.CanRoll(Piece(slot)), slot);
    }

    [TestMethod]
    public void NoPotentialFieldBlocksAnySlot_FixedPotentialStillRerolls()
    {
        Assert.IsTrue(Potential.CanRoll(Piece("Ri")));
        Assert.IsFalse(Potential.CanRoll(new ItemData { ItemId = 1, Slot = "Ri", NoPotential = true }));
        var fixedRing = new ItemData { ItemId = 1, Slot = "Ri", FixedPotential = true };
        Assert.IsTrue(Potential.CanRoll(fixedRing), "the piece still carries its lines");
        Assert.IsTrue(Potential.CanReroll(fixedRing), "user 2026-12-28: no FixedPotential special case; anything with potential can be rerolled");
        Assert.IsTrue(Potential.CanReroll(Piece("Ri")));
    }

    [TestMethod]
    public void EmblemAndHeartTakeNoFlame_TheOtherSlotsAreUnchanged()
    {
        Assert.IsFalse(Flame.CanFlame(Piece("Em")));
        Assert.IsFalse(Flame.CanFlame(Piece("Hc")));
        foreach (string slot in new[] { "Si", "Ba", "Me", "Ri", "Sh" })
            Assert.IsFalse(Flame.CanFlame(Piece(slot)), slot);
        foreach (string slot in new[] { "Cp", "MaPn", "Ma", "Pn", "Gv", "So", "Sr", "Wp", "Pe", "Ae", "Af", "Be" })
            Assert.IsTrue(Flame.CanFlame(Piece(slot)), slot);
        Assert.IsFalse(Flame.CanFlame(new ItemData { ItemId = 1, Slot = "Cp", Cash = true }));
    }

    [TestMethod]
    public void EmblemAndMedalTakeNoStars_BadgeDoes()
    {
        Assert.IsFalse(StarForce.CanStar(Piece("Em")));
        Assert.IsFalse(StarForce.CanStar(Piece("Me")));
        Assert.IsTrue(StarForce.CanStar(Piece("Ba", ItemData.StarterBadge, 200)));
        Assert.IsTrue(StarForce.CanStar(Piece("Ba", 1182274, 200)));
        foreach (string slot in new[] { "Cp", "Wp", "Si", "Hc", "Ri", "Sh" })
            Assert.IsTrue(StarForce.CanStar(Piece(slot)), slot);
    }

    [TestMethod]
    public void MissingPriceNode_IsNotAPriceOfZero()
    {
        var none = new Wz_Node("info");
        Assert.IsNull(Export.PriceOf(none), "no price node");
        Assert.IsNull(Export.PriceOf(null));
        var zero = new Wz_Node("info");
        zero.Nodes.Add(new Wz_Node("price") { Value = 0 });
        Assert.AreEqual(0L, Export.PriceOf(zero), "a free piece");
        var priced = new Wz_Node("info");
        priced.Nodes.Add(new Wz_Node("price") { Value = 1500 });
        Assert.AreEqual(1500L, Export.PriceOf(priced));
    }

    // The four cases of the missing-price rule: a missing node fails, except cash gear and a row marked noPriceNode; price 0 passes.
    [TestMethod]
    public void PriceMissing_FourCases()
    {
        var zero = new Wz_Node("info");
        zero.Nodes.Add(new Wz_Node("price") { Value = 0 });
        long? none = Export.PriceOf(new Wz_Node("info")), free = Export.PriceOf(zero);
        Assert.IsTrue(Export.PriceMissing(none, false, false), "no node, not cash");
        Assert.IsFalse(Export.PriceMissing(none, true, false), "no node, cash");
        Assert.IsFalse(Export.PriceMissing(none, false, true), "no node, noPriceNode row");
        Assert.IsFalse(Export.PriceMissing(free, false, false), "price 0");
    }
}
