using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class VonBonClientTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void VonBonEffects_AndBossGageIcon_AreExported()
    {
        string root = RepoRoot();
        foreach (string key in new[] { "vonbon_ball", "vonbon_crack_plus", "vonbon_crack_minus", "vonbon_shadow", "vonbon_collapse" })
        {
            string json = Path.Combine(root, "assets", "effect", $"{key}.json");
            Assert.IsTrue(File.Exists(json), $"missing assets/effect/{key}.json (run: dotnet run --project MushTown.Exporter -- cra)");
            var seq = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(json))!;
            Assert.IsTrue(seq.Frames.Count > 0, $"empty {key}.json");
            foreach (var f in seq.Frames)
                Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");
        }

        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "assets", "mob", "8910000.json")))!;
        Assert.IsTrue(mob.Gage);
        Assert.IsFalse(string.IsNullOrEmpty(mob.GageIcon));
        Assert.IsTrue(File.Exists(Path.Combine(root, "assets", mob.GageIcon)));
    }

    [TestMethod]
    public void VonBonOrbHazard_RoundTripsWireEncoding()
    {
        var evt = new HazardSpawnEvent(123, CraData.VonBonMap, Net.HazardOrb, "vonbon_ball", 100f, 405f, -900f, 250f, 0, 100, -1, 0);
        byte[] frame = Net.Frame(evt);
        var reader = new NetReader();
        byte[] payload = reader.Feed(frame, frame.Length).Single();
        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var br = new BinaryReader(ms);
        Assert.AreEqual(evt, HazardSpawnEvent.Decode(br));
    }
}
