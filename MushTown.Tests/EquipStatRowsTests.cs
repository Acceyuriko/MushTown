using MushTown.Shared;

namespace MushTown.Tests;

// The tooltip's stat rows: base + star + flame, per piece. The star part is StarForce, not a second table.
[TestClass]
public sealed class EquipStatRowsTests
{
    // The Pensalir Mage Gloves' numbers (level 140, magic attack above attack).
    private static ItemData Gloves() => new()
    {
        ItemId = 1082609,
        Slot = "Gv",
        ReqLevel = 140,
        Def = 40,
        Mad = 2,
        Mdd = 40,
        Int = 11,
        Luk = 11,
        MaxHp = 200,
    };

    private static StatRow Row(List<StatRow> rows, string label) => rows.Single(r => r.Label == label);

    [TestMethod]
    public void NeverEnhanced_BaseOnly_NullAndEmptyRecordAgree()
    {
        var item = Gloves();

        var none = EquipStatRows.Of(item, null);
        var empty = EquipStatRows.Of(item, new EquipEnhance());

        CollectionAssert.AreEqual(none, empty);
        CollectionAssert.AreEqual(new[] { "INT", "LUK", "Magic ATT", "Defense", "Max HP", "Magic Defense" }, none.Select(r => r.Label).ToArray());
        Assert.IsTrue(none.All(r => r.Star == 0 && r.Flame == 0 && r.Total == r.Base));
        Assert.AreEqual(200, Row(none, "Max HP").Total);
    }

    [TestMethod]
    public void Stars_MatchStarForceGain_RowByRow()
    {
        var item = Gloves();
        foreach (int stars in new[] { 1, 5, 15, 17, 30 })
        {
            var gain = StarForce.Gain(item, stars);
            var rows = EquipStatRows.Of(item, new EquipEnhance { Stars = stars });

            Assert.AreEqual(gain.MainStat, Row(rows, "STR").Star, $"{stars} STR"); // a main stat the item has no base of still gets the row
            Assert.AreEqual(gain.MainStat, Row(rows, "DEX").Star);
            Assert.AreEqual(gain.MainStat, Row(rows, "INT").Star);
            Assert.AreEqual(gain.MainStat, Row(rows, "LUK").Star);
            Assert.AreEqual(gain.MaxHp, Row(rows, "Max HP").Star);
            Assert.AreEqual(gain.Defense, Row(rows, "Defense").Star);
            Assert.AreEqual(gain.MagicAttack, rows.Where(r => r.Label == "Magic ATT").Sum(r => r.Star)); // a piece that is not a weapon gets both, whatever its own Atk and Mad are
            Assert.AreEqual(gain.Attack, rows.Where(r => r.Label == "Attack Power").Sum(r => r.Star));
            Assert.AreEqual(gain.Attack, gain.MagicAttack);
            Assert.AreEqual(11 + gain.MainStat, Row(rows, "INT").Total);
        }
    }

    [TestMethod]
    public void Weapon_GetsEachAttackOnlyWhenItOwnsIt()
    {
        var wand = new ItemData { ItemId = 1, Slot = "Wp", ReqLevel = 140, Atk = 100, Mad = 100 };
        var rows = EquipStatRows.Of(wand, new EquipEnhance { Stars = 17 });
        Assert.AreEqual(StarForce.Gain(wand, 17).Attack, Row(rows, "Attack Power").Star);
        Assert.AreEqual(StarForce.Gain(wand, 17).MagicAttack, Row(rows, "Magic ATT").Star);

        var dagger = new ItemData { ItemId = 3, Slot = "Wp", ReqLevel = 140, Atk = 100 };
        var daggerRows = EquipStatRows.Of(dagger, new EquipEnhance { Stars = 17 });
        Assert.IsTrue(Row(daggerRows, "Attack Power").Star > 0);
        Assert.IsFalse(daggerRows.Any(r => r.Label == "Magic ATT"));
    }

    // A mage hat (Atk 0, Mad 0): the 17-star magic attack is above 0, so the Magic ATT row is there with its gold part.
    [TestMethod]
    public void MageHatWithNoBaseMagicAttack_GetsAMagicAttackStarPart()
    {
        var hat = new ItemData { ItemId = 4, Slot = "Cp", ReqLevel = 140, Def = 40 };
        var row = Row(EquipStatRows.Of(hat, new EquipEnhance { Stars = 17 }), "Magic ATT");
        Assert.AreEqual((0, 17), (row.Base, row.Star));
    }

