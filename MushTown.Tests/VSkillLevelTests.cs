using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// B2 (T-20261201161938): a V skill stands at the level of its V Matrix node, not at its max level. The level goes in the Build (WzSkillData.LevelKey), every number is read for the caster's Build
// (WzSkillData.Value(field, Build)), level 0 cannot be cast, and the text of the skill at a level comes from one function (SkillText.EffectAt) that the skill tooltip and the Matrix node tip share.
// The formulas are copied from Skill/40002.img (400021001 DoT Punisher, 400021000 Mana Overload, 400021060 Ethereal Form); String.wz h of 400021001.
[TestClass]
public class VSkillLevelTests
{
    private const int DotPunisher = 400021001, ManaOverload = 400021000, EtherealForm = 400021060;
    private const int TestVSkill = 400029999; // a V skill of the test's own: the generic cast path judges it (DoT Punisher has a server rule of its own since A1)

    private static readonly Build Mage = new(1000, 100, 200, 0, 0, Level: 200, WeaponType: (int)WeaponType.ShortStaff);

    private static Build At(int skill, int level) => Mage.WithPassive(WzSkillData.LevelKey(skill), level);

    private static WzSkillData V(int id, params (string Field, string Formula)[] common)
    {
        var wz = new WzSkillData { SkillId = id, MaxLevel = 30, Kind = WzSkillData.KindActive, VSkill = true };
        foreach (var (field, formula) in common) wz.Common[field] = SkillFormula.Levels(formula, wz.MaxLevel);
        return wz;
    }

    private static WzSkillData DotPunisherData() => V(DotPunisher, ("damage", "400+15*x"), ("attackCount", "5"), ("cooltime", "25"), ("time", "20"), ("x", "15"), ("y", "1"), ("dot", "200+3*x"),
        ("dotInterval", "1"), ("dotTime", "8"), ("mpCon", "500"), ("w", "45"), ("z", "25"));

    private const string DotPunisherH = @"MP Cost: #mpCon, Flame Orbs Created: #x, Damage Per Orb: #damage%, Number of Attacks: #attackCount, Duration: #time sec\nFlame Orb Damage: #dot% damage every #dotInterval sec for #dotTime sec.\nThis skill summons 1 additional orb for every #y of your damage over time stack(s) on enemies in range. Up to #z Flame Orbs can be summoned in total.\nWhen multiple orbs hit a single target, their Final Damage is reduced by #w%, starting with the second orb.\nCooldown: #cooltime sec.";

    // The one entry: the same V skill id gives the numbers of the level in the Build. The real DoT Punisher has a damage and a DoT that grow with the level; its count, MP and time are fixed numbers in WZ.
    [TestMethod]
    public void Value_ByBuild_DotPunisher_DamageAndDotFollowTheLevel()
    {
        var wz = DotPunisherData();
        CollectionAssert.AreEqual(new[] { 415.0, 625, 850 }, new[] { 1, 15, 30 }.Select(lv => wz.Value("damage", At(DotPunisher, lv))).ToArray());
        CollectionAssert.AreEqual(new[] { 203.0, 245, 290 }, new[] { 1, 15, 30 }.Select(lv => wz.Value("dot", At(DotPunisher, lv))).ToArray());
        foreach (int lv in new[] { 1, 15, 30 })
        {
            Assert.AreEqual(5, wz.Value("attackCount", At(DotPunisher, lv)));
            Assert.AreEqual(500, wz.Value("mpCon", At(DotPunisher, lv)));
        }
    }

    // The common nodes show the MP/cooldown/count side: Mana Overload's cooltime is 60-x and its z is 5+d(x/10); Ethereal Form's cooltime is 75-d(x/2). SkillCost reads the level the caller passes (the client passes the node level).
    [TestMethod]
    public void Value_ByBuild_ManaOverloadAndEtherealForm_CooldownAndCountFollowTheLevel()
    {
        var overload = V(ManaOverload, ("cooltime", "60-x"), ("x", "2"), ("z", "5+d(x/10)"), ("mpCon", "0"));
        CollectionAssert.AreEqual(new[] { 59.0, 45, 30 }, new[] { 1, 15, 30 }.Select(lv => overload.Value("cooltime", At(ManaOverload, lv))).ToArray());
        CollectionAssert.AreEqual(new[] { 5.0, 6, 8 }, new[] { 1, 15, 30 }.Select(lv => overload.Value("z", At(ManaOverload, lv))).ToArray());
        var ethereal = V(EtherealForm, ("cooltime", "75-d(x/2)"));
        CollectionAssert.AreEqual(new[] { 75.0, 68, 60 }, new[] { 1, 15, 30 }.Select(lv => ethereal.Value("cooltime", At(EtherealForm, lv))).ToArray());
        CollectionAssert.AreEqual(new[] { 59000f, 45000f, 30000f }, new[] { 1, 15, 30 }.Select(lv => SkillCost.CooldownMs(overload, overload.LevelIn(At(ManaOverload, lv)))).ToArray());
    }

