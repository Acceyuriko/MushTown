using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison hyper skills (T-20261201155217): nine hyper passives that change the numbers of Poison Mist, Flame Sweep and Mist Eruption through the Build's passive block (HyperPassive, SkillBoost: no skill id
// branch in the boosted skills), and Epic Adventure (a timed self buff). Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private static Build Boosted(int skill, string field, int value, Build? build = null) => (build ?? Mage).WithPassive(SkillBoost.Of(skill, field), value);

    // The nine passives as 212.img writes them: one level, one common number each.
    private static Dictionary<int, WzSkillData> HyperTable()
    {
        var table = new Dictionary<int, WzSkillData>();
        foreach (var (id, field, value) in new[]
        {
            (WzSkillData.PoisonMistReinforce, "damR", "20"), (WzSkillData.PoisonMistAftermath, "dotTime", "6"), (WzSkillData.PoisonMistCripple, "dot", "20"),
            (WzSkillData.FlameSweepReinforce, "damR", "10"), (WzSkillData.FlameSweepCripple, "dot", "20"), (WzSkillData.FlameSweepExtraStrike, "attackCount", "1"),
            (WzSkillData.MistEruptionReinforce, "damR", "10"), (WzSkillData.MistEruptionGuardbreaker, "ignoreMobpdpR", "20"), (WzSkillData.MistEruptionCooldownCutter, "coolTimeR", "50"),
        })
        {
            var data = new WzSkillData { SkillId = id, MaxLevel = 1, Kind = WzSkillData.KindPassive };
            data.Common[field] = SkillFormula.Levels(value, 1);
            table[id] = data;
        }
        return table;
    }

    // Each hyper passive puts its WZ number in the Build as the boost of the skill it works on, and only that: the nine numbers are the whole list.
    [TestMethod]
    public void HyperPassives_PutTheirWzNumberAsABoostOfTheirSkill()
    {
        var passives = SkillPassives.For(StatTables.FirePoisonMage, HyperTable());
        var expected = new (int skill, string field, int value)[]
        {
            (WzSkillData.PoisonMist, SkillBoost.DamR, 20), (WzSkillData.PoisonMist, SkillBoost.DotTime, 6), (WzSkillData.PoisonMist, SkillBoost.Dot, 20),
            (WzSkillData.FlameSweep, SkillBoost.DamR, 10), (WzSkillData.FlameSweep, SkillBoost.Dot, 20), (WzSkillData.FlameSweep, SkillBoost.AttackCount, 1),
            (WzSkillData.MistEruption, SkillBoost.DamR, 10), (WzSkillData.MistEruption, SkillBoost.IgnoreMobpdpR, 20), (WzSkillData.MistEruption, SkillBoost.CoolTimeR, 50),
        };
        Assert.AreEqual(expected.Length, passives.Items.Count);
        foreach (var (skill, field, value) in expected) Assert.AreEqual(value, passives.Get(SkillBoost.Of(skill, field)), $"{skill} {field}");
    }

    // The twelve hyper skills are the last ones of page IV (page index 3), after the 4th job skills: nine passives, Epic Adventure (T-20261201155217), then Megiddo Flame and Inferno Aura (T-20261201155218). A page is the registry's answer (JobSkills.Pages).
    [TestMethod]
    public void PageIV_EndsWithTheTwelveHyperSkills()
    {
        var page = JobSkills.Pages(StatTables.FirePoisonMage)[3];
        CollectionAssert.AreEqual(new[]
        {
            WzSkillData.PoisonMistReinforce, WzSkillData.PoisonMistAftermath, WzSkillData.PoisonMistCripple,
            WzSkillData.FlameSweepReinforce, WzSkillData.FlameSweepCripple, WzSkillData.FlameSweepExtraStrike,
            WzSkillData.MistEruptionReinforce, WzSkillData.MistEruptionGuardbreaker, WzSkillData.MistEruptionCooldownCutter,
            WzSkillData.EpicAdventure, WzSkillData.MegiddoFlame, WzSkillData.InfernoAura,
        }, page.TakeLast(12).ToArray());
        Assert.AreEqual(5, JobSkills.Pages(StatTables.FirePoisonMage).Length); // no hyper page
        foreach (int id in page) Assert.IsTrue(JobSkills.Has(StatTables.FirePoisonMage, id));
    }

    // Poison Mist's cast hit and its first poison tick: (cast damage, tick damage).
    private static (long cast, long tick) MistRun(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Mist, 270);
        var hits = ZoneRun(world, 3000);
        return (hits.First(h => !h.Dot).Damage, hits.First(h => h.Dot).Damage);
    }

    // Flame Sweep's hits and its first burn tick: (the segments' damage, the first tick's damage, the number of segments).
    private static (long cast, long tick, int segments) SweepRun(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Sweep, 200);
        var cast = Ticks(world, 500);
        var tick = Ticks(world, 1000).First(h => h.Dot);
        return (cast.Sum(h => h.Damage), tick.Damage, cast.Count);
    }

    // Mist Eruption's hits on the mob in the mist it blows up.
    private static List<MobWorld.Hit> EruptionRun(Build build, WzSkillData? data = null)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(data ?? MistEruptionData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Mist, 270);
        ZoneRun(world, 800);
        world.SkillStrike(7, 0, 100, true, new Random(2), build, Eruption, 125);
        return Ticks(world, 520).Where(h => h.Skill == Eruption && !h.Dot).ToList();
    }

    private static double Ratio(long boosted, long plain) => (double)boosted / plain;

    // Poison Mist - Reinforce: damR 20 is damage % in the damage bucket (added to the other damage %, not a final damage): the cast hit and every poison tick do 1.20 times the damage of the same cast without it.
    [TestMethod]
    public void PoisonMistReinforce_AddsTwentyPercentDamage_ToTheHitAndTheTicks()
    {
        var plain = MistRun(Mage);
        var boosted = MistRun(Boosted(Mist, SkillBoost.DamR, 20));
        Assert.AreEqual(1.20, Ratio(boosted.cast, plain.cast), 0.001);
        Assert.AreEqual(1.20, Ratio(boosted.tick, plain.tick), 0.001);
        Assert.AreEqual(plain, MistRun(Boosted(Sweep, SkillBoost.DamR, 20))); // the boost of another skill changes nothing here
    }

    // The damage % is one bucket: the boost adds to the build's own damage %. With 100% already on the panel (a bucket of 2.00) damR 10 makes it 2.10 (1.05 times; a final damage would be 1.10 times).
    [TestMethod]
    public void HyperDamR_IsAddedToTheDamageBucket_NotMultiplied()
    {
        var panel = Mage with { DmgPct = 100 };
        Assert.AreEqual(1.05, Ratio(SweepRun(Boosted(Sweep, SkillBoost.DamR, 10, panel)).cast, SweepRun(panel).cast), 0.001);
    }

    // Poison Mist - Aftermath: dotTime 6 adds 6 seconds to the DoT of the cast (6 s at max level becomes 12 s); Burning Magic's percent works on the sum.
    [TestMethod]
    public void PoisonMistAftermath_AddsSixSeconds_ToTheDot()
    {
        long Ms(Build build) => MobWorld.MakeDot(MistData(), AttackElement.Poison, build, new Random(1), 7, 0, 0, 100)!.MsLeft;
        Assert.AreEqual(6000, Ms(Mage));
        Assert.AreEqual(12000, Ms(Boosted(Mist, SkillBoost.DotTime, 6)));
        Assert.AreEqual(18000, Ms(Boosted(Mist, SkillBoost.DotTime, 6, Mage with { DotTimePct = 50 })));
        Assert.AreEqual(6000, Ms(Boosted(Sweep, SkillBoost.DotTime, 6))); // another skill's boost
    }

    // Poison Mist - Cripple: dot 20 adds 20 percent points to the DoT percent of the cast (240 becomes 260); it comes after Mist Eruption's passive (300 becomes 320).
    [TestMethod]
    public void PoisonMistCripple_AddsTwentyPoints_ToTheDotPercent()
    {
        int Pct(Build build) => MobWorld.MakeDot(MistData(), AttackElement.Poison, build, new Random(1), 7, 0, 0, 100)!.Pct;
        Assert.AreEqual(240, Pct(Mage));
        Assert.AreEqual(260, Pct(Boosted(Mist, SkillBoost.Dot, 20)));
        Assert.AreEqual(300, Pct(Mage.WithPassive(MistEruption.PoisonMistDot, 300)));
        Assert.AreEqual(320, Pct(Boosted(Mist, SkillBoost.Dot, 20, Mage.WithPassive(MistEruption.PoisonMistDot, 300))));
        var plain = MistRun(Mage);
        Assert.AreEqual(260.0 / 240.0, Ratio(MistRun(Boosted(Mist, SkillBoost.Dot, 20)).tick, plain.tick), 0.001); // the tick follows the percent
        Assert.AreEqual(plain.cast, MistRun(Boosted(Mist, SkillBoost.Dot, 20)).cast); // the cast hit does not
    }

    // Flame Sweep - Reinforce: damR 10 on the 7 segments and on the burn ticks.
    [TestMethod]
    public void FlameSweepReinforce_AddsTenPercentDamage_ToTheSegmentsAndTheBurn()
    {
        var plain = SweepRun(Mage);
        var boosted = SweepRun(Boosted(Sweep, SkillBoost.DamR, 10));
        Assert.AreEqual(1.10, Ratio(boosted.cast, plain.cast), 0.001);
        Assert.AreEqual(1.10, Ratio(boosted.tick, plain.tick), 0.001);
        Assert.AreEqual(plain, SweepRun(Boosted(Mist, SkillBoost.DamR, 10)));
    }

    // Flame Sweep - Cripple: dot 20 makes the burn 260% instead of 240% (a tick is 260/240 of the plain tick); the segments do not change.
    [TestMethod]
    public void FlameSweepCripple_AddsTwentyPoints_ToTheBurn()
    {
        var plain = SweepRun(Mage);
        var boosted = SweepRun(Boosted(Sweep, SkillBoost.Dot, 20));
        Assert.AreEqual(plain.cast, boosted.cast);
        Assert.AreEqual(260.0 / 240.0, Ratio(boosted.tick, plain.tick), 0.001); // the test data's dot is 120 + 4 x 30 = 240 (level 30)
    }

    // Flame Sweep - Extra Strike: attackCount 1 makes 8 segments instead of 7.
    [TestMethod]
    public void FlameSweepExtraStrike_AddsOneSegment()
    {
        Assert.AreEqual(7, SweepRun(Mage).segments);
        Assert.AreEqual(8, SweepRun(Boosted(Sweep, SkillBoost.AttackCount, 1)).segments);
        Assert.AreEqual(7, SweepRun(Boosted(Eruption, SkillBoost.AttackCount, 1)).segments);
    }

    // Mist Eruption - Reinforce: damR 10 on its 10 segments.
    [TestMethod]
    public void MistEruptionReinforce_AddsTenPercentDamage()
    {
        var plain = EruptionRun(Mage);
        var boosted = EruptionRun(Boosted(Eruption, SkillBoost.DamR, 10));
        Assert.AreEqual(10, plain.Count);
        Assert.AreEqual(10, boosted.Count);
        Assert.AreEqual(1.10, Ratio(boosted.Sum(h => h.Damage), plain.Sum(h => h.Damage)), 0.001);
    }

    // Mist Eruption - Guardbreaker: ignoreMobpdpR 20 is its own factor beside the skill's own 40 (the user's rule, 2026-12-04: DEF ignored from different sources multiplies, it was a sum before): the same damage as a skill that
    // ignores 1 - 0.6 x 0.8 = 52 itself (it was 60).
    [TestMethod]
    public void MistEruptionGuardbreaker_IsItsOwnFactorBesideTheSkillsOwnDefenseIgnored()
    {
        var own60 = MistEruptionData();
        own60.Common["ignoreMobpdpR"] = SkillFormula.Levels("52", 30);
        var plain = EruptionRun(Mage);
        var boosted = EruptionRun(Boosted(Eruption, SkillBoost.IgnoreMobpdpR, 20));
        CollectionAssert.AreEqual(EruptionRun(Mage, own60).Select(h => h.Damage).ToList(), boosted.Select(h => h.Damage).ToList());
        Assert.IsTrue(boosted.Sum(h => h.Damage) > plain.Sum(h => h.Damage));
    }

    // Mist Eruption - Cooldown Cutter: coolTimeR 50 cuts the cooldown by half (10 s becomes 5 s); the cast starts the cooldown it has, and a boost of another skill does not cut it.
    [TestMethod]
    public void MistEruptionCooldownCutter_HalvesTheCooldown()
    {
        var wz = MistEruptionData();
        var cutter = SkillPassives.For(StatTables.FirePoisonMage, HyperTable());
        Assert.AreEqual(10000f, SkillCost.CooldownMs(wz, 30));
        Assert.AreEqual(5000f, SkillCost.CooldownMs(wz, 30, cutter));
        Assert.AreEqual(10000f, SkillCost.CooldownMs(wz, 30, default(PassiveValues).With(SkillBoost.Of(Sweep, SkillBoost.CoolTimeR), 50)));
        var chara = new CharaSlot { Level = 200, Mp = 1000 };
        var cooldowns = new Dictionary<int, float>();
        Assert.IsTrue(new SkillCost().Pay(chara, wz, 30, cooldowns, passives: cutter));
        Assert.AreEqual(5000f, cooldowns[Eruption]);
        Assert.IsFalse(new SkillCost().Pay(chara, wz, 30, cooldowns, passives: cutter)); // cooling
    }

    // A boost of one skill changes no other skill: Mist Eruption hits the same with every boost of Flame Sweep and Poison Mist in the Build.
    [TestMethod]
    public void Boosts_OfOtherSkills_ChangeNothing()
    {
        var others = Mage;
        foreach (var (id, field, value) in new[] { (Sweep, "damR", 10), (Sweep, "attackCount", 1), (Mist, "damR", 20), (Mist, "dot", 20), (Mist, "dotTime", 6) })
            others = others.WithPassive(SkillBoost.Of(id, field), value);
        CollectionAssert.AreEqual(EruptionRun(Mage).Select(h => h.Damage).ToList(), EruptionRun(others).Select(h => h.Damage).ToList());
    }

    // Over the wire: the Build carries the boost, the server judges Flame Sweep with 8 segments.
    [TestMethod]
    public void Loopback_FlameSweepExtraStrike_ServerJudgesEightSegments()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData(attackDelayMs: 300));
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 154);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 154);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        a.SendBuild(Boosted(Sweep, SkillBoost.AttackCount, 1));
        a.SendSkillCast(Sweep, 200);
        var hits = Enumerable.Range(0, 8).Select(_ => WaitHit(a)).ToList();
        Assert.IsTrue(hits.All(h => !h.Dot && h.Skill == Sweep && h.Damage > 0));
        Assert.AreEqual(1, hits.Count(h => h.Settle));
    }

    // Epic Adventure as 212.img writes it: MP 100, 60 s, cooldown 120 s, indieDamR 10.
    private static WzSkillData EpicData()
    {
        var data = new WzSkillData { SkillId = WzSkillData.EpicAdventure, MaxLevel = 1, Kind = WzSkillData.KindBuff };
        data.Common["mpCon"] = SkillFormula.Levels("100", 1);
        data.Common["time"] = SkillFormula.Levels("60", 1);
        data.Common["cooltime"] = SkillFormula.Levels("120", 1);
        data.Common["indieDamR"] = SkillFormula.Levels("10", 1);
        return data;
    }

    // Epic Adventure: the cast pays 100 MP and starts both clocks: the buff (60 s) and the cooldown (120 s). The buff ends at 60 s, the cooldown at 120 s; it cannot be recast before.
    [TestMethod]
    public void EpicAdventure_RunsSixtySeconds_CoolsDownOneHundredTwentySeconds()
    {
        var wz = EpicData();
        var chara = new CharaSlot { Level = 200, Mp = 1000 };
        var fighter = new Fighter();
        var cost = new SkillCost();
        Assert.IsTrue(fighter.TryCastTimedBuff(cost, chara, wz, 1));
        Assert.AreEqual(900, chara.Mp);
        Assert.AreEqual((60000f, 60000f), fighter.TimedBuffs[wz.SkillId]);
        Assert.AreEqual(120000f, fighter.Cooldowns[wz.SkillId]);
        fighter.Tick(59000f);
        Assert.AreEqual(1000f, fighter.TimedBuffs[wz.SkillId].LeftMs);
        Assert.AreEqual(60000f, fighter.TimedBuffs[wz.SkillId].TotalMs);
        Assert.IsFalse(fighter.TryCastTimedBuff(cost, chara, wz, 1)); // cooling
        Assert.AreEqual(900, chara.Mp);
        fighter.Tick(1000f);
        Assert.AreEqual(0, fighter.TimedBuffs.Count); // 60 s: the buff is gone
        Assert.AreEqual(60000f, fighter.Cooldowns[wz.SkillId]);
        Assert.IsFalse(fighter.TryCastTimedBuff(cost, chara, wz, 1)); // the cooldown still runs
        fighter.Tick(60000f);
        Assert.IsTrue(fighter.TryCastTimedBuff(cost, chara, wz, 1)); // 120 s: cast again
        Assert.AreEqual(800, chara.Mp);
        fighter.Reset();
        Assert.AreEqual(0, fighter.TimedBuffs.Count);
    }

    // The buff time takes BUFF_DURATION_PCT (Buff Mastery's bufftimeR 50): 60 s x (100+50)/100 = 90 s, the buff bar's total with it. The cooldown stays 120 s.
    // Without Buff Mastery the time is the WZ 60 s. The same Fighter.TryCastTimedBuff serves every TimedBuff skill.
    [TestMethod]
    public void EpicAdventure_Duration_TakesBuffDurationBonus()
    {
        var wz = EpicData();
        long pct = StatAggregator.Aggregate(WzSkillStats.Modifiers(WzSkillTests.FourthJobPassives(), 200, 0)).IntValue(StatKey.BUFF_DURATION_PCT);
        Assert.AreEqual(50, pct);
        var without = new Fighter();
        Assert.IsTrue(without.TryCastTimedBuff(new SkillCost(), new CharaSlot { Level = 200, Mp = 1000 }, wz, 1, durationPct: 0));
        Assert.AreEqual((60000f, 60000f), without.TimedBuffs[wz.SkillId]);
        var with = new Fighter();
        Assert.IsTrue(with.TryCastTimedBuff(new SkillCost(), new CharaSlot { Level = 200, Mp = 1000 }, wz, 1, durationPct: (int)pct));
        Assert.AreEqual((90000f, 90000f), with.TimedBuffs[wz.SkillId]);
        Assert.AreEqual(120000f, with.Cooldowns[wz.SkillId]);
        with.Tick(30000f);
        Assert.AreEqual((60000f, 90000f), with.TimedBuffs[wz.SkillId]);
    }

    // Not enough MP: no buff, no cooldown.
    [TestMethod]
    public void EpicAdventure_WithoutMp_DoesNotCast()
    {
        var fighter = new Fighter();
        Assert.IsFalse(fighter.TryCastTimedBuff(new SkillCost(), new CharaSlot { Level = 200, Mp = 99 }, EpicData(), 1));
        Assert.AreEqual(0, fighter.TimedBuffs.Count);
        Assert.AreEqual(0, fighter.Cooldowns.Count);
    }

    // Epic Adventure's indieDamR is damage % while the buff runs, in the damage bucket: +10 on DAMAGE_PCT and nothing on the final damage. It is gone with the buff.
    [TestMethod]
    public void EpicAdventure_GivesTenDamagePercent_NotFinalDamage()
    {
        var table = new Dictionary<int, WzSkillData> { [WzSkillData.EpicAdventure] = EpicData() };
        var none = StatAggregator.Aggregate(WzSkillStats.TimedBuffs(Array.Empty<int>(), table));
        var running = StatAggregator.Aggregate(WzSkillStats.TimedBuffs(new[] { WzSkillData.EpicAdventure }, table));
        Assert.AreEqual(0, none.IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(10, running.IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(none.Value(StatKey.FINAL_DAMAGE_PCT), running.Value(StatKey.FINAL_DAMAGE_PCT));
        var mod = WzSkillStats.TimedBuffs(new[] { WzSkillData.EpicAdventure }, table).Single();
        Assert.AreEqual((StatKey.DAMAGE_PCT, StatValueType.FLAT, StatSource.Buff), (mod.Key, mod.Type, mod.Source));
    }
}
