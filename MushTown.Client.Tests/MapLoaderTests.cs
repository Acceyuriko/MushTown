using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class MapLoaderTests
{
    private const string Minimal = """
        {
          "MapId": 1,
          "Info": { "Bgm": "Bgm00/SleepyWood", "ReturnMap": 1, "SpawnX": 10, "SpawnY": 100 },
          "Footholds": [ { "X1": 0, "Y1": 100, "X2": 100, "Y2": 100 } ],
          "MiniMap": {}
        }
        """;

    private static string WriteMap(string json)
    {
        string dir = Path.Combine(Path.GetTempPath(), $"map-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(dir, "maps"));
        File.WriteAllText(Path.Combine(dir, "maps", "1.json"), json);
        return dir;
    }

    private static string WriteSpineMap(bool json = true, bool page = true)
    {
        string dir = WriteMap(Minimal.Replace("\"MiniMap\": {}",
            "\"MiniMap\": {}, \"Backs\": [ { \"Image\": \"\", \"Spine\": \"mapspine/1/0.json\" } ]"));
        Directory.CreateDirectory(Path.Combine(dir, "mapspine", "1"));
        if (json)
            File.WriteAllText(Path.Combine(dir, "mapspine", "1", "0.json"),
                """{"fps":30,"pages":["a.png"],"pma":true,"slots":[{"blend":0,"tris":[],"uvs":[],"frames":[{"v":[],"c":[],"p":0}]}]}""");
        if (page) File.WriteAllBytes(Path.Combine(dir, "mapspine", "1", "a.png"), Array.Empty<byte>());
        return dir;
    }

    // A map whose WZ has no miniMap exports an empty MiniMap: the loader accepts it.
    [TestMethod]
    public void Load_EmptyMiniMap_IsAllowed()
    {
        string dir = WriteMap(Minimal);
        try
        {
            var loaded = MapLoader.Load(dir, 1);
            Assert.AreEqual("", loaded.Map.MiniMap.Image);
        }
        finally { Directory.Delete(dir, true); }
    }

    // An image with no size is a stale export, not a map without a minimap.
    [TestMethod]
    public void Load_MiniMapImageWithoutSize_IsStale()
    {
        string dir = WriteMap(Minimal.Replace("\"MiniMap\": {}", "\"MiniMap\": { \"Image\": \"minimap/1.png\" }"));
        try
        {
            Assert.ThrowsException<InvalidDataException>(() => MapLoader.Load(dir, 1));
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void Load_EmptyBgm_IsStale()
    {
        string dir = WriteMap(Minimal.Replace("\"Bgm\": \"Bgm00/SleepyWood\"", "\"Bgm\": \"\""));
        try
        {
            Assert.ThrowsException<InvalidDataException>(() => MapLoader.Load(dir, 1));
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void Load_SpineMap_ReadsClipAndPage()
    {
        string dir = WriteSpineMap();
        try
        {
            var loaded = MapLoader.Load(dir, 1);
            Assert.AreEqual(1, loaded.Spines.Count);
            Assert.AreEqual("a.png", loaded.Spines["mapspine/1/0.json"].Pages[0]);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void Load_MissingSpineJson_IsInvalid()
    {
        string dir = WriteSpineMap(json: false);
        try { Assert.ThrowsException<InvalidDataException>(() => MapLoader.Load(dir, 1)); }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void Load_MissingSpinePage_IsInvalid()
    {
        string dir = WriteSpineMap(page: false);
        try { Assert.ThrowsException<InvalidDataException>(() => MapLoader.Load(dir, 1)); }
        finally { Directory.Delete(dir, true); }
    }
}
