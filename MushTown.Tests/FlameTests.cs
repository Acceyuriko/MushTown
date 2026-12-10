using MushTown.Shared;

namespace MushTown.Tests;

// The flame (Bonus Stats) numbers of T-20261114000514: the 140-level tables of .dsh/research/gmsr-enhancement.md sections 4.2
// and 4.5-4.6, and the pure roll. The Random is fixed so the tier, the keys and the values are repeatable.
[TestClass]
public class FlameTests
{
    private static ItemData Armor(int level = 140) => new() { ItemId = 1004230, Slot = "Cp", ReqLevel = level };

    private static ItemData Wand(int level = 140) => new() { ItemId = 1372207, Slot = "Wp", ReqLevel = level, Atk = 93, Mad = 153 };

    // Section 4.2 / 4.5: the 140 band's T1..T7 numbers, exactly as the report lists them.
    [TestMethod]
    public void Level140TablesMatchTheReport()
    {
        int[] single = { 8, 16, 24, 32, 40, 48, 56 };
        int[] doubleStat = { 4, 8, 12, 16, 20, 24, 28 };
        for (int tier = 1; tier <= 7; tier++)
        {
            Assert.AreEqual(single[tier - 1], Flame.SingleStat(140, tier), $"single T{tier}");
            Assert.AreEqual(doubleStat[tier - 1], Flame.DoubleStat(140, tier), $"double T{tier}");
            Assert.AreEqual(420 * tier, Flame.MaxHp(140, tier), $"Max HP T{tier}");
            Assert.AreEqual(tier, Flame.AttackStat(tier), $"non-weapon attack T{tier}");
        }
    }

    // Section 4.6: the 140 weapon coefficients - Normal T1..T5, Flame Advantaged T3..T7.
    [TestMethod]
    public void Level140WeaponCoefficientsMatchTheReport()
    {
        double[] normal = { 1.0400, 1.0880, 1.1452, 1.2130, 1.2928 };
        for (int tier = 1; tier <= 5; tier++)
            Assert.AreEqual(normal[tier - 1], Flame.WeaponCoefficient(140, tier, false), 1e-9, $"normal T{tier}");
        double[] advantaged = { 1.1200, 1.1760, 1.2420, 1.3194, 1.4099 };
        for (int tier = 3; tier <= 7; tier++)
            Assert.AreEqual(advantaged[tier - 3], Flame.WeaponCoefficient(140, tier, true), 1e-9, $"FA T{tier}");
    }

    // Fixed RNG: four lines, no repeated stat kind, and every value is the table's value at that line's own tier.
    [TestMethod]
    public void ArmorRollGivesFourCorrectLines()
    {
        var item = Armor();
        for (int seed = 0; seed < 40; seed++)
        {
            var lines = Flame.RollFlame(item, new Random(seed));
            Assert.AreEqual(Flame.MaxLines, lines.Count, $"seed {seed}: four lines");
            var kinds = new List<string>();
            foreach (var line in lines)
            {
                Assert.AreEqual(StatValueType.FLAT, line.Type);
                Assert.IsTrue(line.Tier is >= 2 and <= 5, $"seed {seed}: normal tier {line.Tier}");
                Assert.AreEqual(Expected(line), line.Value, $"seed {seed}: {line.Key}/{line.Key2} T{line.Tier}");
                kinds.Add(line.Key2 is { } k2 ? line.Key + "&" + k2 : line.Key.ToString());
            }
            Assert.AreEqual(4, kinds.Distinct().Count(), $"seed {seed}: no repeated kind");
        }
    }

    // The value a line must carry, read back from its own keys and tier (the tables are the single source).
    private static int Expected(EnhanceLine line)
    {
        if (line.Key2 is not null) return Flame.DoubleStat(140, line.Tier);
        if (line.Key == StatKey.MAX_HP) return Flame.MaxHp(140, line.Tier);
        if (line.Key == StatKey.DEF) return Flame.SingleStat(140, line.Tier);
        if (line.Key == StatKey.MATT) return Flame.AttackStat(line.Tier); // armor: the non-weapon flat attack
        return Flame.SingleStat(140, line.Tier);
    }

    // A mage weapon's attack line is Magic ATT, the wand's 153 times (coefficient - 1).
    [TestMethod]
    public void WandRollUsesMagicAttack()
    {
        var item = Wand();
        for (int seed = 0; seed < 200; seed++)
        {
            foreach (var line in Flame.RollFlame(item, new Random(seed)))
            {
                if (line.Key != StatKey.MATT) continue;
                Assert.IsNull(line.Key2);
                Assert.AreEqual(Flame.WeaponAttack(140, line.Tier, 153, false), line.Value, $"seed {seed} T{line.Tier}");
                return;
            }
        }
        Assert.Fail("no Magic ATT line in 200 rolls");
    }

