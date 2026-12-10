using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison 5th job C12 (T-20261201165246): the skill-level bonus (Decent Combat Orders, 400001004, a passive) and the "over max level" numbers.
// Shares the helpers of FirePoisonCombatTests (Mage, TempAssets, World, MistData, Ticks).
public partial class FirePoisonCombatTests
{
    private const int Dco = WzSkillData.DecentCombatOrders;

    // A 4th-job skill as the exporter now writes it: its common formulas filled to MaxLevel + 2 (32), with the combatOrders flag.
    private static WzSkillData OrdersSkill(int id, string damage, string? dot = null, string time = "1")
    {
        var data = new WzSkillData { SkillId = id, MaxLevel = 30, Kind = WzSkillData.KindActive, CombatOrders = true };
        data.Common["damage"] = SkillFormula.Levels(damage, 32);
        data.Common["dot"] = SkillFormula.Levels(dot ?? "1", 32);
        data.Common["time"] = SkillFormula.Levels(time, 32);
        data.Common["attackCount"] = SkillFormula.Levels("1", 32);
        data.Common["mobCount"] = SkillFormula.Levels("1", 32);
        return data;
    }

    // A passive at its max level, with its common formulas filled to MaxLevel + 2 (the exporter's extra levels).
    private static WzSkillData Passive(int id, int maxLevel, params (string Field, string Formula)[] fields)
    {
        var data = new WzSkillData
        {
            SkillId = id,
            MaxLevel = maxLevel,
            Kind = WzSkillData.KindPassive,
            CombatOrders = true,
            Name = id switch
            {
                WzSkillData.Infinity => "Infinity",
                WzSkillData.ArcaneAim => "Arcane Aim",
                WzSkillData.BuffMastery => "Buff Mastery",
                WzSkillData.MeteorPassive => "Meteor Shower's passive",
                _ => "Mist Eruption",
            },
        };
        foreach (var (field, formula) in fields) data.Common[field] = SkillFormula.Levels(formula, maxLevel + 2);
        return data;
    }

    // The Build as the client makes it while the DCO node has a level: the +1 is in the passives.
    private static Build WithOrders(Build build) => build.WithPassive(WzSkillData.CombatOrdersBonusKey, 1);

    // Three different kinds of 4th-job skill (an active with a DoT, an active, the Meteor Shower active): at level 31 the WZ formula's number, not the
    // level-30 one; the DoT percent grows too. With no bonus the numbers are exactly what they were (MaxLevel).
    [TestMethod]
    public void CombatOrders_ActiveSkillsUseTheLevel31Formula()
    {
        var sweep = OrdersSkill(2121006, "140+2*x", dot: "120+4*x");
        var mist = OrdersSkill(2121003, "95+x");
        var meteor = OrdersSkill(2121007, "225+3*x");
        var without = Mage;
        var with = WithOrders(Mage);
        foreach (var skill in new[] { sweep, mist, meteor })
        {
            Assert.AreEqual(30, skill.LevelIn(without), $"{skill.SkillId} level without the bonus");
            Assert.AreEqual(31, skill.LevelIn(with), $"{skill.SkillId} level with the bonus");
            Assert.AreEqual(skill.Value("damage", 30), skill.Value("damage", without), 1e-9);
            Assert.AreEqual(skill.Value("damage", 31), skill.Value("damage", with), 1e-9);
            Assert.AreNotEqual(skill.Value("damage", without), skill.Value("damage", with), $"{skill.SkillId} damage");
        }
        Assert.AreEqual(240.0, sweep.Value("dot", without));
        Assert.AreEqual(244.0, sweep.Value("dot", with));
        var ifrit = OrdersSkill(2121005, "90+2*x", time: "100+50*d(x/3)"); // a summon: its damage formula is read at the effective level too
        Assert.AreEqual(150.0, ifrit.Value("damage", without));
        Assert.AreEqual(152.0, ifrit.Value("damage", with));
    }

