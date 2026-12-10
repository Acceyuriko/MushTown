using System.Globalization;
using System.Text.RegularExpressions;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The numbers behind the Hyper Stats window (T-20261209142849): the cost table, the points a level has earned, and the spend,
// refund, cap and reset of one character. What a term does to the stats (the records) is tested below too (T-20261114000518).
[TestClass]
public class HyperStatTests
{
    // A character of that level (and purse) with no hyper levels yet.
    private static CharaSlot Chara(int level, long mesos = 0)
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Level = level;
        chara.Mesos = mesos;
        return chara;
    }

    [TestMethod]
    public void Cost_IsTheFifteenOfficialSteps()
    {
        CollectionAssert.AreEqual(new[] { 1, 2, 4, 8, 10, 15, 20, 25, 30, 35, 50, 65, 80, 95, 110 }, HyperStat.Cost);
        Assert.AreEqual(15, HyperStat.MaxLevel);
        Assert.AreEqual(HyperStat.Cost.Length, HyperStat.MaxLevel);
    }

    [TestMethod]
    public void CostTo_FifteenLevelsCost550()
    {
        Assert.AreEqual(0, HyperStat.CostTo(0));
        Assert.AreEqual(1, HyperStat.CostTo(1));
        Assert.AreEqual(3, HyperStat.CostTo(2));
        Assert.AreEqual(150, HyperStat.CostTo(10));
        Assert.AreEqual(550, HyperStat.CostTo(15));
        Assert.AreEqual(550, HyperStat.CostTo(20), "a level past the cap costs no more");
    }

    [TestMethod]
    public void Points_FollowTheLevelBands()
    {
        Assert.AreEqual(0, HyperStat.Points(139), "below 140 there are no hyper points");
        Assert.AreEqual(3, HyperStat.Points(140));
        Assert.AreEqual(330, HyperStat.Points(199));
        Assert.AreEqual(339, HyperStat.Points(200), "a level 200 character has 339 points");
        Assert.AreEqual(420, HyperStat.Points(209));
        Assert.AreEqual(430, HyperStat.Points(210));
        Assert.AreEqual(894, HyperStat.Points(250));
    }

    [TestMethod]
    public void NoTerms_AllPointsAreInHand()
    {
        var chara = Chara(200);
        Assert.IsNull(chara.Hyper);
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[0]));
        Assert.AreEqual(0, HyperStat.Spent(chara));
        Assert.AreEqual(339, HyperStat.Left(chara));
    }

    [TestMethod]
    public void SetLevel_SpendsTheStepAndZeroGivesItBack()
    {
        var chara = Chara(200);
        int id = HyperStat.Terms[3];
        Assert.IsTrue(HyperStat.CanUp(chara, id));
        Assert.AreEqual(1, HyperStat.SetLevel(chara, id, 1));
        Assert.AreEqual(1, HyperStat.Spent(chara));
        Assert.AreEqual(338, HyperStat.Left(chara));
        Assert.AreEqual(2, HyperStat.SetLevel(chara, id, 2));
        Assert.AreEqual(3, HyperStat.Spent(chara));
        Assert.AreEqual(1, HyperStat.SetLevel(chara, id, 1));
        Assert.AreEqual(1, HyperStat.Spent(chara));
        Assert.AreEqual(0, HyperStat.SetLevel(chara, id, 0));
        Assert.AreEqual(0, HyperStat.LevelOf(chara, id), "level 0 stays 0");
        Assert.AreEqual(339, HyperStat.Left(chara));
        Assert.IsNull(chara.Hyper, "a term back at 0 is not saved");
    }

    [TestMethod]
    public void CanUp_NeedsThePoints()
    {
        var chara = Chara(140); // 3 points
        int id = HyperStat.Terms[5];
        HyperStat.SetLevel(chara, id, 1);
        HyperStat.SetLevel(chara, id, 2); // 1 + 2 = 3 points: nothing left
        Assert.AreEqual(2, HyperStat.LevelOf(chara, id));
        Assert.AreEqual(0, HyperStat.Left(chara));
        Assert.IsFalse(HyperStat.CanUp(chara, id), "the next step costs 4 and there are 0");
        Assert.IsFalse(HyperStat.CanUp(chara, HyperStat.Terms[6]), "a fresh term costs 1 too");
        Assert.AreEqual(2, HyperStat.SetLevel(chara, id, 3), "a target past the points stops where they end");
    }

    [TestMethod]
    public void MaxTo_IsWhatThePointsInHandCover()
    {
        var chara = Chara(200); // 339 points
        int id = HyperStat.Terms[6];
        Assert.AreEqual(10, HyperStat.SetLevel(chara, id, 10)); // 150 points
        Assert.AreEqual(189, HyperStat.Left(chara));
        Assert.AreEqual(12, HyperStat.MaxTo(chara, id), "the term's own 150 points come back first: 339 buys 12 levels");
        int other = HyperStat.Terms[7];
        Assert.AreEqual(10, HyperStat.MaxTo(chara, other), "with 189 in hand a fresh term reaches 10");
    }

    [TestMethod]
    public void SetLevel_ClampsToTheCapAndThePoints()
    {
        var rich = Chara(250);
        Assert.AreEqual(15, HyperStat.SetLevel(rich, HyperStat.Terms[0], 99), "no term goes past 15");
        Assert.AreEqual(550, HyperStat.Spent(rich), "15 levels cost 550 points");
        Assert.AreEqual(344, HyperStat.Left(rich));
        Assert.IsFalse(HyperStat.CanUp(rich, HyperStat.Terms[0]), "a term at 15 has no plus");
        var poor = Chara(140); // 3 points
        Assert.AreEqual(2, HyperStat.SetLevel(poor, HyperStat.Terms[1], 15), "a target past the points stops at what they cover");
        Assert.AreEqual(0, HyperStat.SetLevel(poor, HyperStat.Terms[1], -5), "a target below 0 goes to 0");
    }

    [TestMethod]
    public void Reset_PaysTenMillionAndClears()
    {
        var chara = Chara(200, 20_000_000);
        HyperStat.SetLevel(chara, HyperStat.Terms[0], 5);
        HyperStat.SetLevel(chara, HyperStat.Terms[9], 3);
        Assert.IsTrue(HyperStat.CanReset(chara));
        Assert.IsTrue(HyperStat.Reset(chara));
        Assert.AreEqual(10_000_000L, chara.Mesos);
        Assert.IsNull(chara.Hyper);
        Assert.AreEqual(339, HyperStat.Left(chara));
        Assert.AreEqual(0, HyperStat.LevelOf(chara, HyperStat.Terms[0]));
    }

    [TestMethod]
    public void Reset_WithoutTheMesos_KeepsTheLevels()
    {
        var chara = Chara(200, HyperStat.ResetMesos - 1);
        HyperStat.SetLevel(chara, HyperStat.Terms[0], 5);
        Assert.IsFalse(HyperStat.CanReset(chara));
        Assert.IsFalse(HyperStat.Reset(chara));
        Assert.AreEqual(HyperStat.ResetMesos - 1, chara.Mesos);
        Assert.AreEqual(5, HyperStat.LevelOf(chara, HyperStat.Terms[0]));
    }

    // The sums the six terms with WZ sentences (String.wz/Skill.img/<id>/h1..h15) give at levels 1..15 (research hyper-window-fix.md 2.3).
    private static readonly (int Id, double[] Sums)[] Wz =
    {
        (80000409, new double[] { 1, 2, 3, 4, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 25 }),
        (80000414, new double[] { 3, 6, 9, 12, 15, 19, 23, 27, 31, 35, 39, 43, 47, 51, 55 }),
        (80000416, new double[] { 1, 2, 3, 4, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 25 }),
        (80000420, new[] { 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.0, 6.0, 7.0, 8.0, 9.0, 10.0 }),
        (80000421, new double[] { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 60, 70, 80, 90, 100 }),
        (80000422, new double[] { 3, 6, 9, 12, 15, 19, 23, 27, 31, 35, 39, 43, 47, 51, 55 }),
    };

    [TestMethod]
    public void Value_MatchesTheWzSentencesOfTheSixTerms()
    {
        foreach (var (id, sums) in Wz)
            for (int level = 1; level <= HyperStat.MaxLevel; level++)
                Assert.AreEqual(sums[level - 1], HyperStat.Value(id, level), 1e-9, $"term {id} level {level}");
    }

    [TestMethod]
    public void Value_OfTheElevenTemplateTerms_IsTheWikiStepTimesTheLevel()
    {
        Assert.AreEqual(0, HyperStat.Value(80000412, 0));
        Assert.AreEqual(3, HyperStat.Value(80000412, 1), "Ignore Defense +3% a level");
        Assert.AreEqual(45, HyperStat.Value(80000412, 15));
        Assert.AreEqual(150, HyperStat.Value(80000402, 5), "INT +30 a level");
        Assert.AreEqual(450, HyperStat.Value(80000400, 15));
        Assert.AreEqual(8, HyperStat.Value(80000404, 4), "Max HP +2% a level");
        Assert.AreEqual(30, HyperStat.Value(80000405, 15));
        Assert.AreEqual(15, HyperStat.Value(80000410, 15), "Critical Damage +1% a level");
        Assert.AreEqual(45, HyperStat.Value(80000413, 15), "Damage +3% a level");
        Assert.AreEqual(45, HyperStat.Value(80000419, 15), "ATT / MATT +3 a level");
        Assert.AreEqual(100, HyperStat.Value(80000406, 10), "DF/TF +10 a level");
    }

    [TestMethod]
    public void Value_StopsAtLevel15()
    {
        foreach (int id in HyperStat.Terms)
        {
            Assert.AreEqual(HyperStat.Value(id, 15), HyperStat.Value(id, 16), $"term {id}");
            Assert.AreEqual(HyperStat.Value(id, 15), HyperStat.Value(id, 99), $"term {id}");
        }
    }

    [TestMethod]
    public void Desc_HasTheSeventeenTerms()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets", "ui", "hyper_desc.json");
        if (!File.Exists(file))
        {
            Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- panel hyper)");
            return;
        }
        var data = ServerAssets.LoadJson<HyperDescData>(file);
        Assert.AreEqual(17, data.Rows.Count);
        CollectionAssert.AreEqual(HyperStat.Terms, data.Rows.Select(r => r.Id).ToArray(), "the rows follow the window's rows");
        foreach (var row in data.Rows)
        {
            Assert.IsTrue(row.Name != "" && row.Short != "", $"term {row.Id} name");
            Assert.AreEqual(HyperStat.MaxLevel, row.MaxLevel, $"term {row.Id} max level");
            Assert.IsTrue(row.Desc.Count > 0 && row.Desc.All(l => l != ""), $"term {row.Id} desc");
            Assert.IsTrue(row.Next.Count is 1 or 15 && row.Next.All(l => l != ""), $"term {row.Id} next sentences");
            for (int level = 1; level <= HyperStat.MaxLevel; level++)
            {
                string text = row.NextText(level);
                Assert.IsTrue(text != "" && !text.Contains('#'), $"term {row.Id} level {level}: {text}");
            }
        }
        Assert.AreEqual(6, data.Rows.Count(r => r.Next.Count == 15), "the six WZ-sentence terms");
        Assert.AreEqual("DEF Ignored: +9%", data.Rows.Single(r => r.Id == 80000412).NextText(3), "a template term fills in the table's value");
        Assert.AreEqual("Critical Rate: +17%", data.Rows.Single(r => r.Id == 80000409).NextText(11), "a WZ-sentence term keeps its sentence");
    }

    [TestMethod]
    public void Desc_WzSentencesCarryTheTableValues()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets", "ui", "hyper_desc.json");
        if (!File.Exists(file))
        {
            Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- panel hyper)");
            return;
        }
        var data = ServerAssets.LoadJson<HyperDescData>(file);
        foreach (var row in data.Rows.Where(r => r.Next.Count == 15))
            for (int level = 1; level <= 15; level++)
            {
                double number = double.Parse(Regex.Match(row.Next[level - 1], @"\d+(\.\d+)?").Value, CultureInfo.InvariantCulture);
                Assert.AreEqual(number, HyperStat.Value(row.Id, level), 1e-9, $"term {row.Id} level {level}: {row.Next[level - 1]}");
            }
    }

    // The stat records of a character with these term levels (T-20261114000518).
    private static List<StatModifier> Records(params (int Id, int Level)[] levels)
    {
        var chara = Chara(250);
        chara.Hyper = levels.ToDictionary(l => l.Id, l => l.Level);
        return HyperStat.Modifiers(chara).ToList();
    }

    [TestMethod]
    public void Modifiers_NoLevels_NoRecords()
    {
        Assert.AreEqual(0, HyperStat.Modifiers(Chara(200)).Count());
        Assert.AreEqual(0, Records((HyperStat.Terms[3], 4)).Count(m => m.Key != StatKey.LUK), "a term with no level gives nothing");
    }

    // Every term at level 7 gives its own records: the keys and the bucket of the table, the number of Value.
    [TestMethod]
    public void Modifiers_EveryTermFeedsItsKeysInItsBucket()
    {
        var expect = new (int Id, StatKey[] Keys, StatValueType Type)[]
        {
            (80000400, new[] { StatKey.STR }, StatValueType.FINAL_FLAT),
            (80000401, new[] { StatKey.DEX }, StatValueType.FINAL_FLAT),
            (80000402, new[] { StatKey.INT }, StatValueType.FINAL_FLAT),
            (80000403, new[] { StatKey.LUK }, StatValueType.FINAL_FLAT),
            (80000404, new[] { StatKey.MAX_HP }, StatValueType.PERCENT),
            (80000405, new[] { StatKey.MAX_MP }, StatValueType.PERCENT),
            (80000406, new[] { StatKey.DF, StatKey.TF }, StatValueType.FINAL_FLAT),
            (80000409, new[] { StatKey.CRIT_RATE }, StatValueType.FLAT),
            (80000410, new[] { StatKey.CRIT_DAMAGE }, StatValueType.FLAT),
            (80000412, new[] { StatKey.IED_PCT }, StatValueType.MULTIPLIER),
            (80000413, new[] { StatKey.DAMAGE_PCT }, StatValueType.FLAT),
            (80000414, new[] { StatKey.BOSS_PCT }, StatValueType.FLAT),
            (80000422, new[] { StatKey.NORMAL_PCT }, StatValueType.FLAT),
            (80000416, new[] { StatKey.STATUS_RESISTANCE }, StatValueType.FLAT),
            (80000419, new[] { StatKey.ATT, StatKey.MATT }, StatValueType.FINAL_FLAT),
            (80000420, new[] { StatKey.EXP_PCT }, StatValueType.FLAT),
            (80000421, new[] { StatKey.ARCANE_POWER }, StatValueType.FLAT),
        };
        CollectionAssert.AreEquivalent(HyperStat.Terms, expect.Select(e => e.Id).ToArray(), "all 17 terms");
        foreach (var (id, keys, type) in expect)
        {
            var records = Records((id, 7));
            CollectionAssert.AreEquivalent(keys, records.Select(m => m.Key).ToArray(), $"term {id} keys");
            double value = HyperStat.Value(id, 7);
            foreach (var m in records)
            {
                Assert.AreEqual(type, m.Type, $"term {id}");
                Assert.AreEqual(StatSource.HyperStat, m.Source);
                Assert.AreEqual(type == StatValueType.MULTIPLIER ? 1.0 - value / 100.0 : value, m.Value, 1e-9, $"term {id}");
            }
        }
    }

    [TestMethod]
    public void Modifiers_IgnoreDefense_IsTheMultiplierOneMinusThreeNOverHundred()
    {
        foreach (int n in new[] { 1, 5, 15 })
        {
            var m = Records((80000412, n)).Single();
            Assert.AreEqual(StatValueType.MULTIPLIER, m.Type);
            Assert.AreEqual(1.0 - 3 * n / 100.0, m.Value, 1e-9);
        }
    }

    [TestMethod]
    public void Modifiers_AttackGivesBothAttackAndMagicAttack_DfTfGiveBoth()
    {
        var att = Records((80000419, 4));
        Assert.AreEqual(12, att.Single(m => m.Key == StatKey.ATT).Value);
        Assert.AreEqual(12, att.Single(m => m.Key == StatKey.MATT).Value);
        var df = Records((80000406, 4));
        Assert.AreEqual(40, df.Single(m => m.Key == StatKey.DF).Value);
        Assert.AreEqual(40, df.Single(m => m.Key == StatKey.TF).Value);
    }

    // The records reach the numbers the stat panel shows and the damage chain reads, through the one aggregator.
    [TestMethod]
    public void Modifiers_ReachThePanelAndTheDamageChain()
    {
        var chara = Chara(250);
        chara.Hyper = new Dictionary<int, int>
        {
            [80000402] = 5,
            [80000404] = 10,
            [80000405] = 3,
            [80000419] = 4,
            [80000413] = 6,
            [80000414] = 8,
            [80000422] = 7,
            [80000412] = 5,
            [80000409] = 9,
            [80000410] = 12,
        };
        var basis = new[]
        {
            new StatModifier(StatKey.INT, StatValueType.FLAT, 1000, StatSource.Base),
            new StatModifier(StatKey.MAX_HP, StatValueType.FLAT, 10_000, StatSource.Base),
            new StatModifier(StatKey.MAX_MP, StatValueType.FLAT, 10_000, StatSource.Base),
            new StatModifier(StatKey.MATT, StatValueType.FLAT, 100, StatSource.Base),
        };
        var bare = StatAggregator.Aggregate(basis);
        var snap = StatAggregator.Aggregate(basis.Concat(HyperStat.Modifiers(chara)));
        Assert.AreEqual(1150, snap.IntValue(StatKey.INT), "INT +30 x 5, final fixed");
        Assert.AreEqual(1150, StatDisplay.Number(snap, 4), "the INT panel row");
        Assert.AreEqual(12_000, snap.IntValue(StatKey.MAX_HP), "Max HP +2% x 10");
        Assert.AreEqual(12_000, StatDisplay.Number(snap, 0), "the HP panel row");
        Assert.AreEqual(10_600, StatDisplay.Number(snap, 1), "the MP panel row: +2% x 3");
        Assert.AreEqual(100, DamageChain.TotalAttack(bare, magic: true));
        Assert.AreEqual(112, DamageChain.TotalAttack(snap, magic: true), "MATT +3 x 4 after the percent");
        Assert.AreEqual(112, StatDisplay.Number(snap, 14), "the Magic ATT panel row");
        Assert.AreEqual(18, StatDisplay.Number(snap, 7), "Damage +3% x 6 (panel row)");
        Assert.AreEqual(1.0 + (18 + 27) / 100.0, DamageChain.DamageMultiplier(snap, boss: true), 1e-9, "Damage 18 + Boss level 8 (27)");
        Assert.AreEqual(1.0 + (18 + 23) / 100.0, DamageChain.DamageMultiplier(snap, boss: false), 1e-9, "Damage 18 + Normal level 7 (23)");
        Assert.AreEqual(1.0, DamageChain.DamageMultiplier(bare, boss: true));
        Assert.AreEqual(0.85, DamageChain.IedMultiplier(snap), 1e-9, "Ignore Defense level 5: 15% ignored");
        Assert.AreEqual(15.0, StatDisplay.Number(snap, StatDisplay.IedRow), 1e-9, "the Ignore Defense panel row");
        Assert.AreEqual(13, StatDisplay.Number(snap, 13), 1e-9, "Critical Rate 1x5 + 2x4 (panel row)");
        Assert.AreEqual(13, snap.IntValue(StatKey.CRIT_RATE));
        Assert.AreEqual(12, StatDisplay.Number(snap, 15), 1e-9, "Critical Damage +1% x 12 (panel row)");
        Assert.AreEqual(1.0 + (50.0 + 12) / 100.0, DamageChain.CritMultiplier(true, snap.Value(StatKey.CRIT_DAMAGE)), 1e-9);
    }
}
