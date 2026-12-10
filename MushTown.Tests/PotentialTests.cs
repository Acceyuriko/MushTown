using MushTown.Shared;

namespace MushTown.Tests;

// The potential numbers of T-20261114000515: the 140~150 and 151~300 tables of .dsh/research/gmsr-enhancement.md section 5.8,
// the three lines of 5.11, the cube prices of 5.10 and the grade-up chances of .dsh/research/gms-cube-rates.md (a GMS Reboot
// player census 2015-2019, before v239: GMS has no official rate page and no pity), doubled by the always-on event, and the
// default enhancement every new piece gets from every source. The Random is fixed so the rolls are repeatable.
[TestClass]
public class PotentialTests
{
    private static Dictionary<int, ItemData> Items() => new()
    {
        [ItemData.StarterHat] = new() { ItemId = ItemData.StarterHat, Slot = "Cp", ReqLevel = 140 },
        [ItemData.StarterOverall] = new() { ItemId = ItemData.StarterOverall, Slot = "MaPn", ReqLevel = 140 },
        [ItemData.StarterGloves] = new() { ItemId = ItemData.StarterGloves, Slot = "Gv", ReqLevel = 140 },
        [ItemData.StarterShoes] = new() { ItemId = ItemData.StarterShoes, Slot = "So", ReqLevel = 140 },
        [ItemData.StarterCape] = new() { ItemId = ItemData.StarterCape, Slot = "Sr", ReqLevel = 140 },
        [ItemData.StarterWand] = new() { ItemId = ItemData.StarterWand, Slot = "Wp", ReqLevel = 140, Atk = 93, Mad = 153 },
        [ItemData.StarterEmblem] = new() { ItemId = ItemData.StarterEmblem, Slot = "Em", ReqLevel = 100 },
        [ItemData.StarterMedal] = new() { ItemId = ItemData.StarterMedal, Slot = "Me" },
        [ItemData.StarterSecondary] = new() { ItemId = ItemData.StarterSecondary, Slot = "Si", ReqLevel = 130 },
        [ItemData.StarterHeart] = new() { ItemId = ItemData.StarterHeart, Slot = "Hc", ReqLevel = 100 },
        [ItemData.StarterBadge] = new() { ItemId = ItemData.StarterBadge, Slot = "Ba", ReqLevel = 200 },
        [ItemData.StarterTotem1] = new() { ItemId = ItemData.StarterTotem1, Slot = "To", ReqLevel = 100 },
        [ItemData.StarterTotem2] = new() { ItemId = ItemData.StarterTotem2, Slot = "To", ReqLevel = 100 },
        [ItemData.StarterTotem3] = new() { ItemId = ItemData.StarterTotem3, Slot = "To", ReqLevel = 100 },
    };

