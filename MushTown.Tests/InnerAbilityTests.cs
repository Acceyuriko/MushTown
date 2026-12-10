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
            chara.AbilityLines = new List<AbilityLine>
            {
                L(AbilityKind.Boss, 9, PotentialGrade.Unique), L(AbilityKind.Matt, 12, PotentialGrade.Epic), L(AbilityKind.CritRate, 6, PotentialGrade.Epic),
                L(AbilityKind.StrLuk, 38, PotentialGrade.Legendary), L(AbilityKind.AttackSpeed, 1, PotentialGrade.Legendary), // words added at the end of the enum
            };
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
    // every number is one the wiki lists for the word at that grade; a Rare line never has a word that first comes at a higher grade.
    [TestMethod]
    public void Reroll_LinesAreDistinct_OnTheWikiNumbers_AndRareHasNoLateWords()
    {
        var late = new[] { AbilityKind.Boss, AbilityKind.CritRate, AbilityKind.Matt, AbilityKind.CooldownSkip, AbilityKind.Att, AbilityKind.MaxHpPct, AbilityKind.MaxMpPct, AbilityKind.AttackSpeed };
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
                    var slots = InnerAbility.Slots(line.Kind, line.Grade) ?? throw new AssertFailedException($"{line.Kind} at {line.Grade}");
                    Assert.IsTrue(slots.Any(slot => slot.Value == line.Value), $"{line.Kind} {line.Grade} {line.Value}");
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
            [AbilityKind.Str] = "STR +15",
            [AbilityKind.Dex] = "DEX +15",
            [AbilityKind.Luk] = "LUK +15",
            [AbilityKind.MaxHp] = "Max HP +15",
            [AbilityKind.MaxMp] = "Max MP +15",
            [AbilityKind.MaxHpPct] = "Max HP +15%",
            [AbilityKind.MaxMpPct] = "Max MP +15%",
            [AbilityKind.Att] = "ATT +15",
            [AbilityKind.NormalDamage] = "Normal Monster Damage +15%",
            [AbilityKind.StatusDamage] = "Abnormal Status Damage +15%",
            [AbilityKind.AttackSpeed] = "Attack Speed +15",
            [AbilityKind.AttLevel] = "ATT +1 every 15 Levels",
            [AbilityKind.MattLevel] = "Magic ATT +1 every 15 Levels",
            [AbilityKind.PassiveLevel] = "Passive Skills +15 Level",
            [AbilityKind.MultiTarget] = "Multi-target Hit Count +15",
            [AbilityKind.ApStrDex] = "15% of AP in STR added to DEX",
            [AbilityKind.ApDexStr] = "15% of AP in DEX added to STR",
            [AbilityKind.ApIntLuk] = "15% of AP in INT added to LUK",
            [AbilityKind.ApLukDex] = "15% of AP in LUK added to DEX",
        };
        foreach (var kind in Enum.GetValues<AbilityKind>().Where(k => k < AbilityKind.StrDex || k > AbilityKind.LukInt))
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
            (AbilityKind.Str, new[] { StatKey.STR }, StatValueType.FINAL_FLAT),
            (AbilityKind.Dex, new[] { StatKey.DEX }, StatValueType.FINAL_FLAT),
            (AbilityKind.Luk, new[] { StatKey.LUK }, StatValueType.FINAL_FLAT),
            (AbilityKind.MaxHp, new[] { StatKey.MAX_HP }, StatValueType.FLAT),
            (AbilityKind.MaxMp, new[] { StatKey.MAX_MP }, StatValueType.FLAT),
            (AbilityKind.MaxHpPct, new[] { StatKey.MAX_HP }, StatValueType.PERCENT),
            (AbilityKind.MaxMpPct, new[] { StatKey.MAX_MP }, StatValueType.PERCENT),
            (AbilityKind.Att, new[] { StatKey.ATT }, StatValueType.FINAL_FLAT),
            (AbilityKind.NormalDamage, new[] { StatKey.NORMAL_PCT }, StatValueType.FLAT),
            (AbilityKind.StatusDamage, new[] { StatKey.STATUS_DAMAGE_PCT }, StatValueType.FLAT),
            (AbilityKind.AttackSpeed, new[] { StatKey.ATTACK_SPEED }, StatValueType.FLAT),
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

    // The twelve pairs, in the wiki's order: the first stat takes the main number, the second the smaller one of the same slot; both are
    // final fixed values; the line writes both. 12 pairs, 12 different words.
    [TestMethod]
    public void DualStats_TwelvePairs_MainAndSecondNumber()
    {
        var order = new[] { "STR,DEX", "STR,INT", "STR,LUK", "DEX,INT", "DEX,LUK", "INT,LUK", "DEX,STR", "INT,STR", "LUK,STR", "INT,DEX", "LUK,DEX", "LUK,INT" };
        var keys = new Dictionary<string, StatKey> { ["STR"] = StatKey.STR, ["DEX"] = StatKey.DEX, ["INT"] = StatKey.INT, ["LUK"] = StatKey.LUK };
        for (int i = 0; i < 12; i++)
        {
            var kind = AbilityKind.StrDex + i;
            string[] pair = order[i].Split(',');
            // Epic slot 3 (index 2): main 17, second 9. Legendary slot 6: main 40, second 20.
            var line = L(kind, 17, PotentialGrade.Epic);
            Assert.AreEqual($"{pair[0]} +17, {pair[1]} +9", InnerAbility.LineText(line), order[i]);
            var mods = InnerAbility.Modifiers(new CharaSlot { AbilityLines = new List<AbilityLine> { line, L(kind, 40, PotentialGrade.Legendary) } }).ToList();
            CollectionAssert.AreEqual(new[] { keys[pair[0]], keys[pair[1]], keys[pair[0]], keys[pair[1]] }, mods.Select(m => m.Key).ToArray(), order[i]);
            CollectionAssert.AreEqual(new[] { 17, 9, 40, 20 }, mods.Select(m => (int)m.Value).ToArray(), order[i]);
            Assert.IsTrue(mods.All(m => m.Type == StatValueType.FINAL_FLAT));
        }
        Assert.AreEqual(AbilityKind.LukInt, AbilityKind.StrDex + 11);
    }

    // The save writes the number of a word, so every number is pinned: the enum only grows at the end (38 words now).
    [TestMethod]
    public void TheEnum_KeepsItsNumbers()
    {
        string[] names =
        {
            "Int", "AllStats", "Matt", "Boss", "CritRate", "BuffDuration", "CooldownSkip", "Str", "Dex", "Luk",
            "StrDex", "StrInt", "StrLuk", "DexInt", "DexLuk", "IntLuk", "DexStr", "IntStr", "LukStr", "IntDex", "LukDex", "LukInt",
            "MaxHp", "MaxMp", "MaxHpPct", "MaxMpPct", "Att", "NormalDamage", "StatusDamage", "AttackSpeed",
            "AttLevel", "MattLevel", "PassiveLevel", "MultiTarget", "ApStrDex", "ApDexStr", "ApIntLuk", "ApLukDex",
        };
        Assert.AreEqual(names.Length, Enum.GetValues<AbilityKind>().Length);
        for (int i = 0; i < names.Length; i++)
            Assert.AreEqual(i, (int)Enum.Parse<AbilityKind>(names[i]), names[i]);
    }

    // The table against the wiki's column sums: in each grade column the chances of the words in Defs plus the chances of the words the
    // wiki lists that are not in Defs (Mesos, Drop Rate, Final Damage +% of DEF: numbers from the wiki's Line Type table, .dsh/research/inner-ability-pool.md 1.2)
    // add up to 100. A wrong number in a Defs row (or a row missing) breaks the sum.
    [TestMethod]
    public void TheChances_PlusTheWordsNotInTheTable_AddUpTo100()
    {
        double[][] notInTheTable =
        {
            new[] { 3.4602, 2.7804, 1.8779, 1.8501 }, // Item Drop Rate
            new[] { 3.4602, 2.7804, 1.8779, 1.8501 }, // Mesos Obtained
            new[] { 0, 0, 1.8779, 1.8501 }, // Final Damage +% of DEF
        };
        for (int g = 0; g < 4; g++)
        {
            var grade = (PotentialGrade)(g + 1);
            double sum = Enum.GetValues<AbilityKind>().Sum(k => InnerAbility.Weight(k, grade)) + notInTheTable.Sum(row => row[g]);
            Assert.AreEqual(100.0, sum, 1e-3, grade.ToString());
        }
    }

    // Spot checks against the wiki tables (read 2026-12-10): a word's first grade, a chance, the slots of some words.
    [TestMethod]
    public void TheTables_AreTheWikisNumbers()
    {
        Assert.AreEqual(3.8927, InnerAbility.Weight(AbilityKind.Str, PotentialGrade.Rare));
        Assert.AreEqual(3.2377, InnerAbility.Weight(AbilityKind.StrDex, PotentialGrade.Legendary));
        Assert.AreEqual(0.0, InnerAbility.Weight(AbilityKind.Boss, PotentialGrade.Epic), "Boss first comes at Unique");
        Assert.AreEqual(0.4625, InnerAbility.Weight(AbilityKind.AttackSpeed, PotentialGrade.Legendary));
        Assert.IsNull(InnerAbility.Slots(AbilityKind.AttackSpeed, PotentialGrade.Unique));
        CollectionAssert.AreEqual(new[] { (1, 100) }, InnerAbility.Slots(AbilityKind.AttackSpeed, PotentialGrade.Legendary));
        // Buff Duration skips numbers: Rare has no 11, Epic no 21.
        CollectionAssert.AreEqual(new[] { 7, 8, 9, 10, 12, 13 }, InnerAbility.Slots(AbilityKind.BuffDuration, PotentialGrade.Rare)!.Select(s => s.Value).ToArray());
        CollectionAssert.AreEqual(new[] { 19, 20, 22, 23, 24, 25 }, InnerAbility.Slots(AbilityKind.BuffDuration, PotentialGrade.Epic)!.Select(s => s.Value).ToArray());
        // Magic ATT Epic: 6 at 40, 9 at 50, 12 at 10; Unique: 15 at 20, 18 at 55, 21 at 25; Legendary: 27 at 60, 30 at 40.
        foreach (var (grade, want) in new[]
        {
            (PotentialGrade.Epic, new[] { (6, 40), (9, 50), (12, 10) }),
            (PotentialGrade.Unique, new[] { (15, 20), (18, 55), (21, 25) }),
            (PotentialGrade.Legendary, new[] { (27, 60), (30, 40) }),
        })
            CollectionAssert.AreEqual(want, InnerAbility.Slots(AbilityKind.Matt, grade)!.GroupBy(s => s.Value).Select(g => (g.Key, g.Sum(s => s.Pct))).ToArray(), grade.ToString());
        // Normal monster and Abnormal Status damage: Rare 2 at 75 / 3 at 25, Legendary 9 at 40 / 10 at 60.
        foreach (var kind in new[] { AbilityKind.NormalDamage, AbilityKind.StatusDamage })
        {
            CollectionAssert.AreEqual(new[] { (2, 75), (3, 25) }, InnerAbility.Slots(kind, PotentialGrade.Rare)!.GroupBy(s => s.Value).Select(g => (g.Key, g.Sum(s => s.Pct))).ToArray());
            CollectionAssert.AreEqual(new[] { (9, 40), (10, 60) }, InnerAbility.Slots(kind, PotentialGrade.Legendary)!.GroupBy(s => s.Value).Select(g => (g.Key, g.Sum(s => s.Pct))).ToArray());
        }
        // Max HP: Rare 75..150 in 15s, Legendary 525..600; Max HP %: Unique 5..10, Legendary 15..20 and none below.
        CollectionAssert.AreEqual(new[] { 75, 90, 105, 120, 135, 150 }, InnerAbility.Slots(AbilityKind.MaxHp, PotentialGrade.Rare)!.Select(s => s.Value).ToArray());
        CollectionAssert.AreEqual(new[] { 525, 540, 555, 570, 585, 600 }, InnerAbility.Slots(AbilityKind.MaxMp, PotentialGrade.Legendary)!.Select(s => s.Value).ToArray());
        Assert.IsNull(InnerAbility.Slots(AbilityKind.MaxHpPct, PotentialGrade.Epic));
        CollectionAssert.AreEqual(new[] { 5, 6, 7, 8, 9, 10 }, InnerAbility.Slots(AbilityKind.MaxMpPct, PotentialGrade.Unique)!.Select(s => s.Value).ToArray());
        // The pool of each grade: no Meso or Drop Rate (not in the enum), nothing of the later tickets.
        CollectionAssert.Contains(InnerAbility.Pool(PotentialGrade.Legendary), AbilityKind.AttackSpeed);
        Assert.IsFalse(InnerAbility.Pool(PotentialGrade.Rare).Contains(AbilityKind.AttackSpeed));
        Assert.AreEqual(4 + 12 + 1 + 2 + 1 + 2 + 4, InnerAbility.Pool(PotentialGrade.Rare).Length, "Rare: 4 single, 12 pairs, All Stats, Max HP / MP, Buff Duration, normal / Abnormal Status damage, 4 AP conversions");
    }

    // A hundred thousand draws of a line's word at each grade, fixed seed: every word's share is its wiki chance among the words in the table
    // (the words that are not there are left out of the sum), within four standard errors.
    [TestMethod]
    public void DrawKind_FollowsTheWikiChances()
    {
        var rng = new Random(20261212);
        const int n = 100_000;
        foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
        {
            var pool = InnerAbility.Pool(grade);
            double total = pool.Sum(k => InnerAbility.Weight(k, grade));
            var counts = pool.ToDictionary(k => k, _ => 0);
            for (int i = 0; i < n; i++) counts[InnerAbility.DrawKind(grade, new HashSet<AbilityKind>(), rng)]++;
            foreach (var kind in pool)
            {
                double p = InnerAbility.Weight(kind, grade) / total;
                double sigma = Math.Sqrt(p * (1 - p) / n);
                Assert.IsTrue(Math.Abs(counts[kind] / (double)n - p) < 4 * sigma + 1e-4, $"{grade} {kind}: {counts[kind] / (double)n:P3} (wiki {p:P3})");
            }
        }
    }

    // The same for the numbers: each number's share is the sum of its slots' chances, and nothing else is drawn.
    [TestMethod]
    public void DrawValue_FollowsTheWikiChances_AndOnlyTheListedNumbers()
    {
        var rng = new Random(20261213);
        const int n = 50_000;
        foreach (var kind in Enum.GetValues<AbilityKind>())
            foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
            {
                var slots = InnerAbility.Slots(kind, grade);
                if (slots == null) continue;
                Assert.AreEqual(100, slots.Sum(s => s.Pct), $"{kind} {grade}");
                var want = slots.GroupBy(s => s.Value).ToDictionary(g => g.Key, g => g.Sum(s => s.Pct) / 100.0);
                var counts = want.Keys.ToDictionary(v => v, _ => 0);
                for (int i = 0; i < n; i++) counts[InnerAbility.DrawValue(kind, grade, rng)]++; // a number that is not listed throws here
                foreach (var (value, p) in want)
                    Assert.IsTrue(Math.Abs(counts[value] / (double)n - p) < 4 * Math.Sqrt(p * (1 - p) / n) + 1e-4, $"{kind} {grade} {value}: {counts[value] / (double)n:P2} (wiki {p:P0})");
            }
    }

    // A word that is in `used` (the other lines of the reroll) is never drawn.
    [TestMethod]
    public void DrawKind_NeverReturnsAUsedWord()
    {
        var rng = new Random(5);
        var used = new HashSet<AbilityKind> { AbilityKind.Str, AbilityKind.Dex, AbilityKind.Int };
        for (int i = 0; i < 5000; i++) CollectionAssert.DoesNotContain(used.ToList(), InnerAbility.DrawKind(PotentialGrade.Rare, used, rng));
    }

    // The new words through the one aggregator: the panel rows and the numbers the fight reads.
    [TestMethod]
    public void NewWords_ReachThePanelRows()
    {
        var basis = new[]
        {
            new StatModifier(StatKey.MAX_HP, StatValueType.FLAT, 1000, StatSource.Base),
            new StatModifier(StatKey.MAX_MP, StatValueType.FLAT, 2000, StatSource.Base),
            new StatModifier(StatKey.STR, StatValueType.FLAT, 4, StatSource.Base),
            new StatModifier(StatKey.DEX, StatValueType.FLAT, 4, StatSource.Base),
            new StatModifier(StatKey.LUK, StatValueType.FLAT, 4, StatSource.Base),
            new StatModifier(StatKey.ATT, StatValueType.FLAT, 50, StatSource.Base),
            new StatModifier(StatKey.ATTACK_SPEED, StatValueType.FLAT, 4, StatSource.Base),
        };
        var bare = StatAggregator.Aggregate(basis);
        CharaSlot Lines(params AbilityLine[] lines) => new() { AbilityLines = lines.ToList() };
        double Row(CharaSlot chara, int row) => StatDisplay.Number(StatAggregator.Aggregate(basis.Concat(InnerAbility.Modifiers(chara))), row);
        double Bare(int row) => StatDisplay.Number(bare, row);
        var g = PotentialGrade.Legendary;
        Assert.AreEqual(Bare(0) + 540, Row(Lines(L(AbilityKind.MaxHp, 540, g)), 0), "Max HP fixed");
        Assert.AreEqual(Bare(1) + 600, Row(Lines(L(AbilityKind.MaxMp, 600, g)), 1), "Max MP fixed");
        Assert.AreEqual(Bare(0) + 150, Row(Lines(L(AbilityKind.MaxHpPct, 15, g)), 0), "Max HP 15% of 1000");
        Assert.AreEqual(Bare(1) + 400, Row(Lines(L(AbilityKind.MaxMpPct, 20, g)), 1), "Max MP 20% of 2000");
        Assert.AreEqual(Bare(2) + 40, Row(Lines(L(AbilityKind.Str, 40, g)), 2), "STR");
        Assert.AreEqual(Bare(3) + 36, Row(Lines(L(AbilityKind.Dex, 36, g)), 3), "DEX");
        Assert.AreEqual(Bare(5) + 35, Row(Lines(L(AbilityKind.Luk, 35, g)), 5), "LUK");
        var pair = Lines(L(AbilityKind.StrLuk, 38, g)); // STR +38, LUK +19
        Assert.AreEqual(Bare(2) + 38, Row(pair, 2), "the pair's main stat");
        Assert.AreEqual(Bare(5) + 19, Row(pair, 5), "the pair's second stat");
        Assert.AreEqual(Bare(12) + 30, Row(Lines(L(AbilityKind.Att, 30, g)), 12), "ATT");
        Assert.AreEqual(Bare(11) + 10, Row(Lines(L(AbilityKind.NormalDamage, 10, g)), 11), "normal monster damage");
        Assert.AreEqual(Bare(20) + 9, Row(Lines(L(AbilityKind.StatusDamage, 9, g)), 20), "Abnormal Status damage");
        Assert.AreEqual(Bare(33) + 1, Row(Lines(L(AbilityKind.AttackSpeed, 1, g)), 33), "Attack Speed +1 stage");
        var fast = StatAggregator.Aggregate(basis.Concat(InnerAbility.Modifiers(Lines(L(AbilityKind.AttackSpeed, 1, g)))));
        Assert.IsTrue(StatTables.DelayScale(fast.Value(StatKey.ATTACK_SPEED)) < StatTables.DelayScale(bare.Value(StatKey.ATTACK_SPEED)), "a faster swing");
        Assert.AreEqual(1.0 + 10 / 100.0, DamageChain.DamageMultiplier(StatAggregator.Aggregate(basis.Concat(InnerAbility.Modifiers(Lines(L(AbilityKind.NormalDamage, 10, g))))), boss: false), 1e-9, "normal monster damage reaches the damage chain");
    }
    // T-20261210111043, ATT / Magic ATT +1 every X levels: Legendary only, X is 16 / 14 / 12 / 10 at 20 / 40 / 30 / 10 percent, and the record is floor(level / X) in FINAL_FLAT.
    [TestMethod]
    public void EveryXLevels_TheNumbersAndTheChances()
    {
        foreach (var kind in new[] { AbilityKind.AttLevel, AbilityKind.MattLevel })
        {
            CollectionAssert.AreEqual(new[] { (16, 20), (14, 40), (12, 30), (10, 10) }, InnerAbility.Slots(kind, PotentialGrade.Legendary));
            Assert.AreEqual(2.3127, InnerAbility.Weight(kind, PotentialGrade.Legendary));
            foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique })
            {
                Assert.IsNull(InnerAbility.Slots(kind, grade), grade.ToString());
                CollectionAssert.DoesNotContain(InnerAbility.Pool(grade), kind);
            }
            CollectionAssert.Contains(InnerAbility.Pool(PotentialGrade.Legendary), kind);
        }
        foreach (var kind in new[] { AbilityKind.PassiveLevel, AbilityKind.MultiTarget })
        {
            CollectionAssert.AreEqual(new[] { (1, 100) }, InnerAbility.Slots(kind, PotentialGrade.Legendary));
            Assert.AreEqual(0.7401, InnerAbility.Weight(kind, PotentialGrade.Legendary));
            Assert.AreEqual(0.0, InnerAbility.Weight(kind, PotentialGrade.Unique));
        }
    }

    [TestMethod]
    public void EveryXLevels_GivesFloorLevelOverX_AndAFollowsTheLevel()
    {
        foreach (var (x, level, want) in new[] { (16, 200, 12), (14, 200, 14), (12, 200, 16), (10, 200, 20), (16, 15, 0), (16, 16, 1), (10, 99, 9), (10, 100, 10) })
        {
            var chara = new CharaSlot { Level = level, AbilityLines = new List<AbilityLine> { L(AbilityKind.AttLevel, x, PotentialGrade.Legendary), L(AbilityKind.MattLevel, x, PotentialGrade.Legendary) } };
            var mods = InnerAbility.Modifiers(chara).ToList();
            CollectionAssert.AreEqual(new[] { StatKey.ATT, StatKey.MATT }, mods.Select(m => m.Key).ToArray());
            Assert.IsTrue(mods.All(m => m.Type == StatValueType.FINAL_FLAT && m.Value == want && m.Source == StatSource.InnerAbility), $"X {x} at level {level}");
        }
        // The records are worked out from the character's level each time: the same lines at the next level give the next number.
        var hero = new CharaSlot { Level = 159, AbilityLines = new List<AbilityLine> { L(AbilityKind.AttLevel, 16, PotentialGrade.Legendary) } };
        Assert.AreEqual(9, InnerAbility.Modifiers(hero).Single().Value);
        hero.Level = 160;
        Assert.AreEqual(10, InnerAbility.Modifiers(hero).Single().Value);
    }

    // T-20261210111044, the four AP conversions: the chances are the wiki's, the numbers are 2 2 3 / 4 5 5 / 7 7 8 / 9 10 10 percent, and the record is floor((stat - 4) x percent / 100) on the second stat (FINAL_FLAT).
    [TestMethod]
    public void ApConversion_TheNumbersAndTheChances()
    {
        foreach (var kind in new[] { AbilityKind.ApStrDex, AbilityKind.ApDexStr, AbilityKind.ApIntLuk, AbilityKind.ApLukDex })
        {
            Assert.AreEqual(2.5952, InnerAbility.Weight(kind, PotentialGrade.Rare));
            Assert.AreEqual(2.3127, InnerAbility.Weight(kind, PotentialGrade.Legendary));
            CollectionAssert.AreEqual(new[] { (9, 40), (10, 35), (10, 25) }, InnerAbility.Slots(kind, PotentialGrade.Legendary));
            CollectionAssert.AreEqual(new[] { (2, 40), (2, 35), (3, 25) }, InnerAbility.Slots(kind, PotentialGrade.Rare));
        }
    }

    // INT to LUK 5 percent on a mage with 1004 INT: LUK +floor(1000 x 5 / 100) = 50; the other three words give 0 (the mage has 4 in every other stat) and no error.
    [TestMethod]
    public void ApConversion_IntToLuk_GivesFloorOfTheAp_TheOtherThreeGiveZero()
    {
        var chara = new CharaSlot { Int = 1004, Luk = 4, AbilityLines = new List<AbilityLine> { L(AbilityKind.ApIntLuk, 5, PotentialGrade.Legendary) } };
        var mod = InnerAbility.Modifiers(chara).Single();
        Assert.AreEqual((StatKey.LUK, StatValueType.FINAL_FLAT, 50.0), (mod.Key, mod.Type, (double)mod.Value));
        chara.Int = 1003; // 999 x 5 / 100 = 49.95
        Assert.AreEqual(49, InnerAbility.Modifiers(chara).Single().Value);
        foreach (var kind in new[] { AbilityKind.ApStrDex, AbilityKind.ApDexStr, AbilityKind.ApLukDex })
        {
            chara.AbilityLines = new List<AbilityLine> { L(kind, 10, PotentialGrade.Legendary) };
            var none = StatAggregator.Aggregate(InnerAbility.Modifiers(chara));
            foreach (var key in new[] { StatKey.STR, StatKey.DEX, StatKey.INT, StatKey.LUK })
                Assert.AreEqual(0, none.FinalFlat(key), kind + " " + key);
        }
        chara.Str = 1004; // STR to DEX does have a number once there is AP on STR
        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.ApStrDex, 10, PotentialGrade.Legendary) };
        Assert.AreEqual(100, StatAggregator.Aggregate(InnerAbility.Modifiers(chara)).FinalFlat(StatKey.DEX));
    }

    // Honor EXP picked up: added to the save; an old save with no Honor starts from the default.
    [TestMethod]
    public void AddHonor_AddsToTheSave_AnOldSaveStartsFromTheDefault()
    {
        var chara = new CharaSlot { Honor = 100 };
        InnerAbility.AddHonor(chara, 150);
        Assert.AreEqual(250, chara.Honor);
        var old = new CharaSlot();
        InnerAbility.AddHonor(old, 10);
        Assert.AreEqual(InnerAbility.StartHonor + 10, old.Honor);
    }

    // Passive Skills +Level and multi-target +1 give no stat record: the game reads them with Total.
    [TestMethod]
    public void PassiveLevelAndMultiTarget_GiveNoRecord_AndTotalReadsThem()
    {
        var chara = new CharaSlot { Level = 200, AbilityLines = new List<AbilityLine> { L(AbilityKind.PassiveLevel, 1, PotentialGrade.Legendary), L(AbilityKind.Boss, 18, PotentialGrade.Legendary) } };
        CollectionAssert.AreEqual(new[] { StatKey.BOSS_PCT }, InnerAbility.Modifiers(chara).Select(m => m.Key).ToArray());
        Assert.AreEqual(1, InnerAbility.Total(chara, AbilityKind.PassiveLevel));
        Assert.AreEqual(0, InnerAbility.Total(chara, AbilityKind.MultiTarget));
        Assert.AreEqual(0, InnerAbility.Total(new CharaSlot(), AbilityKind.PassiveLevel), "an old save");
    }
}
