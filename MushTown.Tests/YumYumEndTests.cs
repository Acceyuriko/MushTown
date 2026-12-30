using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Yum Yum Island east segment (T-20261230002436): 450015240-300, with 6 linked
// mobs (8642060-65, WZ link 8642050-55, own Lv220 / HP 187,966,240 / EXP 309,470),
// and restored cross-ticket links 450015090 east01 -> 450015280, 450015140 east00
// -> 450015290, and 450015190 east00 -> 450015240.
[TestClass]
public sealed class YumYumEndTests
{
    private const int Village = 450015060;
    private const int Mush6 = 450015090;
    private const int IlliardSome = 450015140;
    private const int FungosIn = 450015190;
    private const int Fungos4 = 450015240;
    private const int Fungos5 = 450015250;
    private const int Fungos6 = 450015260;
    private const int FungosEdge = 450015270;
    private const int HiddenMush = 450015280;
    private const int HiddenIlliard = 450015290;
    private const int HiddenFungos = 450015300;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Fungos4, 160, new[] { ("west00", FungosIn, "east00"), ("east00", Fungos5, "west00") }, new[] { (8642054, 81) }),
        (Fungos5, 160, new[] { ("west00", Fungos4, "east00"), ("east00", Fungos6, "west00") }, new[] { (8642054, 36), (8642055, 45) }),
        (Fungos6, 160, new[] { ("west00", Fungos5, "east00"), ("east00", FungosEdge, "west00") }, new[] { (8642055, 81) }),
        (FungosEdge, 0, new[] { ("west00", Fungos6, "east00"), ("east00", HiddenFungos, "west00") }, Array.Empty<(int, int)>()),
        (HiddenMush, 190, new[] { ("west00", Mush6, "east01") }, new[] { (8642060, 39), (8642061, 42) }),
        (HiddenIlliard, 190, new[] { ("west00", IlliardSome, "east00") }, new[] { (8642062, 42), (8642063, 39) }),
        (HiddenFungos, 190, new[] { ("west00", FungosEdge, "east00") }, new[] { (8642064, 36), (8642065, 45) }),
    };

    [TestMethod]
    public void EndMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Village] = LoadMap(Village), [Mush6] = LoadMap(Mush6), [IlliardSome] = LoadMap(IlliardSome), [FungosIn] = LoadMap(FungosIn) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // YY1/YY2 cross-ticket links all restored.
        Assert.AreEqual((HiddenMush, "west00"), (maps[Mush6].Portals.Single(p => p.Pn == "east01").Tm, maps[Mush6].Portals.Single(p => p.Pn == "east01").Tn));
        Assert.AreEqual((HiddenIlliard, "west00"), (maps[IlliardSome].Portals.Single(p => p.Pn == "east00").Tm, maps[IlliardSome].Portals.Single(p => p.Pn == "east00").Tn));
        Assert.AreEqual((Fungos4, "west00"), (maps[FungosIn].Portals.Single(p => p.Pn == "east00").Tm, maps[FungosIn].Portals.Single(p => p.Pn == "east00").Tn));

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(Village, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(PortalRules.NoTarget, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(Village, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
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
    }

    [TestMethod]
    public void EndMobs_DropTablesStatsAndLinkedNumbers()
    {
        var expected = new[]
        {
            (Id: 8642060, AtkType: 2, Speed: 300),
            (Id: 8642061, AtkType: 0, Speed: 0),
            (Id: 8642062, AtkType: 0, Speed: 0),
            (Id: 8642063, AtkType: 0, Speed: 0),
            (Id: 8642064, AtkType: 0, Speed: 0),
            (Id: 8642065, AtkType: 7, Speed: 0),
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
            Assert.AreEqual(220, mob.Level, $"mob {e.Id} level");
            Assert.AreEqual(187_966_240L, mob.MaxHp, $"mob {e.Id} HP");
            Assert.AreEqual(309_470L, mob.Exp, $"mob {e.Id} EXP");
            Assert.AreEqual(e.AtkType, mob.Attacks![0].Type, $"mob {e.Id} attack type");
            Assert.AreEqual(e.Speed, mob.Attacks[0].BulletSpeed, $"mob {e.Id} bullet speed");
            Assert.IsTrue(mob.Actions.Count >= 5, $"mob {e.Id} linked actions present");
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
            world.EnterMap(to);
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        Walk(FungosIn, "east00", Fungos4, 81);
        Walk(Fungos4, "east00", Fungos5, 81);
        Walk(Fungos5, "east00", Fungos6, 81);
        Walk(Fungos6, "east00", FungosEdge);
        Walk(FungosEdge, "east00", HiddenFungos, 81);
        Walk(HiddenFungos, "west00", FungosEdge);
        Walk(FungosEdge, "west00", Fungos6, 81);
        Walk(Fungos6, "west00", Fungos5, 81);
        Walk(Fungos5, "west00", Fungos4, 81);
        Walk(Fungos4, "west00", FungosIn);
        Walk(Mush6, "east01", HiddenMush, 81);
        Walk(HiddenMush, "west00", Mush6, 81);
        Walk(IlliardSome, "east00", HiddenIlliard, 81);
        Walk(HiddenIlliard, "west00", IlliardSome);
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
            (Fungos5, 8642054, 36, 8642055, 45, 303_394L),
            (HiddenMush, 8642060, 39, 8642061, 42, 309_470L),
            (HiddenIlliard, 8642062, 42, 8642063, 39, 309_470L),
            (HiddenFungos, 8642064, 36, 8642065, 45, 309_470L),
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
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712002), $"map {mapId} symbol 1712002");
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

    // 8642060 fires type=2 ball (spd=300); 8642065 triggers type=7 rotating shot;
    // 8642061-64 trigger type=0 melee attacks on their real maps.
    [TestMethod]
    public void PotentMonkeyrog8642060_FiresBallOnRealMap()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(HiddenMush);
        var mob = world.MobsOn(HiddenMush).First(m => m.Mob == 8642060);
        var players = new List<(int id, int map, float x, float y)> { (1, HiddenMush, mob.X - 200f, mob.Y) };
        bool sawAttack = false;
        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 30 && shot == null; i++)
        {
            world.Tick(100, players);
            if (world.Events.Take<MobActionEvent>().Any(a => a.Uid == mob.Uid && a.Action == "attack1"))
                sawAttack = true;
            shot = world.Events.Take<HazardSpawnEvent>().Cast<HazardSpawnEvent?>()
                .FirstOrDefault(h => h!.Value.ArtKey.StartsWith("mobball/8642060/attack1", StringComparison.Ordinal));
        }
        Assert.IsTrue(sawAttack, "8642060 plays attack1");
        Assert.IsNotNull(shot, "8642060 fires type=2 ball");
        Assert.AreEqual(300f, shot!.Value.FallSpeed, "8642060 bulletSpeed 300");
    }

    [DataTestMethod]
    [DataRow(HiddenMush, 8642061, 120f)]
    [DataRow(HiddenIlliard, 8642062, 120f)]
    [DataRow(HiddenIlliard, 8642063, 120f)]
    [DataRow(HiddenFungos, 8642064, 120f)]
    [DataRow(HiddenFungos, 8642065, 180f)]
    public void PotentMobs_TriggerAttacksOnRealMap(int mapId, int mobId, float dx)
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(mapId);
        var mob = world.MobsOn(mapId).First(m => m.Mob == mobId);
        var players = new List<(int id, int map, float x, float y)> { (1, mapId, mob.X - dx, mob.Y) };
        bool sawAttack = false;
        MobWorld.Hurt? hurt = null;
        for (int t = 0; t < 40 && hurt == null; t++)
        {
            var tick = world.Tick(100, players);
            if (world.Events.Take<MobActionEvent>().Any(e => e.Uid == mob.Uid && e.Action == "attack1"))
                sawAttack = true;
            hurt = tick.Hurts.FirstOrDefault(h => h.Uid == mob.Uid && h.Victim == 1);
        }
        Assert.IsTrue(sawAttack, $"mob {mobId} on {mapId} plays attack1");
        Assert.IsNotNull(hurt, $"mob {mobId} on {mapId} attack lands hurt");
        Assert.IsTrue(hurt!.Damage > 0);
    }
}
