using MushTown.Shared;

namespace MushTown.Tests;

// C8 (T-20261201163912): Blink's random landing and float time, and Maple World Goddess's Blessing's damage and clock.
// The numbers are copied from WZ (Skill/40000.img 400001007 and 400001042, plus Blink's child 400001052).
[TestClass]
public class C8CommonVSkillsTests
{
    private static readonly int[] Levels = { 1, 15, 30 };

    private static WzSkillData V(int id, int kind, bool notIncBuffDuration, params (string Field, string Formula)[] common)
    {
        var wz = new WzSkillData { SkillId = id, MaxLevel = 30, Kind = kind, VSkill = true, NotIncBuffDuration = notIncBuffDuration };
        foreach (var (field, formula) in common) wz.Common[field] = SkillFormula.Levels(formula, wz.MaxLevel);
        return wz;
    }

    private static CharaSlot Rich() => new() { Level = 200, Mp = 1000, Hp = 1000 };

    private static WzSkillData Blink() => V(WzSkillData.Blink, WzSkillData.KindActive, false,
        ("cooltime", "20"), ("hpCon", "100"), ("padX", "x"), ("madX", "x"));

    private static WzSkillData BlinkChild()
    {
        var child = new WzSkillData { SkillId = WzSkillData.BlinkFloat, MaxLevel = 30, Kind = WzSkillData.KindBuff };
        foreach (var (field, formula) in new[] { ("time", "3000+400*d(x/6)"), ("v", "250"), ("w", "30"), ("z", "60") })
            child.Common[field] = SkillFormula.Levels(formula, child.MaxLevel);
        return child;
    }

    private static WzSkillData Goddess() => V(WzSkillData.MapleWorldGoddessBlessing, WzSkillData.KindBuff, true,
        ("mpCon", "500"), ("time", "60"), ("indieDamR", "5+d(x/2)"), ("x", "100+10*x"), ("cooltime", "120"));

    // Blink pays WZ hpCon 100 HP (flat, not the wiki's percent) and starts WZ cooltime 20 s; no MP. HP must be above 100 (the cast cannot kill).
    [TestMethod]
    public void Blink_PaysHp_AndStartsTheCooldown()
    {
        var wz = Blink();
        var chara = Rich();
        var cooldowns = new Dictionary<int, float>();
        Assert.IsTrue(new SkillCost().Pay(chara, wz, 30, cooldowns));
        Assert.AreEqual(900, chara.Hp);
        Assert.AreEqual(1000, chara.Mp);
        Assert.AreEqual(20000f, cooldowns[WzSkillData.Blink]);
        Assert.IsFalse(new SkillCost().Pay(new CharaSlot { Level = 200, Mp = 1000, Hp = 100 }, wz, 30, new Dictionary<int, float>()), "HP not above hpCon");
    }

    // The float time is the child's WZ time: 3000+400*d(x/6) ms = 3 s at level 1 and 5 s at 30.
    [TestMethod]
    public void Blink_FloatSeconds_AreTheChildTime()
    {
        var child = BlinkChild();
        Assert.AreEqual(3f, MushTown.Skills.Blink.FloatSeconds(child, 1), 1e-6);
        Assert.AreEqual(5f, MushTown.Skills.Blink.FloatSeconds(child, 30), 1e-6);
    }

