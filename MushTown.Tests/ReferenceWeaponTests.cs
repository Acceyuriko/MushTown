using MushTown.Shared;

namespace MushTown.Tests;

// The reference weapon correction of the Combat Power: (reference bow + its star attack) - (the weapon's own attack + its star attack).
[TestClass]
public sealed class ReferenceWeaponTests
{
    private static readonly Dictionary<int, ItemData> Items = new[]
    {
        new ItemData { ItemId = 1372207, Slot = "Wp", ReqLevel = 140, Atk = 93, Mad = 153 },
        new ItemData { ItemId = 1302000, Slot = "Wp", ReqLevel = 10, Atk = 20 },
        new ItemData { ItemId = 1040001, Slot = "Ma", ReqLevel = 140, Def = 20 },
    }.ToDictionary(d => d.ItemId);

    private static EquipPiece Piece(int itemId, int stars = 0) => new() { Uid = itemId + stars, ItemId = itemId, Enhance = stars == 0 ? null : new EquipEnhance { Stars = stars } };

    [TestMethod]
    public void NoWeapon_OrNoRow_OrNoAttackOfTheKind_NoCorrection()
    {
        Assert.AreEqual(0, ReferenceWeapon.Correction(new[] { Piece(1040001) }, Items, magic: true)); // no weapon
        Assert.AreEqual(0, ReferenceWeapon.Correction(new[] { Piece(1302000) }, Items, magic: false)); // a level 10 sword: no reference row
    }

    [TestMethod]
    public void Unenhanced_MageWeapon_IsTheBowAttackMinusTheMagicAttack()
    {
        Assert.AreEqual(115 - 153, ReferenceWeapon.Correction(new[] { Piece(1372207) }, Items, magic: true));
        Assert.AreEqual(115 - 93, ReferenceWeapon.Correction(new[] { Piece(1372207) }, Items, magic: false)); // read as attack
    }

    [TestMethod]
    public void Stars_AddEachWeaponsOwnStarAttack()
    {
        var wand = Items[1372207];
        var bow = new ItemData { Slot = "Wp", ReqLevel = 140, Atk = 115 };
        foreach (int stars in new[] { 1, 15, 17, 30 })
        {
            long expected = 115 + StarForce.Gain(bow, stars).Attack - (153 + StarForce.Gain(wand, stars).MagicAttack);
            Assert.AreEqual(expected, ReferenceWeapon.Correction(new[] { Piece(1372207, stars) }, Items, magic: true), $"{stars} stars");
        }
    }

    [TestMethod]
    public void OfGear_AppliesTheCorrectionToTheCombatPower()
    {
        var gear = new[] { Piece(1372207) };
        var stats = StatAggregator.Aggregate(WornGear.Modifiers(gear, Items, new Dictionary<int, SetData>())
            .Concat(new[] { new StatModifier(StatKey.INT, StatValueType.FLAT, 1000, StatSource.Base), new StatModifier(StatKey.LUK, StatValueType.FLAT, 100, StatSource.Base) }));
        var job = StatTables.Job(StatTables.FirePoisonMage) with { Weapon = WeaponType.ShortStaff };

        long with = CombatPower.OfGear(stats, StatTables.FirePoisonMage, gear, Items);
        long without = CombatPower.Calculate(stats, job, StatTables.MaxWeaponCoefficient(StatTables.FirePoisonMage));

        Assert.IsTrue(with < without); // 115 < 153: the reference bow hits less than the wand
        Assert.AreEqual(CombatPower.Calculate(stats, job, StatTables.MaxWeaponCoefficient(StatTables.FirePoisonMage), 115 - 153), with);
    }
}