    // Only a skill whose WZ node has combatOrders takes the bonus: Fervent Drain (none) and a V skill (its node's level) never do; a skill with no
    // flag keeps its MaxLevel numbers even when the bonus is in the Build (the other read paths do not change).
    [TestMethod]
    public void CombatOrders_OnlyTheFlaggedSkillsTakeIt()
    {
        var drain = new WzSkillData { SkillId = 2120014, MaxLevel = 1, Kind = WzSkillData.KindPassive };
        Assert.AreEqual(1, drain.LevelIn(WithOrders(Mage)));
        var v = new WzSkillData { SkillId = WzSkillData.SharpEyes, MaxLevel = 30, Kind = WzSkillData.KindPassive, VSkill = true };
        var vBuild = WithOrders(Mage).WithPassive(WzSkillData.LevelKey(WzSkillData.SharpEyes), 10);
        Assert.AreEqual(10, v.LevelIn(vBuild));
        var flagged = OrdersSkill(2121005, "150");
        Assert.AreEqual(30, flagged.LevelIn(Mage));
        Assert.AreEqual(31, flagged.LevelIn(WithOrders(Mage)));
    }

    // T-20261210111043: the Inner Ability's Passive Skills +Level (the Build's PassiveLevelKey) raises a PASSIVE 4th job skill (Infinity, Buff Mastery) and no active one (Ifrit, Flame Sweep); Decent Combat Orders'
    // +1 raises both, and the two add on a passive (2 levels). LevelAt (the stats, the casts, the skill window) and LevelIn (the Build, the server) say the same.
    [TestMethod]
    public void PassiveLevelWord_RaisesOnlyAPassive_AndAddsToDecentCombatOrders()
    {
        var passive = Passive(WzSkillData.BuffMastery, 10, ("madX", "30+3*x"));
        var active = OrdersSkill(2121005, "150");
        foreach (var (orders, word, passiveLevel, activeLevel) in new[] { (0, 0, 10, 30), (1, 0, 11, 31), (0, 1, 11, 30), (1, 1, 12, 31) })
        {
            var build = Mage.WithPassive(WzSkillData.CombatOrdersBonusKey, orders).WithPassive(WzSkillData.PassiveLevelKey, word);
            Assert.AreEqual(passiveLevel, passive.LevelIn(build), $"orders {orders}, word {word}: a passive");
            Assert.AreEqual(passiveLevel, passive.LevelAt(orders, word), $"orders {orders}, word {word}: a passive, the stats and the skill window");
            Assert.AreEqual(activeLevel, active.LevelIn(build), $"orders {orders}, word {word}: an active");
            Assert.AreEqual(activeLevel, active.LevelAt(orders, word), $"orders {orders}, word {word}: an active, the stats and the skill window");
        }
        var drain = new WzSkillData { SkillId = 2120014, MaxLevel = 1, Kind = WzSkillData.KindPassive };
        Assert.AreEqual(1, drain.LevelIn(Mage.WithPassive(WzSkillData.PassiveLevelKey, 1)), "a passive with no combatOrders flag does not change");
    }

    // The bonus is not free: it exists only while the DCO V Matrix node has a level (> 0). A node at level 0 gives no +1.
    [TestMethod]
    public void CombatOrdersBonus_OnlyWhileTheNodeHasALevel()
    {
        Assert.AreEqual(0, WzSkillData.CombatOrdersBonus(0).Length);
        var bonus = WzSkillData.CombatOrdersBonus(1);
        Assert.AreEqual(1, bonus.Length);
        Assert.AreEqual(WzSkillData.CombatOrdersBonusKey, bonus[0].Key);
        Assert.AreEqual(1, bonus[0].Value);
    }

