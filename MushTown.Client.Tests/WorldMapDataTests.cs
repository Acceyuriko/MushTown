using System.Text.Json;
using MushTown.Client;

namespace MushTown.Client.Tests;

// The exported world map file (assets/ui/worldmap.json): the worlds of the first combo and the
// Arcane River pages. Like the quest chain sim, this reads the exported assets (run the export first).
[TestClass]
public class WorldMapDataTests
{
    private static WorldMapData Load()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string path = Path.Combine(root, "assets", "ui", "worldmap.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<WorldMapData>(File.ReadAllText(path))!;
    }

    // The first combo lists only the worlds we have a map in, by the official names and in the official order.
    [TestMethod]
    public void Worlds_AreMapleWorldGrandisAndArcaneRiver()
    {
        var worlds = Load().Worlds;
        CollectionAssert.AreEqual(new[] { "Maple World", "Grandis", "Arcane River" }, worlds.Select(w => w.Text).ToArray());
        CollectionAssert.AreEqual(new[] { "WorldMap", "GWorldMap", "WorldMap082" }, worlds.Select(w => w.Page).ToArray());
    }

    // Every world root has no parent; every other page hangs off one of them.
    [TestMethod]
    public void Roots_HaveNoParent()
    {
        var data = Load();
        var byName = data.Maps.ToDictionary(m => m.Name);
        foreach (var world in data.Worlds) Assert.AreEqual("", byName[world.Page].Parent);
        Assert.AreEqual(3, data.Maps.Count(m => m.Parent == ""));
    }

    // Arcane River lists Vanishing Journey, and that page holds the town, entrance (450001003),
    // passages, the first field, the two branch maps, the ARC30/40 segment maps, the cave segment
    // maps (450001200, 450001210-219), Arma's Hideout/Cave's End/Damp Falls and the three hidden
    // maps as the only nodes that open (T-20261229204608, T-20261229214935, T-20261229222629,
    // T-20261230002427, T-20261230002428).
    [TestMethod]
    public void ArcaneRiver_VanishingJourneyHoldsOurMaps()
    {
        var data = Load();
        var byName = data.Maps.ToDictionary(m => m.Name);
        var link = byName["WorldMap082"].Links.Single(l => l.ToolTip == "Vanishing Journey");
        Assert.AreEqual("WorldMap0821", link.Target);
        var page = byName["WorldMap0821"];
        Assert.AreEqual("WorldMap082", page.Parent);
        var ours = page.Nodes.Where(n => n.Ours).ToList();
        CollectionAssert.AreEqual(new[] { "Nameless Town", "Vanishing Journey Entrance", "Lakeshore", "Lake of Oblivion", "Weathered Land of Happiness", "Weathered Land of Happiness and Rage", "Weathered Land of Rage", "Weathered Land of Rage and Sorrow", "Weathered Land of Sorrow", "Weathered Land of Sorrow and Joy", "Weathered Land of Joy", "Mirage Cliff", "Lakeshore", "Fire Zone Cliff", "Rock Zone", "Fire Rock Zone", "Fire Zone", "Fire Spirit Zone", "Spirit Zone", "Cave Entrance", "Forked Road 1", "Western Cave Path 1", "Western Cave Path 2", "Eastern Cave Path 1", "Eastern Cave Path 2", "Forked Road 2", "Below the Cave", "Above the Cave", "Cave Depths", "Split Road of Destiny", "Arma's Hideout", "Cave's End", "Damp Falls", "Hidden Lakeshore", "Hidden Fire Zone", "Hidden Cave", "Subway Station Entrance" }, ours.Select(n => n.Name).ToArray());
        CollectionAssert.AreEqual(new[] { 450001000, 450001003, 450001005, 450001007, 450001010, 450001011, 450001012, 450001013, 450001014, 450001015, 450001016, 450001100, 450001105, 450001107, 450001110, 450001111, 450001112, 450001113, 450001114, 450001200, 450001210, 450001211, 450001212, 450001213, 450001214, 450001215, 450001216, 450001217, 450001218, 450001219, 450001230, 450001240, 450001250, 450001260, 450001261, 450001262, 450001002 }, ours.Select(n => n.Maps.Single()).ToArray());
    }

