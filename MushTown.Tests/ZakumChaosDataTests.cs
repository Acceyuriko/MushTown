using System.Text.Json;
using MushTown.Exporter;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class ZakumChaosDataTests
{
    private static readonly int[] Arms = { 8800103, 8800104, 8800105, 8800106, 8800107, 8800108, 8800109, 8800110 };
    private static readonly int[] Petrified = { 8800130, 8800131, 8800132, 8800133, 8800134, 8800135, 8800136, 8800137 };
    private static readonly int[] Statues = { 8800111, 8800112, 8800113, 8800114, 8800115 };
    private static readonly int[] ExtraMobs = { 8800116, 8800117, 8800120, 8800118 };

    private static IEnumerable<int> AllChaosIds =>
        new[] { 8800102 }.Concat(Arms).Concat(Petrified).Concat(Statues).Concat(ExtraMobs);

    private static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "mob", "8800102.json")))
                return d.FullName;
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: run `zakum` first");
        }
    }

    private static MobData LoadMob(string assetsDir, int id)
    {
        string path = Path.Combine(assetsDir, "mob", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"missing mob json: {path}");
        return JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
    }

    // The MobGage boss-bar fields (T-20261220213444): the body has a MobGage entry
    // (Gage, its info hpTag pair, and the BossList family icon it points at); an arm
    // has no entry, so no Gage and no icon (its hpTag stays 0: the WZ info has none).
    [TestMethod]
    public void GageFields_BodyHasThem_ArmDoesNot()
    {
        string assetsDir = Path.Combine(Root(), "assets");
        var body = LoadMob(assetsDir, 8800102);
        Assert.IsTrue(body.Gage, "8800102 must wear the top boss bar");
        Assert.AreEqual(4, body.HpTagColor);
        Assert.AreEqual(5, body.HpTagBgcolor);
        Assert.AreEqual("ui/boss_icon_1.png", body.GageIcon);
        Assert.IsTrue(File.Exists(Path.Combine(assetsDir, body.GageIcon)), "the reused family icon is exported");

        var arm = LoadMob(assetsDir, 8800103);
        Assert.IsFalse(arm.Gage, "an arm never wears the top bar");
        Assert.AreEqual("", arm.GageIcon);
    }

    [TestMethod]
    public void AllChaosZakumMobs_HaveValidDataArtAndOnlyTheBodyDrops()
    {
        string root = Root();
        string assetsDir = Path.Combine(root, "assets");
        var serverAssets = new ServerAssets(assetsDir);

        foreach (int id in AllChaosIds)
        {
            var mob = LoadMob(assetsDir, id);
            Assert.AreEqual(id, mob.MobId);
            Assert.IsFalse(string.IsNullOrEmpty(mob.Name), $"mob {id} has no name");
            Assert.IsTrue(mob.MaxHp > 0, $"mob {id} has bad MaxHp");

            if (mob.Spine != null)
            {
                Assert.IsTrue(File.Exists(Path.Combine(assetsDir, mob.Spine.Rig)), $"mob {id} missing rig {mob.Spine.Rig}");
                Assert.IsTrue(mob.Spine.Actions.ContainsKey("die1"), $"mob {id} missing die1");
                Assert.IsTrue(mob.Spine.Actions.ContainsKey(mob.Spine.Idle), $"mob {id} missing idle {mob.Spine.Idle}");
            }
            else
            {
                Assert.IsTrue(mob.Actions.Any(a => a.Name == mob.Idle), $"mob {id} missing idle {mob.Idle}");
                Assert.IsTrue(mob.Actions.Any(a => a.Name == "hit1"), $"mob {id} missing hit1");
                Assert.IsTrue(mob.Actions.Any(a => a.Name == "die1"), $"mob {id} missing die1");
                foreach (var action in mob.Actions)
                {
                    Assert.IsTrue(action.Frames.Count > 0, $"mob {id} action {action.Name} empty");
                    foreach (var frame in action.Frames)
                    {
                        Assert.IsTrue(frame.Delay > 0, $"mob {id} action {action.Name} bad delay");
                        Assert.IsTrue(File.Exists(Path.Combine(assetsDir, frame.Image)), $"mob {id} missing {frame.Image}");
                    }
                }
            }

            // ServerAssets.Mob also validates drops/{id}.json exists and matches id.
            var stats = serverAssets.Mob(id);
            Assert.AreEqual(mob.MaxHp, stats.Hp, $"mob {id} ServerAssets HP mismatch");
            string dropPath = Path.Combine(root, "drops", $"{id}.json");
            var drop = JsonSerializer.Deserialize<DropData>(File.ReadAllText(dropPath))!;
            Assert.AreEqual(id, drop.MobId);
            if (id == 8800102) continue; // the body's table pays (T-20261220213451): DropTableTests reads it
            Assert.AreEqual(0, drop.MesoMin);
            Assert.AreEqual(0, drop.MesoMax);
            Assert.AreEqual(0, drop.Items.Count);
        }
    }

    [TestMethod]
    public void BodyAndArms_HaveWikiVerifiedLongHp_AndCompleteTables()
    {
        string assetsDir = Path.Combine(Root(), "assets");
        var body = LoadMob(assetsDir, 8800102);
        Assert.AreEqual(56_700_000_000L, body.MaxHp);
        Assert.IsTrue(body.MaxHp > int.MaxValue);
        Assert.IsTrue(body.Boss);
        Assert.IsTrue(body.NoFlip);
        Assert.AreEqual(1_000_000, body.HpRecovery);
        Assert.AreEqual(100, body.MpRecovery);
        CollectionAssert.AreEqual(new[] { "", "3", "4" }, body.Spine!.Looks);

        Assert.AreEqual(9, body.Attacks!.Count);
        var atk3 = body.Attacks.Single(a => a.Index == 3);
        Assert.AreEqual(99, atk3.FixDamR);
        Assert.AreEqual(123, atk3.Disease);
        Assert.AreEqual(3, atk3.Level);
        Assert.IsTrue(atk3.Knockback);
        var atk6 = body.Attacks.Single(a => a.Index == 6);
        Assert.AreEqual(100, atk6.FixDamR);
        Assert.IsTrue(atk6.Magic);
        Assert.IsTrue(atk6.StopByBind);
        Assert.IsFalse(string.IsNullOrEmpty(atk6.Speak));
        var atk7 = body.Attacks.Single(a => a.Index == 7);
        Assert.AreEqual(30, atk7.FixDamR);
        Assert.AreEqual(126, atk7.Disease);
        Assert.AreEqual(18, atk7.Level);
        Assert.IsNotNull(body.Attacks.Single(a => a.Index == 8).CallSkill);
        Assert.AreEqual(170, body.Attacks.Single(a => a.Index == 8).CallSkill!.Skill);
        Assert.AreEqual(5, body.Skills!.Count);
        CollectionAssert.AreEquivalent(
            new[] { "176/29", "201/162", "201/172", "170/1", "201/175" },
            body.Skills.Select(s => $"{s.Skill}/{s.Level}").ToArray());

        for (int i = 0; i < Arms.Length; i++)
        {
            var arm = LoadMob(assetsDir, Arms[i]);
            Assert.AreEqual(10_500_000_000L, arm.MaxHp, $"arm {Arms[i]}");
            Assert.IsTrue(arm.MaxHp > int.MaxValue);
            Assert.IsTrue(arm.Boss);
            CollectionAssert.AreEqual(new[] { Petrified[i] }, arm.Revive);
            bool hasGrab = Arms[i] is not (8800106 or 8800110);
            Assert.AreEqual(hasGrab ? 4 : 3, arm.Skills!.Count, $"arm {Arms[i]} skill count");
            Assert.AreEqual(hasGrab, arm.Skills.Any(s => s.Skill == 123 && s.Level == 75), $"arm {Arms[i]} grab skill");
            Assert.AreEqual(hasGrab ? 1 : 0, arm.Attacks?.Count ?? 0, $"arm {Arms[i]} attack count");
        }
    }

    [TestMethod]
    public void SummonsAndMobSkills_ExportCompleteChains()
    {
        string assetsDir = Path.Combine(Root(), "assets");
        foreach (int id in new[] { 8800112, 8800113, 8800114, 8800115 })
            Assert.AreEqual("fly", LoadMob(assetsDir, id).Idle, $"statue {id} should use fly idle");
        CollectionAssert.AreEqual(new[] { 8800116, 8800116 }, LoadMob(assetsDir, 8800115).Revive);
        CollectionAssert.AreEqual(new[] { 8800120 }, LoadMob(assetsDir, 8800117).Revive);

        var table = JsonSerializer.Deserialize<MobSkillTable>(File.ReadAllText(Path.Combine(assetsDir, "mobskill.json")))!;
        Assert.IsTrue(table.Skills.Count >= 32, $"expected at least 32 mobskills (27 Zakum + 5 Gollux + CRA), got {table.Skills.Count}");
        foreach (var (skId, skLv) in new[] { (123, 52), (142, 8), (145, 26), (171, 7), (188, 3) })
            Assert.IsNotNull(table.Find(skId, skLv), $"missing Gollux mobskill {skId}/{skLv}");
        Assert.AreEqual(100, table.Find(176, 25)!.FixDamR);
        Assert.AreEqual(100, table.Find(176, 26)!.FixDamR);
        Assert.AreEqual(100, table.Find(176, 27)!.FixDamR);
        Assert.AreEqual(125, table.Find(123, 75)!.AffectedOtherSkillId);
        Assert.AreEqual(39, table.Find(123, 75)!.AffectedOtherSkillLev);
        Assert.AreEqual(2, table.Find(125, 39)!.FixDamR);
        Assert.AreEqual(50, table.Find(126, 18)!.X);
        Assert.IsTrue(table.Find(126, 18)!.LimitMoveSkill);
        Assert.AreEqual(10, table.Find(201, 172)!.Summons!.Count);
        CollectionAssert.AreEqual(new[] { 8800117 }, table.Find(201, 162)!.Summons);
        CollectionAssert.AreEqual(new[] { 8800118 }, table.Find(201, 175)!.Summons);
        Assert.AreEqual(19500, table.Find(214, 13)!.CastingTime);
        Assert.IsNotNull(table.Find(136, 9));
    }

    [TestMethod]
    public void ExcludedZakumIds_AreNotExported()
    {
        string root = Root();
        var excluded = new[] { 8800100, 8800101, 8800119, 8800035, 8800000, 8800001, 8800002, 8800020, 8800021 }
            .Concat(Enumerable.Range(8800141, 8))
            .Concat(Enumerable.Range(8800003, 13))
            .Concat(Enumerable.Range(8800023, 12));
        foreach (int id in excluded)
        {
            Assert.IsFalse(File.Exists(Path.Combine(root, "assets", "mob", $"{id}.json")), $"mob {id} must not be exported");
            Assert.IsFalse(Directory.Exists(Path.Combine(root, "assets", "spineboss", id.ToString())), $"spineboss {id} must not be exported");
            Assert.IsFalse(File.Exists(Path.Combine(root, "drops", $"{id}.json")), $"drop {id} must not be exported");
        }
    }

    [TestMethod]
    public void Map280030000_HasBossInfoAndBgm()
    {
        string assetsDir = Path.Combine(Root(), "assets");
        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assetsDir, "maps", "280030000.json")))!;
        Assert.AreEqual(8800102, map.Info.BossMobId);
        Assert.AreEqual(12, map.Info.FieldType);
        Assert.AreEqual(211042300, map.Info.ReturnMap);
        Assert.AreEqual(211042300, map.Info.ForcedReturn);
        Assert.IsTrue(map.Info.ReviveCurFieldOfNoTransfer);
        Assert.AreEqual(-332, map.Info.ReviveX);
        Assert.AreEqual(-32, map.Info.ReviveY);
        Assert.AreEqual(2000, map.Info.ReviveNotDamagedMs);
        Assert.AreEqual(10, map.Info.ConsumeItemCoolTime);
        Assert.AreEqual("Bgm06/WelcomeToTheHell", map.Info.Bgm);
        Assert.IsTrue(File.Exists(Path.Combine(assetsDir, "sound", $"{SoundKey.FromBgm(map.Info.Bgm)}.wav")));
        Assert.AreEqual(2030010, map.Npcs.Single().NpcId);
    }

    [TestMethod]
    public void ResolveMaxHp_OverridesOnlyChaosZakumBodyAndArms()
    {
        Assert.AreEqual(56_700_000_000L, Export.ResolveMaxHp(8800102, 2_100_000_000L));
        Assert.AreEqual(10_500_000_000L, Export.ResolveMaxHp(8800103, 2_099_999_999L));
        Assert.AreEqual(5_000_000L, Export.ResolveMaxHp(8800130, 5_000_000L));
        Assert.AreEqual(7_000_000L, Export.ResolveMaxHp(8800002, 7_000_000L));
    }

    [TestMethod]
    public void MobDataIdle_FallsBackToFly()
    {
        var mob = new MobData();
        mob.Actions.Add(new MobAction { Name = "fly", Frames = { new MobFrame { OriginY = 209 } } });
        Assert.AreEqual("fly", mob.Idle);
        Assert.AreEqual(209f, mob.BodyHeight);
    }
}
