using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// C9 (T-20261201163913): Erda Nova's WZ numbers and its fixed 10 s bind, and Will of Erda's 3 s status-immune buff.
// The numbers are copied from WZ (Skill/40000.img 400001008 and 400001009). The entry is tested with plain fake
// values (no test IStatusEffect class); no player abnormal status exists yet, so the production interface is still empty.
public partial class FirePoisonCombatTests
{
    private static WzSkillData ErdaNovaData()
    {
        var data = new WzSkillData { SkillId = WzSkillData.ErdaNova, MaxLevel = 30, Kind = WzSkillData.KindActive, AttackDelayMs = 0 };
        data.Common["hpCon"] = SkillFormula.Levels("100", 30);
        data.Common["damage"] = SkillFormula.Levels("150+6*x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("5", 30);
        data.Common["mobCount"] = SkillFormula.Levels("10", 30);
        data.Common["time"] = SkillFormula.Levels("10", 30);
        data.Common["cooltime"] = SkillFormula.Levels("220-4*x", 30);
        data.Vectors["lt"] = new[] { -350, -450 };
        data.Vectors["rb"] = new[] { 350, 50 };
        return data;
    }

    private static WzSkillData WillOfErdaData()
    {
        var data = new WzSkillData { SkillId = WzSkillData.WillOfErda, MaxLevel = 30, Kind = WzSkillData.KindBuff, NotIncBuffDuration = true };
        data.Common["hpCon"] = SkillFormula.Levels("100", 30);
        data.Common["cooltime"] = SkillFormula.Levels("480-5*x", 30);
        data.Common["time"] = SkillFormula.Levels("1", 30);
        return data;
    }

    // Erda Nova pays WZ hpCon 100 HP and starts WZ cooltime 220-4*x s (216/160/100); the damage is 150+6*x at the node's 1/15/30.
    [TestMethod]
    public void ErdaNova_PaysHpAndStartsTheCooldown_AtLevels()
    {
        var data = ErdaNovaData();
        foreach (var (level, cooldown) in new[] { (1, 216_000f), (15, 160_000f), (30, 100_000f) })
        {
            var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
            var cooldowns = new Dictionary<int, float>();
            Assert.IsTrue(new SkillCost().Pay(chara, data, level, cooldowns), $"level {level}");
            Assert.AreEqual(900, chara.Hp, $"level {level} HP");
            Assert.AreEqual(1000, chara.Mp, $"level {level} MP");
            Assert.AreEqual(cooldown, cooldowns[WzSkillData.ErdaNova], $"level {level} cooldown");
            Assert.AreEqual(150 + 6 * level, (int)data.Value("damage", level), $"level {level} damage");
            Assert.AreEqual(5, (int)data.Value("attackCount", level), $"level {level} segments");
            Assert.AreEqual(10, (int)data.Value("mobCount", level), $"level {level} mobs");
        }
    }

    // Will of Erda pays WZ hpCon 100 HP and starts WZ cooltime 480-5*x s (475/405/330) at the node's 1/15/30.
    [TestMethod]
    public void WillOfErda_PaysHpAndStartsTheCooldown_AtLevels()
    {
        foreach (var (level, cooldown) in new[] { (1, 475_000f), (15, 405_000f), (30, 330_000f) })
        {
            var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
            var cooldowns = new Dictionary<int, float>();
            Assert.IsTrue(new SkillCost().Pay(chara, WillOfErdaData(), level, cooldowns), $"level {level}");
            Assert.AreEqual(900, chara.Hp, $"level {level} HP");
            Assert.AreEqual(1000, chara.Mp, $"level {level} MP");
            Assert.AreEqual(cooldown, cooldowns[WzSkillData.WillOfErda], $"level {level} cooldown");
        }
    }

    // The bind is always 10 s: the server file answers prop 100 and fixed 10000 ms (the damage-dependent +100% is not implemented).
    [TestMethod]
    public void ErdaNova_Bind_IsAlwaysTenSeconds()
    {
        var behavior = ServerSkills.Default.Find(WzSkillData.ErdaNova)!;
        var (prop, ms) = behavior.Bind(ErdaNovaData());
        Assert.AreEqual(100, prop);
        Assert.AreEqual(10_000, ms);
        Assert.AreEqual((0, 0), behavior.Stun(ErdaNovaData())); // Erda Nova binds, it does not stun
    }

    // Generic box judge: five segments each, at most ten mobs, and every mob hit gets the 10 s bind. Twelve mobs stand in the box.
    [TestMethod]
    public void ErdaNova_BoxHitsAtMostTenMobs_WithFiveSegmentsEach_AndBindsThem()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ErdaNovaData());
        var xs = new[] { -300, -250, -200, -150, -100, -50, 0, 50, 100, 150, 200, 250 };
        var world = World(assets, xs.Select(x => (x, 100)).ToArray());

        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), Mage, WzSkillData.ErdaNova, 330);

        Assert.AreEqual(50, hits.Count); // 10 mobs x 5 segments
        var hitUids = hits.Select(h => h.Uid).Distinct().ToArray();
        Assert.AreEqual(10, hitUids.Length);
        Assert.AreEqual(10, hitUids.Count(uid => world.StatusValue(uid, MobStatusKind.Bind) == WzSkillData.ErdaNova));
        Assert.AreEqual(0, hitUids.Count(uid => world.StatusValue(uid, MobStatusKind.Stun) != 0)); // a bind, not a stun
    }

    // Will of Erda is a timed buff with the StatusImmune trait; WZ time says 1 s but the text and ticket say 3 s, so the clock is 3000 ms.
    [TestMethod]
    public void WillOfErda_IsATimedStatusImmuneBuff_ForThreeSeconds()
    {
        var data = WillOfErdaData();
        Assert.AreEqual(SkillTraits.TimedBuff | SkillTraits.StatusImmune, SkillRegistry.Default.Find(WzSkillData.WillOfErda)!.Traits);

        var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
        var fighter = new Fighter();
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, data, 30, durationPct: 50));
        Assert.AreEqual(900, chara.Hp);
        Assert.AreEqual(1000, chara.Mp);
        Assert.AreEqual((3000f, 3000f), fighter.TimedBuffs[WzSkillData.WillOfErda]); // the 3 s text, not WZ's 1 s or the buff duration %
        Assert.AreEqual(330_000f, fighter.Cooldowns[WzSkillData.WillOfErda]);
        Assert.IsTrue(fighter.StatusImmune);
        Assert.IsFalse(new Fighter().StatusImmune);
    }

    // The four entry cases (report E.6): immunity blocks before the shield; no buff and no shield cuts by resistance; the shield blocks and spends a layer.
    [TestMethod]
    public void TryApplyStatus_ChecksImmunityThenShieldThenTheResistanceCut()
    {
        var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
        var shield = AdaptationData();

        var immune = new Fighter { StatusShield = 3 };
        immune.TimedBuffs[WzSkillData.WillOfErda] = (3000f, 3000f);
        Assert.IsFalse(immune.TryApplyStatus(87, 10_000, chara, shield, 20, 500, out int ms));
        Assert.AreEqual(0, ms);
        Assert.AreEqual(3, immune.StatusShield); // the immunity spends no layer
        Assert.AreEqual(1000, chara.Mp);

        var plain = new Fighter();
        Assert.IsTrue(plain.TryApplyStatus(0, 10_000, chara, null, 0, 0, out ms));
        Assert.AreEqual(10_000, ms); // no resistance: the whole time

        Assert.IsTrue(plain.TryApplyStatus(87, 10_000, chara, null, 0, 0, out ms));
        Assert.AreEqual(4_500, ms); // StatusReductionPct(87) = 55, so 45% of the time

        var shielded = new Fighter { StatusShield = 3 };
        Assert.IsFalse(shielded.TryApplyStatus(87, 10_000, chara, shield, 20, 500, out ms));
        Assert.AreEqual(2, shielded.StatusShield); // 2% of max MP 500 = 10 MP paid, one layer spent
        Assert.AreEqual(990, chara.Mp);

        // The last layer starts the cooldown with the passives the caller passed (the same cut as TryBlockStatus): 240 s halved.
        var cut = default(PassiveValues).With(SkillBoost.Of(WzSkillData.ElementalAdaptation, SkillBoost.CoolTimeR), 50);
        var last = new Fighter { StatusShield = 1 };
        Assert.IsFalse(last.TryApplyStatus(87, 10_000, chara, shield, 20, 500, out ms, cut));
        Assert.AreEqual(120_000f, last.Cooldowns[WzSkillData.ElementalAdaptation]);
    }

    [TestMethod]
    public void WillOfErda_ExemptsSwingDrops_AndClearsAllActiveStatuses()
    {
        var data = WillOfErdaData();
        var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
        var fighter = new Fighter { AttackLock = 500 };

        Assert.IsFalse(fighter.SwingDrops(data), "StatusImmune skills must bypass SwingDrops (WZ ignoreSetAttackDoingSkill=1)");

        fighter.SetStatus(PlayerStatus.Stun, 3000);
        fighter.SetStatus(PlayerStatus.Reverse, 3000);
        fighter.SetStatus(PlayerStatus.Slow, 3000);
        fighter.SetStatus(PlayerStatus.Poison, 3000);
        fighter.SetStatus(PlayerStatus.Blind, 3000);
        fighter.SetPierreHat(BossRules.HatRed, 10_000);

        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, data, 30));
        Assert.IsFalse(fighter.Stunned);
        Assert.IsFalse(fighter.Reversed);
        Assert.IsFalse(fighter.Slowed);
        Assert.IsFalse(fighter.Poisoned);
        Assert.IsFalse(fighter.Blinded);
        Assert.AreEqual(BossRules.HatRed, fighter.PierreHat, "Will of Erda must not remove Pierre hat (cleared only on death/exit)");
        Assert.IsTrue(fighter.StatusImmune, "3s StatusImmune must remain active after clearing statuses");
    }
}