    // Reverse City entry, mid and end segments (T-20261230002429, T-20261230002430,
    // T-20261230002431): WorldMap0828 opens all 27 Reverse City maps.
    [TestMethod]
    public void ArcaneRiver_ReverseCityHoldsOurMaps()
    {
        var data = Load();
        var byName = data.Maps.ToDictionary(m => m.Name);
        var link = byName["WorldMap082"].Links.Single(l => l.ToolTip == "Reverse City");
        Assert.AreEqual("WorldMap0828", link.Target);
        var page = byName["WorldMap0828"];
        Assert.AreEqual("WorldMap082", page.Parent);
        var ours = page.Nodes.Where(n => n.Ours).ToList();
        CollectionAssert.AreEqual(
            new[] { "Subway Tunnel Entrance", "Subway Tunnel 1", "Subway Tunnel 2", "Subway Tunnel 3", "Subway Tunnel Refuge", "Subway Tunnel 4", "Subway Tunnel 5", "Subway Tunnel 6", "Barr's Abode", "T-Boy's Research Train 1", "T-Boy's Research Train 2", "T-Boy's Research Train 3", "Remote Subway Tunnel", "Underground Train 1", "Underground Train 2", "Underground Train 3", "Surface Train 1", "Surface Train 2", "Surface Train 3", "M Tower 1", "M Tower 2", "M Tower 3", "M Tower 4", "M Tower Top Floor", "Hidden Research Train", "Hidden Underground Train", "Hidden M Tower" },
            ours.Select(n => n.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { 450014010, 450014020, 450014030, 450014040, 450014050, 450014060, 450014070, 450014080, 450014090, 450014100, 450014110, 450014120, 450014130, 450014140, 450014150, 450014160, 450014170, 450014180, 450014190, 450014200, 450014210, 450014220, 450014230, 450014240, 450014300, 450014310, 450014320 },
            ours.Select(n => n.Maps.Single()).ToArray());
    }

    // Chu Chu Island west and east segments (T-20261230002432, T-20261230002433):
    // WorldMap0822 opens all 24 Chu Chu Island maps (450002000-020, 021, 023, 025).
    [TestMethod]
    public void ArcaneRiver_ChuChuIslandHoldsOurMaps()
    {
        var data = Load();
        var byName = data.Maps.ToDictionary(m => m.Name);
        var link = byName["WorldMap082"].Links.Single(l => l.ToolTip == "Chu Chu Island");
        Assert.AreEqual("WorldMap0822", link.Target);
        var page = byName["WorldMap0822"];
        Assert.AreEqual("WorldMap082", page.Parent);
        var ours = page.Nodes.Where(n => n.Ours).ToList();
        CollectionAssert.AreEqual(
            new[] { "Chu Chu Village", "Hill Path", "Mottled Forest 1", "Mottled Forest 2", "Mottled Forest 3", "Within Five-Color Hill", "Dealie-Bobber Forest 1", "Dealie-Bobber Forest 2", "Bitty-Bobble Forest 1", "Bitty-Bobble Forest 2", "Slurpy Forest Depths", "Chu Chu Village Entrance", "Torrent Zone 1", "Torrent Zone 2", "Torrent Zone 3", "Below the Falls", "Mountain's Mouth", "Skywhale Mountainside 1", "Skywhale Mountainside 2", "Skywhale Peak", "Colossal Tail", "Muto's Descent", "Quiet Village Path", "Back of Skywhale" },
            ours.Select(n => n.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { 450002000, 450002001, 450002002, 450002003, 450002004, 450002005, 450002006, 450002007, 450002008, 450002009, 450002010, 450002011, 450002012, 450002013, 450002014, 450002015, 450002016, 450002017, 450002018, 450002019, 450002020, 450002021, 450002023, 450002025 },
            ours.Select(n => n.Maps.Single()).ToArray());
    }

    // Yum Yum Island west, mid and east segments (T-20261230002434, T-20261230002435,
    // T-20261230002436): WorldMap0829 opens all 29 Yum Yum Island maps (450015020-300).
    [TestMethod]
    public void ArcaneRiver_YumYumIslandHoldsOurMaps()
    {
        var data = Load();
        var byName = data.Maps.ToDictionary(m => m.Name);
        var link = byName["WorldMap082"].Links.Single(l => l.ToolTip == "Yum Yum Island");
        Assert.AreEqual("WorldMap0829", link.Target);
        var page = byName["WorldMap0829"];
        Assert.AreEqual("WorldMap082", page.Parent);
        var ours = page.Nodes.Where(n => n.Ours).ToList();
        CollectionAssert.AreEqual(
            new[] { "Yum Yum Island Entrance", "Mushbud Forest 1", "Mushbud Forest 2", "Mushbud Forest 3", "Yum Yum Village", "Mushbud Forest 4", "Mushbud Forest 5", "Mushbud Forest 6", "Illiard Field Entrance", "Illiard Field 1", "Illiard Field 2", "Illiard Field 3", "Somewhere in Illiard Field", "Illiard Field 4", "Illiard Field 5", "Illiard Field 6", "Illiard Field Edge", "Fungos Forest Entrance", "Fungos Forest 1", "Fungos Forest 2", "Fungos Forest 3", "Somewhere in Fungos Forest", "Fungos Forest 4", "Fungos Forest 5", "Fungos Forest 6", "Fungos Forest Edge", "Hidden Mushbud Forest", "Hidden Illiard Field", "Hidden Fungos Forest" },
            ours.Select(n => n.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { 450015020, 450015030, 450015040, 450015050, 450015060, 450015070, 450015080, 450015090, 450015100, 450015110, 450015120, 450015130, 450015140, 450015150, 450015160, 450015170, 450015180, 450015190, 450015200, 450015210, 450015220, 450015230, 450015240, 450015250, 450015260, 450015270, 450015280, 450015290, 450015300 },
            ours.Select(n => n.Maps.Single()).ToArray());
    }

    // Lachelein west and east segments (T-20261230002437, T-20261230002438):
    // WorldMap0823 opens all 24 Lachelein maps (incl. Lucid entry 450004000).
    [TestMethod]
    public void ArcaneRiver_LacheleinHoldsOurMaps()
    {
        var data = Load();
        var byName = data.Maps.ToDictionary(m => m.Name);
        var link = byName["WorldMap082"].Links.Single(l => l.ToolTip == "Lachelein, the Dreaming City");
        Assert.AreEqual("WorldMap0823", link.Target);
        var page = byName["WorldMap0823"];
        Assert.AreEqual("WorldMap082", page.Parent);
        var ours = page.Nodes.Where(n => n.Ours).ToList();
        CollectionAssert.AreEqual(
            new[] { "Lachelein Main Street", "Hideout", "Outlaw's Street 1", "Outlaw's Street 2", "Outlaw's Street 3", "Chicken Festival 1", "Chicken Festival 2", "Chicken Festival 3", "Noisy Market", "Victory Plate Street 1", "Victory Plate Street 2", "Revelation Place 1", "Revelation Place 2", "Revelation Place 3", "Bright Ballroom", "Occupied Dance Floor 1", "Occupied Dance Floor 2", "Nightmare Clocktower 1F", "Nightmare Clocktower 2F", "Nightmare Clocktower 3F", "Nightmare Clocktower 4F", "Nightmare Clocktower 5F", "Nightmare Clocktower", "Lachelein Canal" },
            ours.Select(n => n.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { 450003000, 450003100, 450003200, 450003210, 450003220, 450003300, 450003310, 450003320, 450003330, 450003340, 450003350, 450003400, 450003410, 450003420, 450003430, 450003440, 450003450, 450003500, 450003510, 450003520, 450003530, 450003540, 450004000, 450003010 },
            ours.Select(n => n.Maps.Single()).ToArray());
    }

    // The Maple World pages are the ones the file carried before the second world came.
    [TestMethod]
    public void MapleWorld_KeepsItsPages()
    {
        var names = Load().Maps.Select(m => m.Name).ToHashSet();
        foreach (string page in new[] { "WorldMap", "WorldMap000", "WorldMap010", "WorldMap020", "WorldMap030", "WorldMap040",
            "WorldMap050", "WorldMap060", "WorldMap070", "WorldMap080", "WorldMap090", "WorldMap100", "WorldMap110",
            "WorldMap170", "WorldMap160", "WorldMap178" })
            Assert.IsTrue(names.Contains(page), page);
    }
}
