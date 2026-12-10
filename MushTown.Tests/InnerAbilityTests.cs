using System.Text.Json.Nodes;
using MushTown.Exporter;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Tests;

// T-20261210094712: the Inner Ability data, the defaults, the reroll (the Random is fixed) and the stat records.
[TestClass]
public class InnerAbilityTests
{
    private static AbilityLine L(AbilityKind kind, int value, PotentialGrade grade) => new() { Kind = kind, Value = value, Grade = grade };

    // A character of that total grade with three lines of the spread's grades (the words are only there to be different).
    private static CharaSlot Chara(PotentialGrade total, long honor = 100_000_000, PotentialGrade? second = null, PotentialGrade? third = null) => new()
    {
        AbilityGrade = total,
        Honor = honor,
        AbilityLines = new List<AbilityLine>
        {
            L(AbilityKind.Int, 5, total),
            L(AbilityKind.AllStats, 5, second ?? PotentialGrade.Rare),
            L(AbilityKind.BuffDuration, 7, third ?? PotentialGrade.Rare),
        },
    };

    private static readonly bool[] None = { false, false, false };

    // At most two lines can be locked: with three Unique or Legendary lines, locking all three fails and changes nothing; two is fine.
    [TestMethod]
    public void Reroll_ThreeLocks_AreRefused_TwoAreFine()
    {
        var chara = new CharaSlot
        {
            AbilityGrade = PotentialGrade.Legendary,
            Honor = 100_000_000,
            AbilityLines = new List<AbilityLine>
            {
                L(AbilityKind.Boss, 18, PotentialGrade.Legendary), L(AbilityKind.CritRate, 17, PotentialGrade.Unique), L(AbilityKind.Matt, 9, PotentialGrade.Unique),
            },
        };
        var before = chara.AbilityLines.ToList();
        Assert.AreEqual(AbilityResult.CannotLock, InnerAbility.Reroll(chara, new[] { true, true, true }, new Random(1)));
        Assert.AreEqual(100_000_000, chara.Honor);
        CollectionAssert.AreEqual(before, chara.AbilityLines, "the same line objects, in the same order");
        Assert.AreEqual(AbilityResult.Ok, InnerAbility.Reroll(chara, new[] { true, true, false }, new Random(1)));
        Assert.AreEqual(100_000_000 - InnerAbility.RerollCost(PotentialGrade.Legendary, 2), chara.Honor);
    }

    // CanLock: Unique and Legendary lines only, and only while fewer than two lines are locked.
    [TestMethod]
    public void CanLock_NeedsUniqueOrLegendary_AndFewerThanTwoLocked()
    {
        Assert.IsFalse(InnerAbility.CanLock(L(AbilityKind.Int, 5, PotentialGrade.Rare), 0));
        Assert.IsFalse(InnerAbility.CanLock(L(AbilityKind.Int, 5, PotentialGrade.Epic), 0));
        Assert.IsTrue(InnerAbility.CanLock(L(AbilityKind.Int, 5, PotentialGrade.Unique), 0));
        Assert.IsTrue(InnerAbility.CanLock(L(AbilityKind.Int, 5, PotentialGrade.Legendary), 1));
        Assert.IsFalse(InnerAbility.CanLock(L(AbilityKind.Int, 5, PotentialGrade.Legendary), 2));
    }

