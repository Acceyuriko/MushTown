using MushTown.Exporter;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Tests;

[TestClass]
public sealed class HairExportTests
{
    [TestMethod]
    public void HairFrames_MoreThanTheBodyPass_FewerFail()
    {
        Assert.IsTrue(Export.HairFramesCover("hair", 1, 1));
        Assert.IsTrue(Export.HairFramesCover("hair", 4, 1));
        Assert.IsFalse(Export.HairFramesCover("hair", 2, 3));
        Assert.IsFalse(Export.HairFramesCover("hair", 0, 1));
    }

    // Ciel Hair's jump holds 4 frames (its walk pictures) and the body's holds 1: all 4 go out, each with the hair of one walk
    // frame, and the body under them stays its one frame.
    [TestMethod]
    public void CielHairJump_ExportsAllFourHairFramesOverTheBodysOne()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) Assert.Inconclusive("needs the WZ data");
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var zNames = baseRoot.Find("zmap.img")!.Nodes.Select(z => z.Text).ToList();
        var output = Directory.CreateTempSubdirectory("mushtown-hair-");
        try
        {
            foreach (string action in new[] { "walk1", "jump" })
                Assert.IsTrue(Export.ExportAvatarPart(baseRoot, chara, output.FullName, action, "hair", 45000, zNames, new HashSet<string>()));

            var walk = Frames(output.FullName, "walk1");
            var jump = Frames(output.FullName, "jump");
            Assert.AreEqual(4, jump.Count);
            for (int i = 0; i < jump.Count; i++)
            {
                Assert.AreEqual(200, jump[i].Delay);
                var stride = walk[i].Parts.Select(p => Pixels(output.FullName, p)).ToHashSet();
                Assert.IsTrue(jump[i].Parts.Count > 0);
                Assert.IsTrue(jump[i].Parts.All(p => stride.Contains(Pixels(output.FullName, p))), $"jump {i} is not walk1 {i}'s hair");
            }
            Assert.AreEqual(4, jump.Select(f => string.Concat(f.Parts.Select(p => Pixels(output.FullName, p)))).Distinct().Count());
            var bodyJump = Directory.GetFiles(Path.Combine(output.FullName, "chara", "body", "jump")).Select(Path.GetFileName);
            Assert.IsTrue(bodyJump.All(f => f!.StartsWith("0_")), "the extra hair frames add no body pictures");
        }
        finally
        {
            output.Delete(true);
        }
    }

    private static List<CharaFrame> Frames(string outDir, string action) =>
        System.Text.Json.JsonSerializer.Deserialize<CharaData>(
            File.ReadAllText(Path.Combine(outDir, "chara", "hair", "00045000", $"{action}.json")))!.Frames;

    private static string Pixels(string outDir, CharaPart part) =>
        Convert.ToBase64String(File.ReadAllBytes(Path.Combine(outDir, part.Image)));
}
