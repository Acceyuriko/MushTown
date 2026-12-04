using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// C7 (T-20261201163911): the five common-node V skills every mage has. Each stands at its node's level; the numbers are read from WZ (Skill/40000.img). Decent Advanced Blessing's stats stay in the C6 node passives
// (VMatrixData.NodePassives, its own test), so its skill body adds none. The formulas are copied from WZ and String.wz h. The user made Decent Sharp Eyes and Decent Hyper Body always-on passives (2026-12-05, C7
// acceptance): they add their numbers with no cast.
[TestClass]
public class C7CommonVSkillsTests
{
    private static readonly int[] Levels = { 1, 15, 30 };

    private static WzSkillData V(int id, int kind, bool notIncBuffDuration, params (string Field, string Formula)[] common)
    {
        var wz = new WzSkillData { SkillId = id, MaxLevel = 30, Kind = kind, VSkill = true, NotIncBuffDuration = notIncBuffDuration };
        foreach (var (field, formula) in common) wz.Common[field] = SkillFormula.Levels(formula, wz.MaxLevel);
        return wz;
    }

    private static CharaSlot Rich() => new() { Level = 200, Mp = 1000, Hp = 1000 };

    private static WzSkillData SharpEyes() => V(WzSkillData.SharpEyes, WzSkillData.KindPassive, false,
        ("x", "10"), ("y", "8"), ("strX", "u(x/5)"));

    private static WzSkillData HyperBody() => V(WzSkillData.HyperBody, WzSkillData.KindPassive, false,
        ("x", "40"), ("y", "40"), ("strX", "u(x/5)"));

    private static WzSkillData Arcane() => V(WzSkillData.ArcaneOverdrive, WzSkillData.KindBuff, true,
        ("mpCon", "500"), ("cooltime", "120"), ("time", "15+d(x/2)"), ("x", "3"), ("y", "10"), ("z", "2+d(x/6)"));

    private static WzSkillData SpeedInfusion() => V(WzSkillData.SpeedInfusion, WzSkillData.KindPassive, false,
        ("boosterActionSpeed", "-1"), ("strX", "u(x/5)"));

    private static WzSkillData AdvancedBlessing() => V(WzSkillData.AdvancedBlessing, WzSkillData.KindPassive, false,
        ("padX", "20"), ("madX", "20"), ("pddX", "425"), ("mhpX", "475"), ("mmpX", "475"), ("strX", "u(x/5)"));

    // Decent Sharp Eyes: an always-on passive. Crit rate WZ x 10 and crit damage WZ y 8 at every level, as CRIT_RATE / CRIT_DAMAGE FLAT points from the skill (StatSource.Skill), with no cast.
    [TestMethod]
    public void SharpEyes_AlwaysOnCrit()
    {
        var wz = SharpEyes();
        foreach (int lv in Levels)
        {
            var stats = SkillRegistry.Default.Find(WzSkillData.SharpEyes)!.AlwaysOnStats(wz, lv).ToArray();
            CollectionAssert.AreEqual(new[] { (StatKey.CRIT_RATE, StatValueType.FLAT, 10.0, StatSource.Skill), (StatKey.CRIT_DAMAGE, StatValueType.FLAT, 8.0, StatSource.Skill) },
                stats.Select(m => (m.Key, m.Type, m.Value, m.Source)).ToArray());
        }
    }

    // Decent Hyper Body: an always-on passive. Max HP and max MP +WZ x/y (40) percent at every level (MAX_HP / MAX_MP PERCENT from the skill), with no cast.
    [TestMethod]
    public void HyperBody_AlwaysOnHpMp()
    {
        var wz = HyperBody();
        foreach (int lv in Levels)
        {
            var stats = SkillRegistry.Default.Find(WzSkillData.HyperBody)!.AlwaysOnStats(wz, lv).ToArray();
            CollectionAssert.AreEqual(new[] { (StatKey.MAX_HP, StatValueType.PERCENT, 40.0, StatSource.Skill), (StatKey.MAX_MP, StatValueType.PERCENT, 40.0, StatSource.Skill) },
                stats.Select(m => (m.Key, m.Type, m.Value, m.Source)).ToArray());
        }
    }

