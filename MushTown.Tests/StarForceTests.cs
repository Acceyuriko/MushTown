using MushTown.Shared;

namespace MushTown.Tests;

// The Star Force formulas and tables of T-20261114000513 (numbers from .dsh/research/gmsr-enhancement.md section 3): the
// level-aware meso cost, the safeguard, the destroy roll and the per-star stat increments. The odds themselves are pinned in
// StarForceTableTests (the 140 table); this file adds the 140-300 ranges and the stat totals.
[TestClass]
public class StarForceTests
{
    private static ItemData Armor(int reqLevel = 140) => new() { Slot = "MaPn", ReqLevel = reqLevel };
    private static ItemData Weapon(int atk, int mad = 0, int reqLevel = 140) => new() { Slot = "Wp", ReqLevel = reqLevel, Atk = atk, Mad = mad };

    // The cost column of section 3.10 at four levels, plus the 0 -> 15 total the doc gives for 140.
    [TestMethod]
    public void CostMatchesTheDocumentedColumns()
    {
        Assert.AreEqual(110800L, StarForce.Cost(0, 140));
        Assert.AreEqual(4448200L, StarForce.Cost(10, 140));
        Assert.AreEqual(54799600L, StarForce.Cost(14, 140));
        Assert.AreEqual(24462200L, StarForce.Cost(15, 140)); // 15 -> 16 is cheaper than 14 -> 15 in GMS
        Assert.AreEqual(133531800L, StarForce.Cost(29, 140));

        Assert.AreEqual(321000L, StarForce.Cost(0, 200));
        Assert.AreEqual(626000L, StarForce.Cost(0, 250));
        Assert.AreEqual(1081000L, StarForce.Cost(0, 300));
        Assert.AreEqual(43759700L, StarForce.Cost(10, 300));
    }

    [TestMethod]
    public void ZeroToFifteenTotalsMatchTheDocumentedRows()
    {
        long Sum(int level) { long t = 0; for (int s = 0; s < 15; s++) t += StarForce.Cost(s, level); return t; }
        Assert.AreEqual(125155500L, Sum(140));
        Assert.AreEqual(364855800L, Sum(200));
        Assert.AreEqual(712594900L, Sum(250));
        Assert.AreEqual(1231353100L, Sum(300));
    }

    [TestMethod]
    public void SafeguardTriplesTheCostAndIsOnlyAt15To17()
    {
        Assert.AreEqual(StarForce.Cost(15, 140) * 3, StarForce.SafeguardCost(15, 140));
        Assert.IsTrue(StarForce.CanSafeguard(15));
        Assert.IsTrue(StarForce.CanSafeguard(16));
        Assert.IsTrue(StarForce.CanSafeguard(17));
        Assert.IsFalse(StarForce.CanSafeguard(14));
        Assert.IsFalse(StarForce.CanSafeguard(18));
    }

    // 0 -> 1 star: 95 / 5 / 0. A roll in the fail band is a fail; destroy cannot happen because the destroy chance is 0.
    [TestMethod]
    public void FirstStarRollsSuccessOrFailButNeverDestroys()
    {
        Assert.AreEqual(StarForceOutcome.Success, StarForce.Roll(0.5, 0, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.97, 0, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.999, 0, false)); // no destroy zone at 0 stars
    }

    // 15 -> 16 star is the first step with a destroy chance (30 / 67.9 / 2.1): all three outcomes are reachable.
    [TestMethod]
    public void FirstStepWithDestroyChanceGivesAllThreeOutcomes()
    {
        Assert.AreEqual(StarForceOutcome.Success, StarForce.Roll(0.10, 15, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.80, 15, false));
        Assert.AreEqual(StarForceOutcome.Destroy, StarForce.Roll(0.995, 15, false));
    }

    // 17 -> 18 star has a 6.8% destroy chance: the top of the roll is destroy, and Safeguard turns it into a fail.
    [TestMethod]
    public void DestroyRollsAndSafeguardTurnsItIntoAFail()
    {
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.90, 17, false));
        Assert.AreEqual(StarForceOutcome.Destroy, StarForce.Roll(0.99, 17, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.99, 17, true));
    }

    [TestMethod]
    public void StarsCapAtThirty()
    {
        Assert.AreEqual(30, StarForce.MaxStarsFor(140));
        Assert.AreEqual(30, StarForce.MaxStarsFor(300));
        var capped = StarForce.Gain(Armor(), 30);
        Assert.AreEqual(capped, StarForce.Gain(Armor(), 99));
    }

    // The 140 armour stat increments from section 3.3 / 3.9: main stat (the four stats summed once), MaxHP, defense percent
    // and the flat attack column.
    [TestMethod]
    public void ArmorStatsAtTenFifteenAndThirtyMatchTheReport()
    {
        var ten = StarForce.Gain(Armor(), 10);
        Assert.AreEqual(25, ten.MainStat);   // 1-5:+2, 6-10:+3
        Assert.AreEqual(135, ten.MaxHp);     // 5,5,10,10,10,15,15,20,20,25
        Assert.AreEqual(50, ten.DefensePct); // 5 per star

        var fifteen = StarForce.Gain(Armor(), 15);
        Assert.AreEqual(40, fifteen.MainStat);   // + 5 more stars of +3
        Assert.AreEqual(260, fifteen.MaxHp);
        Assert.AreEqual(75, fifteen.DefensePct);

        var thirty = StarForce.Gain(Armor(), 30);
        Assert.AreEqual(103, thirty.MainStat);   // + 16-22 at +9, 23-30 at 0
        Assert.AreEqual(255, thirty.Attack);     // the armour attack column 16-30
        Assert.AreEqual(260, thirty.MaxHp);      // no MaxHP after 15 star
        Assert.AreEqual(150, thirty.DefensePct);
    }

    // A weapon's attack below 16 star is floor(baseAttack*0.02+1) every star; a 100-attack weapon gives 3 a star.
    [TestMethod]
    public void WeaponAttackUsesTheBaseAttackFormula()
    {
        var ten = StarForce.Gain(Weapon(100), 10);
        Assert.AreEqual(30, ten.Attack);
        Assert.AreEqual(25, ten.MainStat);

        var fifteen = StarForce.Gain(Weapon(100), 15);
        Assert.AreEqual(45, fifteen.Attack);
    }

    // The aggregator records: a magic weapon's attack goes to MATT, four main stats and MaxHP are flat; only armour gets
    // the defense percent (a weapon has no DEF).
    [TestMethod]
    public void ModifiersMapWeaponAttackToMagicWhenMadIsHigher()
    {
        var mods = StarForce.Modifiers(Weapon(atk: 10, mad: 100), 15).ToList();
        Assert.IsTrue(mods.Any(m => m.Key == StatKey.MATT && m.Type == StatValueType.FLAT && m.Value == 45));
        Assert.IsFalse(mods.Any(m => m.Key == StatKey.ATT));
        Assert.AreEqual(4, mods.Count(m => m.Key is StatKey.STR or StatKey.DEX or StatKey.INT or StatKey.LUK));
        Assert.IsFalse(mods.Any(m => m.Key == StatKey.DEF)); // a weapon gets no DEF

        var armor = StarForce.Modifiers(Armor(), 15).ToList();
        Assert.IsTrue(armor.Any(m => m.Key == StatKey.DEF && m.Type == StatValueType.PERCENT && m.Value == 75)); // 5% x 15 stars
    }
}
