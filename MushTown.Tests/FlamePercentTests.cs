using MushTown.Shared;

namespace MushTown.Tests;

// The percent flame lines (T-20261210195031): All Stats %, Boss Damage and Damage %, Speed and Jump, Max MP. This ticket only shows and adds them up;
// the roll does not give them yet, so the lines here are put on the piece by hand.
[TestClass]
public sealed class FlamePercentTests
{
    private const int Mage = StatTables.FirePoisonMage;
    private const int Wand = 1372207;
    private const int Gloves = 1082609;

    private static readonly Dictionary<int, ItemData> Items = new[]
    {
        new ItemData { ItemId = Wand, Slot = "Wp", ReqLevel = 140, Atk = 93, Mad = 153 },
        new ItemData { ItemId = Gloves, Slot = "Gv", ReqLevel = 140, Mad = 2, Speed = 10 },
    }.ToDictionary(d => d.ItemId);

    private static EquipPiece Piece(int itemId, params EnhanceLine[] flame) =>
        new() { Uid = 1, ItemId = itemId, Enhance = new EquipEnhance { Flame = flame.ToList() } };

    // The character's own numbers, then the gear through the stat panel's path (WornGear.Modifiers and CombatPower.OfGear).
    private static (StatSnapshot Stats, long Power) Read(params EquipPiece[] gear)
    {
        var mods = new List<StatModifier>
        {
            new(StatKey.STR, StatValueType.FLAT, 200, StatSource.Base),
            new(StatKey.DEX, StatValueType.FLAT, 200, StatSource.Base),
            new(StatKey.INT, StatValueType.FLAT, 1000, StatSource.Base),
            new(StatKey.LUK, StatValueType.FLAT, 100, StatSource.Base),
            new(StatKey.SPEED, StatValueType.FLAT, PlayerMover.WalkSpeed, StatSource.Base),
            new(StatKey.JUMP, StatValueType.FLAT, PlayerMover.JumpV0, StatSource.Base),
        };
        mods.AddRange(WornGear.Modifiers(gear, Items, new Dictionary<int, SetData>()));
        var stats = StatAggregator.Aggregate(mods);
        return (stats, CombatPower.OfGear(stats, Mage, gear, Items));
    }

    [TestMethod]
    public void AllStats_BecomesAPercentRecordOnEachMainStat_NoneForTheKeyItself()
    {
        var piece = Piece(Gloves, new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6, 6));

        var mods = piece.Enhance!.Modifiers().ToList();

