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
