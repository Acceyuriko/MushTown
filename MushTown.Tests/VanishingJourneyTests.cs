using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The Vanishing Journey town, first field and branch maps (450001000, 450001010,
// 450001011, 450001012; T-20261229204608): the exported map files, their doors, and
// the two Erda that live there. Like the quest chain sim, these read the exported
// assets (run the export first; `vanishing` refreshes just the open Vanishing maps).
[TestClass]
public sealed class VanishingJourneyTests
{
    private const int Town = 450001000, Field = 450001010;
    private const int BranchMixed = 450001011, BranchRage = 450001012;
    private const int HappyErda = 8641000, RagingErda = 8641001;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    // The town opens to the Vanishing Journey entrance (450001003), Reverse City
    // entry (450001002 via north00), Lakeshore and the first field. The field's cross
    // doors are PV00 back to the town and PV01/PV02 to the two branch maps; the mirror
    // pads inside each map stay on that map. No door leads to a map we do not have.
    [TestMethod]
    public void Doors_TownAndFieldOpenBothRoutes()
    {
        var town = LoadMap(Town);
        var field = LoadMap(Field);

        var townDoors = town.Portals.Where(p => p.Tm != PortalRules.NoTarget).ToList();
        CollectionAssert.AreEquivalent(
            new[] { ("PV00", 450001003, "PV01"), ("PV01", 450001005, "PV00"), ("PV02", Field, "PV00"), ("north00", 450001002, "west00") },
            townDoors.Select(p => (p.Pn, p.Tm, p.Tn)).ToArray());
        Assert.IsTrue(townDoors.All(p => p.Frames.Count > 0));

        var fieldDoors = field.Portals.Where(p => p.Tm != PortalRules.NoTarget && p.Tm != Field).ToList();
        CollectionAssert.AreEquivalent(
            new[] { ("PV00", Town, "PV02"), ("PV01", BranchMixed, "PV00"), ("PV02", BranchRage, "PV00") },
            fieldDoors.Select(p => (p.Pn, p.Tm, p.Tn)).ToList());
        Assert.IsTrue(field.Portals.Where(p => p.Tm == Field).All(p => field.Portals.Any(q => q.Pn == p.Tn)));
    }

    // Spawn, return map, Arcane Power gate, minimap and the placements of the two maps.
    [TestMethod]
    public void Maps_CarryTheWzNumbers()
    {
        var town = LoadMap(Town);
        var field = LoadMap(Field);

        Assert.AreEqual((-272, -7), (town.Info.SpawnX, town.Info.SpawnY));
        Assert.AreEqual(0, town.Info.BarrierArc);
        Assert.AreEqual(Town, town.Info.ReturnMap);
        Assert.AreEqual(30, field.Info.BarrierArc);
        Assert.AreEqual(Town, field.Info.ReturnMap);
        Assert.IsTrue(town.MiniMap.Image != "" && field.MiniMap.Image != "");

        Assert.AreEqual(66, field.Life.Count); // 22 WZ spawns x 3
        Assert.IsTrue(field.Life.All(l => l.MobId == HappyErda));
        Assert.AreEqual(0, town.Life.Count);
        Assert.IsTrue(town.Npcs.Any(n => n.NpcId == 3003100 && n.X == -991 && n.Cy == 60)); // Lento
        Assert.IsTrue(town.Npcs.Any(n => n.NpcId == 3003101 && n.X == -1458 && n.Cy == 60)); // Largo
        Assert.AreEqual(0, field.Npcs.Count);
    }

    // The real world loads the field (its drop table too), spawns 66 Happy Erda, and one
    // dies to strikes and pays mesos in the table's range.
    [TestMethod]
    public void HappyErda_SpawnsDiesAndPaysMesos()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(Field);
        var mobs = world.MobsOn(Field);
        Assert.AreEqual(66, mobs.Count);
        Assert.AreEqual(44_640_000, mobs[0].MaxHp);

        var stats = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{HappyErda}.json")))!;
        Assert.AreEqual(200, stats.Level);
        Assert.AreEqual(44_640_000, stats.MaxHp);
        Assert.AreEqual(98_708, stats.Exp);
        Assert.AreEqual(12_825, stats.Touch);
        Assert.AreEqual(70, stats.Speed);
        Assert.IsFalse(stats.Boss);

        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200);
        var rng = new Random(1);
        long left = mobs[0].Hp;
        for (int i = 0; i < 1000 && left > 0; i++)
            left = world.Strike(Field, mobs[0].X, mobs[0].Y, true, rng, big).First(h => h.Uid == mobs[0].Uid).HpLeft;
        Assert.AreEqual(0, left);
        var pay = world.TakeDrops().First(d => d.Kind == DropKind.Mesos);
        Assert.IsTrue(pay.Amount is >= 72_000 and <= 108_000);
    }

    // The table no longer carries a Nodestone row (T-20261229213208): only the medal pays from it.
    [TestMethod]
    public void HappyErda_TableKeepsTheMedalAfterRemovingPotions()
    {
        var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{HappyErda}.json")))!;
        var table = new DropTable(data);
        var ids = Enumerable.Range(0, 200).SelectMany(seed => table.Roll(new Random(seed)))
            .Where(d => d.kind == DropKind.Item).Select(d => d.id).Distinct().ToList();
        CollectionAssert.AreEquivalent(new[] { 2431174 }, ids);
    }

    // The branch doors (plans/arcane-river-portals.csv): each branch map goes back to
    // the field, and its mirror pads chain inside the map (011: PH00 -> PH02 -> PH01
    // -> PH00; 012: PH00 <-> PH01, PH02 -> PH00). Since T-20261229214935, 012 also opens
    // onward (PV01 -> 450001013, PV02 -> 450001014). Every landing portal exists and has
    // ground under it. Both maps ask ARC 30 and return to the town.
    [TestMethod]
    public void BranchMaps_DoorsLandAndReturnToTown()
    {
        var maps = new Dictionary<int, MapData> { [Town] = LoadMap(Town) };
        foreach (int id in new[] { Field, BranchMixed, BranchRage, 450001013, 450001014 }) maps[id] = LoadMap(id);

        void Door(int mapId, string pn, int tm, string tn)
        {
            var door = maps[mapId].Portals.First(p => p.Pn == pn);
            Assert.AreEqual((tm, tn), (door.Tm, door.Tn), $"map {mapId} door {pn}");
            Assert.IsTrue(door.Frames.Count > 0, $"map {mapId} door {pn} has art");
            var land = maps[tm].Portals.FirstOrDefault(q => q.Pn == tn);
            Assert.IsNotNull(land, $"map {mapId} door {pn}: '{tn}' missing on map {tm}");
            Assert.IsNotNull(SceneMath.ArrivalGround(maps[tm].Footholds, land!.X, land.Y),
                $"map {mapId} door {pn}: no ground under '{tn}' on map {tm}");
        }

        Door(Town, "PV02", Field, "PV00");
        Door(Field, "PV00", Town, "PV02");
        Door(Field, "PV01", BranchMixed, "PV00");
        Door(Field, "PV02", BranchRage, "PV00");
        Door(Field, "PH00", Field, "PH01");
        Door(Field, "PH01", Field, "PH00");
        Door(BranchMixed, "PV00", Field, "PV01");
        Door(BranchMixed, "PH00", BranchMixed, "PH02");
        Door(BranchMixed, "PH02", BranchMixed, "PH01");
        Door(BranchMixed, "PH01", BranchMixed, "PH00");
        Door(BranchRage, "PV00", Field, "PV02");
        Door(BranchRage, "PV01", 450001013, "PV00");
        Door(BranchRage, "PV02", 450001014, "PV00");
        Door(BranchRage, "PH00", BranchRage, "PH01");
        Door(BranchRage, "PH01", BranchRage, "PH00");
        Door(BranchRage, "PH02", BranchRage, "PH00");
        // Cross-map doors: 011 opens only back to the field; 012 also opens onward.
        Assert.AreEqual(1, maps[BranchMixed].Portals.Count(p => p.Tm != PortalRules.NoTarget && p.Tm != BranchMixed), "map 450001011 cross doors");
        Assert.AreEqual(3, maps[BranchRage].Portals.Count(p => p.Tm != PortalRules.NoTarget && p.Tm != BranchRage), "map 450001012 cross doors");

        foreach (int id in new[] { BranchMixed, BranchRage })
        {
            Assert.AreEqual(30, maps[id].Info.BarrierArc, $"map {id} ARC");
            Assert.AreEqual(Town, maps[id].Info.ReturnMap, $"map {id} return map");
            Assert.IsNotNull(SceneMath.GroundBelow(maps[id].Footholds, maps[id].Info.SpawnX, maps[id].Info.SpawnY), $"map {id} spawn ground");
            foreach (var life in maps[id].Life)
            {
                var ground = SceneMath.GroundBelow(maps[id].Footholds, life.X, life.Cy);
                Assert.IsNotNull(ground, $"map {id}: life at ({life.X},{life.Cy}) has no ground");
                Assert.AreEqual(life.Cy, SceneMath.FootholdY(ground!, life.X), $"map {id}: life at ({life.X},{life.Cy}) is not on its ground");
            }
        }
        Assert.AreEqual(42, maps[BranchMixed].Life.Count(l => l.MobId == HappyErda));
        Assert.AreEqual(45, maps[BranchMixed].Life.Count(l => l.MobId == RagingErda));
        Assert.AreEqual(78, maps[BranchRage].Life.Count(l => l.MobId == RagingErda));
        Assert.AreEqual(66, maps[Field].Life.Count);
    }

    // Raging Erda's numbers (plans/arcane-river-mobs.csv 8641001 row) and its drop
    // table: gold and medal. The Nodestone is not in the table (T-20261229213208): a river kill pays it by the
    // level curve (201 -> 0.0005572362), judged once in DropKill.
    [TestMethod]
    public void RagingErda_StatsAndTable()
    {
        var stats = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{RagingErda}.json")))!;
        Assert.AreEqual(201, stats.Level);
        Assert.AreEqual(46_056_000, stats.MaxHp);
        Assert.AreEqual(101_389, stats.Exp);
        Assert.AreEqual(0.1, stats.Def);
        Assert.AreEqual(0.1, stats.MDef);
        Assert.AreEqual(90, stats.Speed);
        Assert.AreEqual(12_938, stats.Touch);
        Assert.IsFalse(stats.Boss);
        Assert.AreEqual(new MobTouchBox(-82, -175, 82, -1), stats.TouchBox, "the plans idle box of 8641001");
        foreach (string need in new[] { stats.Idle, "move", "hit1", "die1" })
            Assert.IsTrue(stats.Actions.Any(a => a.Name == need), $"missing action {need}");
        // The pictures are 8641001's own WZ frames under mob/8641001/: every frame
        // points there, exists, and differs from Happy Erda's.
        foreach (var frame in stats.Actions.SelectMany(a => a.Frames))
        {
            Assert.IsTrue(frame.Image.StartsWith($"mob/{RagingErda}/"), frame.Image);
            Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", frame.Image.Replace('/', Path.DirectorySeparatorChar))), frame.Image);
        }
        var happyPng = File.ReadAllBytes(Path.Combine(Root, "assets", "mob", $"{HappyErda}", "stand", "0.png"));
        var ragingPng = File.ReadAllBytes(Path.Combine(Root, "assets", "mob", $"{RagingErda}", "stand", "0.png"));
        Assert.IsFalse(happyPng.SequenceEqual(ragingPng), "the raging frame is its own WZ art, not a copy");

        var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{RagingErda}.json")))!;
        Assert.AreEqual((1200, 1800), (data.MesoMin, data.MesoMax));
        Assert.IsFalse(data.Items.Any(i => i.Item == ItemData.Nodestone), "no stone row: the curve judges it, once per river kill");
        Assert.AreEqual(0.0005572362, DropTable.NodestoneChance(201), 1e-12);
        Assert.AreEqual(0.1, data.Items.Single(i => i.Item == 2431174).Chance);
    }

    // The live branch maps: entering spawns the mixed crowd once (a second entry adds
    // nothing), a kill pays and the grave re-plants the same spot after 2 s. The
    // first-island symbol drops on both branch maps (one roll per kill, by area).
    [TestMethod]
    public void BranchMaps_SpawnKillRespawnAndSymbol()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(BranchMixed);
        world.EnterMap(BranchMixed); // re-entry: no second crowd
        var mixed = world.MobsOn(BranchMixed);
        Assert.AreEqual(87, mixed.Count);
        Assert.AreEqual(42, mixed.Count(m => m.Mob == HappyErda));
        Assert.AreEqual(45, mixed.Count(m => m.Mob == RagingErda));
        world.EnterMap(BranchRage);
        Assert.AreEqual(78, world.MobsOn(BranchRage).Count);
        Assert.IsTrue(world.MobsOn(BranchRage).All(m => m.Mob == RagingErda));

        var symbols = new SymbolDrops(Path.Combine(Root, "assets"));
        foreach (int map in new[] { BranchMixed, BranchRage })
        {
            var (symbol, count) = symbols.Roll(map, new Random(1), 1000);
            Assert.AreEqual(1712001, symbol, $"map {map} symbol");
            Assert.IsTrue(count >= 6, $"map {map} pays whole hundreds at 1000x drop");
        }

        // The strike box takes the victim's trio-mates with it, so count the dead
        // instead of assuming one: every grave re-plants its own spot after 2 s.
        // The drop rate is maxed (100x and +1000% Drop) so a kill pays the island
        // symbol for sure, like ArcaneSystemTests.Kill_OnAnAreaMap_DropsItsSymbol.
        world.Rates = new WorldRates(10, 10, 100);
        var victim = mixed.First(m => m.Mob == RagingErda);
        float homeX = victim.X, homeY = victim.Y;
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        var rng = new Random(1);
        long left = victim.Hp;
        MobWorld.Hit? killingHit = null;
        for (int i = 0; i < 1000 && left > 0; i++)
        {
            var victimHit = world.Strike(BranchMixed, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
            left = victimHit.HpLeft;
            if (left == 0) killingHit = victimHit;
        }
        Assert.AreEqual(0, left);
        Assert.AreEqual(101_389, killingHit!.Exp, "the killing hit carries Raging Erda's EXP");
        var drops = world.TakeDrops();
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos));
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001),
            "a branch-map kill drops the first-island symbol at high drop");
        int killed = mixed.Count - world.MobsOn(BranchMixed).Count;
        Assert.IsTrue(killed >= 1, "the victim died");

        var players = new List<(int id, int map, float x, float y)> { (1, BranchMixed, 0f, 47f) };
        Assert.AreEqual(0, world.Tick(1999, players).Spawns.Count);
        Assert.AreEqual(mixed.Count - killed, world.MobsOn(BranchMixed).Count);
        var spawns = world.Tick(1, players).Spawns;
        Assert.AreEqual(killed, spawns.Count);
        Assert.IsTrue(spawns.Any(s => s.Mob == RagingErda && s.X == homeX && s.Y == homeY),
            "the victim re-plants at its home spot");
        Assert.AreEqual(87, world.MobsOn(BranchMixed).Count);
    }
}