        Assert.AreEqual(4, mods.Count);
        CollectionAssert.AreEquivalent(new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK }, mods.Select(m => m.Key).ToArray());
        Assert.IsTrue(mods.All(m => m.Type == StatValueType.PERCENT && m.Value == 6 && m.Source == StatSource.Equipment));
    }

    [TestMethod]
    public void AllStats_RaisesTheFourStatsByThePercent_TheMageIntToo()
    {
        var plain = Read(Piece(Gloves));
        var six = Read(Piece(Gloves, new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6, 6)));
        var nine = Read(Piece(Gloves, new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6, 6), new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 3, 3)));

        Assert.AreEqual(1000, plain.Stats.IntValue(StatKey.INT));
        Assert.AreEqual(1060, six.Stats.IntValue(StatKey.INT), "1000 INT + 6%");
        Assert.AreEqual(106, six.Stats.IntValue(StatKey.LUK));
        Assert.AreEqual(212, six.Stats.IntValue(StatKey.STR));
        Assert.AreEqual(212, six.Stats.IntValue(StatKey.DEX));
        Assert.AreEqual(1090, nine.Stats.IntValue(StatKey.INT), "two lines add up: 6% + 3%");
        Assert.IsTrue(six.Power > plain.Power, "the mage's INT is the main stat: the combat power rises");
    }

    // Boss Damage and Damage carry no "final" word, so they are percentage points of the damage bucket (FLAT, added up), and the combat power reads them.
    [TestMethod]
    public void BossAndDamage_GoIntoTheDamageBuckets_AndRaiseTheCombatPower()
    {
        var plain = Read(Piece(Wand));
        var boss = Read(Piece(Wand, new EnhanceLine(StatKey.BOSS_PCT, StatValueType.FLAT, 10, 5)));
        var damage = Read(Piece(Wand, new EnhanceLine(StatKey.DAMAGE_PCT, StatValueType.FLAT, 5, 5)));
        var both = Read(Piece(Wand, new EnhanceLine(StatKey.BOSS_PCT, StatValueType.FLAT, 10, 5), new EnhanceLine(StatKey.DAMAGE_PCT, StatValueType.FLAT, 5, 5)));

        Assert.AreEqual(10, both.Stats.IntValue(StatKey.BOSS_PCT));
        Assert.AreEqual(5, both.Stats.IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(0, both.Stats.IntValue(StatKey.FINAL_DAMAGE_PCT), "not a final damage line");
        Assert.IsTrue(boss.Power > plain.Power, "Boss Damage +10% raises the combat power");
        Assert.IsTrue(damage.Power > plain.Power, "Damage +5% raises the combat power");
        Assert.IsTrue(both.Power > boss.Power && both.Power > damage.Power);
    }

    [TestMethod]
    public void SpeedAndJump_ArePercentPoints_NotPixels()
    {
        var plain = Read(Piece(Gloves));
        var lines = Read(Piece(Gloves, new EnhanceLine(StatKey.SPEED, StatValueType.PERCENT, 4, 4), new EnhanceLine(StatKey.JUMP, StatValueType.PERCENT, 3, 3)));

        var mods = Piece(Gloves, new EnhanceLine(StatKey.SPEED, StatValueType.PERCENT, 4, 4)).Enhance!.Modifiers().Single();
        Assert.AreEqual(StatValueType.PERCENT, mods.Type);
        Assert.AreEqual(110.0, plain.Stats.SpeedPercent, 1e-9, "the gloves' own Speed 10");
        Assert.AreEqual(114.0, lines.Stats.SpeedPercent, 1e-9, "+4 percent points, not 4 pixels");
        Assert.AreEqual(103.0, lines.Stats.JumpPercent, 1e-9);
    }

    [TestMethod]
    public void MaxMp_FlameLineAddsPoints()
    {
        var plain = Read(Piece(Gloves));
        var mp = Read(Piece(Gloves, new EnhanceLine(StatKey.MAX_MP, StatValueType.FLAT, 840, 2)));

        Assert.AreEqual(plain.Stats.IntValue(StatKey.MAX_MP) + 840, mp.Stats.IntValue(StatKey.MAX_MP));
    }

    [TestMethod]
    public void TooltipRows_SpeedAndJumpMergeIntoTheirRows_AllStatsHasOneRow()
    {
        var piece = Piece(Gloves,
            new EnhanceLine(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6, 6), new EnhanceLine(StatKey.SPEED, StatValueType.PERCENT, 4, 4),
            new EnhanceLine(StatKey.JUMP, StatValueType.PERCENT, 3, 3), new EnhanceLine(StatKey.MAX_MP, StatValueType.FLAT, 840, 2));

        var rows = EquipStatRows.Of(Items[Gloves], piece.Enhance);

        CollectionAssert.AreEqual(new[] { "Magic ATT", "Speed", "Max MP", "Jump", "All Stats" }, rows.Select(r => r.Label).ToArray());
        Assert.AreEqual(new StatRow("Speed", false, 10, 0, 4), rows.Single(r => r.Label == "Speed"), "the item's own 10 and the flame's 4 in one row");
        Assert.AreEqual(14, rows.Single(r => r.Label == "Speed").Total);
        Assert.AreEqual(new StatRow("Jump", false, 0, 0, 3), rows.Single(r => r.Label == "Jump"));
        Assert.AreEqual(new StatRow("All Stats", true, 0, 0, 6), rows.Single(r => r.Label == "All Stats"));
        Assert.AreEqual(new StatRow("Max MP", false, 0, 0, 840), rows.Single(r => r.Label == "Max MP"));
    }

    [TestMethod]
    public void TooltipRows_BossAndDamageShowTheFlamePointsAsPercentRows()
    {
        var piece = Piece(Wand, new EnhanceLine(StatKey.BOSS_PCT, StatValueType.FLAT, 10, 5), new EnhanceLine(StatKey.DAMAGE_PCT, StatValueType.FLAT, 5, 5));

        var rows = EquipStatRows.Of(Items[Wand], piece.Enhance);

        CollectionAssert.AreEqual(new[] { "Attack Power", "Magic ATT", "Boss Damage", "Damage" }, rows.Select(r => r.Label).ToArray());
        Assert.AreEqual(new StatRow("Boss Damage", true, 0, 0, 10), rows[2]);
        Assert.AreEqual(new StatRow("Damage", true, 0, 0, 5), rows[3]);
        Assert.AreEqual(2, EquipStatRows.Of(Items[Wand], new EquipEnhance()).Count, "no flame line, no row");
    }

    [TestMethod]
    public void Text_NamesAndAmountsCarryThePercentSign()
    {
        string Text(StatKey key, StatValueType type, int value) => EnhanceText.Name(new EnhanceLine(key, type, value, 3)) + " " + EnhanceText.Amount(new EnhanceLine(key, type, value, 3));

        Assert.AreEqual("All Stats +6%", Text(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6));
        Assert.AreEqual("Boss Damage +10%", Text(StatKey.BOSS_PCT, StatValueType.FLAT, 10));
        Assert.AreEqual("Damage +5%", Text(StatKey.DAMAGE_PCT, StatValueType.FLAT, 5));
        Assert.AreEqual("Speed +4%", Text(StatKey.SPEED, StatValueType.PERCENT, 4));
        Assert.AreEqual("Jump +3%", Text(StatKey.JUMP, StatValueType.PERCENT, 3));
        Assert.AreEqual("Max MP +840", Text(StatKey.MAX_MP, StatValueType.FLAT, 840));
    }

    [TestMethod]
    public void NewKey_IsLast_OldKeysKeepTheirNumbers_AndTheLinesRoundTrip()
    {
        Assert.AreEqual((int)StatKey.TF + 1, (int)StatKey.ALL_STATS_PCT, "the new key is appended after the last old one");
        Assert.AreEqual(StatKey.ALL_STATS_PCT, StatSnapshot.AllKeys[^1]);
        Assert.AreEqual(8, (int)StatKey.MATT, "the numbers a save stores do not move");

        var lines = new List<EnhanceLine>
        {
            new(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6, 6), new(StatKey.BOSS_PCT, StatValueType.FLAT, 10, 5),
            new(StatKey.SPEED, StatValueType.PERCENT, 4, 4), new(StatKey.MAX_MP, StatValueType.FLAT, 840, 2),
        };
        CollectionAssert.AreEqual(lines, EquipEnhance.Decode(new EquipEnhance { Flame = lines }.Encode()).Flame);

        string path = Path.Combine(Path.GetTempPath(), $"saves-flamepct-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Gear![0].Enhance = new EquipEnhance { Flame = lines };
            store.Save(path);
            CollectionAssert.AreEqual(lines, SaveStore.Load(path).Saves[0]!.Slots[0]!.Gear![0].Enhance!.Flame);
        }
        finally { File.Delete(path); }
    }
}