    private static readonly Dictionary<string, int[][]> Band140 = new()
    {
        ["STAT_PCT"] = new[] { new[] { 3 }, new[] { 6 }, new[] { 9 }, new[] { 12 } },
        ["STAT_FLAT"] = new[] { new[] { 12 }, new[] { 14 }, new[] { 16 }, new[] { 18 } },
        ["MAXHP_PCT"] = new[] { new[] { 3 }, new[] { 6 }, new[] { 9 }, new[] { 12 } },
        ["MAXMP_PCT"] = new[] { new[] { 3 }, new[] { 6 }, new[] { 9 }, new[] { 12 } },
        ["MAXHP_FLAT"] = new[] { new[] { 120 }, new[] { 180 }, new[] { 240 }, new[] { 300 } },
        ["ATT_PCT"] = new[] { new[] { 3 }, new[] { 6 }, new[] { 9 }, new[] { 12 } },
        ["MATT_PCT"] = new[] { new[] { 3 }, new[] { 6 }, new[] { 9 }, new[] { 12 } },
        ["ATT_FLAT"] = new[] { new[] { 12 }, new[] { 14 }, new[] { 16 }, new[] { 18 } },
        ["DAMAGE_PCT"] = new[] { new[] { 3 }, new[] { 6 }, new[] { 9 }, new[] { 12 } },
        ["CRIT_PCT"] = new[] { new[] { 4 }, new[] { 8 }, new[] { 9 }, new[] { 12 } },
        ["BOSS_PCT"] = new[] { Array.Empty<int>(), Array.Empty<int>(), new[] { 20, 30 }, new[] { 30, 35, 40 } },
        ["IED_PCT"] = new[] { new[] { 15 }, new[] { 15 }, new[] { 30 }, new[] { 35, 40 } },
        ["CRITDMG_PCT"] = new[] { Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), new[] { 8 } },
        ["CD_SEC"] = new[] { Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), new[] { 1, 2 } },
    };

    // Section 5.8: the 140~150 column, exactly as the report lists it. 141 and 149 sit in the same column (section 5.7), and so
    // does 150: the band is level <= 150.
    [TestMethod]
    public void Level140TableMatchesTheReport()
    {
        foreach (var (kind, rows) in Band140)
            for (int grade = 1; grade <= 4; grade++)
            {
                CollectionAssert.AreEqual(rows[grade - 1], Potential.Values(140, kind)[grade - 1], $"{kind} grade {grade}");
                CollectionAssert.AreEqual(Potential.Values(140, kind)[grade - 1], Potential.Values(141, kind)[grade - 1], $"{kind} grade {grade} at 141");
                CollectionAssert.AreEqual(Potential.Values(140, kind)[grade - 1], Potential.Values(149, kind)[grade - 1], $"{kind} grade {grade} at 149");
                CollectionAssert.AreEqual(Potential.Values(140, kind)[grade - 1], Potential.Values(150, kind)[grade - 1], $"{kind} grade {grade} at 150");
            }
    }

    // Section 5.8: the 151~300 column (L16..L20 are the same).
    [TestMethod]
    public void Level151TableMatchesTheReport()
    {
        var expected = new Dictionary<string, int[]>
        {
            ["STAT_PCT"] = new[] { 4, 7, 10, 13 },
            ["STAT_FLAT"] = new[] { 13, 15, 17, 19 },
            ["MAXHP_PCT"] = new[] { 4, 7, 10, 13 },
            ["MAXMP_PCT"] = new[] { 4, 7, 10, 13 },
            ["MAXHP_FLAT"] = new[] { 125, 195, 240, 300 },
            ["ATT_PCT"] = new[] { 4, 7, 10, 13 },
            ["MATT_PCT"] = new[] { 4, 7, 10, 13 },
            ["ATT_FLAT"] = new[] { 13, 15, 17, 19 },
            ["DAMAGE_PCT"] = new[] { 4, 7, 10, 13 },
            ["CRIT_PCT"] = new[] { 4, 8, 10, 12 },
        };
        foreach (var (kind, values) in expected)
            for (int grade = 1; grade <= 4; grade++)
                CollectionAssert.AreEqual(new[] { values[grade - 1] }, Potential.Values(151, kind)[grade - 1], $"{kind} grade {grade}");
        // The words that are the same in both columns.
        foreach (string kind in new[] { "BOSS_PCT", "IED_PCT", "CRITDMG_PCT", "CD_SEC" })
            for (int grade = 1; grade <= 4; grade++)
                CollectionAssert.AreEqual(Potential.Values(140, kind)[grade - 1], Potential.Values(151, kind)[grade - 1], $"{kind} grade {grade}");
    }

    // Three lines: the first at the piece's own grade, the next two one grade lower (or back up with the cube's chance), and
    // every value is one the table gives that word at that line's own grade.
    [TestMethod]
    public void RollGivesThreeLinesAtTheirGrades()
    {
        var wand = Items()[ItemData.StarterWand];
        var hat = Items()[ItemData.StarterHat];
        foreach (var item in new[] { wand, hat })
            foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
                for (int seed = 0; seed < 40; seed++)
                {
                    var lines = Potential.Roll(item, grade, PotentialCube.Glowing, new Random(seed));
                    Assert.AreEqual(EquipEnhance.PotentialLines, lines.Count, $"seed {seed}: three lines");
                    Assert.AreEqual((int)grade, lines[0].Tier, $"seed {seed}: line 1 at the piece's grade");
                    foreach (var line in lines)
                    {
                        Assert.IsTrue(line.Tier is >= 1 and <= 4, $"seed {seed}: tier {line.Tier}");
                        Assert.IsNull(line.Key2, $"seed {seed}: a potential line holds one key");
                        string kind = Kind(line);
                        CollectionAssert.Contains(Potential.Values(140, kind)[line.Tier - 1], line.Value,
                            $"seed {seed}: {kind} T{line.Tier} = {line.Value} is not in the table");
                        if (line != lines[0])
                            Assert.IsTrue(line.Tier == lines[0].Tier || line.Tier == lines[0].Tier - 1,
                                $"seed {seed}: a sub line is one grade lower, or the piece's grade");
                    }
                }
    }

    // Section 5.11: the 2nd and 3rd lines climb back with 10% / 1% under Glowing and 20% / 5% under Bright.
    [TestMethod]
    public void SubLinesClimbWithTheCubeChance()
    {
        var hat = Items()[ItemData.StarterHat];
        foreach (var (cube, pct) in new[] { (PotentialCube.Glowing, 10), (PotentialCube.Bright, 20) })
        {
            int climbs = 0, total = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var lines = Potential.Roll(hat, PotentialGrade.Epic, cube, new Random(seed));
                if (lines[1].Tier == (int)PotentialGrade.Epic) climbs++;
                total++;
            }
            double got = 100.0 * climbs / total;
            Assert.IsTrue(Math.Abs(got - pct) <= 4, $"{cube}: line 2 climbed {got:0.0}%, expected about {pct}%");
        }
    }

    // The Bright Cube's keep/replace screen (T-20261208094915) takes the roll here only when the player picks the new card: Apply
    // writes the rolled grade and its three lines into the piece, and nothing calls it while the screen is still up.
    [TestMethod]
    public void Apply_WritesTheRolledGradeAndLines()
    {
        var old = new List<EnhanceLine> { new(StatKey.INT, StatValueType.PERCENT, 6, 2) };
        var rolled = new List<EnhanceLine> { new(StatKey.LUK, StatValueType.PERCENT, 9, 3) };

        var taken = new EquipEnhance { Grade = PotentialGrade.Epic, Potential = old };
        Potential.Apply(taken, PotentialGrade.Unique, rolled);
        Assert.AreEqual(PotentialGrade.Unique, taken.Grade, "the rolled grade");
        CollectionAssert.AreEqual(rolled, taken.Potential, "the rolled lines");
    }

    // Section 5.9: optionType 10 is the weapon, the secondary weapon and the emblem, so the attack pool is Wp, Si and Em
    // (T-20261208161122); armour such as the hat never rolls it.
    [TestMethod]
    public void TheAttackPoolIsTheWeaponTheShieldAndTheEmblem()
    {
        var emblem = Items()[ItemData.StarterEmblem];
        foreach (string kind in new[] { "BOSS_PCT", "DAMAGE_PCT", "CRIT_PCT" })
            CollectionAssert.Contains(Rolled(emblem), kind, $"the emblem never rolled {kind}");

        var swordShield = new ItemData { ItemId = 1, Slot = "Si", ReqLevel = 140, Atk = 20 };
        var mageShield = new ItemData { ItemId = 2, Slot = "Si", ReqLevel = 140, Mad = 20 };
        var hat = Items()[ItemData.StarterHat];
        CollectionAssert.Contains(Rolled(swordShield), "ATT_PCT");
        CollectionAssert.Contains(Rolled(mageShield), "MATT_PCT");
        CollectionAssert.Contains(Rolled(swordShield), "BOSS_PCT");
        CollectionAssert.Contains(Rolled(mageShield), "BOSS_PCT");
        foreach (string kind in new[] { "ATT_PCT", "MATT_PCT", "DAMAGE_PCT", "BOSS_PCT", "IED_PCT", "CRIT_PCT" })
            CollectionAssert.DoesNotContain(Rolled(hat), kind, $"a hat rolled {kind}");

        // 60 seeds at Legendary: three lines each, so every word of the pool comes up at least once.
        static List<string> Rolled(ItemData def) =>
            Enumerable.Range(0, 60).SelectMany(seed => Potential.Roll(def, PotentialGrade.Legendary, PotentialCube.Glowing, new Random(seed)).Select(Kind)).ToList();
    }

    // The GMS base rates of .dsh/research/gms-cube-rates.md (Reboot census, user decision 2026-12-08) with the always-on event.
    [TestMethod]
    public void UpgradeChancesMatchTheReportTimesTheEvent()
    {
        Assert.AreEqual(28.2, Potential.UpgradeChance(PotentialGrade.Rare, PotentialCube.Glowing), 1e-9);
        Assert.AreEqual(12.12, Potential.UpgradeChance(PotentialGrade.Epic, PotentialCube.Glowing), 1e-9);
        Assert.AreEqual(4.9, Potential.UpgradeChance(PotentialGrade.Unique, PotentialCube.Glowing), 1e-9);
        Assert.AreEqual(33.66, Potential.UpgradeChance(PotentialGrade.Rare, PotentialCube.Bright), 1e-9);
        Assert.AreEqual(22.34, Potential.UpgradeChance(PotentialGrade.Epic, PotentialCube.Bright), 1e-9);
        Assert.AreEqual(9.48, Potential.UpgradeChance(PotentialGrade.Unique, PotentialCube.Bright), 1e-9);
        Assert.AreEqual(0.0, Potential.UpgradeChance(PotentialGrade.Legendary, PotentialCube.Bright), 1e-9);
        Assert.AreEqual(PotentialGrade.Rare, Potential.Upgrade(PotentialGrade.None, PotentialCube.Glowing, new Random(1)));
        Assert.AreEqual(PotentialGrade.Legendary, Potential.Upgrade(PotentialGrade.Legendary, PotentialCube.Bright, new Random(1)));
    }

    // Section 5.10: the cube prices.
    [TestMethod]
    public void PricesMatchTheReport()
    {
        Assert.AreEqual(12_000_000, Potential.Price(PotentialCube.Glowing));
        Assert.AreEqual(22_000_000, Potential.Price(PotentialCube.Bright));
    }

    // Every starter piece: an Epic potential of three lines (the first Epic) and, where the slot takes flames, the four flame lines.
    [TestMethod]
    public void StarterKitGetsEpicPotentialAndFlame()
    {
        var items = Items();
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage, items, new Random(7));
        Assert.AreEqual(ItemData.StarterEquips.Length, chara.Gear!.Count);
        foreach (var piece in chara.Gear!)
        {
            if (piece.ItemId == ItemData.StarterMedal || EquipSlots.IsTotem(piece.ItemId)) // the medal and the totems take no potential (nor flame)
            {
                Assert.IsNull(piece.Enhance, $"piece {piece.ItemId}");
                continue;
            }
            Assert.AreEqual(PotentialGrade.Epic, piece.Enhance?.Grade, $"piece {piece.ItemId}");
            Assert.AreEqual(EquipEnhance.PotentialLines, piece.Enhance?.Potential.Count ?? 0, $"piece {piece.ItemId}: three lines");
            Assert.AreEqual((int)PotentialGrade.Epic, piece.Enhance!.Potential[0].Tier, $"piece {piece.ItemId}: line 1 is Epic");
            int flames = Flame.CanFlame(items[piece.ItemId]) ? Flame.MaxLines : 0; // the shield, the emblem, the heart and the badge take none
            Assert.AreEqual(flames, piece.Enhance.Flame.Count, $"piece {piece.ItemId}: flame lines");
        }
    }

    // A piece bought from the shop and a piece picked up as a drop carry the same default potential and flame.
    [TestMethod]
    public void ShopAndDropPiecesGetPotentialAndFlame()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        Assert.IsTrue(Shop.Buy(chara, ItemData.StarterGloves, 0, "equip", 1, Items(), new Random(11)));
        var bought = chara.GearBag!.Single(p => p?.ItemId == ItemData.StarterGloves)!;
        Assert.AreEqual(PotentialGrade.Epic, bought.Enhance?.Grade, "shop");
        Assert.AreEqual(EquipEnhance.PotentialLines, bought.Enhance?.Potential.Count ?? 0, "shop: three lines");
        Assert.AreEqual(Flame.MaxLines, bought.Enhance?.Flame.Count ?? 0, "shop: four flame lines");

        Assert.IsTrue(Inventory.TakeIn(chara, "equip", ItemData.StarterHat, 1, null, Items(), new Random(12)));
        var dropped = chara.GearBag!.Last(p => p?.ItemId == ItemData.StarterHat)!;
        Assert.AreEqual(PotentialGrade.Epic, dropped.Enhance?.Grade, "drop");
        Assert.AreEqual(EquipEnhance.PotentialLines, dropped.Enhance?.Potential.Count ?? 0, "drop: three lines");
        Assert.AreEqual(Flame.MaxLines, dropped.Enhance?.Flame.Count ?? 0, "drop: four flame lines");
    }

    // A potential line reaches the stat panel's path (WornGear.Modifiers -> StatAggregator) but not the tooltip's stat rows (T-20261209163457): the tooltip shows it in its own potential block.
    [TestMethod]
    public void PotentialLinesReachTheStats_ButNotTheTooltipStatRows()
    {
        var items = new Dictionary<int, ItemData> { [ItemData.StarterHat] = new() { ItemId = ItemData.StarterHat, Slot = "Cp", ReqLevel = 140, Int = 100 } };
        var line = new EnhanceLine(StatKey.INT, StatValueType.PERCENT, 6, 2);
        var piece = new EquipPiece { Uid = 1, ItemId = ItemData.StarterHat, Enhance = new EquipEnhance { Grade = PotentialGrade.Epic, Potential = new List<EnhanceLine> { line } } };
        var snapshot = StatAggregator.Aggregate(WornGear.Modifiers(new[] { piece }, items, new Dictionary<int, SetData>()));
        Assert.AreEqual(106, snapshot.IntValue(StatKey.INT));

        var rows = EquipStatRows.Of(items[ItemData.StarterHat], piece.Enhance);
        Assert.IsFalse(rows.Any(r => r.Percent), "no percent row for a potential line");
        Assert.AreEqual(100, rows.Single(r => r.Label == "INT").Total, "the INT row is the item's own 100: the potential's 6% is not in it");
    }

    // The four combat words reach the buckets the damage chain reads (review M1). Boss, Damage, Critical Rate and Critical
    // Damage are percentage points (FLAT), so another source of the same key adds up (the Familiar's 120 Boss makes 150).
    // Ignore Defense is a MULTIPLIER, so another source of it multiplies (50% and 30% leave 35%). None of the words has a tooltip stat row
    // (T-20261209163457): the potential block of the tooltip shows the lines.
    [TestMethod]
    public void CombatWordsReachTheDamageBucketsAndTheTooltip()
    {
        var items = new Dictionary<int, ItemData>
        {
            [ItemData.StarterWand] = new() { ItemId = ItemData.StarterWand, Slot = "Wp", ReqLevel = 140, Atk = 93, Mad = 153 },
            [ItemData.StarterGloves] = new() { ItemId = ItemData.StarterGloves, Slot = "Gv", ReqLevel = 140 },
            [ItemData.StarterHat] = new() { ItemId = ItemData.StarterHat, Slot = "Cp", ReqLevel = 140 },
        };
        var weapon = new EquipPiece
        {
            Uid = 1,
            ItemId = ItemData.StarterWand,
            Enhance = new EquipEnhance
            {
                Grade = PotentialGrade.Legendary,
                Potential = new List<EnhanceLine>
                {
                    new(StatKey.BOSS_PCT, StatValueType.FLAT, 30, 4),
                    new(StatKey.DAMAGE_PCT, StatValueType.FLAT, 12, 4),
                    new(StatKey.CRIT_RATE, StatValueType.FLAT, 8, 2),
                },
            },
        };
        var snapshot = StatAggregator.Aggregate(WornGear.Modifiers(new[] { weapon }, items, new Dictionary<int, SetData>()));
        Assert.AreEqual(30, snapshot.IntValue(StatKey.BOSS_PCT), "boss damage is percentage points");
        Assert.AreEqual(12, snapshot.IntValue(StatKey.DAMAGE_PCT), "damage is percentage points");
        Assert.AreEqual(8, snapshot.IntValue(StatKey.CRIT_RATE), "critical rate is percentage points");

        var ied = new EquipPiece
        {
            Uid = 2,
            ItemId = ItemData.StarterWand,
            Enhance = new EquipEnhance { Grade = PotentialGrade.Unique, Potential = new List<EnhanceLine> { new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 30, 3) } },
        };
        var all = StatAggregator.Aggregate(WornGear.Modifiers(new[] { weapon, ied }, items, new Dictionary<int, SetData>()).Concat(FamiliarBonus.Modifiers));
        Assert.AreEqual(150, all.IntValue(StatKey.BOSS_PCT), "120 from the Familiar and 30 from the potential add up");
        Assert.AreEqual(0.35, all.Multiplier(StatKey.IED_PCT), 1e-9, "50% from the Familiar and 30% from the potential multiply");

        var gloves = new EquipPiece
        {
            Uid = 3,
            ItemId = ItemData.StarterGloves,
            Enhance = new EquipEnhance { Grade = PotentialGrade.Legendary, Potential = new List<EnhanceLine> { new(StatKey.CRIT_DAMAGE, StatValueType.FLAT, 8, 4) } },
        };
        var hat = new EquipPiece
        {
            Uid = 4,
            ItemId = ItemData.StarterHat,
            Enhance = new EquipEnhance { Grade = PotentialGrade.Legendary, Potential = new List<EnhanceLine> { new(StatKey.CDR_SECONDS, StatValueType.FLAT, 2, 4) } },
        };
        Assert.AreEqual(8, StatAggregator.Aggregate(WornGear.Modifiers(new[] { gloves }, items, new Dictionary<int, SetData>())).IntValue(StatKey.CRIT_DAMAGE),
            "critical damage is percentage points, the key the combat power's critical zone reads");

        Assert.AreEqual(0, EquipStatRows.Of(items[ItemData.StarterGloves], gloves.Enhance).Count, "critical damage has no stat row");
        Assert.AreEqual(0, EquipStatRows.Of(items[ItemData.StarterHat], hat.Enhance).Count, "cooldown has no stat row");
        CollectionAssert.AreEquivalent(new[] { "Attack Power", "Magic ATT" }, EquipStatRows.Of(items[ItemData.StarterWand], weapon.Enhance).Select(r => r.Label).ToArray(),
            "the weapon's own two stats only: its Boss Damage, Damage and Critical Rate lines have no row");
        Assert.AreEqual("Boss Damage: +30%", EnhanceText.Line(weapon.Enhance.Potential[0]), "a FLAT Boss line shows its percent points with one percent sign");
        Assert.AreEqual("Damage: +12%", EnhanceText.Line(weapon.Enhance.Potential[1]));
        Assert.AreEqual("Critical Rate: +8%", EnhanceText.Line(weapon.Enhance.Potential[2]));
        Assert.AreEqual("Critical Damage: +8%", EnhanceText.Line(gloves.Enhance.Potential[0]));
        Assert.AreEqual("Cooldown: -2 sec", EnhanceText.Line(hat.Enhance.Potential[0]));
        Assert.AreEqual("Ignore Defense: +30%", EnhanceText.Line(ied.Enhance.Potential[0]), "a MULTIPLIER line still shows its percent points");
    }

    // The stat key back to the word it rolled: the test reads the table through the same word. Meso and Drop have no word
    // (user decision 2026-12-08): the global meso/drop rates are their own setting (T-20261114000520), so nothing here maps them.
    private static string Kind(EnhanceLine line) => (line.Key, line.Type) switch
    {
        (StatKey.STR or StatKey.DEX or StatKey.INT or StatKey.LUK, StatValueType.PERCENT) => "STAT_PCT",
        (StatKey.STR or StatKey.DEX or StatKey.INT or StatKey.LUK, StatValueType.FLAT) => "STAT_FLAT",
        (StatKey.MAX_HP, StatValueType.PERCENT) => "MAXHP_PCT",
        (StatKey.MAX_MP, StatValueType.PERCENT) => "MAXMP_PCT",
        (StatKey.MAX_HP, StatValueType.FLAT) => "MAXHP_FLAT",
        (StatKey.ATT_PCT, _) => "ATT_PCT",
        (StatKey.MATT_PCT, _) => "MATT_PCT",
        (StatKey.ATT or StatKey.MATT, StatValueType.FLAT) => "ATT_FLAT",
        (StatKey.DAMAGE_PCT, _) => "DAMAGE_PCT",
        (StatKey.BOSS_PCT, _) => "BOSS_PCT",
        (StatKey.IED_PCT, _) => "IED_PCT",
        (StatKey.CRIT_RATE, _) => "CRIT_PCT",
        (StatKey.CRIT_DAMAGE, _) => "CRITDMG_PCT",
        (StatKey.CDR_SECONDS, _) => "CD_SEC",
        _ => throw new AssertFailedException($"unmapped potential key {line.Key}/{line.Type}"),
    };
}