    // The tier of a line stays in the range of both flames (section 4.8: T2..T5, FA T4..T7; the Black flame rolls like the Eternal one).
    [TestMethod]
    public void TierStaysInTheFlameRange()
    {
        foreach (var (advantaged, low, high) in new[] { (false, 2, 5), (true, 4, 7) })
        {
            var item = Armor();
            item.FlameAdvantaged = advantaged;
            for (int seed = 0; seed < 200; seed++)
                foreach (var line in Flame.RollFlame(item, new Random(seed)))
                    Assert.IsTrue(line.Tier >= low && line.Tier <= high, $"adv={advantaged}: T{line.Tier} outside {low}..{high}");
        }
    }

    // The two flames and their prices (T-20261208094042): the same as the Glowing and Bright Cubes. The red flame is gone.
    [TestMethod]
    public void TwoFlames_Eternal12M_Black22M()
    {
        CollectionAssert.AreEqual(new[] { "Eternal", "Black" }, Enum.GetNames<RebirthFlame>());
        Assert.AreEqual(12_000_000L, Flame.Price(RebirthFlame.Eternal));
        Assert.AreEqual(22_000_000L, Flame.Price(RebirthFlame.Black));
        Assert.AreEqual(Potential.Price(PotentialCube.Glowing), Flame.Price(RebirthFlame.Eternal));
        Assert.AreEqual(Potential.Price(PotentialCube.Bright), Flame.Price(RebirthFlame.Black));
    }

    // The starter kit (the six Pensalir / Utgard pieces and the five no-boss-drop pieces) is made with its Epic potential,
    // and with flame lines only on the parts that take them (CreateChara with the item defs).
    [TestMethod]
    public void StarterKitGetsFlamesOnThePartsThatTakeThem()
    {
        var items = new Dictionary<int, ItemData>
        {
            [ItemData.StarterHat] = new() { ItemId = ItemData.StarterHat, Slot = "Cp", ReqLevel = 140 },
            [ItemData.StarterOverall] = new() { ItemId = ItemData.StarterOverall, Slot = "MaPn", ReqLevel = 140 },
            [ItemData.StarterGloves] = new() { ItemId = ItemData.StarterGloves, Slot = "Gv", ReqLevel = 140 },
            [ItemData.StarterShoes] = new() { ItemId = ItemData.StarterShoes, Slot = "So", ReqLevel = 140 },
            [ItemData.StarterCape] = new() { ItemId = ItemData.StarterCape, Slot = "Sr", ReqLevel = 140 },
            [ItemData.StarterWand] = Wand(),
            [ItemData.StarterEmblem] = new() { ItemId = ItemData.StarterEmblem, Slot = "Em", ReqLevel = 100 },
            [ItemData.StarterMedal] = new() { ItemId = ItemData.StarterMedal, Slot = "Me" },
            [ItemData.StarterSecondary] = new() { ItemId = ItemData.StarterSecondary, Slot = "Si", ReqLevel = 130 },
            [ItemData.StarterHeart] = new() { ItemId = ItemData.StarterHeart, Slot = "Hc", ReqLevel = 100 },
            [ItemData.StarterBadge] = new() { ItemId = ItemData.StarterBadge, Slot = "Ba", ReqLevel = 200 },
        };
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage, items, new Random(7));
        Assert.AreEqual(ItemData.StarterEquips.Length, chara.Gear!.Count);
        foreach (var piece in chara.Gear!)
        {
            int lines = Flame.CanFlame(items[piece.ItemId]) ? Flame.MaxLines : 0; // the shield, the medal and the badge take none
            Assert.AreEqual(lines, piece.Enhance?.Flame.Count ?? 0, $"piece {piece.ItemId}");
        }
    }

    // A double-stat line adds its value to both keys, in the aggregator and in the tooltip's rows.
    [TestMethod]
    public void DoubleStatLineFeedsBothKeys()
    {
        var line = new EnhanceLine(StatKey.STR, StatValueType.FLAT, 16, 4, StatKey.DEX);
        var enhance = new EquipEnhance { Flame = new List<EnhanceLine> { line } };
        Assert.AreEqual(2, enhance.Modifiers().Count());

        var back = EquipEnhance.Decode(enhance.Encode());
        Assert.AreEqual(line, back.Flame[0], "Encode/Decode keeps the second key");

        var rows = EquipStatRows.Of(Armor(), enhance);
        Assert.AreEqual(16, rows.First(r => r.Label == "STR").Flame);
        Assert.AreEqual(16, rows.First(r => r.Label == "DEX").Flame);
    }

    // The flames reach the stat panel's path too: WornGear.Modifiers (GameStats) reads EquipEnhance.Modifiers.
    [TestMethod]
    public void FlamesReachTheStatAggregator()
    {
        var items = new Dictionary<int, ItemData> { [ItemData.StarterHat] = new() { ItemId = ItemData.StarterHat, Slot = "Cp", ReqLevel = 140 } };
        var piece = new EquipPiece { Uid = 1, ItemId = ItemData.StarterHat, Enhance = new EquipEnhance { Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4) } } };
        var snapshot = StatAggregator.Aggregate(WornGear.Modifiers(new[] { piece }, items, new Dictionary<int, SetData>()));
        Assert.AreEqual(24, snapshot.IntValue(StatKey.INT));
    }
}
