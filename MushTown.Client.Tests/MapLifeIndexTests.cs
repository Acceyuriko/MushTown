using System.Collections;
using System.Reflection;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class MapLifeIndexTests
{
    // Every map in the panel data carries its index from the file, and it equals the
    // final spawns of maps/{id}.json. The data is reloaded fresh here so a runtime
    // fallback that filled Index lazily could not hide a stale mapui.json.
    [TestMethod]
    public void Index_EveryMapCarriesTheFinalSpawnsOfItsFile()
    {
        using var game = TestGame.Loaded("map-index.png", new CharaSlot());
        var ui = typeof(MapUi);
        ui.GetField("_data", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, null);
        ((IDictionary)ui.GetField("_names", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Clear();
        _ = MapUi.Data;
        foreach (var map in MapUi.Data.Maps)
        {
            Assert.IsNotNull(map.Index, $"map {map.Id}: ui/mapui.json lacks the spawn index (rerun export or panel map)");
            var path = Path.Combine(MushTownGame.AssetsDir, "maps", $"{map.Id}.json");
            var file = MushTownGame.LoadJson<MapData>(path);
            CollectionAssert.AreEqual(file.Npcs.Select(n => n.NpcId).Distinct().ToArray(), map.Index!.NpcIds, $"map {map.Id} NPCs");
            CollectionAssert.AreEqual(file.Life.Select(l => l.MobId).Distinct().ToArray(), map.Index.MobIds, $"map {map.Id} mobs");
            // The reader the exporter writes the index with reads the same final spawns.
            var read = MapLifeIndex.Read(path);
            CollectionAssert.AreEqual(map.Index.NpcIds, read.NpcIds, $"map {map.Id} reader NPCs");
            CollectionAssert.AreEqual(map.Index.MobIds, read.MobIds, $"map {map.Id} reader mobs");
        }
    }

    // The ARC30/40 segment maps (T-20261229214935), the hidden maps
    // (T-20261229222629, T-20261230002428), the cave segment maps
    // (T-20261230002427), the Reverse City entry, mid and end segment maps
    // (T-20261230002429, T-20261230002430, T-20261230002431), and the Chu Chu
    // west and east segment maps (T-20261230002432, T-20261230002433), and the
    // Yum Yum Island west, mid and east segment maps (T-20261230002434,
    // T-20261230002435, T-20261230002436), and the Lachelein west and east
    // segment maps (T-20261230002437, T-20261230002438) are listed in the panel
    // data with a spawn index and their mobs, so their world-map nodes open them.
    [TestMethod]
    public void SegmentMaps_AreListedWithTheirMobs()
    {
        using var game = TestGame.Loaded("map-segment.png", new CharaSlot());
        var expected = new Dictionary<int, int[]>
        {
            [450001013] = new[] { 8641001, 8641002 },
            [450001014] = new[] { 8641002 },
            [450001015] = new[] { 8641002, 8641003 },
            [450001016] = new[] { 8641003 },
            [450001110] = new[] { 8641004 },
            [450001111] = new[] { 8641004, 8641005 },
            [450001112] = new[] { 8641005 },
            [450001113] = new[] { 8641005, 8641006 },
            [450001114] = new[] { 8641006 },
            [450001210] = new[] { 8641007 },
            [450001211] = new[] { 8641007 },
            [450001212] = new[] { 8641007 },
            [450001213] = new[] { 8641007 },
            [450001214] = new[] { 8641007 },
            [450001215] = new[] { 8641007 },
            [450001216] = new[] { 8641007 },
            [450001217] = new[] { 8641007 },
            [450001218] = new[] { 8641007 },
            [450001230] = new[] { 8641012 },
            [450001260] = new[] { 8641013 },
            [450001261] = new[] { 8641014 },
            [450001262] = new[] { 8641015 },
            [450002001] = new[] { 8642000 },
            [450002002] = new[] { 8642001 },
            [450002003] = new[] { 8642002 },
            [450002004] = new[] { 8642002, 8642003 },
            [450002005] = new[] { 8642003 },
            [450002006] = new[] { 8642006 },
            [450002007] = new[] { 8642007 },
            [450002008] = new[] { 8642004 },
            [450002009] = new[] { 8642005 },
            [450002010] = new[] { 8642005, 8642007 },
            [450002011] = new[] { 8642008 },
            [450002012] = new[] { 8642009 },
            [450002013] = new[] { 8642010 },
            [450002014] = new[] { 8642010, 8642011 },
            [450002015] = new[] { 8642011 },
            [450002016] = new[] { 8642012 },
            [450002017] = new[] { 8642012, 8642013 },
            [450002018] = new[] { 8642014 },
            [450002019] = new[] { 8642013 },
            [450002020] = new[] { 8642015 },
            [450003200] = new[] { 8643001 },
            [450003210] = new[] { 8643001, 8643002 },
            [450003220] = new[] { 8643002 },
            [450003300] = new[] { 8643003 },
            [450003310] = new[] { 8643004 },
            [450003320] = new[] { 8643003, 8643004 },
            [450003340] = new[] { 8643005 },
            [450003350] = new[] { 8643006 },
            [450003400] = new[] { 8643008 },
            [450003410] = new[] { 8643009 },
            [450003420] = new[] { 8643008, 8643009 },
            [450003440] = new[] { 8643012 },
            [450003450] = new[] { 8643007 },
            [450003500] = new[] { 8643000 },
            [450003510] = new[] { 8643000 },
            [450003520] = new[] { 8643010 },
            [450003530] = new[] { 8643011 },
            [450003540] = new[] { 8643010, 8643011 },
            [450014020] = new[] { 8641051 },
            [450014030] = new[] { 8641051, 8641052 },
            [450014040] = new[] { 8641052 },
            [450014060] = new[] { 8641051 },
            [450014070] = new[] { 8641051, 8641052 },
            [450014080] = new[] { 8641052 },
            [450014100] = new[] { 8641053 },
            [450014110] = new[] { 8641053, 8641054 },
            [450014120] = new[] { 8641054 },
            [450014140] = new[] { 8641055 },
            [450014150] = new[] { 8641055, 8641056 },
            [450014160] = new[] { 8641056 },
            [450014170] = new[] { 8641055 },
            [450014180] = new[] { 8641055, 8641056 },
            [450014190] = new[] { 8641056 },
            [450014210] = new[] { 8641057 },
            [450014220] = new[] { 8641057, 8641058 },
            [450014230] = new[] { 8641058 },
            [450014300] = new[] { 8641066, 8641067 },
            [450014310] = new[] { 8641068, 8641069 },
            [450014320] = new[] { 8641070, 8641071 },
            [450015030] = new[] { 8642050 },
            [450015040] = new[] { 8642050, 8642051 },
            [450015050] = new[] { 8642051 },
            [450015070] = new[] { 8642050 },
            [450015080] = new[] { 8642050, 8642051 },
            [450015090] = new[] { 8642051 },
            [450015110] = new[] { 8642052 },
            [450015120] = new[] { 8642052, 8642053 },
            [450015130] = new[] { 8642053 },
            [450015150] = new[] { 8642052 },
            [450015160] = new[] { 8642052, 8642053 },
            [450015170] = new[] { 8642053 },
            [450015200] = new[] { 8642054 },
            [450015210] = new[] { 8642054, 8642055 },
            [450015220] = new[] { 8642055 },
            [450015240] = new[] { 8642054 },
            [450015250] = new[] { 8642054, 8642055 },
            [450015260] = new[] { 8642055 },
            [450015280] = new[] { 8642060, 8642061 },
            [450015290] = new[] { 8642062, 8642063 },
            [450015300] = new[] { 8642064, 8642065 },
        };
        foreach (var (id, mobs) in expected)
        {
            var map = MapUi.Name(id); // throws when the panel data lacks the map
            Assert.AreEqual(id, map.Id, $"map {id} listed");
            Assert.IsNotNull(map.Index, $"map {id} spawn index");
            foreach (int mob in mobs)
                CollectionAssert.Contains(WorldMapUi.LivesOf(id), (1, mob));
        }
    }

    [TestMethod]
    public void QuestValidation_SearchAndTravel_DoNotFillWorldMapCache()
    {
        using var game = TestGame.Loaded("map-search.png", new CharaSlot { Level = 100 });
        var files = (Dictionary<int, MapData>)typeof(WorldMapUi)
            .GetField("_files", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var before = files.Keys.ToArray();
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "ValidateCustomQuests");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 10000);
        const int field = 450001010, mob = 8641000;
        CollectionAssert.Contains(WorldMapUi.LivesOf(field), (1, mob));
        CollectionAssert.Contains(WorldMapUi.Holds(1, mob), MapUi.Name(field).Name);

        var window = TestGame.Get<WorldMapWindow>(game, "_worldMapWindow");
        void Search(int type, string name)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(WorldMapWindow).GetField("_type", flags)!.SetValue(window, type);
            var hits = (IList)typeof(WorldMapWindow).GetField("_hits", flags)!.GetValue(window)!;
            hits.Clear();
            TestGame.Call(window, "Collect", name.ToLowerInvariant());
            Assert.IsTrue(hits.Count > 0, name);
        }
        Search(0, MapUi.Name(field).Name);
        Search(1, game.NpcName(2030008));
        Search(2, game.MobName(mob));
        // Searching "Rage" by map name hits the two branch maps (T-20261229204608).
        Search(0, "Rage");
        var rageIds = new List<int>();
        foreach (object hit in (IList)typeof(WorldMapWindow).GetField("_hits", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!)
            rageIds.Add((int)hit.GetType().GetProperty("MapId")!.GetValue(hit)!);
        CollectionAssert.Contains(rageIds, 450001011);
        CollectionAssert.Contains(rageIds, 450001012);
        var quests = TestGame.Get<Dictionary<int, QuestData>>(game, "_quests");
        var log = TestGame.Get<QuestLog>(game, "_questLog");
        int quest = quests.Keys.Order().First(q => log.CanAccept(game.Chara!, q));
        int giver = quests[quest].Npc0;
        int destination = MapUi.Data.Maps.First(m => MapUi.Life(m).NpcIds.Contains(giver)).Id;
        TestGame.Call(game, "TravelToQuestNpc", quest);
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        Assert.AreEqual(destination, session.Id);
        Assert.IsTrue(session.Map.Npcs.Any(n => n.NpcId == giver));
        CollectionAssert.AreEquivalent(before, files.Keys.ToArray());
    }
}