    // Every other skill stands at its max level whatever the Build holds: nothing changes for them.
    [TestMethod]
    public void LevelIn_NonVSkill_IsMaxLevelWhateverTheBuild()
    {
        var plain = new WzSkillData { SkillId = WzSkillData.EnergyBolt, MaxLevel = 20, Kind = WzSkillData.KindActive };
        plain.Common["damage"] = SkillFormula.Levels("50+x", 20);
        Assert.AreEqual(20, plain.LevelIn(Mage));
        Assert.AreEqual(20, plain.LevelIn(At(WzSkillData.EnergyBolt, 3))); // a stray level number in the Build is not read
        Assert.AreEqual(70, plain.Value("damage", Mage));
        Assert.AreEqual(70, plain.Value("damage", plain.MaxLevel));
    }

    // A temporary test skill: at level 0 (no level in the Build) it cannot be cast. The client pays by SkillCost.Pay with level 0 and it refuses without taking MP or starting a cooldown;
    // a server that is asked for the numbers of a level-0 V skill (a foreign client) fails loud. At level 1 it is cast and pays.
    [TestMethod]
    public void Level0_CannotBeCast()
    {
        var wz = DotPunisherData();
        Assert.AreEqual(0, wz.LevelIn(Mage));
        var chara = new CharaSlot { Mp = 1000 };
        var cooldowns = new Dictionary<int, float>();
        Assert.IsFalse(new SkillCost().Pay(chara, wz, wz.LevelIn(Mage), cooldowns));
        Assert.AreEqual(1000, chara.Mp);
        Assert.AreEqual(0, cooldowns.Count);
        Assert.ThrowsException<InvalidDataException>(() => wz.Value("damage", Mage));
        var one = At(DotPunisher, 1);
        Assert.IsTrue(new SkillCost().Pay(chara, wz, wz.LevelIn(one), cooldowns));
        Assert.AreEqual(500, chara.Mp);
        Assert.AreEqual(25000f, cooldowns[DotPunisher]);
    }

