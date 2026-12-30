using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Reverse City entry segment (T-20261230002429): 450001002 and 450014010-120,
// entered from 450001000 north00, with mobs 8641051-8641054 (type=0 melee on
// 1051/1052, type=7 rotating shots on 1053/1054).
[TestClass]
public sealed class ReverseCityEntryTests
{
    private const int Town = 450001000;
    private const int Station = 450001002;
    private const int RcStart = 450014010;
    private const int Refuge = 450014050;
    private const int BarrsAbode = 450014090;
    private const int Train1 = 450014100;
    private const int Train2 = 450014110;
    private const int Train3 = 450014120;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, int Ret, int ForcedRet, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Station, 0, Town, PortalRules.NoTarget, new[] { ("west00", Town, "north00"), ("east00", RcStart, "west00") }, Array.Empty<(int, int)>()),
        (450014010, 0, RcStart, RcStart, new[] { ("west00", Station, "east00"), ("east00", 450014020, "west00") }, Array.Empty<(int, int)>()),
        (450014020, 40, RcStart, PortalRules.NoTarget, new[] { ("west00", 450014010, "east00"), ("east00", 450014030, "west00") }, new[] { (8641051, 78) }),
        (450014030, 40, RcStart, PortalRules.NoTarget, new[] { ("west00", 450014020, "east00"), ("east00", 450014040, "west00") }, new[] { (8641051, 39), (8641052, 39) }),
        (450014040, 40, RcStart, PortalRules.NoTarget, new[] { ("west00", 450014030, "east00"), ("east00", Refuge, "west00") }, new[] { (8641052, 78) }),
        (Refuge, 0, Refuge, PortalRules.NoTarget, new[] { ("west00", 450014040, "east00"), ("east00", 450014060, "west00") }, Array.Empty<(int, int)>()),
        (450014060, 40, Refuge, PortalRules.NoTarget, new[] { ("west00", Refuge, "east00"), ("east00", 450014070, "west00") }, new[] { (8641051, 78) }),
        (450014070, 40, Refuge, PortalRules.NoTarget, new[] { ("west00", 450014060, "east00"), ("east00", 450014080, "west00") }, new[] { (8641051, 42), (8641052, 39) }),
        (450014080, 40, Refuge, PortalRules.NoTarget, new[] { ("west00", 450014070, "east00"), ("east00", BarrsAbode, "west00") }, new[] { (8641052, 78) }),
        (BarrsAbode, 0, Refuge, PortalRules.NoTarget, new[] { ("west00", 450014080, "east00"), ("east00", Train1, "west00"), ("east01", 450014130, "west00") }, Array.Empty<(int, int)>()),
        (Train1, 40, Refuge, PortalRules.NoTarget, new[] { ("west00", BarrsAbode, "east00"), ("east00", Train2, "west00") }, new[] { (8641053, 81) }),
        (Train2, 40, Refuge, PortalRules.NoTarget, new[] { ("west00", Train1, "east00"), ("east00", Train3, "west00") }, new[] { (8641053, 42), (8641054, 42) }),
        (Train3, 40, Refuge, PortalRules.NoTarget, new[] { ("west00", Train2, "east00"), ("east01", 450014300, "west00") }, new[] { (8641054, 81) }),
    };

    [TestMethod]
    public void ReverseCityMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Town] = LoadMap(Town), [450014130] = LoadMap(450014130), [450014300] = LoadMap(450014300) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        var north = maps[Town].Portals.Single(p => p.Pn == "north00");
        Assert.AreEqual((Station, "west00"), (north.Tm, north.Tn));
        Assert.IsTrue(north.Frames.Count > 0, "450001000 north00 has art");
        Assert.IsNotNull(SceneMath.ArrivalGround(maps[Town].Footholds, north.X, north.Y));

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(spec.Ret, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(spec.ForcedRet, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(spec.Ret, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
            Assert.IsNotNull(SceneMath.GroundBelow(map.Footholds, map.Info.SpawnX, map.Info.SpawnY), $"map {spec.Map} spawn ground");

            var realDoors = map.Portals.Where(p => p.Tm != PortalRules.NoTarget).ToList();
            Assert.AreEqual(spec.Doors.Length, realDoors.Count, $"map {spec.Map} door count");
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
    }

    [TestMethod]
    public void ReverseCityMobs_DropTablesStatsAndAttackTypes()
    {
        var expected = new[]
        {
            (Id: 8641051, Level: 205, Exp: 112_662L, AttackType: 0),
            (Id: 8641052, Level: 205, Exp: 112_662L, AttackType: 0),
            (Id: 8641053, Level: 206, Exp: 115_470L, AttackType: 7),
            (Id: 8641054, Level: 206, Exp: 115_470L, AttackType: 7),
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
            Assert.AreEqual(e.Exp, mob.Exp, $"mob {e.Id} exp");
            Assert.AreEqual(e.AttackType, mob.Attacks![0].Type, $"mob {e.Id} attack type");
        }
    }

    [TestMethod]
    public void ReverseCityChain_WalkTownToTrain3AndBack_NoDoubleSpawn()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        int current = Town;
        world.EnterMap(current);

        void Walk(string pn, int to, int expect = 0)
        {
            var door = LoadMap(current).Portals.Single(p => p.Pn == pn);
            Assert.AreEqual(to, door.Tm, $"map {current} door {pn}");
            var target = LoadMap(to);
            var land = target.Portals.Single(p => p.Pn == door.Tn);
            Assert.IsNotNull(SceneMath.ArrivalGround(target.Footholds, land.X, land.Y), $"map {to} {door.Tn}");
            world.EnterMap(to);
            world.EnterMap(to); // re-entry never doubles mobs
            current = to;
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        Walk("north00", Station);
        Walk("east00", 450014010);
        Walk("east00", 450014020, 78);
        Walk("east00", 450014030, 78);
        Walk("east00", 450014040, 78);
        Walk("east00", Refuge);
        Walk("east00", 450014060, 78);
        Walk("east00", 450014070, 81);
        Walk("east00", 450014080, 78);
        Walk("east00", BarrsAbode);
        Walk("east00", Train1, 81);
        Walk("east00", Train2, 84);
        Walk("east00", Train3, 81);
        Walk("west00", Train2, 84);
        Walk("west00", Train1, 81);
        Walk("west00", BarrsAbode);
        Walk("west00", 450014080, 78);
        Walk("west00", 450014070, 81);
        Walk("west00", 450014060, 78);
        Walk("west00", Refuge);
        Walk("west00", 450014040, 78);
        Walk("west00", 450014030, 78);
        Walk("west00", 450014020, 78);
        Walk("west00", 450014010);
        Walk("west00", Station);
        Walk("west00", Town);
    }

    // 水平可达关键门实走验证；跨高台门（如 450014090 east00）已验目标与落点平台。
    [DataTestMethod]
    [DataRow(Station, "west00", "east00", RcStart)]
    [DataRow(Station, "east00", "west00", Town)]
    [DataRow(RcStart, "west00", "east00", 450014020)]
    [DataRow(RcStart, "east00", "west00", Station)]
    [DataRow(Refuge, "west00", "east00", 450014060)]
    [DataRow(Refuge, "east00", "west00", 450014040)]
    public void ReverseCityPassage_WalkFromArrivalToExit(int id, string landing, string exit, int target)
    {
        var map = LoadMap(id);
        var start = map.Portals.Single(p => p.Pn == landing);
        var door = map.Portals.Single(p => p.Pn == exit);
        Assert.IsTrue(door.Frames.Count > 0);
        var ground = SceneMath.ArrivalGround(map.Footholds, start.X, start.Y)!;
        var mover = new PlayerMover { Map = map };
        mover.Land(start.X, SceneMath.FootholdY(ground, start.X), ground);
        mover.OnTravel();
        for (int frame = 0; frame < 3600; frame++)
        {
            bool up = Math.Abs(mover.X - door.X) < 10 && Math.Abs(mover.Y - door.Y) < 40 && mover.Ground != null;
            mover.Input = new PlayerInput
            {
                Walk = PlayerMover.WalkSpeed,
                Jump = PlayerMover.JumpV0,
                Dir = up || mover.Ground == null ? 0 : Math.Sign(door.X - mover.X),
                Up = up,
                UpPressed = up,
            };
            mover.Update(1f / 60);
            Assert.IsFalse(mover.FellOut);
            if (mover.Travel == null) continue;
            Assert.AreSame(door, mover.Travel);
            Assert.AreEqual(target, door.Tm);
            return;
        }
        Assert.Fail($"stopped at {mover.X},{mover.Y}, door {door.X},{door.Y}");
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    // Mixed maps (450014030, 450014110): kill pays EXP, mesos, 2431174, symbol 1712001,
    // and curve nodestone; no respawn at 1999 ms; respawns at 2 s without doubling.
    [TestMethod]
    public void ReverseCityMixedMaps_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        foreach (var (mapId, mobA, countA, mobB, countB, exp) in new[]
        {
            (450014030, 8641051, 39, 8641052, 39, 112_662L),
            (Train2, 8641053, 42, 8641054, 42, 115_470L),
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
            Assert.AreEqual(exp, hit.Exp, $"map {mapId} EXP");
            var drops = world.TakeDrops();
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos), $"map {mapId} gold");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 2431174), $"map {mapId} medal");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001), $"map {mapId} symbol 1712001");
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

    // Real maps 450014100/120: Seeker T-Drones 8641053/8641054 trigger type=7 rotating attack.
    [DataTestMethod]
    [DataRow(Train1, 8641053)]
    [DataRow(Train3, 8641054)]
    public void Drones_TriggerRotatingAttackOnRealMap(int mapId, int mobId)
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(mapId);
        var drone = world.MobsOn(mapId).First(m => m.Mob == mobId);
        var players = new List<(int id, int map, float x, float y)> { (1, mapId, drone.X - 180f, drone.Y) };
        bool sawAttack = false;
        MobWorld.Hurt? hurt = null;
        for (int t = 0; t < 40 && hurt == null; t++)
        {
            var tick = world.Tick(100, players);
            if (world.Events.Take<MobActionEvent>().Any(e => e.Uid == drone.Uid && e.Action == "attack1"))
                sawAttack = true;
            hurt = tick.Hurts.FirstOrDefault(h => h.Uid == drone.Uid && h.Victim == 1);
        }
        Assert.IsTrue(sawAttack, $"mob {mobId} on {mapId} plays attack1");
        Assert.IsNotNull(hurt, $"mob {mobId} on {mapId} rotating attack lands hurt");
        Assert.IsTrue(hurt!.Damage > 0);
    }
}