    // Decent Advanced Blessing keeps its numbers in the C6 node passives (attack/magic attack 20, defense 425, HP/MP 475, all-stats u(x/5)); the skill body adds no stat of its own (no double count).
    [TestMethod]
    public void AdvancedBlessing_BodyAddsNoStat_NodePassivesCarryIt()
    {
        var wz = AdvancedBlessing();
        foreach (int lv in Levels)
            Assert.AreEqual(0, SkillRegistry.Default.Find(WzSkillData.AdvancedBlessing)!.AlwaysOnStats(wz, lv).Count());
        Assert.AreEqual(20, wz.Value("padX", 15));
        Assert.AreEqual(20, wz.Value("madX", 15));
        Assert.AreEqual(425, wz.Value("pddX", 15));
        Assert.AreEqual(475, wz.Value("mhpX", 15));
        Assert.AreEqual(475, wz.Value("mmpX", 15));
        CollectionAssert.AreEqual(new[] { 1.0, 3, 6 }, Levels.Select(lv => wz.Value("strX", lv)).ToArray());
    }

    // Decent Speed Infusion: one attack speed stage (-boosterActionSpeed = +1) at every level, as an ATTACK_SPEED FLAT record.
    [TestMethod]
    public void SpeedInfusion_OneAttackSpeedStage()
    {
        var wz = SpeedInfusion();
        foreach (int lv in Levels)
        {
            var stats = SkillRegistry.Default.Find(WzSkillData.SpeedInfusion)!.AlwaysOnStats(wz, lv).ToArray();
            CollectionAssert.AreEqual(new[] { (StatKey.ATTACK_SPEED, StatValueType.FLAT, 1.0, StatSource.Skill) },
                stats.Select(m => (m.Key, m.Type, m.Value, m.Source)).ToArray());
        }
    }

    // Arcane Overdrive: MP 500, cooldown 120 s, time 15+d(x/2) (15/22/30), z final damage per stage 2+d(x/6) (2/4/7), 3 stages.
    [TestMethod]
    public void ArcaneOverdrive_TimeZAndCast()
    {
        var wz = Arcane();
        CollectionAssert.AreEqual(new[] { 15.0, 22, 30 }, Levels.Select(lv => wz.Value("time", lv)).ToArray());
        CollectionAssert.AreEqual(new[] { 2.0, 4, 7 }, Levels.Select(lv => wz.Value("z", lv)).ToArray());
        var chara = Rich();
        var fighter = new Fighter();
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        Assert.AreEqual(500, 1000 - chara.Mp, "MP 500");
        Assert.AreEqual(120000f, fighter.Cooldowns[WzSkillData.ArcaneOverdrive]);
        Assert.AreEqual((30000f, 30000f), fighter.TimedBuffs[WzSkillData.ArcaneOverdrive], "WZ time 15+d(30/2) = 30 s");
    }