    // The 4th-job passives read at their effective level: Arcane Aim's ignoreMobpdpR 20 -> 21, Buff Mastery's madX 30 -> 33/bufftimeR 50 -> 55/
    // stanceProp 60 -> 66, and Infinity's mdR 91 at both (its formula has no step between 30 and 31). WzSkillStats.Modifiers takes the bonus.
    [TestMethod]
    public void CombatOrders_FourthJobPassivesUseTheLevel31Number()
    {
        var skills = WzSkillTests.FourthJobPassives();
        skills[WzSkillData.Infinity] = Passive(WzSkillData.Infinity, 30, ("mdR", "7+14*d(x/5)"), ("x", "5"), ("s", "10"));
        var aim = Passive(WzSkillData.ArcaneAim, 30, ("prop", "25+5*d(x/2)"), ("x", "2+d(x/5)"), ("y", "5"), ("ignoreMobpdpR", "20"), ("time", "5"));
        aim.Common["ignoreMobpdpR"][30] = 21; // the exported level 31: 21 (the formula's step is not at 30/31)
        aim.Common["ignoreMobpdpR"][31] = 21;
        skills[WzSkillData.ArcaneAim] = aim;
        skills[WzSkillData.BuffMastery] = Passive(WzSkillData.BuffMastery, 10, ("madX", "3*x"), ("bufftimeR", "5*x"), ("stanceProp", "6*x"));

        var without = WzSkillStats.Modifiers(skills, 200, 0).ToList();
        var with = WzSkillStats.Modifiers(skills, 200, 0, 1).ToList();
        double Ied(List<StatModifier> m) => m.Single(x => x.Key == StatKey.IED_PCT).Value;
        double Buff(MushTown.Shared.StatKey key) => with.Single(x => x.Key == key && x.Label == "Buff Mastery").Value;
        Assert.AreEqual(1.0 - 20 / 100.0, Ied(without), 1e-9);
        Assert.AreEqual(1.0 - 21 / 100.0, Ied(with), 1e-9);
        Assert.AreEqual(30.0, without.Single(x => x.Key == StatKey.MATT && x.Label == "Buff Mastery").Value);
        Assert.AreEqual(33.0, Buff(StatKey.MATT));
        Assert.AreEqual(55.0, Buff(StatKey.BUFF_DURATION_PCT));
        Assert.AreEqual(66.0, Buff(StatKey.KNOCKBACK_RESISTANCE));
        Assert.AreEqual(1.0 + 91 / 100.0, without.Single(x => x.Key == StatKey.FINAL_DAMAGE_PCT && x.Label == "Infinity").Value, 1e-9);
        Assert.AreEqual(1.0 + 91 / 100.0, with.Single(x => x.Key == StatKey.FINAL_DAMAGE_PCT && x.Label == "Infinity").Value, 1e-9);
    }

    // The passives in the per-job cache read the effective level: Meteor Shower's passive chance 60 -> 62 and Mist Eruption's Poison Mist DoT 300 -> 301.
    // SkillPassives.For takes the bonus the client passes (and the cache key is the DCO node level, so a Matrix change rebuilds it).
    [TestMethod]
    public void CombatOrders_CachedPassivesUseTheLevel31Number()
    {
        var meteor = Passive(WzSkillData.MeteorPassive, 30, ("prop", "2*x"));
        var mist = Passive(WzSkillData.MistEruption, 30, ("x", "270+x"));
        var skills = new Dictionary<int, WzSkillData> { [WzSkillData.MeteorPassive] = meteor, [WzSkillData.MistEruption] = mist };
        var without = SkillPassives.For(StatTables.FirePoisonMage, skills);
        var with = SkillPassives.For(StatTables.FirePoisonMage, skills, 1);
        Assert.AreEqual(60, without.Get(MeteorPassive.Prop));
        Assert.AreEqual(62, with.Get(MeteorPassive.Prop));
        Assert.AreEqual(300, without.Get(MistEruption.PoisonMistDot));
        Assert.AreEqual(301, with.Get(MistEruption.PoisonMistDot));
    }

    // Decent Combat Orders itself: a passive owned by the job (no cast, no cost, no clock). Its +1 goes into the Build through
    // WzSkillData.CombatOrdersBonus, and only while its node has a level.
    [TestMethod]
    public void DecentCombatOrders_IsAPassiveOwnedByTheJob()
    {
        var def = SkillRegistry.Default.Find(Dco)!;
        Assert.AreEqual(SkillTraits.None, def.Traits);
        var wz = new WzSkillData { SkillId = Dco, MaxLevel = 30, Kind = WzSkillData.KindPassive, VSkill = true };
        wz.Common["asrR"] = SkillFormula.Levels("u(x/5)", 30);
        Assert.AreEqual(0, def.AlwaysOnStats(wz, 30).Count()); // its asrR is the V Matrix node's (NodePassives), not this file's
        Assert.IsTrue(JobSkills.Has(StatTables.FirePoisonMage, Dco));
        Assert.IsFalse(JobSkills.Has(999, Dco));
        Assert.IsTrue(JobSkills.Pages(StatTables.FirePoisonMage)[4].Contains(Dco));
    }