    // The server judges with the level in the caster's Build: a test V skill whose mobCount is x hits 1, 2 and 3 mobs at levels 1, 2 and 3 (the generic cast path, MobWorld.WzStrike); level 0 fails loud.
    [TestMethod]
    public void Server_SkillStrike_ReadsTheCastersBuildLevel()
    {
        using var assets = new TempAssets();
        var wz = new WzSkillData { SkillId = TestVSkill, MaxLevel = 3, Kind = WzSkillData.KindActive, VSkill = true };
        foreach (var (field, formula) in new[] { ("mpCon", "10"), ("damage", "100"), ("attackCount", "1"), ("mobCount", "x") }) wz.Common[field] = SkillFormula.Levels(formula, wz.MaxLevel);
        wz.Vectors["lt"] = new[] { -300, -100 };
        wz.Vectors["rb"] = new[] { 300, 100 };
        assets.AddWzSkill(wz);
        assets.AddMap(7, "[" + string.Join(",", new[] { -100, 0, 100 }.Select(x => $$"""{"MobId":100000,"X":{{x}},"Cy":100}""")) + "]", """[{"X1":-1000,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        foreach (int lv in new[] { 1, 2, 3 })
            Assert.AreEqual(lv, world.SkillStrike(7, 0, 100, false, new Random(1), At(TestVSkill, lv), TestVSkill, 100).Select(h => h.Uid).Distinct().Count());
        Assert.ThrowsException<InvalidDataException>(() => world.SkillStrike(7, 0, 100, false, new Random(1), Mage, TestVSkill, 100));
    }

    // The levels ride Build.Passives over the wire: the server holds the Build the client sent, with each V skill's level, and nothing else of the Matrix (no Node data).
    [TestMethod]
    public void Loopback_Build_CarriesTheVSkillLevels()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 123);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 123);
        var build = Mage.WithPassive(WzSkillData.LevelKey(DotPunisher), 15).WithPassive(WzSkillData.LevelKey(ManaOverload), 30);
        a.SendBuild(build);
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var players = ((MobWorld)typeof(GameServer).GetField("_mobs", priv)!.GetValue(server)!).Players;
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        Build got = default;
        for (int i = 0; i < 500; i++)
        {
            lock (mobLock)
                if (players.TryGetBuild(a.PlayerId, out got)) break;
            Thread.Sleep(10);
        }
        Assert.AreEqual(build, got);
        Assert.AreEqual(15, DotPunisherData().LevelIn(got));
        Assert.AreEqual(30, got.Passive(WzSkillData.LevelKey(ManaOverload)));
    }

    private static VMatrixData Matrix()
    {
        var data = new VMatrixData();
        data.Nodes.Add(new VNode { Id = 10020001, Kind = NodeKind.Job, MaxLevel = 30, Skills = { DotPunisher } });
        data.Nodes.Add(new VNode { Id = 20020005, Kind = NodeKind.Boost, MaxLevel = 60, Skills = { 400004177, 400004178 } });
        data.Nodes.Add(new VNode { Id = 10020000, Kind = NodeKind.Common, MaxLevel = 30, Skills = { ManaOverload } });
        return data;
    }

    // What the client puts in the Build: each skill of a job or common node at its node's level (a job node is at 1 from the start); a boost node's skills are left out (the boost adds to a skill, B5); a node at level 0 puts nothing in the Build.
    [TestMethod]
    public void SkillLevels_FromTheNodes_BoostNodesLeftOut_LevelZeroNotCarried()
    {
        var data = Matrix();
        var chara = new CharaSlot();
        Assert.AreEqual(1, data.SkillLevel(chara, DotPunisher));
        Assert.AreEqual(0, data.SkillLevel(chara, ManaOverload));
        Assert.AreEqual(0, data.SkillLevel(chara, 400004177));
        chara.NodeLevels[10020001] = 15;
        chara.NodeLevels[10020000] = 30;
        chara.NodeLevels[20020005] = 60;
        Assert.AreEqual(15, data.SkillLevel(chara, DotPunisher));
        Assert.AreEqual(30, data.SkillLevel(chara, ManaOverload));
        Assert.AreEqual(0, data.SkillLevel(chara, 400004177)); // the boost node's level is not the skill's level
        var carried = PassiveValues.From(data.SkillLevels(chara));
        CollectionAssert.AreEqual(new[] { (WzSkillData.LevelKey(ManaOverload), 30), (WzSkillData.LevelKey(DotPunisher), 15) }, carried.Items.ToArray());
        Assert.AreEqual(1, PassiveValues.From(data.SkillLevels(new CharaSlot())).Items.Count); // a fresh character: only the job node's free level
    }

    // The text: the same function fills the skill tooltip and the Matrix node tip. The numbers of the level are in it, so the three levels read differently; the fixed ones stay.
    [TestMethod]
    public void EffectAt_FillsTheNumbersOfTheLevel()
    {
        var wz = DotPunisherData();
        wz.EffectTemplate = DotPunisherH;
        var one = SkillText.EffectAt(wz, 1);
        var mid = SkillText.EffectAt(wz, 15);
        var max = SkillText.EffectAt(wz, 30);
        Assert.AreEqual(5, one.Count); // the five lines of the WZ text
        Assert.AreEqual("MP Cost: 500, Flame Orbs Created: 15, Damage Per Orb: 415%, Number of Attacks: 5, Duration: 20 sec", one[0]);
        Assert.AreEqual("Flame Orb Damage: 203% damage every 1 sec for 8 sec.", one[1]);
        Assert.AreEqual("MP Cost: 500, Flame Orbs Created: 15, Damage Per Orb: 625%, Number of Attacks: 5, Duration: 20 sec", mid[0]);
        Assert.AreEqual("Flame Orb Damage: 245% damage every 1 sec for 8 sec.", mid[1]);
        Assert.AreEqual("MP Cost: 500, Flame Orbs Created: 15, Damage Per Orb: 850%, Number of Attacks: 5, Duration: 20 sec", max[0]);
        Assert.AreEqual("Flame Orb Damage: 290% damage every 1 sec for 8 sec.", max[1]);
        Assert.AreEqual("Cooldown: 25 sec.", max[4]);
        Assert.AreEqual(3, new[] { one, mid, max }.Select(lines => string.Join("\n", lines)).Distinct().Count());
        Assert.AreEqual(0, SkillText.EffectAt(wz, 0).Count); // a node nobody raised has no effect
    }

    // A #name with no number is a bad text: it fails loud, never shows a raw mark. A colour mark is dropped.
    [TestMethod]
    public void Fill_NameWithoutNumber_FailsLoud_ColourMarksDropped()
    {
        Assert.ThrowsException<InvalidDataException>(() => SkillText.Fill("a #zzz b", _ => null));
        Assert.AreEqual("[Final Attack] 25%", SkillText.Fill("#c[Final Attack]# #prop%", name => name == "prop" ? 25 : null));
    }
}
