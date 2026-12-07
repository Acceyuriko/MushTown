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

    // The 140 armour stat increments from section 3.3 / 3.9: main stat (the four stats summed once), MaxHP, flat defense
    // points and the flat attack column. Armor() has base defense 0, so section 3.13 adds 1 point a star (the count
    // snowballs to +2 once its running defense passes 20, so 30 stars is 40).
    [TestMethod]
    public void ArmorStatsAtTenFifteenAndThirtyMatchTheReport()
    {
        var ten = StarForce.Gain(Armor(), 10);
        Assert.AreEqual(25, ten.MainStat);   // 1-5:+2, 6-10:+3
        Assert.AreEqual(135, ten.MaxHp);     // 5,5,10,10,10,15,15,20,20,25
        Assert.AreEqual(10, ten.Defense);    // base 0: floor(0/20)+1 = 1 point per star

        var fifteen = StarForce.Gain(Armor(), 15);
        Assert.AreEqual(40, fifteen.MainStat);   // + 5 more stars of +3
        Assert.AreEqual(260, fifteen.MaxHp);
        Assert.AreEqual(15, fifteen.Defense);

        var thirty = StarForce.Gain(Armor(), 30);
        Assert.AreEqual(103, thirty.MainStat);   // + 16-22 at +9, 23-30 at 0
        Assert.AreEqual(255, thirty.Attack);     // the armour attack column 16-30
        Assert.AreEqual(255, thirty.MagicAttack); // magic attack is the same number, whatever the piece's own Mad is
        Assert.AreEqual(260, thirty.MaxHp);      // no MaxHP after 15 star
        Assert.AreEqual(40, thirty.Defense);     // base 0: +1 a star to 20 stars, then +2 to 40
    }

    // Section 3.13: each star adds floor(currentDefense/20)+1 flat points, and currentDefense snowballs from the piece's
    // own base defense. Oath of Death (base 300) per-star increments and totals, and 6 -> 7 must be +21 (the official
    // 6-star screenshot).
    [TestMethod]
    public void DefenseFollowsTheOathOfDeathTable()
    {
        var item = new ItemData { Slot = "Pe", ReqLevel = 250, Def = 300 };
        int[] increments = { 16, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 27, 28, 29, 31, 32, 34, 36, 37, 39, 41, 43, 45, 48, 50, 53, 55, 58, 61, 64 };
        int[] totals = { 16, 32, 49, 67, 86, 106, 127, 149, 172, 196, 221, 248, 276, 305, 336, 368, 402, 438, 475, 514, 555, 598, 643, 691, 741, 794, 849, 907, 968, 1032 };
        int prev = 0;
        for (int s = 1; s <= 30; s++)
        {
            int now = StarForce.Gain(item, s).Defense;
            Assert.AreEqual(increments[s - 1], now - prev, $"increment at {s} star");
            Assert.AreEqual(totals[s - 1], now, $"total at {s} star");
            prev = now;
        }
        Assert.AreEqual(21, StarForce.Gain(item, 7).Defense - StarForce.Gain(item, 6).Defense); // 6 -> 7
    }

    // Section 3.13 total rows for base defense 100: 0 -> 15 = 119, 0 -> 30 = 368.
    [TestMethod]
    public void DefenseTotalsForBaseHundredMatchTheReport()
    {
        var item = new ItemData { Slot = "So", ReqLevel = 140, Def = 100 };
        Assert.AreEqual(119, StarForce.Gain(item, 15).Defense);
        Assert.AreEqual(368, StarForce.Gain(item, 30).Defense);
    }

    // A weapon (Slot Wp) adds no defense, even though the flat rule would give a point per star on a 0 base.
    [TestMethod]
    public void WeaponGainsNoDefense()
    {
        foreach (int stars in new[] { 1, 15, 30 })
            Assert.AreEqual(0, StarForce.Gain(Weapon(100), stars).Defense);
    }

    // A weapon's attack below 16 star is floor(baseAttack*0.02+1) every star; a 100-attack weapon gives 3 a star.
    [TestMethod]
    public void WeaponAttackUsesTheBaseAttackFormula()
    {
        var ten = StarForce.Gain(Weapon(100), 10);
        Assert.AreEqual(30, ten.Attack);
        Assert.AreEqual(0, ten.MagicAttack); // a weapon with no Mad gets no magic attack
        Assert.AreEqual(25, ten.MainStat);

        var fifteen = StarForce.Gain(Weapon(100), 15);
        Assert.AreEqual(45, fifteen.Attack);
        Assert.AreEqual(0, fifteen.MagicAttack);
    }

    // The aggregator records: a weapon with both Atk and Mad gets an ATT record and a MATT record, each from its own base
    // (Atk 10: 1 a star, Mad 100: 3 a star); four main stats and MaxHP are flat; only armour gets flat defense (a weapon has no DEF).
    [TestMethod]
    public void ModifiersGiveAWeaponWithBothAttacksAnAttRecordAndAMattRecord()
    {
        var mods = StarForce.Modifiers(Weapon(atk: 10, mad: 100), 15).ToList();
        Assert.IsTrue(mods.Any(m => m.Key == StatKey.ATT && m.Type == StatValueType.FLAT && m.Value == 15));
        Assert.IsTrue(mods.Any(m => m.Key == StatKey.MATT && m.Type == StatValueType.FLAT && m.Value == 45));
        Assert.AreEqual(4, mods.Count(m => m.Key is StatKey.STR or StatKey.DEX or StatKey.INT or StatKey.LUK));
        Assert.IsFalse(mods.Any(m => m.Key == StatKey.DEF)); // a weapon gets no DEF

        var armor = StarForce.Modifiers(Armor(), 15).ToList();
        Assert.IsTrue(armor.Any(m => m.Key == StatKey.DEF && m.Type == StatValueType.FLAT && m.Value == 15)); // base 0: 1 point x 15 stars
    }

    // A dagger (Atk only) gets no magic attack record; a wand with both gets both.
    [TestMethod]
    public void ModifiersGiveAWeaponOnlyTheAttacksItOwns()
    {
        var dagger = StarForce.Modifiers(Weapon(atk: 100), 17).ToList();
        Assert.IsTrue(dagger.Any(m => m.Key == StatKey.ATT));
        Assert.IsFalse(dagger.Any(m => m.Key == StatKey.MATT));

        var staff = StarForce.Modifiers(Weapon(atk: 0, mad: 100), 17).ToList();
        Assert.IsFalse(staff.Any(m => m.Key == StatKey.ATT));
        Assert.IsTrue(staff.Any(m => m.Key == StatKey.MATT));
    }

    // A mage hat (Atk 0, Mad 0) at 17 stars gets attack and magic attack, both 17 (the armour column 16-17: 8 + 9).
    [TestMethod]
    public void ModifiersGiveAnArmourWithNoOwnAttackBothAttacks()
    {
        var mods = StarForce.Modifiers(Armor(), 17).ToList();
        Assert.AreEqual(17, mods.Single(m => m.Key == StatKey.ATT).Value);
        Assert.AreEqual(17, mods.Single(m => m.Key == StatKey.MATT).Value);
    }
}