    // A random landing is on a floor (a non-vertical foothold) at that floor's height, inside the map, and never inside a wall (same seeds).
    [TestMethod]
    public void RandomLanding_IsOnAFloor_NotInsideAWall()
    {
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -1000, VrRight = 1000, VrTop = -1000, VrBottom = 1000 },
            Footholds = new List<FootholdItem> { new() { X1 = -500, Y1 = 100, X2 = 500, Y2 = 100 }, new() { X1 = 0, Y1 = 100, X2 = 0, Y2 = 0 } },
        };
        for (int seed = 0; seed < 300; seed++)
        {
            var land = BlinkRules.RandomLanding(map, new Random(seed))!.Value;
            Assert.AreNotEqual(land.Ground.X1, land.Ground.X2, "landed on a vertical foothold");
            Assert.IsTrue(land.X >= Math.Min(land.Ground.X1, land.Ground.X2) && land.X <= Math.Max(land.Ground.X1, land.Ground.X2));
            Assert.AreEqual(SceneMath.FootholdY(land.Ground, (int)land.X), land.Y);
            Assert.IsTrue(land.X >= map.Info.VrLeft && land.X <= map.Info.VrRight);
            Assert.IsFalse(Math.Abs(land.X) <= 1, $"seed {seed}: landed inside the wall at x 0");
        }
    }

    // A slope floor: the feet height is the floor's own line at the chosen x.
    [TestMethod]
    public void RandomLanding_ASlopeUsesTheFloorHeight()
    {
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -1000, VrRight = 1000, VrTop = -1000, VrBottom = 1000 },
            Footholds = new List<FootholdItem> { new() { X1 = -100, Y1 = 100, X2 = 100, Y2 = 200 } },
        };
        for (int seed = 0; seed < 100; seed++)
        {
            var land = BlinkRules.RandomLanding(map, new Random(seed))!.Value;
            Assert.AreEqual(SceneMath.FootholdY(land.Ground, (int)land.X), land.Y);
        }
    }

    // A map with no floor has no landing: the cast is refused (nothing paid).
    [TestMethod]
    public void RandomLanding_NoFloor_IsNull()
    {
        var map = new MapData { Info = new MapInfo { VrLeft = -100, VrRight = 100, VrTop = -100, VrBottom = 100 } };
        Assert.IsNull(BlinkRules.RandomLanding(map, new Random(0)));
    }

    // Goddess's Blessing gives WZ indieDamR as damage % (5+d(x/2): 5, 12, 20), from the buff (StatSource.Buff), in the damage bucket, never the final one.
    [TestMethod]
    public void Goddess_TimedDamage_IsTheDamageBucket()
    {
        var wz = Goddess();
        var def = SkillRegistry.Default.Find(WzSkillData.MapleWorldGoddessBlessing)!;
        foreach (int lv in Levels)
        {
            var mods = def.TimedStats(wz, lv, 0).ToArray();
            Assert.AreEqual(1, mods.Length);
            Assert.AreEqual(StatKey.DAMAGE_PCT, mods[0].Key);
            Assert.AreEqual(StatValueType.FLAT, mods[0].Type);
            Assert.AreEqual(5.0 + Math.Floor(lv / 2.0), mods[0].Value, 1e-9);
            Assert.AreEqual(StatSource.Buff, mods[0].Source);
        }
    }

    // The Maple Warrior part is 15% x (#x/100) of the pure stat (reading (2), ticket T-20261205122804): at 30, 60% of each pure stat
    // (600/1200/1800/2400 for 1000/2000/3000/4000), so 75% with Maple Warrior's own 15%; at 1, 16.5% (165/330/495/660).
    // All four stats get it, as FLAT, so gear % raises it but gear FLAT does not enlarge it.
    [TestMethod]
    public void Goddess_StatBonus_IsMapleWarriorAtX_OnAllFourStats_AndGearPercentRaisesIt()
    {
        var wz = Goddess();
        var def = SkillRegistry.Default.Find(WzSkillData.MapleWorldGoddessBlessing)!;
        var chara = new CharaSlot { Level = 200, Str = 1000, Dex = 2000, Int = 3000, Luk = 4000 };

        foreach (var (key, pure, at30Value, at1Value) in new[]
        {
            (StatKey.STR, 1000, 600.0, 165.0),
            (StatKey.DEX, 2000, 1200.0, 330.0),
            (StatKey.INT, 3000, 1800.0, 495.0),
            (StatKey.LUK, 4000, 2400.0, 660.0),
        })
        {
            var at30 = def.TimedStats(wz, 30, 0, chara).Single(m => m.Key == key);
            Assert.AreEqual(at30Value, at30.Value, 1e-9, $"{key} pure {pure} at 30");
            Assert.AreEqual(StatValueType.FLAT, at30.Type);
            Assert.AreEqual(StatSource.Buff, at30.Source);
            var at1 = def.TimedStats(wz, 1, 0, chara).Single(m => m.Key == key);
            Assert.AreEqual(at1Value, at1.Value, 1e-9, $"{key} pure {pure} at 1");
        }

        var base30 = new[] { new StatModifier(StatKey.STR, StatValueType.FLAT, 1000, StatSource.Base, "Base"), DefaultPassives.MapleWarrior(StatKey.STR, 1000) }
            .Concat(def.TimedStats(wz, 30, 0, chara).Where(m => m.Key == StatKey.STR));
        Assert.AreEqual(1750L, StatAggregator.Aggregate(base30.ToArray()).IntValue(StatKey.STR)); // 1000 + 150 + 600 = 75% of the pure stat
        var base1 = new[] { new StatModifier(StatKey.STR, StatValueType.FLAT, 1000, StatSource.Base, "Base"), DefaultPassives.MapleWarrior(StatKey.STR, 1000) }
            .Concat(def.TimedStats(wz, 1, 0, chara).Where(m => m.Key == StatKey.STR));
        Assert.AreEqual(1315L, StatAggregator.Aggregate(base1.ToArray()).IntValue(StatKey.STR)); // 1000 + 150 + 165 = 31.5%

        // The buff's 600 is FLAT: 20% gear stat percent raises it to floor(1750 * 1.2); 500 gear FLAT just adds on and leaves the buff record at 600.
        var gearPercent = base30.Append(new StatModifier(StatKey.STR, StatValueType.PERCENT, 20, StatSource.Equipment, "gear"));
        Assert.AreEqual(2100L, StatAggregator.Aggregate(gearPercent.ToArray()).IntValue(StatKey.STR));
        var gearFlat = base30.Append(new StatModifier(StatKey.STR, StatValueType.FLAT, 500, StatSource.Equipment, "gear"));
        Assert.AreEqual(2250L, StatAggregator.Aggregate(gearFlat.ToArray()).IntValue(StatKey.STR));
    }

    // The cast pays WZ mpCon 500 and starts WZ cooltime 120 s; the clock is WZ time 60 s and WZ says notIncBuffDuration (the buff time % does not lengthen it).
    [TestMethod]
    public void Goddess_PaysCast_RunsItsClock()
    {
        var wz = Goddess();
        var fighter = new Fighter();
        var chara = Rich();
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30, durationPct: 50));
        Assert.AreEqual(500, chara.Mp);
        Assert.AreEqual((60000f, 60000f), fighter.TimedBuffs[WzSkillData.MapleWorldGoddessBlessing]);
        Assert.AreEqual(120000f, fighter.Cooldowns[WzSkillData.MapleWorldGoddessBlessing]);
    }

    // A V timed buff is read by its own TimedStats, never by WzSkillStats.TimedBuffs (the old max-level path): no double count and no max-level number.
    [TestMethod]
    public void Goddess_IsNotReadTwice()
    {
        var table = new Dictionary<int, WzSkillData> { [WzSkillData.MapleWorldGoddessBlessing] = Goddess() };
        Assert.AreEqual(0, WzSkillStats.TimedBuffs(new[] { WzSkillData.MapleWorldGoddessBlessing }, table).Count());
    }
}
