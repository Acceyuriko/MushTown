using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// C10 (T-20261201163914): Erda Shower's WZ numbers and the cooldown cut of 2 s per mob it hits.
// The numbers are copied from Skill/40000.img 400001036 common and common/attackInfo/212.
public partial class FirePoisonCombatTests
{
    private static WzSkillData ErdaShowerData()
    {
        var data = new WzSkillData { SkillId = WzSkillData.ErdaShower, MaxLevel = 30, Kind = WzSkillData.KindActive, AttackDelayMs = 0 };
        data.Common["hpCon"] = SkillFormula.Levels("100", 30);
        data.Common["damage"] = SkillFormula.Levels("507+16*x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("6", 30);
        data.Common["mobCount"] = SkillFormula.Levels("15", 30);
        data.Common["cooltime"] = SkillFormula.Levels("40", 30);
        data.Common["x"] = SkillFormula.Levels("2", 30);
        data.Common["time"] = SkillFormula.Levels("60", 30);
        data.Common["y"] = SkillFormula.Levels("60", 30);
        data.Vectors["lt"] = new[] { -360, -470 };
        data.Vectors["rb"] = new[] { 360, 160 };
        return data;
    }

    // Erda Shower pays WZ hpCon 100 HP and starts the 40 s cooldown; the damage is 507+16*x at the node's 1/15/30.
    [TestMethod]
    public void ErdaShower_PaysHpAndStartsTheCooldown_AtLevels()
    {
        var data = ErdaShowerData();
        foreach (var (level, damage) in new[] { (1, 523), (15, 747), (30, 987) })
        {
            var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 1000 };
            var cooldowns = new Dictionary<int, float>();
            Assert.IsTrue(new SkillCost().Pay(chara, data, level, cooldowns), $"level {level}");
            Assert.AreEqual(900, chara.Hp, $"level {level} HP");
            Assert.AreEqual(1000, chara.Mp, $"level {level} MP");
            Assert.AreEqual(40_000f, cooldowns[WzSkillData.ErdaShower], $"level {level} cooldown");
            Assert.AreEqual(damage, (int)data.Value("damage", level), $"level {level} damage");
            Assert.AreEqual(6, (int)data.Value("attackCount", level), $"level {level} segments");
            Assert.AreEqual(15, (int)data.Value("mobCount", level), $"level {level} mobs");
        }
    }

    // Generic box judge: six segments each, at most fifteen mobs. Sixteen mobs stand in the box.
    [TestMethod]
    public void ErdaShower_BoxHitsAtMostFifteenMobs_WithSixSegmentsEach()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ErdaShowerData());
        var xs = new[] { -300, -260, -220, -180, -140, -100, -60, -20, 20, 60, 100, 140, 180, 220, 260, 300 };
        var world = World(assets, xs.Select(x => (x, 100)).ToArray());

        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), Mage, WzSkillData.ErdaShower, 987);

        Assert.AreEqual(90, hits.Count); // 15 mobs x 6 segments
        Assert.AreEqual(15, hits.Select(h => h.Uid).Distinct().Count());
    }

    // Every mob the cast hits cuts the caster's cooldown by WZ x = 2 s: three mobs give one 6 s cut to the caster only.
    [TestMethod]
    public void ErdaShower_CooldownCut_IsTwoSecondsForEveryMobHit()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ErdaShowerData());
        var world = World(assets, (-60, 100), (0, 100), (60, 100));

        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), Mage, WzSkillData.ErdaShower, 987, attacker: 7);

        Assert.AreEqual(18, hits.Count); // 3 mobs x 6 segments
        CollectionAssert.AreEqual(new[] { (7, WzSkillData.ErdaShower, 6000) }, world.TakeCooldownCuts());
        Assert.AreEqual(0, world.TakeCooldownCuts().Count); // told once
    }
}
