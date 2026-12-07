using MushTown.Shared;

namespace MushTown.Tests;

// The "wear it" compare of the equipment tooltip (T-20261207093047): pure, and it reads the worn list through the same path as the stat
// panel (WornGear.Modifiers and CombatPower.OfGear), so the weapon's reference correction, the flame and the potential are all in it.
[TestClass]
public sealed class EquipCompareTests
{
    private const int Mage = StatTables.FirePoisonMage;

    private static readonly Dictionary<int, ItemData> Items = new[]
    {
        new ItemData { ItemId = 1000001, Slot = "Cp", ReqLevel = 140, Def = 10, Mad = 5, Int = 5 },
        new ItemData { ItemId = 1000002, Slot = "Cp", ReqLevel = 140, Def = 10, Mad = 20, Int = 10 },
        new ItemData { ItemId = 1040001, Slot = "Ma", ReqLevel = 140, Def = 20 },
        new ItemData { ItemId = 1060001, Slot = "Pn", ReqLevel = 140, Def = 20 },
        new ItemData { ItemId = 1050001, Slot = "MaPn", ReqLevel = 140, Def = 40, Mad = 10 },
        new ItemData { ItemId = 1372207, Slot = "Wp", ReqLevel = 140, Atk = 93, Mad = 153 }, // the Utgard Wand: ShortStaff, the 140 reference bow row
        new ItemData { ItemId = 1302000, Slot = "Wp", ReqLevel = 10, Atk = 20 },
    }.ToDictionary(d => d.ItemId);

    private static EquipPiece Piece(int uid, int itemId, EquipEnhance? enhance = null) => new() { Uid = uid, ItemId = itemId, Enhance = enhance };

    // The character's own numbers (no gear), then the gear through the panel's path.
    private static GearReading Read(IReadOnlyList<EquipPiece> gear) => Read(gear, new Dictionary<int, SetData>());

    private static GearReading Read(IReadOnlyList<EquipPiece> gear, IReadOnlyDictionary<int, SetData> sets)
    {
        var mods = new List<StatModifier>
        {
            new(StatKey.INT, StatValueType.FLAT, 1000, StatSource.Base),
            new(StatKey.LUK, StatValueType.FLAT, 100, StatSource.Base),
            new(StatKey.MATT, StatValueType.FLAT, 50, StatSource.Base),
        };
        mods.AddRange(WornGear.Modifiers(gear, Items, sets));
        var stats = StatAggregator.Aggregate(mods);
        return new GearReading(stats, CombatPower.OfGear(stats, Mage, gear, Items));
    }

    private static EquipCompareResult Compare(IReadOnlyList<EquipPiece> gear, EquipPiece piece) => EquipCompare.Of(gear, piece, Items, Read);

    [TestMethod]
    public void SameSlot_DeltaIsWearingBMinusWearingA_AndAIsShown()
    {
        var a = Piece(1, 1000001);
        var b = Piece(2, 1000002);

        var r = Compare(new[] { a }, b);

        Assert.IsFalse(r.Equipped);
        Assert.AreSame(a, r.Shown);
        Assert.AreEqual(Read(new[] { b }).CombatPower - Read(new[] { a }).CombatPower, r.PowerDelta);
        Assert.IsTrue(r.PowerDelta > 0);
        Assert.AreEqual(15, r.StatDelta[StatKey.MATT]); // 20 - 5
        Assert.AreEqual(5, r.StatDelta[StatKey.INT]); // 10 - 5
        Assert.IsFalse(r.StatDelta.ContainsKey(StatKey.LUK)); // unchanged keys are not in the delta
    }

