using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class SetTests
{
    // The shape of the 8th Magician Set: five fixed parts and one choose-one
    // weapon part (three of the eight weapons here), tiers 2 to 6.
    private static SetData Magician() => new()
    {
        Id = 448,
        Name = "8th Magician Set",
        Parts =
        {
            new SetPart { Slot = "Cp", Ids = { 1004230 } },
            new SetPart { Slot = "MaPn", Ids = { 1052800 } },
            new SetPart { Slot = "So", Ids = { 1072968 } },
            new SetPart { Slot = "Gv", Ids = { 1082609 } },
            new SetPart { Slot = "Wp", Ids = { 1212101, 1372207, 1382245 } },
            new SetPart { Slot = "Sr", Ids = { 1102719 } },
        },
        Tiers =
        {
            new SetTier { Count = 2 }, new SetTier { Count = 3 }, new SetTier { Count = 4 },
            new SetTier { Count = 5 }, new SetTier { Count = 6 },
        },
    };

    [TestMethod]
    public void WornCount_CountsEachPartOnce()
    {
        var set = Magician();
        Assert.AreEqual(0, SetRules.WornCount(set, null));
        Assert.AreEqual(0, SetRules.WornCount(set, new List<int> { 1302000 })); // a non-set piece counts nothing
        Assert.AreEqual(3, SetRules.WornCount(set, new List<int> { 1004230, 1052800, 1372207, 1302000 }));
        Assert.AreEqual(6, SetRules.WornCount(set, new List<int> { 1004230, 1052800, 1072968, 1082609, 1372207, 1102719 }));
    }

    [TestMethod]
    public void TierActive_NeedsAtLeastItsPieceCount()
    {
        var set = Magician();
        var three = new List<int> { 1004230, 1052800, 1372207 };
        var active = set.Tiers.Where(t => SetRules.TierActive(set, t, three)).Select(t => t.Count).ToList();
        CollectionAssert.AreEqual(new[] { 2, 3 }, active); // 4, 5 and 6 stay dim
        var all = new List<int> { 1004230, 1052800, 1072968, 1082609, 1372207, 1102719 };
        Assert.IsTrue(set.Tiers.All(t => SetRules.TierActive(set, t, all)));
        Assert.IsFalse(set.Tiers.Any(t => SetRules.TierActive(set, t, null)));
    }

    // Any of the weapon candidates lights the weapon part; two of them are still one piece.
    [TestMethod]
    public void ChooseOnePart_AnyCandidateCountsOnce()
    {
        var set = Magician();
        var weapon = set.Parts[4];
        Assert.IsTrue(SetRules.PartWorn(weapon, new List<int> { 1212101 }));
        Assert.IsTrue(SetRules.PartWorn(weapon, new List<int> { 1382245 }));
        Assert.IsFalse(SetRules.PartWorn(weapon, new List<int> { 1004230 }));
        Assert.AreEqual(1, SetRules.WornCount(set, new List<int> { 1212101, 1382245 }));
    }

    [TestMethod]
    public void Of_NonSetItemHasNoSet()
    {
        var sets = new Dictionary<int, SetData> { [448] = Magician() };
        Assert.IsNull(SetRules.Of(new ItemData { ItemId = 1302000 }, sets));
        Assert.AreEqual("8th Magician Set", SetRules.Of(new ItemData { ItemId = 1372207, SetId = 448 }, sets)!.Name);
    }

    [TestMethod]
    public void Line_UsesTheEffectWords()
    {
        Assert.AreEqual("Defense : 140", SetRules.Line(new SetEffect { Key = "incPDD", Value = 140 }));
        Assert.AreEqual("Max HP : 9%", SetRules.Line(new SetEffect { Key = "incMHPr", Value = 9 }));
        Assert.AreEqual("Damage vs. Normal Monsters : +2%", SetRules.Line(new SetEffect { Key = "nbdR", Value = 2 }));
        Assert.AreEqual("Ignore Enemy Defense : +10%", SetRules.Line(new SetEffect { Key = "ignoreTargetDEF", Value = 10 }));
    }

    [TestMethod]
    public void Category_NamesWeaponsBySlotAndId()
    {
        Assert.AreEqual("Wand", ItemCategory.Of(1372207, "Wp"));
        Assert.AreEqual("Staff (One-Handed Weapon)", ItemCategory.Of(1382245, "Wp"));
        Assert.AreEqual("Hat", ItemCategory.Of(1004230, "Cp"));
        Assert.IsNull(ItemCategory.Of(1990000, "Wp")); // an unknown weapon group: the exporter refuses it
    }

    // The real tier table of set 448 (assets/set/448.json): each tier has only its own lines.
    private static SetData MagicianWithEffects()
    {
        var set = Magician();
        SetEffect E(string key, int value) => new() { Key = key, Value = value };
        set.Tiers[0].Effects.AddRange(new[] { E("incPDD", 140), E("incMDD", 140), E("incACC", 140), E("incEVA", 140) });
        set.Tiers[1].Effects.AddRange(new[] { E("incMHPr", 9), E("incMMPr", 9), E("nbdR", 2) });
        set.Tiers[2].Effects.AddRange(new[] { E("incMAD", 9), E("incINT", 9), E("nbdR", 4) });
        set.Tiers[3].Effects.AddRange(new[] { E("incPDD", 250), E("incMDD", 250), E("incAllStat", 15), E("ignoreTargetDEF", 10), E("nbdR", 6) });
        set.Tiers[4].Effects.AddRange(new[] { E("incPAD", 10), E("incMAD", 10), E("ignoreTargetDEF", 10), E("nbdR", 8) });
        return set;
    }

    // T-20261220213451: the Boss Accessory Set 462 from the exported assets (assets/set/462.json; run the export first): 36 item ids in 19 parts by name, and the
    // three Chaos Zakum pieces (face, eye, belt) make the 3 piece tier.
    [TestMethod]
    public void BossAccessorySet_Has19Parts_AndTheZakumPiecesReachTheFirstTier()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "drops", "8800102.json"))) root = root.Parent;
        string file = Path.Combine(root!.FullName, "assets", "set", "462.json");
        if (!File.Exists(file)) Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        var set = System.Text.Json.JsonSerializer.Deserialize<SetData>(File.ReadAllText(file))!;

        Assert.AreEqual(19, set.Parts.Count);
        Assert.AreEqual(19, set.Parts.Select(p => p.Name).Distinct().Count());
        Assert.AreEqual(36, set.Parts.Sum(p => p.Ids.Count));
        CollectionAssert.AreEqual(new[] { 3, 5, 7, 9 }, set.Tiers.Select(t => t.Count).ToList());
        Assert.AreEqual(10, set.Tiers[3].Effects.Single(e => e.Key == "bdR").Value);

        var sets = new Dictionary<int, SetData> { [462] = set };
        Assert.AreEqual(0, SetRules.Modifiers(sets, new[] { 1012478, 1022231, 1012828 }).Count(), "two of one name are one part");
        var three = StatAggregator.Aggregate(SetRules.Modifiers(sets, new[] { 1012478, 1022231, 1132296 }));
        Assert.AreEqual((10.0, 5.0, 5.0, 0.0), (three.Value(StatKey.INT), three.Value(StatKey.ATT), three.Value(StatKey.MATT), three.Value(StatKey.BOSS_PCT)));
        Assert.AreEqual(5, three.Modifiers.Single(m => m.Key == StatKey.MAX_HP).Value);

        var all = StatAggregator.Aggregate(SetRules.Modifiers(sets, set.Parts.Take(9).Select(p => p.Ids[0]).ToList()));
        Assert.AreEqual(10, all.Value(StatKey.BOSS_PCT), "the 9 piece tier");
        Assert.AreEqual("Boss Damage : +10%", SetRules.Line(set.Tiers[3].Effects.Single(e => e.Key == "bdR")));
    }

    private static readonly int[] SixPieces = { 1004230, 1052800, 1072968, 1082609, 1372207, 1102719 };

    private static StatSnapshot WithSet(int pieces, int weapon = 1372207)
    {
        var sets = new Dictionary<int, SetData> { [448] = MagicianWithEffects() };
        var worn = SixPieces.Take(4).Concat(new[] { weapon, 1102719 }).Take(pieces).ToList();
        return StatAggregator.Aggregate(SetRules.Modifiers(sets, worn));
    }

    [TestMethod]
    public void Modifiers_OnePieceDoesNothing_TwoPiecesGiveOnlyDefense()
    {
        Assert.AreEqual(0, WithSet(1).Modifiers.Count);
        var two = WithSet(2);
        Assert.AreEqual(140, two.Value(StatKey.DEF));
        Assert.AreEqual(0, two.Value(StatKey.NORMAL_PCT));
        Assert.AreEqual(0, two.Value(StatKey.MAX_HP)); // incMDD, incACC and incEVA have no key: no record at all
        Assert.IsTrue(two.Modifiers.All(m => m.Source == StatSource.Set && m.Key == StatKey.DEF));
    }

    // Piece count by piece count, the stats of 3 to 6 pieces are the sum of the tiers up to it.
    [TestMethod]
    public void Modifiers_TiersAddUp()
    {
        var three = WithSet(3);
        Assert.AreEqual(9, three.Modifiers.Single(m => m.Key == StatKey.MAX_HP).Value);
        Assert.AreEqual(9, three.Modifiers.Single(m => m.Key == StatKey.MAX_MP).Value);
        Assert.AreEqual(2, three.Value(StatKey.NORMAL_PCT));

        var four = WithSet(4);
        Assert.AreEqual(9, four.Value(StatKey.MATT));
        Assert.AreEqual(9, four.Value(StatKey.INT));
        Assert.AreEqual(6, four.Value(StatKey.NORMAL_PCT));

        var five = WithSet(5);
        Assert.AreEqual(390, five.Value(StatKey.DEF));
        Assert.AreEqual(15, five.Value(StatKey.STR));
        Assert.AreEqual(15, five.Value(StatKey.DEX));
        Assert.AreEqual(24, five.Value(StatKey.INT)); // 9 + 15
        Assert.AreEqual(15, five.Value(StatKey.LUK));
        Assert.AreEqual(12, five.Value(StatKey.NORMAL_PCT));
        Assert.AreEqual(0.9, five.Multiplier(StatKey.IED_PCT), 1e-9);

        var six = WithSet(6);
        Assert.AreEqual(10, six.Value(StatKey.ATT));
        Assert.AreEqual(19, six.Value(StatKey.MATT));
        Assert.AreEqual(20, six.Value(StatKey.NORMAL_PCT));
        Assert.AreEqual(0.81, six.Multiplier(StatKey.IED_PCT), 1e-9); // two 10% lines multiply: 19%
    }

    [TestMethod]
    public void Modifiers_AnyOfTheWeaponsCountsOnce_TakingAPieceOffDropsTheTier()
    {
        var sets = new Dictionary<int, SetData> { [448] = MagicianWithEffects() };
        var worn = new List<int> { 1004230, 1052800, 1072968, 1082609, 1372207, 1382245 }; // two weapons, no cape
        Assert.AreEqual(5, SetRules.WornCount(sets[448], worn));
        Assert.AreEqual(12, StatAggregator.Aggregate(SetRules.Modifiers(sets, worn)).Value(StatKey.NORMAL_PCT));
        worn.Remove(1382245); // the second weapon off: still 5
        Assert.AreEqual(12, StatAggregator.Aggregate(SetRules.Modifiers(sets, worn)).Value(StatKey.NORMAL_PCT));
        worn.Remove(1372207); // the only weapon off: 4 pieces, the 5 piece tier is gone
        var four = StatAggregator.Aggregate(SetRules.Modifiers(sets, worn));
        Assert.AreEqual(6, four.Value(StatKey.NORMAL_PCT));
        Assert.AreEqual(1.0, four.Multiplier(StatKey.IED_PCT));
        Assert.AreEqual(0, StatAggregator.Aggregate(SetRules.Modifiers(sets, null)).Modifiers.Count);
    }

    // The normal-monster damage of the set counts against a normal monster only, the boss damage is its own number.
    [TestMethod]
    public void NormalMonsterDamage_CountsOnlyAgainstNonBosses()
    {
        var six = WithSet(6);
        Assert.AreEqual(1.20, DamageChain.DamageMultiplier(six, boss: false), 1e-9);
        Assert.AreEqual(1.00, DamageChain.DamageMultiplier(six, boss: true), 1e-9);
    }

    [TestMethod]
    public void Hover_ListsTheSetUnderEquipment()
    {
        var six = WithSet(6);
        var normal = StatDisplay.Sources(six, 11); // row 11: normal enemy damage; the points add up in one Equipment line
        Assert.AreEqual(1, normal.Count);
        Assert.IsTrue(normal[0].Label == "Equipment" && normal[0].Value == 20);
        var intLines = StatDisplay.Sources(six, 4); // row 4: INT
        Assert.IsTrue(intLines.Count == 1 && intLines[0].Label == "Equipment" && intLines[0].Value == 24);
        var ied = StatDisplay.Sources(six, StatDisplay.IedRow); // the two 10% lines are one Equipment line, both values listed
        Assert.AreEqual(1, ied.Count);
        Assert.AreEqual("Equipment", ied[0].Label);
        Assert.AreEqual("10.00%,10.00%", StatDisplay.LineText(StatDisplay.IedRow, ied[0]));
        Assert.AreEqual(19.0, ied[0].Value, 1e-9);
    }

    // Gear and set records of one multiplied key share the Equipment line, the other sources keep their own.
    [TestMethod]
    public void Hover_EquipmentAndSetMultipliersMergeSkillStaysApart()
    {
        var mods = new List<StatModifier>
        {
            new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.8, StatSource.Equipment),
            new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.9, StatSource.Set),
            new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 0.7, StatSource.Skill, "Some Skill"),
        };
        var lines = StatDisplay.Sources(StatAggregator.Aggregate(mods), StatDisplay.IedRow);
        CollectionAssert.AreEqual(new[] { "Equipment", "Some Skill" }, lines.Select(l => l.Label).ToArray());
        Assert.AreEqual("20.00%,10.00%", StatDisplay.LineText(StatDisplay.IedRow, lines[0]));
        Assert.AreEqual("30.00%", StatDisplay.LineText(StatDisplay.IedRow, lines[1]));
    }
}
