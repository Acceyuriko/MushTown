using System.Security.Cryptography;
using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class MapSpineExportTests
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

    // The five empty maps carry every Spine back/obj, keep their one plain
    // obj, and every referenced rig has frames and real content-hashed pages.
    [TestMethod]
    public void FiveEmptyMaps_ExportTheirSpineRigsAndPages()
    {
        string assets = Assets();
        (int Map, int Backs, int Objs, int Pages)[] expected =
        [
            (410007670, 0, 10, 4), (410013608, 2, 2, 6), (410013709, 4, 6, 12),
            (993277350, 3, 1, 4), (993297000, 5, 2, 2),
        ];
        int rigs = 0;
        foreach (var (mapId, backCount, objCount, pageCount) in expected)
        {
            var map = JsonSerializer.Deserialize<MapData>(
                File.ReadAllText(Path.Combine(assets, "maps", $"{mapId}.json")))!;
            var backs = map.Backs.Where(b => b.Spine != null).ToList();
            var objs = map.Objs.Where(o => o.Spine != null).ToList();
            Assert.AreEqual(backCount, backs.Count, $"map {mapId} Spine backs");
            Assert.AreEqual(objCount, objs.Count, $"map {mapId} Spine objs");
            Assert.AreEqual(1, map.Objs.Count(o => o.Spine == null), $"map {mapId} plain objs");
            if (mapId == 410013709)
            {
                Assert.IsTrue(backs.All(b => b.Type == 1), "410013709 backs tile horizontally");
                CollectionAssert.AreEqual(new[] { 1900, 2000, 3500, 2000 }, backs.Select(b => b.Cx).ToArray());
            }
            rigs += backs.Count + objs.Count;
            var pages = new HashSet<string>();
            foreach (string spine in backs.Select(b => b.Spine!).Concat(objs.Select(o => o.Spine!)))
            {
                string jsonPath = Path.Combine(assets, spine);
                Assert.IsTrue(File.Exists(jsonPath), $"missing {spine}");
                var data = JsonSerializer.Deserialize<SpineData>(File.ReadAllText(jsonPath))!;
                Assert.IsTrue(data.Slots.Count > 0, $"no slots: {spine}");
                Assert.IsTrue(data.Slots.All(s => s.Frames.Count > 0), $"no frames: {spine}");
                string dir = Path.GetDirectoryName(jsonPath)!;
                foreach (string page in data.Pages)
                {
                    pages.Add(page);
                    string pagePath = Path.Combine(dir, page);
                    Assert.IsTrue(File.Exists(pagePath), $"missing page {page} for {spine}");
                    string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pagePath))).ToLowerInvariant() + ".png";
                    Assert.AreEqual(hash, page, $"page name is not its content hash: {page}");
                }
            }
            Assert.AreEqual(pageCount, pages.Count, $"map {mapId} pages after content dedupe");
        }
        Assert.AreEqual(35, rigs, "total map Spine rigs");
    }

    // 993277350's BGA_02Building has RGB and alpha timelines: its baked
    // frames keep colour changes and show fully transparent slots at the
    // official fade times.
    [TestMethod]
    public void EmptyMaps_993277350_RgbAndAlphaTimelinesAreBaked()
    {
        string assets = Assets();
        bool rgbVaries = false, fadedAt2500 = false, fadedAt6333 = false;
        foreach (string file in Directory.GetFiles(Path.Combine(assets, "mapspine", "993277350"), "*.json"))
        {
            var data = JsonSerializer.Deserialize<SpineData>(File.ReadAllText(file))!;
            foreach (var slot in data.Slots)
            {
                var first = slot.Frames[0].C;
                if (slot.Frames.All(f => f.C[3] == first[3]) &&
                    slot.Frames.Any(f => f.C[0] != first[0] || f.C[1] != first[1] || f.C[2] != first[2]))
                    rgbVaries = true;
                if (slot.Frames.Count <= 190) continue;
                if (slot.Frames[75].C[3] == 0) fadedAt2500 = true;
                if (slot.Frames[190].C[3] == 0) fadedAt6333 = true;
            }
        }
        Assert.IsTrue(rgbVaries, "no slot keeps a varying RGB with the same alpha");
        Assert.IsTrue(fadedAt2500, "no slot fully transparent at 2.5 s");
        Assert.IsTrue(fadedAt6333, "no slot fully transparent at 6.333 s");
    }

    // 410013709 keeps both door objects in the map JSON: Open is hidden in the
    // default state (WestOpen), Close is the visible one (WestClose).
    [TestMethod]
    public void Map410013709_ExportsDoorHideAndTags()
    {
        string assets = Assets();
        var map = JsonSerializer.Deserialize<MapData>(
            File.ReadAllText(Path.Combine(assets, "maps", "410013709.json")))!;
        var open = map.Objs.Single(o => o.Tags == "WestOpen");
        var close = map.Objs.Single(o => o.Tags == "WestClose");
        Assert.IsTrue(open.Hide, "the open door is hidden by default");
        Assert.IsTrue(open.Spine != null && close.Spine != null);
        Assert.IsFalse(close.Hide, "the closed door stays visible");
    }

    // 410013608 marks only back 0 and the ground rig to start at a random
    // time; no other rig carries the flag.
    [TestMethod]
    public void Map410013608_RandomStartOnlyOnBack0AndGround()
    {
        string assets = Assets();
        var map = JsonSerializer.Deserialize<MapData>(
            File.ReadAllText(Path.Combine(assets, "maps", "410013608.json")))!;
        Assert.IsTrue(map.Backs[0].RandomStart, "back 0 has spineRandomStart");
        var flagged = map.Backs.Where(b => b.RandomStart).Select(b => b.Spine!)
            .Concat(map.Objs.Where(o => o.RandomStart).Select(o => o.Spine!)).ToList();
        CollectionAssert.AreEquivalent(
            new[] { "mapspine/410013608/0.json", "mapspine/410013608/3.json" }, flagged);
        foreach (int mapId in new[] { 410007670, 410013608, 410013709, 993277350, 993297000 })
        {
            var other = JsonSerializer.Deserialize<MapData>(
                File.ReadAllText(Path.Combine(assets, "maps", $"{mapId}.json")))!;
            Assert.AreEqual(mapId == 410013608 ? 1 : 0, other.Backs.Count(b => b.RandomStart), $"map {mapId} random backs");
            Assert.AreEqual(mapId == 410013608 ? 1 : 0, other.Objs.Count(o => o.RandomStart), $"map {mapId} random objs");
        }
    }

    // 410013608 back 1's fixed draw order moves the two black-fluid slots
    // behind the pillars: the first two baked slots fade in at 5.5 s.
    [TestMethod]
    public void Map410013608_Back1DrawOrder_PutsBlackFluidFirst()
    {
        string assets = Assets();
        var data = JsonSerializer.Deserialize<SpineData>(
            File.ReadAllText(Path.Combine(assets, "mapspine", "410013608", "1.json")))!;
        Assert.AreEqual(0.31, data.Slots[0].Frames[165].C[3], 0.02);
        Assert.AreEqual(0.35, data.Slots[1].Frames[165].C[3], 0.02);
    }
}