    // Ifrit's stay time reads the caster's effective level: the WZ time formula at 31, in the Build that owns Decent Combat Orders.
    [TestMethod]
    public void SummonLife_UsesTheEffectiveLevel()
    {
        var ifrit = OrdersSkill(2121005, "150", time: "100+x");
        Assert.AreEqual(130000, SummonLife.Ms(ifrit, Mage));
        Assert.AreEqual(131000, SummonLife.Ms(ifrit, WithOrders(Mage)));
    }

    // Flame Haze's slow reads the caster's effective level: WZ x = -20-x gives -50 at 30 and -51 at 31, so the mob is slowed by 51%.
    [TestMethod]
    public void CombatOrders_FlameHazeSlowUsesTheLevel31Number()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(HazeOrders());
        assets.AddWzSkill(MistData());
        var world = World(assets, 0, (200, 100));
        int uid = world.MobsOn(7).Single().Uid;
        world.SkillStrike(7, 0, 100, true, new Random(1), WithOrders(Mage), WzSkillData.FlameHaze, 203);
        Ticks(world, 914);
        Ticks(world, 1);
        Assert.AreEqual(51.0, world.StatusValue(uid, MobStatusKind.Slow));
    }

    // The cast pays the effective level too (GameCast.WzLv now returns LevelAt): Flame Haze's mpCon is 70 at level 30 and 73 at level 31, so a cast
    // while Decent Combat Orders' node has a level takes 73, the same level the tooltip shows. LevelAt(1) is the level WzLv passes in that case.
    [TestMethod]
    public void CombatOrders_CastPaysTheLevel31Mp()
    {
        var haze = HazeOrders();
        Assert.AreEqual(70.0, haze.Value("mpCon", 30));
        Assert.AreEqual(73.0, haze.Value("mpCon", 31));
        Assert.AreEqual(30, haze.LevelAt(0));
        Assert.AreEqual(31, haze.LevelAt(1));
        var at30 = new CharaSlot { Level = 200, Mp = 1000 };
        var at31 = new CharaSlot { Level = 200, Mp = 1000 };
        Assert.IsTrue(new SkillCost().Pay(at30, haze, haze.LevelAt(0), new Dictionary<int, float>()));
        Assert.IsTrue(new SkillCost().Pay(at31, haze, haze.LevelAt(1), new Dictionary<int, float>()));
        Assert.AreEqual(930, at30.Mp); // 1000 - 70
        Assert.AreEqual(927, at31.Mp); // 1000 - 73
    }

    // Flame Haze as the exporter now writes it: MaxLevel + 2 levels, the combatOrders flag, and the same numbers as FlameHazeData.
    private static WzSkillData HazeOrders()
    {
        var data = new WzSkillData { SkillId = WzSkillData.FlameHaze, MaxLevel = 30, Kind = WzSkillData.KindActive, ElemAttr = "f", AttackDelayMs = 540, CombatOrders = true };
        data.BallFrames.Add("skill/wz/2121011/ball/0.png");
        data.Common["mpCon"] = SkillFormula.Levels("25+3*u(x/2)", 32);
        data.Common["damage"] = SkillFormula.Levels("112+3*x", 32);
        data.Common["attackCount"] = SkillFormula.Levels("15", 32);
        data.Common["range"] = SkillFormula.Levels("450", 32);
        data.Common["prop"] = SkillFormula.Levels("100", 32);
        data.Common["dot"] = SkillFormula.Levels("110+3*x", 32);
        data.Common["dotInterval"] = SkillFormula.Levels("1", 32);
        data.Common["dotTime"] = SkillFormula.Levels("30", 32);
        data.Common["time"] = SkillFormula.Levels("30", 32);
        data.Common["x"] = SkillFormula.Levels("-20-x", 32);
        data.Common["cooltime"] = SkillFormula.Levels("20-d(x/3)", 32);
        return data;
    }
}