    [TestMethod]
    public void NewChara_HasThreeLines_EpicTotal_PlusTwentyFiveAllStats()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        Assert.AreEqual(PotentialGrade.Epic, chara.AbilityGrade);
        CollectionAssert.AreEqual(new[] { PotentialGrade.Epic, PotentialGrade.Rare, PotentialGrade.Rare }, chara.AbilityLines!.Select(l => l.Grade).ToArray());
        Assert.IsTrue(chara.AbilityLines!.All(l => l.Kind == AbilityKind.AllStats));
        Assert.AreEqual(25, chara.AbilityLines!.Sum(l => l.Value), "15 + 5 + 5");
        Assert.AreEqual(1_000_000L, chara.Honor);
        Assert.AreEqual(3, chara.AbilityLines!.Count);
    }

    // An old save has none of the three fields: it loads with the same defaults and does not crash.
    [TestMethod]
    public void OldSave_WithoutTheFields_GetsTheDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
            store.Save(path);
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            var chara = root["Saves"]![0]!["Slots"]![0]!.AsObject();
            foreach (string field in new[] { "AbilityLines", "AbilityGrade", "Honor" })
                Assert.IsTrue(chara.Remove(field), field);
            File.WriteAllText(path, root.ToJsonString());
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(PotentialGrade.Epic, loaded.AbilityGrade);
            Assert.AreEqual(25, loaded.AbilityLines!.Sum(l => l.Value));
            Assert.AreEqual(1_000_000L, loaded.Honor);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void SaveRoundTrip_KeepsLinesGradeAndHonor()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
            chara.AbilityGrade = PotentialGrade.Unique;
            chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.Boss, 9, PotentialGrade.Unique), L(AbilityKind.Matt, 12, PotentialGrade.Epic), L(AbilityKind.CritRate, 6, PotentialGrade.Epic) };
            chara.Honor = 123_456;
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(PotentialGrade.Unique, loaded.AbilityGrade);
            Assert.AreEqual(123_456L, loaded.Honor);
            CollectionAssert.AreEqual(chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray(), loaded.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The twelve numbers of Etc.wz/InnerAbility.img/OptionRequirePoint (needs the WZ data on this machine).
    [TestMethod]
    public void CostTable_MatchesEtcWz()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) { Assert.Inconclusive("needs the WZ data"); return; }
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        string[] names = { "rare", "epic", "unique", "legendary" };
        for (int g = 0; g < 4; g++)
            for (int locks = 0; locks < 3; locks++)
            {
                var node = etc.Find($"InnerAbility.img/OptionRequirePoint/{names[g]}/{locks}");
                Assert.IsNotNull(node, $"{names[g]}/{locks}");
                Assert.AreEqual(node.GetValueEx<int>(-1), InnerAbility.Cost[g][locks], $"{names[g]}/{locks}");
            }
    }

    [TestMethod]
    public void Reroll_ChargesByLockedLines_AndKeepsTheLockedOnes()
    {
        long[] expect = { 8000, 11000, 16000 };
        var shapes = new[] { None, new[] { true, false, false }, new[] { true, true, false } };
        for (int locks = 0; locks < 3; locks++)
        {
            var chara = Chara(PotentialGrade.Legendary, 100_000, PotentialGrade.Unique, PotentialGrade.Epic);
            chara.AbilityLines![0].Kind = AbilityKind.Boss; chara.AbilityLines[0].Value = 17;
            chara.AbilityLines[1].Kind = AbilityKind.CritRate; chara.AbilityLines[1].Value = 18;
            var before = chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray();
            Assert.AreEqual(AbilityResult.Ok, InnerAbility.Reroll(chara, shapes[locks], new Random(locks)));
            Assert.AreEqual(100_000 - expect[locks], chara.Honor, $"locked {locks}");
            var after = chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray();
            for (int i = 0; i < 3; i++)
                if (shapes[locks][i]) Assert.AreEqual(before[i], after[i], $"line {i} stays (locked {locks})");
        }
    }

    [TestMethod]
    public void RareAndEpicLines_CanNotBeLocked_AndNothingChanges()
    {
        var chara = Chara(PotentialGrade.Legendary, 100_000, PotentialGrade.Epic, PotentialGrade.Unique);
        var before = chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray();
        Assert.AreEqual(AbilityResult.CannotLock, InnerAbility.Reroll(chara, new[] { false, true, false }, new Random(1)), "an Epic line");
        Assert.AreEqual(AbilityResult.CannotLock, InnerAbility.Reroll(chara, new[] { true, true, true }, new Random(1)), "three locks");
        Assert.AreEqual(100_000L, chara.Honor);
        CollectionAssert.AreEqual(before, chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray());

        var rare = Chara(PotentialGrade.Epic, 100_000);
        Assert.AreEqual(AbilityResult.CannotLock, InnerAbility.Reroll(rare, new[] { true, false, false }, new Random(1)), "the Epic line 1 of an Epic total");
        Assert.AreEqual(AbilityResult.CannotLock, InnerAbility.Reroll(rare, new[] { false, true, false }, new Random(1)), "a Rare line");
    }

    [TestMethod]
    public void NotEnoughHonor_ChargesNothingAndChangesNothing()
    {
        var chara = Chara(PotentialGrade.Legendary, 7999, PotentialGrade.Epic, PotentialGrade.Epic);
        var before = chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray();
        Assert.AreEqual(AbilityResult.NotEnoughHonor, InnerAbility.Reroll(chara, None, new Random(1)));
        Assert.AreEqual(7999L, chara.Honor);
        Assert.AreEqual(PotentialGrade.Legendary, chara.AbilityGrade);
        CollectionAssert.AreEqual(before, chara.AbilityLines!.Select(l => (l.Kind, l.Value, l.Grade)).ToArray());
    }

    private static int Upgrades(PotentialGrade grade, bool[] locked, int trials, PotentialGrade? second = null, PotentialGrade? third = null)
    {
        var rng = new Random(20261210);
        int up = 0;
        for (int i = 0; i < trials; i++)
        {
            var chara = Chara(grade, 1_000_000, second, third);
            Assert.AreEqual(AbilityResult.Ok, InnerAbility.Reroll(chara, locked, rng));
            if (chara.AbilityGrade > grade) up++;
        }
        return up;
    }

    [TestMethod]
    public void Upgrade_EpicAboutTwoPercent_UniqueAboutOnePercent()
    {
        int epic = Upgrades(PotentialGrade.Epic, None, 40_000);
        Assert.IsTrue(epic is > 700 and < 900, $"Epic -> Unique: {epic} of 40000 (2% = 800)");
        int unique = Upgrades(PotentialGrade.Unique, None, 40_000, PotentialGrade.Rare, PotentialGrade.Epic);
        Assert.IsTrue(unique is > 340 and < 460, $"Unique -> Legendary: {unique} of 40000 (1% = 400)");
    }

    [TestMethod]
    public void Upgrade_RareAlwaysEpic_LegendaryNever_LockedNever()
    {
        Assert.AreEqual(500, Upgrades(PotentialGrade.Rare, None, 500));
        Assert.AreEqual(0, Upgrades(PotentialGrade.Legendary, None, 5000, PotentialGrade.Epic, PotentialGrade.Epic));
        Assert.AreEqual(0, Upgrades(PotentialGrade.Unique, new[] { true, false, false }, 20_000, PotentialGrade.Rare, PotentialGrade.Epic), "a locked line stops the grade-up");
    }

    // 2000 rerolls of every total grade: line 1 has the total grade, no word twice, every word is one its line's grade can carry and
    // every number is in the word's range; a Rare line never has Boss, Critical Rate, Magic ATT or Cooldown Skip.
    [TestMethod]
    public void Reroll_LinesAreDistinct_InRange_AndRareHasNoLateWords()
    {
        var late = new[] { AbilityKind.Boss, AbilityKind.CritRate, AbilityKind.Matt, AbilityKind.CooldownSkip };
        var rng = new Random(7);
        foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
            for (int i = 0; i < 2000; i++)
            {
                var chara = Chara(grade);
                Assert.AreEqual(AbilityResult.Ok, InnerAbility.Reroll(chara, None, rng));
                var lines = chara.AbilityLines!;
                Assert.AreEqual(chara.AbilityGrade, lines[0].Grade, "line 1 is the total grade");
                Assert.AreEqual(3, lines.Select(l => l.Kind).Distinct().Count(), $"{grade}: a word twice");
                foreach (var line in lines)
                {
                    var (min, max) = InnerAbility.Range(line.Kind, line.Grade) ?? throw new AssertFailedException($"{line.Kind} at {line.Grade}");
                    Assert.IsTrue(line.Value >= min && line.Value <= max, $"{line.Kind} {line.Grade} {line.Value}");
                    if (line.Grade == PotentialGrade.Rare) CollectionAssert.DoesNotContain(late, line.Kind);
                }
            }
    }

    [TestMethod]
    public void Reroll_AWordOfALockedLine_IsNotDrawnAgain()
    {
        var rng = new Random(3);
        for (int i = 0; i < 2000; i++)
        {
            var chara = Chara(PotentialGrade.Legendary, 100_000_000, PotentialGrade.Epic, PotentialGrade.Epic);
            chara.AbilityLines![0].Kind = AbilityKind.Boss; chara.AbilityLines[0].Value = 16;
            Assert.AreEqual(AbilityResult.Ok, InnerAbility.Reroll(chara, new[] { true, false, false }, rng));
            Assert.AreEqual(3, chara.AbilityLines!.Select(l => l.Kind).Distinct().Count());
        }
    }

    [TestMethod]
    public void SecondAndThirdLines_FollowTheTotalGradeSpread()
    {
        var rng = new Random(11);
        var seen = new Dictionary<PotentialGrade, HashSet<PotentialGrade>>();
        foreach (var grade in new[] { PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
        {
            seen[grade] = new HashSet<PotentialGrade>();
            for (int i = 0; i < 3000; i++)
            {
                var chara = Chara(grade);
                chara.Honor = 100_000_000;
                InnerAbility.Reroll(chara, new[] { false, false, false }, rng);
                if (chara.AbilityGrade == grade) // a grade-up draws with the new grade's spread, so only the unchanged ones are checked here
                    foreach (var l in chara.AbilityLines!.Skip(1)) seen[grade].Add(l.Grade);
            }
        }
        CollectionAssert.AreEquivalent(new[] { PotentialGrade.Rare }, seen[PotentialGrade.Epic].ToArray());
        CollectionAssert.AreEquivalent(new[] { PotentialGrade.Rare, PotentialGrade.Epic }, seen[PotentialGrade.Unique].ToArray());
        CollectionAssert.AreEquivalent(new[] { PotentialGrade.Epic, PotentialGrade.Unique }, seen[PotentialGrade.Legendary].ToArray());
    }

    // After a grade-up lines 2 and 3 are drawn with the NEW grade's spread (未核实: the wiki does not say): Epic -> Unique gives Rare 70% / Epic 30%,
    // Unique -> Legendary gives Epic 85% / Unique 15%. 60000 rerolls from each grade, fixed seed; only the rerolls that climbed are counted.
    [TestMethod]
    public void AfterAGradeUp_LinesTwoAndThree_FollowTheNewGradesSpread()
    {
        var rng = new Random(20261211);
        foreach (var (from, to, low, high, lowPct) in new[]
        {
            (PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Rare, PotentialGrade.Epic, 70),
            (PotentialGrade.Unique, PotentialGrade.Legendary, PotentialGrade.Epic, PotentialGrade.Unique, 85),
        })
        {
            int lows = 0, total = 0;
            for (int i = 0; i < 60_000; i++)
            {
                var chara = Chara(from);
                InnerAbility.Reroll(chara, None, rng);
                if (chara.AbilityGrade != to) continue;
                foreach (var line in chara.AbilityLines!.Skip(1))
                {
                    Assert.IsTrue(line.Grade == low || line.Grade == high, $"{from} -> {to}: a {line.Grade} line");
                    total++;
                    if (line.Grade == low) lows++;
                }
            }
            Assert.IsTrue(total > 600, $"{from} -> {to}: only {total} lines");
            double pct = 100.0 * lows / total;
            Assert.IsTrue(Math.Abs(pct - lowPct) < 4, $"{from} -> {to}: {low} was {pct:0.0}% of {total} lines (expect {lowPct}%)");
        }
    }

    // The records alone, through the one aggregator: every word reaches the number the panel shows and the damage chain reads
    // (Critical Rate here has no cap in the way: the mage's own 100% is not in this basis).
    [TestMethod]
    public void Modifiers_ReachThePanelAndTheDamageChain()
    {
        var chara = new CharaSlot
        {
            AbilityLines = new List<AbilityLine> { L(AbilityKind.Matt, 29, PotentialGrade.Legendary), L(AbilityKind.Boss, 18, PotentialGrade.Legendary), L(AbilityKind.CritRate, 27, PotentialGrade.Legendary) },
        };
        var basis = new[]
        {
            new StatModifier(StatKey.INT, StatValueType.FLAT, 1000, StatSource.Base),
            new StatModifier(StatKey.MATT, StatValueType.FLAT, 100, StatSource.Base),
        };
        var bare = StatAggregator.Aggregate(basis);
        var snap = StatAggregator.Aggregate(basis.Concat(InnerAbility.Modifiers(chara)));
        Assert.AreEqual(27, snap.IntValue(StatKey.CRIT_RATE));
        Assert.AreEqual(27, StatDisplay.Number(snap, 13), "the Critical Rate panel row");
        Assert.AreEqual(100, DamageChain.TotalAttack(bare, magic: true));
        Assert.AreEqual(129, DamageChain.TotalAttack(snap, magic: true), "MATT +29, final fixed");
        Assert.AreEqual(129, StatDisplay.Number(snap, 14), "the Magic ATT panel row");
        Assert.AreEqual(18, StatDisplay.Number(snap, 9), "the Boss panel row");
        Assert.AreEqual(1.0 + 18 / 100.0, DamageChain.DamageMultiplier(snap, boss: true), 1e-9, "Boss damage 18");
        Assert.AreEqual(1.0, DamageChain.DamageMultiplier(snap, boss: false), 1e-9, "Boss damage does not touch a normal monster");
    }

    // The page's one text table (T-20261210094713): every word has a row (a new word without one throws here), and a % word ends with a %.
    [TestMethod]
    public void LineText_EveryWordHasItsFormat()
    {
        var expect = new Dictionary<AbilityKind, string>
        {
            [AbilityKind.Int] = "INT +15",
            [AbilityKind.AllStats] = "All Stats +15",
            [AbilityKind.Matt] = "Magic ATT +15",
            [AbilityKind.Boss] = "Boss Monster Damage +15%",
            [AbilityKind.CritRate] = "Critical Rate +15%",
            [AbilityKind.BuffDuration] = "Buff Duration +15%",
            [AbilityKind.CooldownSkip] = "Cooldown Skip Chance +15%",
        };
        foreach (var kind in Enum.GetValues<AbilityKind>())
            Assert.AreEqual(expect[kind], InnerAbility.LineText(L(kind, 15, PotentialGrade.Epic)), kind.ToString());
    }

    // Each word's bucket and key (one source of numbers: the line's own Value).
    [TestMethod]
    public void Modifiers_EachWordGivesItsRecordsInItsBucket()
    {
        var expect = new (AbilityKind Kind, StatKey[] Keys, StatValueType Type)[]
        {
            (AbilityKind.Int, new[] { StatKey.INT }, StatValueType.FINAL_FLAT),
            (AbilityKind.AllStats, new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK }, StatValueType.FINAL_FLAT),
            (AbilityKind.Matt, new[] { StatKey.MATT }, StatValueType.FINAL_FLAT),
            (AbilityKind.Boss, new[] { StatKey.BOSS_PCT }, StatValueType.FLAT),
            (AbilityKind.CritRate, new[] { StatKey.CRIT_RATE }, StatValueType.FLAT),
            (AbilityKind.BuffDuration, new[] { StatKey.BUFF_DURATION_PCT }, StatValueType.FLAT),
            (AbilityKind.CooldownSkip, new[] { StatKey.COOLDOWN_SKIP_PCT }, StatValueType.FLAT),
        };
        foreach (var (kind, keys, type) in expect)
        {
            var chara = new CharaSlot { AbilityLines = new List<AbilityLine> { L(kind, 13, PotentialGrade.Legendary) } };
            var mods = InnerAbility.Modifiers(chara).ToList();
            CollectionAssert.AreEqual(keys, mods.Select(m => m.Key).ToArray(), kind.ToString());
            Assert.IsTrue(mods.All(m => m.Type == type && m.Value == 13 && m.Source == StatSource.InnerAbility), kind.ToString());
        }
        Assert.AreEqual(0, InnerAbility.Modifiers(new CharaSlot()).Count(), "an old save before the defaults gives none");
    }

    [TestMethod]
    public void DefaultLines_GiveTwelveRecords_TwentyFiveOnEachStat()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        var mods = InnerAbility.Modifiers(chara).ToList();
        Assert.AreEqual(12, mods.Count);
        var snap = StatAggregator.Aggregate(mods);
        foreach (var key in new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK })
            Assert.AreEqual(25, snap.FinalFlat(key), key.ToString());
    }
}
