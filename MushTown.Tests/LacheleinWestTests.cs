using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Lachelein west segment (T-20261230002437): 450003000, 010, 100, 200-220, 300-350,
// 6 new type=0 melee mobs (8643001-06), cross-area link 450003000 out00 <-> CC1
// 450002021 toLach (picking 450002021 over 270000000), 450003000 in01 -> 3300 and
// in04 -> 3010; in02 preset for L2, in03 left for L2, 450003010 inv00 left for A1.
[TestClass]
public sealed class LacheleinWestTests
{
    private const int MutoDescent = 450002021;
    private const int MainStreet = 450003000;
    private const int Canal = 450003010;
    private const int Hideout = 450003100;
    private const int Outlaw1 = 450003200;
    private const int Outlaw2 = 450003210;
    private const int Outlaw3 = 450003220;
    private const int Chicken1 = 450003300;
    private const int Chicken2 = 450003310;
    private const int Chicken3 = 450003320;
    private const int Market = 450003330;
    private const int Plate1 = 450003340;
    private const int Plate2 = 450003350;
    private const int Revelation1 = 450003400;
    private const int Clocktower1 = 450003500;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (MainStreet, 0, new[] {
            ("out00", MutoDescent, "toLach"),
            ("in00", Hideout, "out00"),
            ("in01", Chicken1, "east00"),
            ("in02", Revelation1, "west00"),
            ("in03", Clocktower1, "bottom00"),
            ("in04", Canal, "out00"),
        }, Array.Empty<(int, int)>()),
        (Canal, 0, new[] { ("out00", MainStreet, "in04") }, Array.Empty<(int, int)>()),
        (Hideout, 0, new[] { ("out00", MainStreet, "in00"), ("west00", Outlaw1, "east00") }, Array.Empty<(int, int)>()),
        (Outlaw1, 190, new[] { ("east00", Hideout, "west00"), ("west00", Outlaw2, "east00") }, new[] { (8643001, 90) }),
        (Outlaw2, 190, new[] { ("east00", Outlaw1, "west00"), ("west00", Outlaw3, "east00") }, new[] { (8643001, 48), (8643002, 42) }),
        (Outlaw3, 190, new[] { ("east00", Outlaw2, "west00") }, new[] { (8643002, 90) }),
        (Chicken1, 210, new[] { ("east00", MainStreet, "in01"), ("west00", Chicken2, "east00") }, new[] { (8643003, 81) }),
        (Chicken2, 210, new[] { ("east00", Chicken1, "west00"), ("west00", Chicken3, "east00") }, new[] { (8643004, 84) }),
        (Chicken3, 210, new[] { ("east00", Chicken2, "west00"), ("west00", Market, "east00") }, new[] { (8643003, 60), (8643004, 57) }),
        (Market, 0, new[] { ("east00", Chicken3, "west00"), ("west00", Plate1, "east00") }, Array.Empty<(int, int)>()),
        (Plate1, 210, new[] { ("east00", Market, "west00"), ("west00", Plate2, "east00") }, new[] { (8643005, 120) }),
        (Plate2, 210, new[] { ("east00", Plate1, "west00") }, new[] { (8643006, 120) }),
    };

    [TestMethod]
    public void WestMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData>
        {
            [MutoDescent] = LoadMap(MutoDescent),
            [Revelation1] = LoadMap(Revelation1),
            [Clocktower1] = LoadMap(Clocktower1),
        };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // CC1 450002021 carries the new return portal to Lachelein Main Street.
        var toLach = maps[MutoDescent].Portals.Single(p => p.Pn == "toLach");
        Assert.AreEqual((MainStreet, "out00", 120, 155), (toLach.Tm, toLach.Tn, toLach.X, toLach.Y));
        Assert.IsTrue(toLach.Frames.Count > 0, "450002021 toLach has art");

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(MainStreet, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(PortalRules.NoTarget, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(MainStreet, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
            Assert.IsNotNull(SceneMath.GroundBelow(map.Footholds, map.Info.SpawnX, map.Info.SpawnY), $"map {spec.Map} spawn ground");

            var crossDoors = map.Portals.Where(p => p.Tm != PortalRules.NoTarget && p.Tm != spec.Map).ToList();
            Assert.AreEqual(spec.Doors.Length, crossDoors.Count, $"map {spec.Map} cross-map door count");
            foreach (var (pn, tm, tn) in spec.Doors)
            {
                var door = map.Portals.Single(p => p.Pn == pn);
                Assert.AreEqual((tm, tn), (door.Tm, door.Tn), $"map {spec.Map} door {pn}");
                Assert.IsTrue(door.Frames.Count > 0, $"map {spec.Map} door {pn} has art");
                var land = maps[tm].Portals.SingleOrDefault(q => q.Pn == tn);
                Assert.IsNotNull(land, $"map {spec.Map} door {pn}: '{tn}' missing on map {tm}");
                Assert.IsNotNull(SceneMath.ArrivalGround(maps[tm].Footholds, land!.X, land.Y),
                    $"map {spec.Map} door {pn}: no ground under '{tn}' on map {tm}");
            }

            foreach (var (mob, count) in spec.Life)
                Assert.AreEqual(count, map.Life.Count(l => l.MobId == mob), $"map {spec.Map} mob {mob} count");
            Assert.AreEqual(spec.Life.Sum(l => l.Count), map.Life.Count, $"map {spec.Map} total life");
            foreach (var life in map.Life)
            {
                var ground = SceneMath.GroundBelow(map.Footholds, life.X, life.Cy);
                Assert.IsNotNull(ground, $"map {spec.Map}: life at ({life.X},{life.Cy}) has no ground");
                Assert.AreEqual(life.Cy, SceneMath.FootholdY(ground!, life.X), $"map {spec.Map}: life at ({life.X},{life.Cy}) not on ground");
            }
        }

        // Doors held for A1 or no-target stay closed with no dead art.
        foreach (var (id, pn) in new[]
        {
            (MainStreet, "pt_regionMove"), (MainStreet, "dreambreaker00"), (Canal, "inv00"),
        })
        {
            var p = maps[id].Portals.Single(q => q.Pn == pn);
            Assert.AreEqual(PortalRules.NoTarget, p.Tm, $"map {id} {pn} closed");
            Assert.AreEqual(0, p.Frames.Count, $"map {id} {pn} no dead art");
        }
    }

    [TestMethod]
    public void WestMobs_DropTablesAndStats()
    {
        var expected = new[]
        {
            (Id: 8643001, Level: 220, Hp: 187_966_240L, Exp: 309_470L),
            (Id: 8643002, Level: 221, Hp: 192_566_700L, Exp: 316_316L),
            (Id: 8643003, Level: 221, Hp: 192_566_700L, Exp: 316_316L),
            (Id: 8643004, Level: 222, Hp: 197_219_720L, Exp: 322_473L),
            (Id: 8643005, Level: 222, Hp: 197_219_720L, Exp: 322_473L),
            (Id: 8643006, Level: 223, Hp: 201_925_300L, Exp: 329_417L),
        };
        foreach (var e in expected)
        {
            var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{e.Id}.json")))!;
            Assert.AreEqual(e.Id, data.MobId);
            Assert.AreEqual((1200, 1800), (data.MesoMin, data.MesoMax), $"mob {e.Id} gold");
            var medal = data.Items.Single(i => i.Item == 2431174);
            Assert.AreEqual((0.1, 1), (medal.Chance, medal.Count), $"mob {e.Id} medal");
            Assert.IsFalse(data.Items.Any(i => i.Item == ItemData.Nodestone), $"mob {e.Id} no stone row");

            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{e.Id}.json")))!;
            Assert.AreEqual(e.Level, mob.Level, $"mob {e.Id} level");
            Assert.AreEqual(e.Hp, mob.MaxHp, $"mob {e.Id} HP");
            Assert.AreEqual(e.Exp, mob.Exp, $"mob {e.Id} EXP");
            Assert.AreEqual(0, mob.Attacks![0].Type, $"mob {e.Id} type=0 melee");
        }
    }

    [TestMethod]
    public void WestChain_RoundTripAndNoDoubleSpawn()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        void Walk(int from, string pn, int to, int expect = 0)
        {
            var door = LoadMap(from).Portals.Single(p => p.Pn == pn);
            Assert.AreEqual(to, door.Tm, $"map {from} door {pn}");
            var target = LoadMap(to);
            var land = target.Portals.Single(p => p.Pn == door.Tn);
            Assert.IsNotNull(SceneMath.ArrivalGround(target.Footholds, land.X, land.Y), $"map {to} {door.Tn}");
            world.EnterMap(to);
            world.EnterMap(to);
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        Walk(MutoDescent, "toLach", MainStreet);
        Walk(MainStreet, "out00", MutoDescent);
        Walk(MutoDescent, "toLach", MainStreet);
        Walk(MainStreet, "in04", Canal);
        Walk(Canal, "out00", MainStreet);
        Walk(MainStreet, "in00", Hideout);
        Walk(Hideout, "west00", Outlaw1, 90);
        Walk(Outlaw1, "west00", Outlaw2, 90);
        Walk(Outlaw2, "west00", Outlaw3, 90);
        Walk(Outlaw3, "east00", Outlaw2, 90);
        Walk(Outlaw2, "east00", Outlaw1, 90);
        Walk(Outlaw1, "east00", Hideout);
        Walk(Hideout, "out00", MainStreet);
        Walk(MainStreet, "in01", Chicken1, 81);
        Walk(Chicken1, "west00", Chicken2, 84);
        Walk(Chicken2, "west00", Chicken3, 117);
        Walk(Chicken3, "west00", Market);
        Walk(Market, "west00", Plate1, 120);
        Walk(Plate1, "west00", Plate2, 120);
        Walk(Plate2, "east00", Plate1, 120);
        Walk(Plate1, "east00", Market);
        Walk(Market, "east00", Chicken3, 117);
        Walk(Chicken3, "east00", Chicken2, 84);
        Walk(Chicken2, "east00", Chicken1, 81);
        Walk(Chicken1, "east00", MainStreet);
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    [TestMethod]
    public void WestMixedMaps_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        foreach (var (mapId, mobA, countA, mobB, countB, expB) in new[]
        {
            (Outlaw2, 8643001, 48, 8643002, 42, 316_316L),
            (Chicken3, 8643003, 60, 8643004, 57, 322_473L),
        })
        {
            var world = new MobWorld(Path.Combine(Root, "assets"), new WorldRates(10, 10, 100));
            world.EnterMap(mapId);
            Assert.AreEqual(countA, world.MobsOn(mapId).Count(m => m.Mob == mobA), $"map {mapId} mobA");
            Assert.AreEqual(countB, world.MobsOn(mapId).Count(m => m.Mob == mobB), $"map {mapId} mobB");

            var victim = world.MobsOn(mapId).First(m => m.Mob == mobB);
            float homeX = victim.X, homeY = victim.Y;
            var hit = world.Strike(mapId, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
            Assert.AreEqual(0, hit.HpLeft, $"map {mapId} victim died");
            Assert.AreEqual(expB, hit.Exp, $"map {mapId} EXP");
            var drops = world.TakeDrops();
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos), $"map {mapId} gold");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 2431174), $"map {mapId} medal");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712003), $"map {mapId} symbol 1712003");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone), $"map {mapId} nodestone");

            int killed = countA + countB - world.MobsOn(mapId).Count;
            var players = new List<(int id, int map, float x, float y)> { (1, mapId, homeX + 2000f, homeY) };
            Assert.AreEqual(0, world.Tick(1999, players).Spawns.Count, $"map {mapId} no respawn at 1999 ms");
            var respawns = world.Tick(1, players).Spawns;
            Assert.AreEqual(killed, respawns.Count, $"map {mapId} respawns at 2 s");
            Assert.IsTrue(respawns.Any(s => s.Mob == mobB && s.X == homeX && s.Y == homeY), $"map {mapId} home spot");
            Assert.AreEqual(countA + countB, world.MobsOn(mapId).Count, $"map {mapId} total restored");
        }
    }
}