    // Wearing the second piece of a set completes its 2-piece tier: the delta holds the set's Magic ATT (the client's read is the
    // stat panel's SnapshotOf, which passes the sets to WornGear; this read does the same).
    [TestMethod]
    public void SetEffect_IsInTheDelta()
    {
        var set = new SetData
        {
            Id = 1,
            Parts = { new SetPart { Ids = { 1000001 } }, new SetPart { Ids = { 1040001 } } },
            Tiers = { new SetTier { Count = 2, Effects = { new SetEffect { Key = "incMAD", Value = 50 } } } },
        };
        var sets = new Dictionary<int, SetData> { [1] = set };
        var hat = Piece(1, 1000001);
        var top = Piece(2, 1040001);

        var withSet = EquipCompare.Of(new[] { hat }, top, Items, gear => Read(gear, sets));
        var withoutSet = Compare(new[] { hat }, top);

        Assert.AreEqual(50, withSet.StatDelta[StatKey.MATT]); // the top has no Magic ATT of its own: all of it is the set tier
        Assert.IsFalse(withoutSet.StatDelta.ContainsKey(StatKey.MATT));
        Assert.IsTrue(withSet.PowerDelta > withoutSet.PowerDelta);
    }

    [TestMethod]
    public void EmptySlot_DeltaIsEverythingTheNewPieceAdds_NothingShown()
    {
        var b = Piece(2, 1000002);
        var r = Compare(new List<EquipPiece>(), b);

        Assert.IsNull(r.Shown);
        Assert.AreEqual(Read(new[] { b }).CombatPower - Read(new List<EquipPiece>()).CombatPower, r.PowerDelta);
    }

    [TestMethod]
    public void HoveringTheWornPiece_IsEquipped_NoDelta()
    {
        var a = Piece(1, 1000001);
        var r = Compare(new[] { a }, a);

        Assert.IsTrue(r.Equipped);
        Assert.IsNull(r.Shown);
        Assert.AreEqual(0, r.PowerDelta);
        Assert.AreEqual(0, r.StatDelta.Count);
    }

