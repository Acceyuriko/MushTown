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

    // Safeguard is offered at 15-17 stars, but 15 is a sure success in the event: no switch there, nothing charged for it.
    [TestMethod]
    public void SafeguardIsAt16And17AndNotAtTheSureSuccessStar15()
    {
        Assert.IsFalse(StarForce.CanSafeguard(15));
        Assert.IsTrue(StarForce.CanSafeguard(16));
        Assert.IsTrue(StarForce.CanSafeguard(17));
        Assert.IsFalse(StarForce.CanSafeguard(14));
        Assert.IsFalse(StarForce.CanSafeguard(18));
    }

    // The event discount is 30% of the base cost (rounded to 100 meso); Safeguard adds 200% of the BASE cost, not discounted
    // (base*0.7 + base*2, not base*3*0.7); a sure-success star pays no Safeguard fee.
    [TestMethod]
    public void ChargeIsSeventyPercentAndSafeguardsExtraIsNotDiscounted()
    {
        Assert.AreEqual(StarForceEvent.CostDiscountPct, 30);
        long Seventy(long cost) => (cost * 70 + 5000) / 10000 * 100; // whole numbers, .5 up
        foreach (int level in new[] { 140, 200, 250, 300 })
            foreach (int stars in new[] { 0, 4, 10, 14, 16, 17, 20, 29 })
            {
                long cost = StarForce.Cost(stars, level);
                Assert.AreEqual(Seventy(cost), StarForce.Charge(stars, level, false), $"{level} level {stars} stars");
                Assert.AreEqual(0, StarForce.Charge(stars, level, false) % 100);
            }
        Assert.AreEqual(77600L, StarForce.Charge(0, 140, false)); // 110800 * 0.7 = 77560 -> 77600
        // the .5 points (a banker's rounding would differ at 1500: 1050 -> 1000): .5 goes up
        Assert.AreEqual(1100L, StarForce.Discounted(1500));
        Assert.AreEqual(400L, StarForce.Discounted(500)); // 350
        Assert.AreEqual(1800L, StarForce.Discounted(2500)); // 1750
        Assert.AreEqual(100L, StarForce.Discounted(100)); // 70 -> 100
        Assert.AreEqual(0L, StarForce.Discounted(0));
        Assert.AreEqual(Seventy(28812500) + 28812500 * 2, StarForce.Charge(16, 140, true)); // 16 stars: 20,168,800 + 57,625,000
        Assert.AreEqual(Seventy(44826900) + 44826900 * 2, StarForce.Charge(17, 140, true));
        Assert.AreEqual(StarForce.Charge(15, 140, false), StarForce.Charge(15, 140, true)); // 15 is a sure success: the switch does nothing
        Assert.AreEqual(StarForce.Charge(0, 140, false), StarForce.Charge(0, 140, true)); // not at 0 stars either
    }

    // The event: 5, 10, 15 and 20 stars always succeed; every other star below the cut line keeps its success chance.
    [TestMethod]
    public void GuaranteedStarsAlwaysSucceedAndTheOthersKeepTheirOdds()
    {
        CollectionAssert.AreEqual(new[] { 5, 10, 15, 20 }, StarForceEvent.GuaranteedAt.ToArray());
        for (int stars = 0; stars < StarForce.MaxStars; stars++)
        {
            var step = StarForce.Step(stars);
            if (StarForceEvent.IsGuaranteed(stars))
            {
                Assert.AreEqual(100, step.Success, $"{stars} stars");
                Assert.AreEqual(0, step.Fail);
                Assert.AreEqual(0, step.Destroy);
                Assert.AreEqual(StarForceOutcome.Success, StarForce.Roll(0.999999, stars, false));
            }
            else
                Assert.AreEqual(StarForceTable.Step(stars).Success, step.Success, $"{stars} stars");
        }
    }

    // The destroy chance is 70% of the table's below 21 stars and the table's from 21 on; the cut part goes to Failure;
    // every step adds up to 100.
    [TestMethod]
    public void DestroyChanceIsCutBelow21AndTheCutPartIsAFail()
    {
        for (int stars = 0; stars < StarForce.MaxStars; stars++)
        {
            var step = StarForce.Step(stars);
            var table = StarForceTable.Step(stars);
            Assert.AreEqual(100, step.Success + step.Fail + step.Destroy, 1e-9, $"{stars} stars");
            if (StarForceEvent.IsGuaranteed(stars)) continue;
            if (stars < 21)
            {
                Assert.AreEqual(table.Destroy * 0.7, step.Destroy, 1e-9, $"{stars} stars");
                Assert.AreEqual(table.Fail + table.Destroy * 0.3, step.Fail, 1e-9, $"{stars} stars");
            }
            else
            {
                Assert.AreEqual(table.Destroy, step.Destroy, $"{stars} stars");
                Assert.AreEqual(table.Fail, step.Fail, $"{stars} stars");
            }
        }
        Assert.AreEqual(0, StarForce.Step(20).Destroy); // 20 is a sure success: no destroy at all
        Assert.AreEqual(8.5 * 0.7, StarForce.Step(19).Destroy, 1e-9);
        Assert.AreEqual(12.75, StarForce.Step(21).Destroy); // 21 -> 22 is not cut (GMS reading)
    }

    // 0 -> 1 star: 95 / 5 / 0. A roll in the fail band is a fail; destroy cannot happen because the destroy chance is 0.
    [TestMethod]
    public void FirstStarRollsSuccessOrFailButNeverDestroys()
    {
        Assert.AreEqual(StarForceOutcome.Success, StarForce.Roll(0.5, 0, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.97, 0, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.999, 0, false)); // no destroy zone at 0 stars
    }

    // 16 -> 17 star is the first step with a destroy chance that is not a sure success (30 / 68.53 / 1.47 with the event: the
    // table's 2.1 destroy is cut 30%): all three outcomes are reachable.
    [TestMethod]
    public void FirstStepWithDestroyChanceGivesAllThreeOutcomes()
    {
        Assert.AreEqual(StarForceOutcome.Success, StarForce.Roll(0.10, 16, false));
        Assert.AreEqual(StarForceOutcome.Fail, StarForce.Roll(0.80, 16, false));
        Assert.AreEqual(StarForceOutcome.Destroy, StarForce.Roll(0.995, 16, false));
    }

    // 17 -> 18 star has a 4.76% destroy chance (the table's 6.8% cut 30%): the top of the roll is destroy, and Safeguard turns it into a fail.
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

    // A weapon's attack below 16 star is floor(currentAttack/50)+1 a star; a 100-attack weapon gives 3 a star (its attack stays below 150
    // for 15 stars, so the snowball does not show here: see WeaponAttackSnowballs).
    [TestMethod]
    public void WeaponAttackUsesTheCurrentAttackFormula()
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

    // A weapon's star attack below 16 star snowballs: each star adds floor(current/50)+1, the current attack being the base plus
    // the stars before. The Utgard Wand (Atk 93, Mad 153; checked by a separate script): attack 11 / 26 / 41 and magic 20 / 40 / 63
    // at 5 / 10 / 15 stars; 16 and 17 stars add the 138 bracket's 7 and 8 (the corrected 17 star cell).
    [TestMethod]
    public void WeaponAttackSnowballs()
    {
        var wand = Weapon(atk: 93, mad: 153);
        foreach (var (stars, attack, magic) in new[] { (1, 2, 4), (5, 11, 20), (10, 26, 40), (15, 41, 63), (16, 48, 70), (17, 56, 78) })
        {
            var gain = StarForce.Gain(wand, stars);
            Assert.AreEqual(attack, gain.Attack, $"attack at {stars} stars");
            Assert.AreEqual(magic, gain.MagicAttack, $"magic at {stars} stars");
        }
        // the example of the biligame wiki: 99 total attack gives +2 on the first star, then 101 gives +3
        Assert.AreEqual(2, StarForce.Gain(Weapon(99), 1).Attack);
        Assert.AreEqual(5, StarForce.Gain(Weapon(99), 2).Attack);
    }

    // The flame is not in the snowball's base: the same weapon at 17 stars, with and without a +60 attack flame line (enough to cross a /50
    // step if it were counted), through the worn-gear path: the attack differs by exactly the flame line.
    [TestMethod]
    public void WeaponSnowballIgnoresTheFlame()
    {
        var wand = new ItemData { ItemId = 1372207, Slot = "Wp", ReqLevel = 140, Atk = 93, Mad = 153 };
        var items = new Dictionary<int, ItemData> { [wand.ItemId] = wand };
        double Attack(EquipEnhance enhance) => StatAggregator.Aggregate(WornGear.Modifiers(
            new[] { new EquipPiece { Uid = 1, ItemId = wand.ItemId, Enhance = enhance } }, items, new Dictionary<int, SetData>())).Value(StatKey.ATT);

        double plain = Attack(new EquipEnhance { Stars = 17 });
        double flamed = Attack(new EquipEnhance { Stars = 17, Flame = new List<EnhanceLine> { new(StatKey.ATT, StatValueType.FLAT, 60, 5) } });
        Assert.AreEqual(93 + 56, plain); // the base and the 17 star attack
        Assert.AreEqual(60, flamed - plain);
    }

    // The 17 star attack of the 138 and 150 weapon brackets is one more than the wiki's increment table (8 and 9); 160 and 200 are unchanged (9 and 13).
    [TestMethod]
    public void SeventeenStarWeaponCellsOfTheTwoLowBrackets()
    {
        int Step17(int level) => StarForce.Gain(Weapon(100, reqLevel: level), 17).Attack - StarForce.Gain(Weapon(100, reqLevel: level), 16).Attack;
        Assert.AreEqual(8, Step17(140));
        Assert.AreEqual(9, Step17(150));
        Assert.AreEqual(9, Step17(160));
        Assert.AreEqual(13, Step17(200));
    }

    // A glove gets +1 attack and +1 magic attack at the stars 5, 7, 9, 11, 13, 14 and 15 (7 in all), on top of the table (nothing below 16 for armour);
    // a piece that is not a glove does not.
    [TestMethod]
    public void GlovesGetOneExtraAttackAndMagicAttackAtSevenStars()
    {
        var glove = new ItemData { Slot = "Gv", ReqLevel = 140 };
        int[] expected = { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 6, 7 };
        for (int stars = 1; stars <= 15; stars++)
        {
            var gain = StarForce.Gain(glove, stars);
            Assert.AreEqual(expected[stars - 1], gain.Attack, $"attack at {stars} stars");
            Assert.AreEqual(expected[stars - 1], gain.MagicAttack, $"magic at {stars} stars");
        }
        // 16 stars on use the table (8, then 9): 15 stars carry 7, 17 stars 7 + 17
        Assert.AreEqual(24, StarForce.Gain(glove, 17).Attack);
        Assert.AreEqual(24, StarForce.Gain(glove, 17).MagicAttack);
        Assert.AreEqual(5, StarForce.Gain(glove, 13).Attack); // falling back to 13 stars loses the 14 and 15 star bonus
        foreach (string slot in new[] { "Cp", "MaPn", "So", "Sr" })
            Assert.AreEqual(0, StarForce.Gain(new ItemData { Slot = slot, ReqLevel = 140 }, 15).Attack, slot);
    }
}
