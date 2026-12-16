using MushTown.Shared;

namespace MushTown.Tests;

// What the summoned pets give the character (T-20261212142948): the set total (1/2/3 different pets of one set give 8/18/36 to both
// attacks, not steps) and the attack of the equipment each pet wears. Only the Pet page counts; the bag's pets give nothing.
[TestClass]
public sealed class PetStatsTests
{
    private const int DuskA = 5002197, DuskB = 5002198, DuskC = 5002199; // one set (812)
    private const int TimeA = 5002561; // another set (940)
    private const int NoSet = 5000001;
    private const int KeyA = 1802771, KeyB = 1802653;

    private static readonly Dictionary<int, ItemData> Items = new()
    {
        [DuskA] = new() { ItemId = DuskA, PetSetId = 812 },
        [DuskB] = new() { ItemId = DuskB, PetSetId = 812 },
        [DuskC] = new() { ItemId = DuskC, PetSetId = 812 },
        [TimeA] = new() { ItemId = TimeA, PetSetId = 940 },
        [NoSet] = new() { ItemId = NoSet },
        [KeyA] = new() { ItemId = KeyA, Atk = 10, Mad = 10 },
        [KeyB] = new() { ItemId = KeyB, Atk = 10, Mad = 10 },
    };

    private static CharaSlot Charas(params int[] pets)
    {
        var chara = new CharaSlot { Name = "hero" };
        chara.PetSlots = Enumerable.Range(0, PetEquipment.Capacity)
            .Select(i => i < pets.Length ? new CashPiece { ItemId = pets[i], Uid = i + 1 } : null).ToList();
        return chara;
    }

    [TestMethod]
    public void SetBonus_IsTheTotalForOneTwoThreeDifferentPetsOfOneSet()
    {
        Assert.AreEqual((0, 0), PetStats.Total(Charas(), Items));
        Assert.AreEqual((8, 8), PetStats.Total(Charas(DuskA), Items));
        Assert.AreEqual((18, 18), PetStats.Total(Charas(DuskA, DuskB), Items));
        Assert.AreEqual((36, 36), PetStats.Total(Charas(DuskA, DuskB, DuskC), Items));
        Assert.AreEqual((36, 36), PetStats.Total(Charas(DuskC, DuskA, DuskB), Items), "the order of the boxes does not matter");
    }

    [TestMethod]
    public void SetBonus_RepeatedPetIdCountsOnce_AndAnEmptyPageGivesNothing()
    {
        Assert.AreEqual((8, 8), PetStats.Total(Charas(DuskA, DuskA, DuskA), Items), "three of one pet are one different pet");
        Assert.AreEqual((18, 18), PetStats.Total(Charas(DuskA, DuskB, DuskA), Items));
        Assert.AreEqual((0, 0), PetStats.Total(new CharaSlot(), Items), "an old save has no Pet page");
    }

    [TestMethod]
    public void Standings_ListEverySetWithAPetOutBySetId_AndTheirBonusesAddUpToTheTotal()
    {
        Assert.AreEqual(0, PetSetRule.Standings(Charas(), Items).Count, "no pet, no set");
        Assert.AreEqual(0, PetSetRule.Standings(Charas(NoSet), Items).Count, "a set-less pet is in no set");
        Assert.AreEqual(0, PetSetRule.Standings(new CharaSlot(), Items).Count, "an old save has no Pet page");

        var two = PetSetRule.Standings(Charas(DuskA, DuskB), Items);
        CollectionAssert.AreEqual(new[] { new PetSetRule.Standing(812, 2, 18) }, two);

        // The sets come by set id, whatever the order of the boxes; a repeated pet counts once.
        var mixed = PetSetRule.Standings(Charas(TimeA, DuskA, DuskB, DuskA), Items);
        Assert.AreEqual(2, mixed.Count);
        Assert.AreEqual(new PetSetRule.Standing(812, 2, 18), mixed[0]);
        Assert.AreEqual(new PetSetRule.Standing(940, 1, 8), mixed[1]);
        Assert.AreEqual(PetSetRule.AttackBonus(Charas(TimeA, DuskA, DuskB), Items), mixed.Sum(s => s.Bonus));
        Assert.AreEqual(26, mixed.Sum(s => s.Bonus));
        Assert.AreEqual(36, PetSetRule.Standings(Charas(DuskA, DuskB, DuskC), Items).Single().Bonus);
    }

