using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class ZakumEntryMapTests
{
    private const int ZakumEntry = 211042300;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    // Zakum's west00 uses the pv/1 art, is the one marked Return door, and the other two doors stay as they were.
    [TestMethod]
    public void Zakum_West00_IsTheOnlyReturnDoor_WithEightFrames()
    {
        var map = LoadMap(ZakumEntry);
        var west = map.Portals.Single(p => p.Pn == "west00");
        Assert.IsTrue(west.Return);
        Assert.AreEqual(PortalRules.NoTarget, west.Tm);
        Assert.AreEqual(8, west.Frames.Count);
        Assert.IsTrue(west.Frames.All(f => f.Image.StartsWith("portal/pv/1/", StringComparison.Ordinal)));
        foreach (var frame in west.Frames)
            Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", frame.Image)), $"missing portal art: {frame.Image}");

        var ps = map.Portals.Single(p => p.Pn == "ps00");
        Assert.IsFalse(ps.Return);
        Assert.AreEqual(0, ps.Frames.Count);
        var spawn = map.Portals.Single(p => p.Pn == "sp");
        Assert.IsFalse(spawn.Return);
        Assert.AreEqual(0, spawn.Frames.Count);

        var returns = Directory.GetFiles(Path.Combine(Root, "assets", "maps"), "*.json")
            .Select(file => JsonSerializer.Deserialize<MapData>(File.ReadAllText(file))!)
            .SelectMany(m => m.Portals.Where(p => p.Return).Select(p => (m.MapId, p.Pn)))
            .OrderBy(x => x.MapId)
            .ThenBy(x => x.Pn, StringComparer.Ordinal)
            .ToList();
        CollectionAssert.AreEqual(
            new[]
            {
                (CraData.LobbyMap, "goOut00"),
                (CraData.LobbyMap, "goOut01"),
                (ZakumEntry, "west00"),
                (PapulatusData.LobbyMap, "out00"),
                (PapulatusData.LobbyMap, "out01"),
                (PinkBeanData.LobbyMap, "out00"),
                (CygnusData.LobbyMap, "out00"),
                (PrincessNoData.LobbyMap, "out00"),
                (GolluxData.LobbyMap, "out00"),
            },
            returns,
            "only CRA lobby goOut00/goOut01, Zakum west00, Papulatus lobby out00/out01, Pink Bean lobby out00, Cygnus lobby out00, Princess No plaza out00, and Gollux lobby out00 are return doors");
    }

    // The event sign 9000453 is gone from the map and from the assets; Adobis stays.
    [TestMethod]
    public void Zakum_EventSignRemoved_AdobisStays()
    {
        var map = LoadMap(ZakumEntry);
        CollectionAssert.AreEqual(new[] { 2030008 }, map.Npcs.Select(n => n.NpcId).ToArray());
        Assert.IsFalse(File.Exists(Path.Combine(Root, "assets", "npc", "9000453.json")));
        Assert.IsFalse(File.Exists(Path.Combine(Root, "assets", "npc", "9000453.png")));
        foreach (string file in Directory.GetFiles(Path.Combine(Root, "assets", "maps"), "*.json"))
        {
            var other = JsonSerializer.Deserialize<MapData>(File.ReadAllText(file))!;
            Assert.IsFalse(other.Npcs.Any(n => n.NpcId == 9000453), $"map {other.MapId} still has NPC 9000453");
        }
    }

    // The other 33 boss entry maps keep every door as it was: none is marked Return.
    [TestMethod]
    public void OtherBossEntryMaps_HaveNoReturnDoor()
    {
        string path = Path.Combine(Root, "assets", "bossparty.json");
        Assert.IsTrue(File.Exists(path), "needs exported assets/bossparty.json");
        var party = JsonSerializer.Deserialize<BossPartyData>(File.ReadAllText(path))!;
        var entryMaps = party.Families
            .SelectMany(f => f.Difficulties)
            .Select(d => d.EnterFieldId)
            .Distinct()
            .ToList();
        Assert.AreEqual(36, entryMaps.Count);
        foreach (int mapId in entryMaps.Where(id => id != ZakumEntry && id != GolluxData.LobbyMap && id != CraData.LobbyMap && id != CygnusData.LobbyMap && id != PrincessNoData.LobbyMap && id != PinkBeanData.LobbyMap && id != PapulatusData.LobbyMap))
            Assert.IsFalse(LoadMap(mapId).Portals.Any(p => p.Return), $"map {mapId} has a return door");
    }
}
