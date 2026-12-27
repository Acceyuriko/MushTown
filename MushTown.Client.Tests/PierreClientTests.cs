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
}
