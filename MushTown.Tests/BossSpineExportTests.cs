using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using MushTown.Exporter;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Tests;

// The exported 8800102 rig: counts matched the WZ probe, durations are the
// real animation lengths, and the directory holds one rig json, its 20
// content-hashed atlas pages and the two phaseAtlas body pages (no baked
// per-frame meshes).
[TestClass]
public sealed class BossSpineExportTests
{
    private static string Assets()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json")))
                return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: run export first");
        }
    }

    [TestMethod]
    public void Zakum8800102_ExportHasExpectedCountsDurationsAndPages()
    {
        string dir = Path.Combine(Assets(), "spineboss", "8800102");
        string jsonPath = Path.Combine(dir, "rig.json");
        Assert.IsTrue(File.Exists(jsonPath), "missing 8800102 rig.json: run `spineboss 8800102`");
        var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(jsonPath))!;

        Assert.AreEqual(460f, rig.Width, 1e-4f);
        Assert.AreEqual(401f, rig.Height, 1e-3f);
        Assert.IsTrue(rig.NoFlip);
        Assert.AreEqual(1, rig.Skins.Count);
        Assert.AreEqual(51, rig.Bones.Count);
        Assert.AreEqual(68, rig.Slots.Count);
        Assert.AreEqual(20, rig.Pages.Count);
        Assert.AreEqual(2, rig.PhasePages.Count);
        Assert.AreEqual(12, rig.Animations.Count);
        Assert.AreEqual(8, rig.Events.Count);
        Assert.AreEqual(0, rig.Ik.Count);

        var attachments = rig.Skins.Values
            .SelectMany(skin => skin.Values)
            .SelectMany(byName => byName.Values)
            .ToList();
        Assert.AreEqual(52, attachments.Count(a => a.Type == 0), "regions");
        Assert.AreEqual(1, attachments.Count(a => a.Type == 1), "bounding boxes");
        Assert.AreEqual(0, attachments.Count(a => a.Type == 2), "plain meshes");
        Assert.AreEqual(15, attachments.Count(a => a.Type == 3), "skinned meshes");
        Assert.IsTrue(attachments.Where(a => a.Type == 0).All(a => a.Vertices.Length == 8 && a.Uvs.Length == 8 && a.Triangles.Length == 6));
        Assert.IsTrue(attachments.Where(a => a.Type == 3).All(a => a.Vertices.Length > 0 && a.Uvs.Length > 0 && a.Triangles.Length > 0));

        Assert.AreEqual(1f, rig.Animations["01_stand"].Duration, 1e-4f);
        Assert.AreEqual(30f, rig.Animations["06_attack_bust"].Duration, 1e-4f);
        Assert.AreEqual(1.9f, rig.Animations["07_die"].Duration, 1e-4f);
        Assert.AreEqual(11, rig.Animations["06_attack_bust"].DrawOrder!.Count);
        Assert.AreEqual(5, rig.Animations["06_attack_bust"].Ffd!.Count);

        Assert.AreEqual(1, Directory.GetFiles(dir, "*.json").Length, "only rig.json, no per-frame mesh json");
        Assert.AreEqual(22, Directory.GetFiles(dir, "*.png").Length, "20 atlas pages plus 2 phase pages");
        foreach (var page in rig.Pages)
        {
            string pagePath = Path.Combine(dir, page.Name);
            Assert.IsTrue(File.Exists(pagePath), $"missing page {page.Name}");
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pagePath))).ToLowerInvariant() + ".png";
            Assert.AreEqual(hash, page.Name, "page name is not its content hash");
        }
    }

    [TestMethod]
    public void Zakum8800102_PhasePagesReplaceTheMainBodyPage()
    {
        string dir = Path.Combine(Assets(), "spineboss", "8800102");
        var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(dir, "rig.json")))!;

        CollectionAssert.AreEquivalent(new[] { "3", "4" }, rig.PhasePages.Select(p => p.Key).ToArray());
        Assert.IsTrue(rig.PhasePages.All(p => p.Page == 0), "phase pages replace the zakum.png atlas page");

        var names = new[] { rig.Pages[0].Name }.Concat(rig.PhasePages.Select(p => p.Name)).ToArray();
        CollectionAssert.AllItemsAreUnique(names);
        foreach (string name in names)
        {
            string path = Path.Combine(dir, name);
            Assert.IsTrue(File.Exists(path), $"missing body page {name}");
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant() + ".png";
            Assert.AreEqual(hash, name, "phase page name is not its content hash");
            var size = PngSize(path);
            Assert.AreEqual(1023, size.Width);
            Assert.AreEqual(1024, size.Height);
        }
    }

    [TestMethod]
    public void Zakum8800102_ActionsMapWzActionNamesToAnimations()
    {
        string dir = Path.Combine(Assets(), "spineboss", "8800102");
        var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(dir, "rig.json")))!;

        Assert.AreEqual(21, rig.Actions.Count); // the WZ's 20 and our "attackAfter7", the landing
        Assert.AreEqual("04_jump_end", rig.Actions["attackAfter7"]);
        Assert.AreEqual("06_attack_bust", rig.Actions["attack4"]);
        Assert.AreEqual("07_die", rig.Actions["die1"]);
        Assert.IsFalse(rig.Actions.ContainsKey("hit1"));
        Assert.IsFalse(rig.Actions.ContainsKey("move"));
        Assert.IsTrue(rig.Actions.Values.All(name => rig.Animations.ContainsKey(name)),
            "an action targets a missing skeleton animation");
    }

    [TestMethod]
    public void Zakum8800102_MobJson_IsTheSpineMob()
    {
        string path = Path.Combine(Assets(), "mob", "8800102.json");
        Assert.IsTrue(File.Exists(path), "missing 8800102 mob json: run `spineboss 8800102`");
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;

        Assert.AreEqual(8800102, mob.MobId);
        Assert.AreEqual("Chaos Zakum", mob.Name);
        Assert.AreEqual(180, mob.Level);
        Assert.AreEqual(56_700_000_000L, mob.MaxHp);
        Assert.IsTrue(mob.Boss);
        Assert.AreEqual(0, mob.Actions.Count, "Spine mobs do not carry per-frame actions");
        Assert.IsNotNull(mob.Spine);
        var spine = mob.Spine;
        Assert.AreEqual("spineboss/8800102/rig.json", spine.Rig);
        Assert.AreEqual("stand", spine.Idle);
        Assert.AreEqual("stand", mob.Idle);
        Assert.AreEqual(460f, spine.Width, 1e-4f);
        Assert.AreEqual(401f, spine.Height, 1e-3f);
        Assert.AreEqual(spine.Height, mob.BodyHeight, 1e-3f);
        Assert.IsTrue(spine.NoFlip);
        CollectionAssert.AreEqual(new[] { "", "3", "4" }, spine.Looks);
        Assert.AreEqual(21, spine.Actions.Count);
        Assert.AreEqual("04_jump_end", spine.Actions["attackAfter7"]);
        // The stage 3 ground pictures (T-20261222220533): the green box (attack7) and the falling rock (attack8).
        CollectionAssert.AreEqual(new[] { ("attack7", 36, 3240), ("attack8", 20, 2400) },
            mob.AreaWarnings!.Select(w => (w.Name, w.Frames.Count, w.Frames.Sum(f => f.Delay))).ToArray());
        Assert.IsTrue(mob.AreaWarnings!.SelectMany(w => w.Frames).All(f => File.Exists(Path.Combine(Assets(), f.Image))));
        Assert.AreEqual((184, 232), (mob.AreaWarnings![0].Frames[6].OriginX, mob.AreaWarnings[0].Frames[6].OriginY), "the box's origin, from the WZ");
        Assert.AreEqual("06_attack_bust", spine.Actions["attack4"]);
        Assert.AreEqual("07_die", spine.Actions["die1"]);
        Assert.IsFalse(spine.Actions.ContainsKey("hit1"));
        Assert.IsFalse(spine.Actions.ContainsKey("move"));
        Assert.IsNotNull(spine.HitBlend);
        Assert.AreEqual(80, spine.HitBlend.Alpha);
        Assert.AreEqual(255, spine.HitBlend.Red);
        Assert.AreEqual(255, spine.HitBlend.Green);
        Assert.AreEqual(255, spine.HitBlend.Blue);
        Assert.AreEqual(3, spine.HitBlend.LoopCount);
        Assert.AreEqual(200, spine.HitBlend.DelayMs);
        CollectionAssert.AreEqual(new[] { "body" }, spine.HitBlend.Slots);
        Assert.AreEqual(1, spine.HitBlend.Groups);
        Assert.AreEqual(0, spine.HitBlend.MissingSlots.Count);
        Assert.AreEqual(4, spine.Effects.Count);
        Assert.AreEqual(2, spine.Effects.Select(e => e.Rig).Distinct().Count(), "blue/red alias puple");
        Assert.AreEqual(4, spine.EffectTriggers.Count);
        Assert.IsTrue(spine.EffectTriggers.All(t => t.Source.Contains("inferred")));
        CollectionAssert.AreEquivalent(new[] { "bust_1", "bust_2", "bust_3", "bust_4" },
            spine.EffectTriggers.Select(t => t.Event).ToArray());
    }

    // The arms' events are all "effect": the frame's string names the sub animation (T-20261222220524). Arm 5 (8800107) slams with the 5th hand and claps the upper row.
    [TestMethod]
    public void Zakum8800107_EffectTriggersFromTheEventStrings()
    {
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Assets(), "mob", "8800107.json")))!;
        var effects = mob.Spine!.EffectTriggers.Where(t => t.Event == "effect").Select(t => (t.EventString, t.Effect, t.Animation)).ToList();
        CollectionAssert.AreEquivalent(new[]
        {
            ("03_attack(Smash)_hand_05", "attack_01_effect", "03_attack(Smash)_hand_05"),
            ("03_attack(Smash)_hand_05[2.5sec]", "attack_01_effect", "03_attack(Smash)_hand_05[2.5sec]"),
            ("04_Arm_Attack02[Clap]_01", "04_Arm_attack01-01", "04_Arm_Attack02[Clap]_01"),
        }, effects);
    }

    [TestMethod]
    public void Zakum8800102_SpineEffectHasOnlyTwoUniqueRigs()
    {
        string dir = Path.Combine(Assets(), "spineboss", "8800102");
        var body = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(dir, "effects", "body_attack", "rig.json")))!;
        var puple = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(dir, "effects", "puple", "rig.json")))!;
        Assert.AreEqual(8, body.Pages.Count);
        Assert.AreEqual(3, puple.Pages.Count);
        CollectionAssert.AreEquivalent(new[] { "bust_1", "bust_2", "bust_3", "bust_4" }, body.Animations.Keys.ToArray());
        CollectionAssert.AreEquivalent(new[] { "blue", "puple", "red" }, puple.Animations.Keys.ToArray());
        Assert.AreEqual(9, Directory.GetFiles(Path.Combine(dir, "effects", "body_attack")).Length, "8 pages and rig.json");
        Assert.AreEqual(4, Directory.GetFiles(Path.Combine(dir, "effects", "puple")).Length, "3 pages and rig.json");
    }

    [TestMethod]
    public void Julieta9402270_UsesInfoDefaultSkinAndLoads22Pages()
    {
        string dir = Path.Combine(Assets(), "spineboss", "9402270");
        Assert.IsTrue(File.Exists(Path.Combine(dir, "rig.json")), "missing 9402270 rig.json: run `spineboss 9402270`");
        var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(dir, "rig.json")))!;
        Assert.AreEqual("phase0", rig.DefaultSkin);
        Assert.AreEqual(5, rig.Skins.Count);
        Assert.IsTrue(rig.Skins.ContainsKey("phase0"));
        Assert.AreEqual(22, rig.Pages.Count);
        Assert.AreEqual(178, rig.Bones.Count);
        Assert.AreEqual(187, rig.Slots.Count);
        Assert.AreEqual(34, rig.Animations.Count);
        Assert.AreEqual(15, rig.Skins.Values.SelectMany(s => s.Values).SelectMany(a => a.Values).Count(a => a.Type == 2));
        Assert.AreEqual(61, rig.Skins.Values.SelectMany(s => s.Values).SelectMany(a => a.Values).Count(a => a.Type == 3));
        Assert.AreEqual(22, Directory.GetFiles(dir, "*.png").Length);
    }

    [TestMethod]
    public void Ursus8881000_HasSixIkAndTwoEmptyHitBlendGroups()
    {
        string path = Path.Combine(Assets(), "mob", "8881000.json");
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        Assert.IsNotNull(mob.Spine);
        Assert.AreEqual(8, mob.Spine.HitBlend!.Groups);
        Assert.AreEqual(2, mob.Spine.HitBlend.EmptyGroups);
        Assert.AreEqual(43, mob.Spine.HitBlend.Slots.Count);
        Assert.AreEqual(0, mob.Spine.HitBlend.MissingSlots.Count);
        Assert.AreEqual(7, mob.Spine.Effects.Count);
        var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(Assets(), "spineboss", "8881000", "rig.json")))!;
        Assert.AreEqual(6, rig.Ik.Count);
    }

    [TestMethod]
    public void AllFiveJson21Rigs_AreExportedAndReadable()
    {
        var counts = new Dictionary<int, int>
        {
            [8240131] = 1,
            [9402204] = 2,
            [9410866] = 8,
            [9410867] = 8,
            [9410868] = 8,
        };
        foreach (var (id, animations) in counts)
        {
            string path = Path.Combine(Assets(), "spineboss", id.ToString(), "rig.json");
            Assert.IsTrue(File.Exists(path), $"missing {id} rig.json: run `spineboss {id}`");
            var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(path))!;
            Assert.AreEqual(animations, rig.Animations.Count, $"id {id}");
            Assert.AreEqual("default", rig.DefaultSkin, $"id {id}");
        }
    }

    [TestMethod]
    public void Kapus8240147_HitBlendMatchesBackSlotIgnoringCase()
    {
        string path = Path.Combine(Assets(), "mob", "8240147.json");
        Assert.IsTrue(File.Exists(path), "missing 8240147 mob json: run `spineboss 8240147`");
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        var hit = mob.Spine!.HitBlend!;
        CollectionAssert.AreEquivalent(new[] { "body_05", "body_07" }, hit.MissingSlots);
        CollectionAssert.Contains(hit.Slots, "body_BACK");
        Assert.IsFalse(hit.Slots.Contains("body_back"));
        Assert.AreEqual(2, hit.Groups);
        Assert.IsFalse(hit.Slots.Contains("body_05"), "missing names stay only in MissingSlots");
        Assert.AreEqual(33, hit.Slots.Count);
    }

    [TestMethod]
    public void Zakum8800102_DrawOrderOffsetsKeepTheirSign()
    {
        string dir = Path.Combine(Assets(), "spineboss", "8800102");
        var rig = JsonSerializer.Deserialize<SpineRigData>(File.ReadAllText(Path.Combine(dir, "rig.json")))!;
        var frames = rig.Animations["05_teleport"].DrawOrder!;

        Assert.AreEqual(4, frames.Count);
        var t04 = frames.Single(f => Math.Abs(f.T - 0.4f) < 1e-4f);
        Assert.AreEqual(-11, t04.Offsets.Single().Offset);
        var t07 = frames.Single(f => Math.Abs(f.T - 0.7f) < 1e-4f);
        CollectionAssert.AreEqual(new[] { 15, 9 }, t07.Offsets.Select(o => o.Offset).ToArray());
    }

    // Every bulk id keeps its rig; a mob json is only valid when its WZ action
    // table has die1 (GameMobs.LoadMob requires it). 8240130 and 8240131 are
    // rig-only samples today: their actions have no die1.
    [TestMethod]
    public void BossSpineIds_AllHaveRigs_AndMobJsonOnlyWhenItHasDie1()
    {
        string assets = Assets();
        foreach (int id in Export.BossSpineIds)
        {
            Assert.IsTrue(File.Exists(Path.Combine(assets, "spineboss", id.ToString(), "rig.json")),
                $"missing {id} rig.json: run `spineboss {id}`");
            string mobPath = Path.Combine(assets, "mob", $"{id}.json");
            if (!File.Exists(mobPath)) continue;
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(mobPath))!;
            Assert.IsNotNull(mob.Spine, $"id {id}: mob json has no Spine");
            Assert.IsTrue(mob.Spine.Actions.ContainsKey("die1"), $"id {id}: mob json actions have no die1");
            Assert.IsTrue(mob.Spine.Actions.ContainsKey(mob.Spine.Idle),
                $"id {id}: mob json idle '{mob.Spine.Idle}' is not in actions");
        }
        foreach (int id in new[] { 8240130, 8240131 })
        {
            Assert.IsFalse(File.Exists(Path.Combine(assets, "mob", $"{id}.json")),
                $"id {id}: no die1, so no mob json");
            Assert.IsTrue(File.Exists(Path.Combine(assets, "spineboss", id.ToString(), "rig.json")),
                $"id {id}: rig must stay");
        }
    }

    // The exporter's no-die1 branch: 8240131 is a real 2.1 JSON rig with only a
    // move action. Export writes the rig and the "rig only" line, no mob json.
    [TestMethod]
    public void Export8240131_WithoutDie1_WritesRigButNoMobJson()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) Assert.Inconclusive("needs the WZ data");
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var output = Directory.CreateTempSubdirectory("mushtown-bossspine-");
        try
        {
            Assert.IsTrue(Export.ExportBossSpine(baseRoot, str, 8240131, output.FullName));
            Assert.IsTrue(File.Exists(Path.Combine(output.FullName, "spineboss", "8240131", "rig.json")));
            Assert.IsFalse(File.Exists(Path.Combine(output.FullName, "mob", "8240131.json")));
        }
        finally
        {
            output.Delete(true);
        }
    }

    private static (int Width, int Height) PngSize(string path)
    {
        byte[] png = File.ReadAllBytes(path);
        return (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)),
            BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
    }
}