    [TestMethod]
    public void Compare_ChangesNothingOfTheCharacter()
    {
        var a = Piece(1, 1000001, new EquipEnhance { Stars = 5 });
        var b = Piece(2, 1000002, new EquipEnhance { Stars = 17, Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 30, 4) } });
        var gear = new List<EquipPiece> { a };
        var before = Read(gear);

        Compare(gear, b);

        CollectionAssert.AreEqual(new[] { a }, gear);
        Assert.AreEqual(5, a.Enhance!.Stars);
        Assert.AreEqual(17, b.Enhance!.Stars);
        Assert.AreEqual(1, b.Enhance.Flame.Count);
        Assert.AreEqual(before.CombatPower, Read(gear).CombatPower);
    }

    // Wearing an overall pushes off a top and pants (the top is the one shown); a top or pants pushes off an overall.
    [TestMethod]
    public void Overall_ShowsTheTopItPushesOff()
    {
        var top = Piece(1, 1040001);
        var pants = Piece(2, 1060001);
        var overall = Piece(3, 1050001);

        Assert.AreSame(top, Compare(new[] { pants, top }, overall).Shown);
        Assert.AreSame(top, Compare(new[] { top }, overall).Shown);
        Assert.AreSame(pants, Compare(new[] { pants }, overall).Shown);
        Assert.AreSame(overall, Compare(new[] { overall }, top).Shown);
        Assert.AreSame(overall, Compare(new[] { overall }, pants).Shown);
    }

    [TestMethod]
    public void Overall_DeltaCountsBothPiecesLeavingAndItselfComing()
    {
        var top = Piece(1, 1040001);
        var pants = Piece(2, 1060001);
        var overall = Piece(3, 1050001);

        var r = Compare(new[] { top, pants }, overall);

        Assert.IsFalse(r.StatDelta.ContainsKey(StatKey.DEF)); // 40 = 20 + 20: no change
        Assert.AreEqual(10, r.StatDelta[StatKey.MATT]);
        Assert.AreEqual(Read(new[] { overall }).CombatPower - Read(new[] { top, pants }).CombatPower, r.PowerDelta);
    }

    // Two copies of the Utgard Wand, 0 and 17 stars. The delta is the delta without the correction plus the difference of the two corrections
    // (this snapshot has no attack percent, so the correction adds to the attack one for one; each reading floors).
    [TestMethod]
    public void ReferenceWeapon_AppearsInTheDelta()
    {
        var plain = Piece(1, 1372207);
        var strong = Piece(2, 1372207, new EquipEnhance { Stars = 17 });
        var job = StatTables.Job(Mage) with { Weapon = WeaponType.ShortStaff };
        double max = StatTables.MaxWeaponCoefficient(Mage);
        long Cp(EquipPiece p, long correction) => CombatPower.Calculate(Read(new[] { p }).Stats, job, max, correction);
        long plainCorrection = ReferenceWeapon.Correction(new[] { plain }, Items, magic: true);
        long strongCorrection = ReferenceWeapon.Correction(new[] { strong }, Items, magic: true);

        var r = Compare(new[] { plain }, strong);

        Assert.AreNotEqual(plainCorrection, strongCorrection);
        Assert.AreEqual(Cp(strong, strongCorrection) - Cp(plain, plainCorrection), r.PowerDelta); // the delta, rebuilt from the formula and the two corrections
        Assert.AreNotEqual(Cp(strong, 0) - Cp(plain, 0), r.PowerDelta); // and it is not the delta without them
    }

    // More flame, more delta; more potential, more delta. The lines go through the same path as the panel's.
    [TestMethod]
    public void Flame_RaisesTheDelta()
    {
        var worn = Piece(1, 1000001);
        var plain = Piece(2, 1000002);
        var flamed = Piece(3, 1000002, new EquipEnhance { Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 60, 4), new(StatKey.MATT, StatValueType.FLAT, 20, 4) } });

        var low = Compare(new[] { worn }, plain);
        var high = Compare(new[] { worn }, flamed);

        Assert.IsTrue(high.PowerDelta > low.PowerDelta);
        Assert.AreEqual(low.StatDelta[StatKey.INT] + 60, high.StatDelta[StatKey.INT]);
    }

    [TestMethod]
    public void Potential_RaisesTheDelta()
    {
        var worn = Piece(1, 1000001);
        var plain = Piece(2, 1000002);
        var potent = Piece(3, 1000002, new EquipEnhance
        {
            Grade = PotentialGrade.Epic,
            Potential = new List<EnhanceLine> { new(StatKey.INT, StatValueType.PERCENT, 12, 2), new(StatKey.MATT, StatValueType.PERCENT, 9, 2) },
        });

        var low = Compare(new[] { worn }, plain);
        var high = Compare(new[] { worn }, potent);

        Assert.IsTrue(high.PowerDelta > low.PowerDelta);
        Assert.IsTrue(high.StatDelta[StatKey.INT] > low.StatDelta[StatKey.INT]); // the percent lifts the whole INT sum
    }

    // The worn piece carries flame and potential, the new one does not: the delta is negative (the worn one's lines leave with it).
    [TestMethod]
    public void WornPieceWithFlameAndPotential_LeavesTheDeltaNegative()
    {
        var enhanced = Piece(1, 1000002, new EquipEnhance
        {
            Grade = PotentialGrade.Epic,
            Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 60, 4) },
            Potential = new List<EnhanceLine> { new(StatKey.MATT, StatValueType.PERCENT, 9, 2) },
        });
        var plain = Piece(2, 1000002);

        var r = Compare(new[] { enhanced }, plain);

        Assert.IsTrue(r.PowerDelta < 0);
        Assert.AreEqual(-60, r.StatDelta[StatKey.INT]);
        Assert.IsTrue(r.StatDelta[StatKey.MATT] < 0);
        Assert.AreEqual(Read(new[] { plain }).CombatPower - Read(new[] { enhanced }).CombatPower, r.PowerDelta);
    }

    [TestMethod]
    public void Weapon_SwapChangesTheWeaponProfile()
    {
        var wand = Piece(1, 1372207);
        var sword = Piece(2, 1302000); // a one-hand sword: another weapon type, no magic attack

        var r = Compare(new[] { wand }, sword);

        Assert.AreSame(wand, r.Shown);
        Assert.AreEqual(Read(new[] { sword }).CombatPower - Read(new[] { wand }).CombatPower, r.PowerDelta);
        Assert.IsTrue(r.PowerDelta < 0);
    }
}
