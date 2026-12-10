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
                Assert.AreEqual(IsPercentKind(line.Key) ? StatValueType.PERCENT : StatValueType.FLAT, line.Type, $"seed {seed}: {line.Key}");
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
        if (line.Key == StatKey.MAX_MP) return Flame.MaxMp(140, line.Tier);
        if (line.Key is StatKey.ATT or StatKey.MATT) return Flame.AttackStat(line.Tier); // armor: the non-weapon flat attack
        if (line.Key == StatKey.ALL_STATS_PCT) return Flame.AllStatsPct(line.Tier);
        if (line.Key == StatKey.SPEED) return Flame.SpeedPct(line.Tier);
        if (line.Key == StatKey.JUMP) return Flame.JumpPct(line.Tier);
        return Flame.SingleStat(140, line.Tier);
    }

    // All Stats, Speed and Jump are percent points (PERCENT); every other flame line is points (FLAT), Boss Damage and Damage included.
    private static bool IsPercentKind(StatKey key) => key is StatKey.ALL_STATS_PCT or StatKey.SPEED or StatKey.JUMP;

    // The kinds of one candidate as a name: "STR", "STR&DEX", "ALL_STATS_PCT".
    private static string KindOf(EnhanceLine line) => line.Key2 is { } k2 ? line.Key + "&" + k2 : line.Key.ToString();

    private static List<string> Kinds(ItemData item) => Flame.Candidates(item).Select(k => KindOf(k(3))).ToList();

    private static readonly string[] Common =
    {
        "STR", "DEX", "INT", "LUK", "STR&DEX", "STR&INT", "STR&LUK", "DEX&INT", "DEX&LUK", "INT&LUK", "MAX_HP", "MAX_MP", "DEF", "ATT", "MATT", "ALL_STATS_PCT",
    };

    // T1..T7 of the new kinds (report section 2.2): Max MP is the Max HP table, All Stats 1..7%, Boss Damage 2..14%, Damage 1..7%, Speed and Jump 1..7.
    [TestMethod]
    public void NewTables_T1ToT7()
    {
        for (int tier = 1; tier <= 7; tier++)
        {
            Assert.AreEqual(tier, Flame.AllStatsPct(tier), $"All Stats T{tier}");
            Assert.AreEqual(tier * 2, Flame.BossPct(tier), $"Boss T{tier}");
            Assert.AreEqual(tier, Flame.DamagePct(tier), $"Damage T{tier}");
            Assert.AreEqual(tier, Flame.SpeedPct(tier), $"Speed T{tier}");
            Assert.AreEqual(tier, Flame.JumpPct(tier), $"Jump T{tier}");
            foreach (int level in new[] { 140, 150, 200, 210, 250, 300 })
                Assert.AreEqual(Flame.MaxHp(level, tier), Flame.MaxMp(level, tier), $"Max MP = Max HP at {level} T{tier}");
        }
    }

    // The pool of a weapon and of any other piece: 18 kinds each, none repeated, and the kinds that belong to the other side are not there.
    [TestMethod]
    public void Candidates_WeaponAndOtherPieceHaveTheirOwn18()
    {
        var weapon = Kinds(Wand());
        var armor = Kinds(Armor());
        Assert.AreEqual(18, weapon.Count);
        Assert.AreEqual(18, armor.Count);
        Assert.AreEqual(18, weapon.Distinct().Count());
        Assert.AreEqual(18, armor.Distinct().Count());
        CollectionAssert.AreEquivalent(Common.Concat(new[] { "BOSS_PCT", "DAMAGE_PCT" }).ToArray(), weapon);
        CollectionAssert.AreEquivalent(Common.Concat(new[] { "SPEED", "JUMP" }).ToArray(), armor);
    }

    // Both attacks are in the pool: a weapon's line is its own base attack times (coefficient - 1) (Attack on the Attack, Magic ATT on the Magic ATT), any other piece's is T x 1.
    [TestMethod]
    public void BothAttacks_WeaponByItsOwnBase_OtherPieceByTier()
    {
        foreach (int tier in new[] { 2, 3, 5 })
        {
            var weapon = Flame.Candidates(Wand()).Select(k => k(tier)).ToList();
            Assert.AreEqual(Flame.WeaponAttack(140, tier, 93, false), weapon.Single(l => l.Key == StatKey.ATT).Value);
            Assert.AreEqual(Flame.WeaponAttack(140, tier, 153, false), weapon.Single(l => l.Key == StatKey.MATT).Value);
            var armor = Flame.Candidates(Armor()).Select(k => k(tier)).ToList();
            Assert.AreEqual(tier, armor.Single(l => l.Key == StatKey.ATT).Value);
            Assert.AreEqual(tier, armor.Single(l => l.Key == StatKey.MATT).Value);
        }
    }

    // A weapon rolls only the attack it has: no Magic ATT without a base Magic ATT, no Attack without a base Attack; a two-attack weapon keeps 18 kinds.
    [TestMethod]
    public void Weapon_OnlyRollsTheAttackItHas()
    {
        var swordLike = new ItemData { ItemId = 1302000, Slot = "Wp", ReqLevel = 140, Atk = 100 };
        var magicOnly = new ItemData { ItemId = 1372000, Slot = "Wp", ReqLevel = 140, Mad = 100 };
        Assert.IsFalse(Kinds(swordLike).Contains("MATT"));
        Assert.IsTrue(Kinds(swordLike).Contains("ATT"));
        Assert.AreEqual(17, Kinds(swordLike).Count);
        Assert.IsFalse(Kinds(magicOnly).Contains("ATT"));
        Assert.IsTrue(Kinds(magicOnly).Contains("MATT"));
        Assert.AreEqual(17, Kinds(magicOnly).Count);
        Assert.AreEqual(18, Kinds(Wand()).Count);
        for (int seed = 0; seed < 300; seed++)
            Assert.IsFalse(Flame.RollFlame(swordLike, new Random(seed)).Any(l => l.Key == StatKey.MATT || l.Value == 0), $"seed {seed}: no Magic ATT line, no +0 line");
    }

    // The same roll check as the armor's, for a weapon: four lines, no repeated kind, the type of each kind, and the value of the table (a weapon attack by its own base,
    // Boss Damage and Damage from their tables). A Flame Advantaged weapon's Boss Damage is T4..T7, 8..14.
    [TestMethod]
    public void WeaponRollGivesFourCorrectLines()
    {
        var item = Wand();
        var seen = new HashSet<StatKey>();
        for (int seed = 0; seed < 300; seed++)
        {
            var lines = Flame.RollFlame(item, new Random(seed));
            Assert.AreEqual(Flame.MaxLines, lines.Count, $"seed {seed}: four lines");
            Assert.AreEqual(4, lines.Select(KindOf).Distinct().Count(), $"seed {seed}: no repeated kind");
            foreach (var line in lines)
            {
                seen.Add(line.Key);
                Assert.AreEqual(IsPercentKind(line.Key) ? StatValueType.PERCENT : StatValueType.FLAT, line.Type, $"seed {seed}: {line.Key}");
                Assert.IsTrue(line.Tier is >= 2 and <= 5, $"seed {seed}: tier {line.Tier}");
                int expected = line.Key switch
                {
                    StatKey.ATT => Flame.WeaponAttack(140, line.Tier, 93, false),
                    StatKey.MATT => Flame.WeaponAttack(140, line.Tier, 153, false),
                    StatKey.BOSS_PCT => Flame.BossPct(line.Tier),
                    StatKey.DAMAGE_PCT => Flame.DamagePct(line.Tier),
                    _ => Expected(line),
                };
                Assert.AreEqual(expected, line.Value, $"seed {seed}: {KindOf(line)} T{line.Tier}");
            }
        }
        Assert.IsTrue(seen.Contains(StatKey.BOSS_PCT) && seen.Contains(StatKey.DAMAGE_PCT) && seen.Contains(StatKey.ATT) && seen.Contains(StatKey.MATT));

        var boss = Wand();
        boss.FlameAdvantaged = true;
        var bossLines = Enumerable.Range(0, 300).SelectMany(seed => Flame.RollFlame(boss, new Random(seed))).Where(l => l.Key == StatKey.BOSS_PCT).ToList();
        Assert.IsTrue(bossLines.Count > 0);
        Assert.IsTrue(bossLines.All(l => l.Tier is >= 4 and <= 7 && l.Value is >= 8 and <= 14 && l.Value == l.Tier * 2), "Flame Advantaged Boss Damage: T4..T7 = 8..14");
    }

    // The line types the tooltip and the aggregator rely on (EquipStatRows sends FLAT lines and Speed/Jump into the stat rows, other PERCENT lines to a row of their own): Boss Damage,
    // Damage and Max MP are FLAT, All Stats, Speed and Jump are PERCENT. For every kind of both pools, a piece with only that line shows the value once, in the row that belongs to it.
    [TestMethod]
    public void EveryKind_HasItsTypeAndItsOwnTooltipRow()
    {
        foreach (var item in new[] { Wand(), Armor() })
        {
            var bare = new ItemData { ItemId = item.ItemId, Slot = item.Slot, ReqLevel = 140 };
            foreach (var kind in Flame.Candidates(item))
            {
                var line = kind(4);
                string name = KindOf(line);
                Assert.AreEqual(IsPercentKind(line.Key) ? StatValueType.PERCENT : StatValueType.FLAT, line.Type, name);
                var rows = EquipStatRows.Of(bare, new EquipEnhance { Flame = new List<EnhanceLine> { line } });
                Assert.AreEqual(line.Key2 is null ? 1 : 2, rows.Count, $"{name}: one row per key, none twice");
                Assert.IsTrue(rows.All(r => r.Total == line.Value && r.Flame == line.Value), name);
                bool percentRow = line.Key is StatKey.ALL_STATS_PCT or StatKey.BOSS_PCT or StatKey.DAMAGE_PCT;
                Assert.IsTrue(rows.All(r => r.Percent == percentRow), $"{name}: percent row = {percentRow}");
            }
        }
    }

    // Many fixed-seed rolls: every kind of the pool shows up, and no kind of the other side ever does.
    [TestMethod]
    public void ManyRolls_EveryKindAppears_NoneFromTheOtherSide()
    {
        foreach (var (item, pool) in new[] { (Wand(), Kinds(Wand())), (Armor(), Kinds(Armor())) })
        {
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 600; seed++)
                foreach (var line in Flame.RollFlame(item, new Random(seed))) seen.Add(KindOf(line));
            CollectionAssert.AreEquivalent(pool, seen.ToList(), item.Slot);
        }
        Assert.IsFalse(Kinds(Wand()).Any(k => k is "SPEED" or "JUMP"), "a weapon rolls no Speed or Jump");
        Assert.IsFalse(Kinds(Armor()).Any(k => k is "BOSS_PCT" or "DAMAGE_PCT"), "any other piece rolls no Boss Damage or Damage");
    }

    // The level limits: Boss Damage needs a weapon of level 90, All Stats on a non-weapon level 70, Attack and Magic ATT on a non-weapon level 60. A weapon's All Stats has no limit.
    [TestMethod]
    public void LevelLimits()
    {
        Assert.IsFalse(Kinds(Wand(89)).Contains("BOSS_PCT"));
        Assert.IsTrue(Kinds(Wand(90)).Contains("BOSS_PCT"));
        Assert.IsTrue(Kinds(Wand(10)).Contains("ALL_STATS_PCT"));
        Assert.IsFalse(Kinds(Armor(69)).Contains("ALL_STATS_PCT"));
        Assert.IsTrue(Kinds(Armor(70)).Contains("ALL_STATS_PCT"));
        Assert.IsFalse(Kinds(Armor(59)).Contains("ATT"));
        Assert.IsFalse(Kinds(Armor(59)).Contains("MATT"));
        Assert.IsTrue(Kinds(Armor(60)).Contains("ATT"));
        Assert.IsTrue(Kinds(Armor(60)).Contains("MATT"));
        Assert.AreEqual(15, Kinds(Armor(59)).Count, "below 60 the non-weapon pool loses Attack, Magic ATT and All Stats");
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
            [ItemData.StarterTotem1] = new() { ItemId = ItemData.StarterTotem1, Slot = "To", ReqLevel = 100 },
            [ItemData.StarterTotem2] = new() { ItemId = ItemData.StarterTotem2, Slot = "To", ReqLevel = 100 },
            [ItemData.StarterTotem3] = new() { ItemId = ItemData.StarterTotem3, Slot = "To", ReqLevel = 100 },
        };
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage, items, new Random(7));
        Assert.AreEqual(ItemData.StarterEquips.Length, chara.Gear!.Count);
        foreach (var piece in chara.Gear!)
        {
            int lines = Flame.CanFlame(items[piece.ItemId]) ? Flame.MaxLines : 0; // the shield, the medal, the badge and the totems take none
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
