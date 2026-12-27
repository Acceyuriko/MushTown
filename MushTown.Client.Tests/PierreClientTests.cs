using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class PierreClientTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        }
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void PierreFireArt_And_BuffLayoutAnchor_ArePresent()
    {
        string root = RepoRoot();
        string fireJson = Path.Combine(root, "assets", "effect", "pierre_fire.json");
        Assert.IsTrue(File.Exists(fireJson), "missing assets/effect/pierre_fire.json (run: dotnet run --project MushTown.Exporter -- cra)");
        var seq = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(fireJson))!;
        Assert.IsTrue(seq.Frames.Count > 0, "pierre_fire.json has no frames");
        foreach (var f in seq.Frames)
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");

        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "layouts", "panel-buff.json")));
        Assert.IsTrue(doc.RootElement.TryGetProperty("pierreHatUp", out var hatUp));
        Assert.AreEqual(52, hatUp.GetInt32());
    }

    [TestMethod]
    public void PierreGroundHazard_RoundTripsWireEncoding()
    {
        var evt = new HazardSpawnEvent(99, CraData.PierreMap, Net.HazardGround, "pierre_fire", 700f, CraData.PierreGroundY, CraData.PierreGroundY, 1f, 4000, 0, -1, 0);
        byte[] frame = Net.Frame(evt);
        var reader = new NetReader();
        byte[] payload = reader.Feed(frame, frame.Length).Single();
        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var br = new BinaryReader(ms);
        Assert.AreEqual(evt, HazardSpawnEvent.Decode(br));
    }

    [TestMethod]
    public void CraBosses_HaveNonEmptyGageIcons()
    {
        string root = RepoRoot();
        foreach (int mobId in new[] { 8900000, 8900001, 8900002, 8910000, 8920000, 8920001, 8920002, 8930000 })
        {
            string mobPath = Path.Combine(root, "assets", "mob", $"{mobId}.json");
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(mobPath))!;
            Assert.IsTrue(mob.Gage, $"mob {mobId} missing Gage=true");
            Assert.IsFalse(string.IsNullOrEmpty(mob.GageIcon), $"mob {mobId} has empty GageIcon");
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", mob.GageIcon)), $"mob {mobId} missing GageIcon file {mob.GageIcon}");
        }
    }

    [TestMethod]
    public void GolluxRewardAndVonBonRealm_AreBossBattleMaps_AndSanitizeDirtyReturnMap()
    {
        var isBattle = typeof(MushTownGame).GetMethod("IsBossBattleMap", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, new[] { typeof(int) })!;
        var isReady = typeof(MushTownGame).GetMethod("IsBossReadyMap", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, new[] { typeof(int) })!;
        Assert.IsTrue((bool)isBattle.Invoke(null, new object[] { GolluxData.RewardMap })!);
        Assert.IsTrue((bool)isBattle.Invoke(null, new object[] { CraData.VonBonRealmMap })!);
        Assert.IsFalse((bool)isReady.Invoke(null, new object[] { GolluxData.RewardMap })!, "reward map must not wait for BossReady");

        using var game = TestGame.Loaded("cra-reward-sanitize.png", new CharaSlot { Level = 200 });
        var dirty = new CharaSlot { BossReturnMap = GolluxData.RewardMap };
        Assert.AreEqual(SaveStore.StartMap, game.SanitizeBossReturnMap(dirty));
        var zero = new CharaSlot { BossReturnMap = 0 };
        Assert.AreEqual(SaveStore.StartMap, game.SanitizeBossReturnMap(zero));
        var valid = new CharaSlot { BossReturnMap = 100000000 };
        Assert.AreEqual(100000000, game.SanitizeBossReturnMap(valid));
    }

    [TestMethod]
    public void HealDamageSkin_And_BossNoFlinch_And_ReactorAt_Work()
    {
        string root = RepoRoot();
        string healPath = Path.Combine(root, "assets", "effect", "healdmg.json");
        Assert.IsTrue(File.Exists(healPath), "missing assets/effect/healdmg.json (run: dotnet run --project MushTown.Exporter -- export)");
        var heal = JsonSerializer.Deserialize<DmgData>(File.ReadAllText(healPath))!;
        Assert.AreEqual(10, heal.Digits.Count);
        Assert.AreEqual(10, heal.Red1.Count);
        foreach (var d in heal.Digits.Concat(heal.Red1))
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", d.Image)), $"missing {d.Image}");

        using var game = TestGame.Loaded("cra-fix-check.png", new CharaSlot { Level = 200 });
        var spawn = typeof(MushTownGame).GetMethod("ApplySpawnFull", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var hit = typeof(MushTownGame).GetMethod("ApplyHit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var numbers = TestGame.Get<List<FloatingNumber>>(game, "_numbers");

        // Non-Spine Boss=true mobs (Pierre 8900000 & Von Bon 8910000) skip hit1 on normal hit, enter hit1 on SetBound(true).
        spawn.Invoke(game, new object[] { 101, CraData.PierrePurpleMob, 500f, 551f, 80_000_000_000L, 80_000_000_000L, false, "stand", 0 });
        hit.Invoke(game, new object[] { 101, 5000L, 79_999_995_000L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual("stand", mobs[101].Action, "Pierre must not switch to hit1 on ordinary hit");
        mobs[101].SetBound(true);
        Assert.AreEqual("hit1", mobs[101].Action, "bound boss must still enter hit1");

        spawn.Invoke(game, new object[] { 103, CraData.VonBonBossMob, 200f, 455f, 100_000_000_000L, 100_000_000_000L, false, "stand", 0 });
        hit.Invoke(game, new object[] { 103, 5000L, 99_999_995_000L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual("stand", mobs[103].Action, "Von Bon must not switch to hit1 on ordinary hit");
        mobs[103].SetBound(true);
        Assert.AreEqual("hit1", mobs[103].Action, "bound Von Bon must still enter hit1");

        // Negative Damage displays green HealSkin number without triggering hit1.
        mobs[101].SetBound(false);
        numbers.Clear();
        hit.Invoke(game, new object[] { 101, -12345L, 80_000_000_000L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual(1, numbers.Count);
        Assert.AreEqual("12345", numbers[0].Text);
        Assert.AreEqual(FloatingNumber.HealSkin, numbers[0].Skin);
        Assert.AreEqual("stand", mobs[101].Action, "heal hit must not play hit1");

        // Ordinary mob (Boss=false) still switches to hit1.
        spawn.Invoke(game, new object[] { 102, 100000, 300f, 551f, 1000L, 1000L, false, "stand", 0 });
        hit.Invoke(game, new object[] { 102, 100L, 900L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual("hit1", mobs[102].Action, "normal mob must still flinch into hit1");

        // ApplyHazardSpawn maps orb TargetX from StartY so rightward orbs flip horizontally.
        var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
        mapSession.StandUp(CraData.VonBonMap);
        var spawnHazard = typeof(MushTownGame).GetMethod("ApplyHazardSpawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        spawnHazard.Invoke(game, new object[] { new HazardSpawnEvent(555, CraData.VonBonMap, Net.HazardOrb, "vonbon_ball", -120f, 405f, 760f, 250f, 0, 0, -1, 0) });
        var hazards = TestGame.Get<System.Collections.IList>(game, "_clientHazards");
        Assert.AreEqual(1, hazards.Count);
        var hObj = hazards[0]!;
        Assert.AreEqual(760f, (float)hObj.GetType().GetField("TargetX")!.GetValue(hObj)!);
        Assert.AreEqual("vonbon_ball", (string)hObj.GetType().GetField("ArtKey")!.GetValue(hObj)!);

        // ReactorAt skips hidden 1058017 after boss stage > 0 and skips missing textures cleanly.
        TestGame.Set(game, "_bossStage", 1);
        Assert.IsNull(game.ReactorAt(0, 0));
    }
}