    [TestMethod]
    public void Flame_FlatLinesSumOntoTheirKey_PercentLinesGetTheirOwnRow()
    {
        var item = Gloves();
        var rows = EquipStatRows.Of(item, new EquipEnhance
        {
            Flame = new List<EnhanceLine>
            {
                new(StatKey.INT, StatValueType.FLAT, 24, 4),
                new(StatKey.INT, StatValueType.FLAT, 18, 3),
                new(StatKey.MAX_HP, StatValueType.FLAT, 180, 5),
                new(StatKey.STR, StatValueType.PERCENT, 6, 2),
            },
        });

        var intRow = Row(rows, "INT");
        Assert.AreEqual((11, 0, 42), (intRow.Base, intRow.Star, intRow.Flame));
        Assert.AreEqual(53, intRow.Total);
        Assert.AreEqual(380, Row(rows, "Max HP").Total);
        var pct = rows.Single(r => r.Percent);
        Assert.AreEqual("STR", pct.Label);
        Assert.AreEqual((0, 0, 6), (pct.Base, pct.Star, pct.Flame));
        Assert.IsTrue(rows.Last().Percent, "percent rows come after the flat ones");
    }

    [TestMethod]
    public void Flame_OnAStatTheItemHasNoBaseOf_AddsTheRow()
    {
        var item = new ItemData { ItemId = 2, Slot = "Cp", ReqLevel = 140, Def = 10 };
        var rows = EquipStatRows.Of(item, new EquipEnhance { Flame = new List<EnhanceLine> { new(StatKey.DEX, StatValueType.FLAT, 7, 2) } });

        var dex = Row(rows, "DEX");
        Assert.AreEqual((0, 0, 7), (dex.Base, dex.Star, dex.Flame));
    }

    // The potential lines are not in the stat rows (T-20261209163457): the tooltip shows them in its own potential block, so the rows are the same with or without them.
    [TestMethod]
    public void Potential_LinesAreNotInTheStatRows()
    {
        var plain = EquipStatRows.Of(Gloves(), new EquipEnhance { Stars = 5 });
        var rows = EquipStatRows.Of(Gloves(), new EquipEnhance
        {
            Stars = 5,
            Grade = PotentialGrade.Legendary,
            Potential = new List<EnhanceLine>
            {
                new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 30, 3), new(StatKey.INT, StatValueType.PERCENT, 12, 4), new(StatKey.DEX, StatValueType.FLAT, 40, 4),
                new(StatKey.CRIT_DAMAGE, StatValueType.FLAT, 8, 4),
            },
        });

        CollectionAssert.AreEqual(plain, rows);
    }

    // T-20261208093339: the flame page and the Black flame's screen show the lines sorted by the whole display name, case-sensitive ordinal. Display only: the sort makes a new list, and the
    // roll (the order the piece keeps and the save stores) is not sorted.
    [TestMethod]
    public void EnhanceText_Sorted_IsOrdinalByTheWholeName_AndLeavesTheInputAlone()
    {
        var lines = new List<EnhanceLine>
        {
            new(StatKey.DAMAGE_PCT, StatValueType.FLAT, 5, 5), new(StatKey.DEX, StatValueType.FLAT, 24, 3), new(StatKey.STR, StatValueType.FLAT, 16, 4, StatKey.DEX),
            new(StatKey.STR, StatValueType.FLAT, 24, 3), new(StatKey.MAX_HP, StatValueType.FLAT, 840, 2), new(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 3, 3), new(StatKey.MATT, StatValueType.FLAT, 3, 3),
        };
        var before = lines.ToList();

        var sorted = EnhanceText.Sorted(lines);

        CollectionAssert.AreEqual(new[] { "All Stats", "DEX", "Damage", "Magic ATT", "Max HP", "STR", "STR, DEX" }, sorted.Select(EnhanceText.Name).ToArray(),
            "a capital before a small letter (DEX before Damage); STR before STR, DEX");
        CollectionAssert.AreEqual(before, lines, "the input is not reordered");

        var item = new ItemData { ItemId = 1004230, Slot = "Cp", ReqLevel = 140 };
        bool someRollIsUnsorted = Enumerable.Range(0, 20).Any(seed =>
        {
            var rolled = Flame.RollFlame(item, new Random(seed));
            return !rolled.SequenceEqual(EnhanceText.Sorted(rolled));
        });
        Assert.IsTrue(someRollIsUnsorted, "RollFlame still gives the lines in the order they were rolled");
    }

    [TestMethod]
    public void EnhanceText_NamesAndAmounts()
    {
        Assert.AreEqual("Attack Power", EnhanceText.Name(StatKey.ATT));
        Assert.AreEqual("Max HP", EnhanceText.Name(StatKey.MAX_HP));
        var names = new (StatKey Key, string Name)[]
        {
            (StatKey.STR, "STR"), (StatKey.DEX, "DEX"), (StatKey.INT, "INT"), (StatKey.LUK, "LUK"), (StatKey.MAX_MP, "Max MP"),
            (StatKey.DEF, "Defense"), (StatKey.MATT, "Magic ATT"), (StatKey.SPEED, "Speed"), (StatKey.JUMP, "Jump"),
        };
        foreach (var (key, name) in names) Assert.AreEqual(name, EnhanceText.Name(key));
        Assert.AreEqual("+24", EnhanceText.Amount(new EnhanceLine(StatKey.INT, StatValueType.FLAT, 24, 4)));
        Assert.AreEqual("+6%", EnhanceText.Amount(new EnhanceLine(StatKey.INT, StatValueType.PERCENT, 6, 2)));
    }
}
