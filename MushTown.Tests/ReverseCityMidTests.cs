using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Reverse City mid segment (T-20261230002430): 450014130-200, 450014300, 450014310,
// with mobs 8641055, 8641056 and linked strong mobs 8641066-8641069 (all type=7
// rotating shots, linked frames with own Lv/HP/EXP).
[TestClass]
public sealed class ReverseCityMidTests
{
    private const int Refuge = 450014050;
    private const int BarrsAbode = 450014090;
    private const int Train3 = 450014120;
    private const int RemoteTunnel = 450014130;
    private const int Under2 = 450014150;
    private const int Under3 = 450014160;
    private const int Surface2 = 450014180;
    private const int MTower1 = 450014200;
    private const int HiddenTrain = 450014300;
    private const int HiddenUnder = 450014310;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (RemoteTunnel, 0, new[] { ("west00", BarrsAbode, "east01"), ("east00", 450014140, "west00") }, Array.Empty<(int, int)>()),
        (450014140, 60, new[] { ("west00", RemoteTunnel, "east00"), ("east00", Under2, "west00") }, new[] { (8641055, 78) }),
        (Under2, 60, new[] { ("west00", 450014140, "east00"), ("east00", Under3, "west00") }, new[] { (8641055, 48), (8641056, 30) }),
        (Under3, 60, new[] { ("west00", Under2, "east00"), ("east00", 450014170, "west00"), ("east01", HiddenUnder, "west00") }, new[] { (8641056, 81) }),
        (450014170, 60, new[] { ("west00", Under3, "east00"), ("east00", Surface2, "west00") }, new[] { (8641055, 81) }),
        (Surface2, 60, new[] { ("west00", 450014170, "east00"), ("east00", 450014190, "west00") }, new[] { (8641055, 39), (8641056, 39) }),
        (450014190, 60, new[] { ("west00", Surface2, "east00"), ("east00", MTower1, "west00") }, new[] { (8641056, 81) }),
        (MTower1, 0, new[] { ("west00", 450014190, "east00") }, Array.Empty<(int, int)>()),
        (HiddenTrain, 100, new[] { ("west00", Train3, "east01") }, new[] { (8641066, 45), (8641067, 39) }),
        (HiddenUnder, 100, new[] { ("west00", Under3, "east01") }, new[] { (8641068, 45), (8641069, 39) }),
    };

    [TestMethod]
    public void MidMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Refuge] = LoadMap(Refuge), [BarrsAbode] = LoadMap(BarrsAbode), [Train3] = LoadMap(Train3) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // RC1 cross-ticket links now restored.
        Assert.AreEqual((RemoteTunnel, "west00"), (maps[BarrsAbode].Portals.Single(p => p.Pn == "east01").Tm, maps[BarrsAbode].Portals.Single(p => p.Pn == "east01").Tn));
        Assert.AreEqual((HiddenTrain, "west00"), (maps[Train3].Portals.Single(p => p.Pn == "east01").Tm, maps[Train3].Portals.Single(p => p.Pn == "east01").Tn));

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(Refuge, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(PortalRules.NoTarget, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(Refuge, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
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

        // 450014200 east00 stays preset NoTarget until RC3 opens 450014210; pt00 stays placeholder.
        var towerEast = maps[MTower1].Portals.Single(p => p.Pn == "east00");
        Assert.AreEqual(PortalRules.NoTarget, towerEast.Tm, "450014200 east00 preset until RC3");
        Assert.AreEqual(0, towerEast.Frames.Count, "450014200 east00 has no dead art");
        Assert.AreEqual(PortalRules.NoTarget, maps[MTower1].Portals.Single(p => p.Pn == "pt00").Tm);
    }

    [TestMethod]
    public void MidMobs_DropTablesStatsAndLinkedNumbers()
    {
        var expected = new[]
        {
            (Id: 8641055, Level: 207, Hp: 55_019_400L, Exp: 118_598L),
            (Id: 8641056, Level: 208, Hp: 56_571_000L, Exp: 121_453L),
            (Id: 8641066, Level: 210, Hp: 119_599_200L, Exp: 248_003L),
            (Id: 8641067, Level: 210, Hp: 119_599_200L, Exp: 248_003L),
            (Id: 8641068, Level: 211, Hp: 122_820_000L, Exp: 253_673L),
            (Id: 8641069, Level: 212, Hp: 126_219_600L, Exp: 260_047L),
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
            Assert.AreEqual(7, mob.Attacks![0].Type, $"mob {e.Id} type=7 rotating shot");
            Assert.IsTrue(mob.Actions.Count >= 5, $"mob {e.Id} linked frames present");
        }
    }

    [TestMethod]
    public void MidChain_RoundTripAndNoDoubleSpawn()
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

        Walk(BarrsAbode, "east01", RemoteTunnel);
        Walk(RemoteTunnel, "east00", 450014140, 78);
        Walk(450014140, "east00", Under2, 78);
        Walk(Under2, "east00", Under3, 81);
        Walk(Under3, "east01", HiddenUnder, 84);
        Walk(HiddenUnder, "west00", Under3, 81);
        Walk(Under3, "east00", 450014170, 81);
        Walk(450014170, "east00", Surface2, 78);
        Walk(Surface2, "east00", 450014190, 81);
        Walk(450014190, "east00", MTower1);
        Walk(MTower1, "west00", 450014190, 81);
        Walk(Train3, "east01", HiddenTrain, 84);
        Walk(HiddenTrain, "west00", Train3, 81);
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    [TestMethod]
    public void MidMixedMaps_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        foreach (var (mapId, mobA, countA, mobB, countB, expB) in new[]
        {
            (Under2, 8641055, 48, 8641056, 30, 121_453L),
            (Surface2, 8641055, 39, 8641056, 39, 121_453L),
            (HiddenTrain, 8641066, 45, 8641067, 39, 248_003L),
            (HiddenUnder, 8641068, 45, 8641069, 39, 260_047L),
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

    // All 6 RC2 drones (including linked 1066-69) trigger type=7 rotating attack on their real maps.
    [DataTestMethod]
    [DataRow(Under2, 8641055)]
    [DataRow(Under2, 8641056)]
    [DataRow(HiddenTrain, 8641066)]
    [DataRow(HiddenTrain, 8641067)]
    [DataRow(HiddenUnder, 8641068)]
    [DataRow(HiddenUnder, 8641069)]
    public void MidDrones_TriggerRotatingAttackOnRealMap(int mapId, int mobId)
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
