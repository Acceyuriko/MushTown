using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Reverse City end segment (T-20261230002431): 450014210-240, 450014320,
// with mobs 8641057/8641070 (type=7 rotating shots) and 8641058/8641071
// (type=0 melee), plus the 16 same-map pt=10 corner teleporters wired to
// their own map id with ph/default art.
[TestClass]
public sealed class ReverseCityEndTests
{
    private const int Refuge = 450014050;
    private const int MTower1 = 450014200;
    private const int MTower2 = 450014210;
    private const int MTower3 = 450014220;
    private const int MTower4 = 450014230;
    private const int MTowerTop = 450014240;
    private const int HiddenMTower = 450014320;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (MTower2, 60, new[] { ("west00", MTower1, "east00"), ("east00", MTower3, "west00") }, new[] { (8641057, 105) }),
        (MTower3, 60, new[] { ("west00", MTower2, "east00"), ("east00", MTower4, "west00") }, new[] { (8641057, 51), (8641058, 51) }),
        (MTower4, 60, new[] { ("west00", MTower3, "east00"), ("east00", MTowerTop, "west00") }, new[] { (8641058, 105) }),
        (MTowerTop, 0, new[] { ("west00", MTower4, "east00") }, Array.Empty<(int, int)>()),
        (HiddenMTower, 100, new[] { ("west00", MTower1, "east01") }, new[] { (8641070, 51), (8641071, 54) }),
    };

    [TestMethod]
    public void EndMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Refuge] = LoadMap(Refuge), [MTower1] = LoadMap(MTower1) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // RC2 links into RC3 are now restored.
        var east00 = maps[MTower1].Portals.Single(p => p.Pn == "east00");
        Assert.AreEqual((MTower2, "west00"), (east00.Tm, east00.Tn));
        Assert.IsTrue(east00.Frames.Count > 0, "450014200 east00 has art");
        var east01 = maps[MTower1].Portals.Single(p => p.Pn == "east01");
        Assert.AreEqual((HiddenMTower, "west00"), (east01.Tm, east01.Tn));
        Assert.IsTrue(east01.Frames.Count > 0, "450014200 east01 has art");

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(Refuge, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(PortalRules.NoTarget, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(Refuge, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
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

        // 450014240 east00 has no target in WZ: stays closed with no dead art.
        var topEast = maps[MTowerTop].Portals.Single(p => p.Pn == "east00");
        Assert.AreEqual(PortalRules.NoTarget, topEast.Tm, "450014240 east00 closed");
        Assert.AreEqual(0, topEast.Frames.Count, "450014240 east00 has no dead art");
    }

    // The 16 corner pt=10 teleporters on 450014210-230/320 have tm=999999999 in WZ;
    // ConnectVanishingPassages points tm at the map itself and attaches ph/default frames.
    [TestMethod]
    public void CornerTeleporters_AllSixteenWorkOnSameMap()
    {
        var expected = new Dictionary<int, (string From, string To)[]>
        {
            [MTower2] = new[] { ("ph_lt", "ph_lb"), ("ph_lb", "ph_lt"), ("ph_rb", "ph_rt"), ("ph_rt", "ph_rb") },
            [MTower3] = new[] { ("pt_lt", "pt_rb"), ("pt_rb", "pt_lt"), ("pt_rt", "pt_lb"), ("pt_lb", "pt_rt") },
            [MTower4] = new[] { ("pt_lt", "pt_lb"), ("pt_lb", "pt_lt"), ("pt_rb", "pt_rt"), ("pt_rt", "pt_rb") },
            [HiddenMTower] = new[] { ("ph_lt", "ph_rb"), ("ph_rt", "ph_lb"), ("ph_lb", "ph_rt"), ("ph_rb", "ph_lt") },
        };
        int count = 0;
        foreach (var (mapId, pairs) in expected)
        {
            var map = LoadMap(mapId);
            foreach (var (from, to) in pairs)
            {
                var p = map.Portals.Single(q => q.Pn == from);
                Assert.AreEqual(10, p.Pt, $"map {mapId} {from} pt");
                Assert.AreEqual(mapId, p.Tm, $"map {mapId} {from} tm points to self");
                Assert.AreEqual(to, p.Tn, $"map {mapId} {from} tn");
                Assert.IsTrue(p.Frames.Count > 0, $"map {mapId} {from} has ph frames");
                var found = SceneMath.FindPortal(map.Portals, p.X, p.Y);
                Assert.IsNotNull(found, $"map {mapId} {from} caught by Up press");
                Assert.AreEqual(from, found!.Pn);
                var land = map.Portals.Single(q => q.Pn == to);
                Assert.IsNotNull(SceneMath.ArrivalGround(map.Footholds, land.X, land.Y), $"map {mapId} {to} has ground");
                count++;
            }
        }
        Assert.AreEqual(16, count);
    }

    [TestMethod]
    public void EndMobs_DropTablesStatsAndLinkedNumbers()
    {
        var expected = new[]
        {
            (Id: 8641057, Level: 209, Hp: 58_208_400L, Exp: 124_322L, AtkType: 7),
            (Id: 8641058, Level: 209, Hp: 58_208_400L, Exp: 124_322L, AtkType: 0),
            (Id: 8641070, Level: 213, Hp: 129_519_600L, Exp: 265_808L, AtkType: 7),
            (Id: 8641071, Level: 213, Hp: 129_519_600L, Exp: 265_808L, AtkType: 0),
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
            Assert.AreEqual(e.AtkType, mob.Attacks![0].Type, $"mob {e.Id} attack type");
            Assert.IsTrue(mob.Actions.Count >= 5, $"mob {e.Id} frames present");
        }
    }

    [TestMethod]
    public void EndChain_RoundTripAndNoDoubleSpawn()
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
            world.EnterMap(to); // re-entry never doubles mobs
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        Walk(MTower1, "east00", MTower2, 105);
        Walk(MTower2, "east00", MTower3, 102);
        Walk(MTower3, "east00", MTower4, 105);
        Walk(MTower4, "east00", MTowerTop);
        Walk(MTowerTop, "west00", MTower4, 105);
        Walk(MTower4, "west00", MTower3, 102);
        Walk(MTower3, "west00", MTower2, 105);
        Walk(MTower2, "west00", MTower1);
        Walk(MTower1, "east01", HiddenMTower, 105);
        Walk(HiddenMTower, "west00", MTower1);
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    [TestMethod]
    public void EndMixedMaps_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        foreach (var (mapId, mobA, countA, mobB, countB, expB) in new[]
        {
            (MTower3, 8641057, 51, 8641058, 51, 124_322L),
            (HiddenMTower, 8641070, 51, 8641071, 54, 265_808L),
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

    // 1057/1070 trigger type=7 rotating shots; 1058/1071 trigger type=0 melee attacks on real maps.
    [DataTestMethod]
    [DataRow(MTower3, 8641057, 180f)]
    [DataRow(MTower3, 8641058, 120f)]
    [DataRow(HiddenMTower, 8641070, 180f)]
    [DataRow(HiddenMTower, 8641071, 120f)]
    public void EndMobs_TriggerAttacksOnRealMap(int mapId, int mobId, float dx)
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(mapId);
        var drone = world.MobsOn(mapId).First(m => m.Mob == mobId);
        var players = new List<(int id, int map, float x, float y)> { (1, mapId, drone.X - dx, drone.Y) };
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
        Assert.IsNotNull(hurt, $"mob {mobId} on {mapId} attack lands hurt");
        Assert.IsTrue(hurt!.Damage > 0);
    }
}