    [TestMethod]
    public void SetBonus_DifferentSetsCountEachOnTheirOwn_AndASetLessPetGivesNone()
    {
        Assert.AreEqual((16, 16), PetStats.Total(Charas(DuskA, TimeA), Items), "two sets of one pet each: 8 + 8");
        Assert.AreEqual((26, 26), PetStats.Total(Charas(DuskA, DuskB, TimeA), Items), "18 + 8");
        Assert.AreEqual((0, 0), PetStats.Total(Charas(NoSet), Items));
        Assert.AreEqual((8, 8), PetStats.Total(Charas(NoSet, DuskA), Items));
    }

    [TestMethod]
    public void Gear_AddsItsAttackOnlyWhileTheItsPetIsOnThePage_OnTopOfTheSet()
    {
        var chara = Charas(DuskA, DuskB);
        chara.PetSlots![0]!.Gear = new CashPiece { ItemId = KeyA, Uid = 10 };
        Assert.AreEqual((18 + 10, 18 + 10), PetStats.Total(chara, Items));
        chara.PetSlots[1]!.Gear = new CashPiece { ItemId = KeyB, Uid = 11 };
        Assert.AreEqual((18 + 20, 18 + 20), PetStats.Total(chara, Items), "each worn piece counts once, whatever the pet");
        chara.PetSlots[0]!.Gear = null;
        Assert.AreEqual((18 + 10, 18 + 10), PetStats.Total(chara, Items), "a take-off gives it back");
        // Two pieces of one id on two pets are two pieces: each adds its own numbers.
        chara.PetSlots[0]!.Gear = new CashPiece { ItemId = KeyB, Uid = 12 };
        Assert.AreEqual((18 + 20, 18 + 20), PetStats.Total(chara, Items));
        // Taken back to the bag: the pet and its equipment leave the page, nothing stays.
        Inventory.Ensure(chara);
        Assert.IsTrue(PetEquipment.TakeOff(chara, 0));
        Assert.AreEqual((8 + 10, 8 + 10), PetStats.Total(chara, Items));
    }

    [TestMethod]
    public void Modifiers_AreFlatAttackAndMagicAttack_AndSumToTheTotalEveryTime()
    {
        var chara = Charas(DuskA, DuskB, DuskC);
        chara.PetSlots![2]!.Gear = new CashPiece { ItemId = KeyA, Uid = 10 };
        for (int round = 0; round < 3; round++) // the stat panel asks every frame: the same records, never a running sum
        {
            var mods = PetStats.Modifiers(chara, Items).ToList();
            Assert.AreEqual(2, mods.Count);
            Assert.AreEqual(46, mods.Single(m => m.Key == StatKey.ATT).Value);
            Assert.AreEqual(46, mods.Single(m => m.Key == StatKey.MATT).Value);
            Assert.IsTrue(mods.All(m => m.Type == StatValueType.FLAT));
            var snapshot = StatAggregator.Aggregate(mods);
            Assert.AreEqual(46, snapshot.IntValue(StatKey.ATT));
            Assert.AreEqual(46, snapshot.IntValue(StatKey.MATT));
        }
    }

    [TestMethod]
    public void SetBonusTable_ReadsOnlyThreeSteps()
    {
        Assert.AreEqual(0, PetSetRule.AttackBonus(0));
        Assert.AreEqual(8, PetSetRule.AttackBonus(1));
        Assert.AreEqual(18, PetSetRule.AttackBonus(2));
        Assert.AreEqual(36, PetSetRule.AttackBonus(3));
    }
}