    // The stage drop: 3 stages at once, one fewer every WZ y (10) s. The final damage multiplier is 1 + stages*z/100 (level 30: 21%, 14%, 7%, then none).
    [TestMethod]
    public void ArcaneOverdrive_StagesDropEvery10s()
    {
        var wz = Arcane();
        CollectionAssert.AreEqual(new[] { 3, 3, 2, 2, 1, 1, 0 },
            new[] { 0f, 9999f, 10000f, 19999f, 20000f, 29999f, 30000f }.Select(ms => MushTown.Skills.ArcaneOverdrive.Stages(wz, 30, ms)).ToArray());
        var def = SkillRegistry.Default.Find(WzSkillData.ArcaneOverdrive)!;
        var multipliers = new[] { 0f, 10000f, 20000f }.Select(ms => def.TimedStats(wz, 30, ms).Single().Value).ToArray();
        var expected = new[] { 1.21, 1.14, 1.07 };
        for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], multipliers[i], 1e-9, $"stage at {i}");
        Assert.AreEqual(0, def.TimedStats(wz, 30, 30000f).Count(), "no stage left: no record");
        foreach (var m in def.TimedStats(wz, 30, 0))
            Assert.AreEqual((StatKey.FINAL_DAMAGE_PCT, StatValueType.MULTIPLIER, StatSource.Buff), (m.Key, m.Type, m.Source));
        Assert.AreEqual(1.12, def.TimedStats(wz, 15, 0).Single().Value, 1e-9, "level 15: 3 * z(4) = 12% -> 1.12"); // guards the per-level z
    }

    // The Build's final damage at each stage (3/2/1 stages = 21/14/7% at level 30) is the multiplier the server multiplies the hit by: a lower stage ends in a lower judged hit, so the Build the client resends at a
    // stage drop (GameStats.BuildNeedsSend / SyncArcaneBuild) lowers the peer's damage instead of keeping the last sent value.
    [TestMethod]
    public void ArcaneStageDrop_LowersTheJudgedFinalDamage()
    {
        var wz = Arcane();
        var def = SkillRegistry.Default.Find(WzSkillData.ArcaneOverdrive)!;
        int Pct(float ms) => (int)Math.Round((def.TimedStats(wz, 30, ms).Single().Value - 1) * 100);
        Assert.AreEqual(21, Pct(0));
        Assert.AreEqual(14, Pct(10000));
        Assert.AreEqual(7, Pct(20000));
        var build = new Build(1000, 100, 200, 0, 0, Level: 200, WeaponType: (int)WeaponType.ShortStaff);
        long Hit(int final) => Damage.SkillCalc(0.5, 1.0, 0.1, build with { FinalDamagePct = final }, 100, 200);
        Assert.IsTrue(Hit(14) < Hit(21), "2 stages (14%) hit less than 3 stages (21%)");
        Assert.IsTrue(Hit(7) < Hit(14), "1 stage (7%) hit less than 2 stages (14%)");
    }

    // The tooltip of each at the node's level (SkillText.EffectAt): the numbers of that level; Sharp Eyes and Hyper Body are passives, so no Duration/Cooldown and no HP cost (WZ's h names #hpCon but the node has only hpRCon 0).
    [TestMethod]
    public void Tooltip_AtTheNodeLevel()
    {
        var sharp = SharpEyes();
        sharp.EffectTemplate = @"Critical Rate: +#x%, Critical Damage: +#y%\n#c[Passive Effect - All Stats: +#strX]#";
        CollectionAssert.AreEqual(new[] { "Critical Rate: +10%, Critical Damage: +8%", "[Passive Effect - All Stats: +1]" }, SkillText.EffectAt(sharp, 1));
        StringAssert.Contains(SkillText.EffectAt(sharp, 15)[1], "+3");

        var hyper = HyperBody();
        hyper.EffectTemplate = @"Max HP: +#x%, Max MP: +#y%\n#c[Passive Effect - All Stats: +#strX]#";
        CollectionAssert.AreEqual(new[] { "Max HP: +40%, Max MP: +40%", "[Passive Effect - All Stats: +1]" }, SkillText.EffectAt(hyper, 1));

        var arcane = Arcane();
        arcane.EffectTemplate = @"MP Cost: #mpCon, Duration: #time sec., Unlocks #x stages of magical power\nFinal Damage +#z% for each stage, and stages decrease every #y sec.\nCooldown: #cooltime sec.";
        Assert.AreEqual("MP Cost: 500, Duration: 15 sec., Unlocks 3 stages of magical power", SkillText.EffectAt(arcane, 1)[0]);
        Assert.AreEqual("Final Damage +7% for each stage, and stages decrease every 10 sec.", SkillText.EffectAt(arcane, 30)[1]);

        Assert.AreEqual(0, SkillText.EffectAt(sharp, 0).Count, "a node nobody raised has no effect");
    }
}
