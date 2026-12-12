using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class BuildPrecisionTests
{
    [TestMethod]
    public void CurrentBuild_KeepsCombinedFractionsAndIntegerValues()
    {
        using var game = TestGame.Loaded("build-precision.png", new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage });
        var stats = StatAggregator.Aggregate(new[]
        {
            new StatModifier(StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, 1.15, StatSource.Skill),
            new StatModifier(StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, 1.23, StatSource.Equipment),
            new StatModifier(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.7, StatSource.Skill),
            new StatModifier(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.75, StatSource.Equipment),
            new StatModifier(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.9, StatSource.Base),
            new StatModifier(StatKey.DAMAGE_PCT, StatValueType.FLAT, 12, StatSource.Base),
        });
        TestGame.Set(game, "_stats", stats);
        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(41.45, build.FinalDamagePct, 1e-9);
        Assert.AreEqual(52.75, build.IedPct, 1e-9);
        Assert.AreEqual(12, build.DmgPct);

        TestGame.Set(game, "_stats", StatAggregator.Aggregate(new[]
        {
            new StatModifier(StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, 1.2, StatSource.Skill),
            new StatModifier(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.7, StatSource.Skill),
        }));
        build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(20.0, build.FinalDamagePct);
        Assert.AreEqual(30.0, build.IedPct);
    }

    [TestMethod]
    public void IntegerCombinedFinalDamage_DoesNotLoseOneAtDamageBoundary()
    {
        using var game = TestGame.Loaded("build-integer-damage.png", new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage });
        TestGame.Set(game, "_stats", StatAggregator.Aggregate(new[]
        {
            new StatModifier(StatKey.INT, StatValueType.FLAT, 100, StatSource.Base),
            new StatModifier(StatKey.LUK, StatValueType.FLAT, 100, StatSource.Base),
            new StatModifier(StatKey.MATT, StatValueType.FLAT, 500, StatSource.Base),
            new StatModifier(StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, 1.2, StatSource.Skill),
            new StatModifier(StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, 1.5, StatSource.Equipment),
        }));
        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(80.0, build.FinalDamagePct);
        var actual = DamageChain.Calculate(build, 1, 1, 0, 0);
        var previousIntegerBuild = build with { FinalDamagePct = 80 };
        Assert.AreEqual(DamageChain.Calculate(previousIntegerBuild, 1, 1, 0, 0).TotalDamage, actual.TotalDamage);
        Assert.AreEqual(5400, actual.TotalDamage);
    }

    [DataTestMethod]
    [DataRow(1372207, WeaponType.ShortStaff)]
    [DataRow(1382000, WeaponType.Staff)]
    public void EquippedWeapon_ReachesBuildAndHasBaseMastery(int itemId, WeaponType type)
    {
        var chara = new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage, Gear = new() { new EquipPiece { ItemId = itemId } } };
        using var game = TestGame.Loaded("weapon-build.png", chara);
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        items[itemId] = new ItemData { ItemId = itemId, Slot = "Wp" };
        TestGame.Call(game, "RefreshStats");
        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual((int)type, build.WeaponType);
        Assert.AreEqual(25.0, StatTables.Weapon((WeaponType)build.WeaponType).MasteryPct, 1e-9);
    }
}
