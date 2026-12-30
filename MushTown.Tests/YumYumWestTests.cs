using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Yum Yum Island west segment (T-20261230002434): 450015020-140, with 4 new mobs
// (8642050 Monkeyrog type=2 spd=300; 8642051-53 Bunshroom/Lytone/Stonepy type=0),
// and CC1<->YY1 link 450002025 out00 <-> 450015020 west00 enabled.
[TestClass]
public sealed class YumYumWestTests
{
    private const int BackSkywhale = 450002025;
    private const int Entrance = 450015020;
    private const int Mush1 = 450015030;
    private const int Mush2 = 450015040;
    private const int Mush3 = 450015050;
    private const int Village = 450015060;
    private const int Mush4 = 450015070;
    private const int Mush5 = 450015080;
    private const int Mush6 = 450015090;
    private const int IlliardIn = 450015100;
    private const int Illiard1 = 450015110;
    private const int Illiard2 = 450015120;
    private const int Illiard3 = 450015130;
    private const int IlliardSome = 450015140;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int ReturnMap, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Entrance, Entrance, 0, new[] { ("west00", BackSkywhale, "out00"), ("east00", Mush1, "west00") }, Array.Empty<(int, int)>()),
        (Mush1, Entrance, 130, new[] { ("west00", Entrance, "east00"), ("east00", Mush2, "west00") }, new[] { (8642050, 81) }),
        (Mush2, Entrance, 130, new[] { ("west00", Mush1, "east00"), ("east00", Mush3, "west00") }, new[] { (8642050, 42), (8642051, 39) }),
        (Mush3, Entrance, 130, new[] { ("west00", Mush2, "east00"), ("east00", Village, "west00") }, new[] { (8642051, 81) }),
        (Village, Village, 0, new[] { ("west00", Mush3, "east00"), ("east00", Mush4, "west00") }, Array.Empty<(int, int)>()),
        (Mush4, Village, 130, new[] { ("west00", Village, "east00"), ("east00", Mush5, "west00") }, new[] { (8642050, 81) }),
        (Mush5, Village, 130, new[] { ("west00", Mush4, "east00"), ("east00", Mush6, "west00") }, new[] { (8642050, 33), (8642051, 48) }),
        (Mush6, Village, 130, new[] { ("west00", Mush5, "east00"), ("east00", IlliardIn, "west00"), ("east01", 450015280, "west00") }, new[] { (8642051, 81) }),
        (IlliardIn, Village, 0, new[] { ("west00", Mush6, "east00"), ("east00", Illiard1, "west00"), ("east01", 450015150, "west00") }, Array.Empty<(int, int)>()),
        (Illiard1, Village, 160, new[] { ("west00", IlliardIn, "east00"), ("east00", Illiard2, "west00") }, new[] { (8642052, 81) }),
        (Illiard2, Village, 160, new[] { ("west00", Illiard1, "east00"), ("east00", Illiard3, "west00") }, new[] { (8642052, 39), (8642053, 42) }),
        (Illiard3, Village, 160, new[] { ("west00", Illiard2, "east00"), ("east00", IlliardSome, "west00") }, new[] { (8642053, 81) }),
        (IlliardSome, Village, 0, new[] { ("west00", Illiard3, "east00"), ("east00", 450015290, "west00") }, Array.Empty<(int, int)>()),
    };

    [TestMethod]
    public void WestMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [BackSkywhale] = LoadMap(BackSkywhale), [450015150] = LoadMap(450015150), [450015280] = LoadMap(450015280), [450015290] = LoadMap(450015290) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // CC1 preset link now enabled.
        var fromCc1 = maps[BackSkywhale].Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual((Entrance, "west00"), (fromCc1.Tm, fromCc1.Tn));
        Assert.IsTrue(fromCc1.Frames.Count > 0, "450002025 out00 has art");

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(spec.ReturnMap, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(PortalRules.NoTarget, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(spec.ReturnMap, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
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

        // No-target placeholders stay closed with no dead art.
        foreach (var (id, pn) in new[] { (Entrance, "hid00"), (Entrance, "hid01"), (Village, "hid00"), (Village, "hid01"), (Village, "pt_regionMove") })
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
            (Id: 8642050, Level: 215, Hp: 136_530_000L, Exp: 278_138L, AtkType: 2, Speed: 300),
            (Id: 8642051, Level: 216, Hp: 139_950_000L, Exp: 284_043L, AtkType: 0, Speed: 0),
            (Id: 8642052, Level: 217, Hp: 143_560_800L, Exp: 290_679L, AtkType: 0, Speed: 0),
            (Id: 8642053, Level: 218, Hp: 147_060_000L, Exp: 296_653L, AtkType: 0, Speed: 0),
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
            Assert.AreEqual(e.Speed, mob.Attacks[0].BulletSpeed, $"mob {e.Id} bullet speed");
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

        Walk(BackSkywhale, "out00", Entrance);
        Walk(Entrance, "east00", Mush1, 81);
        Walk(Mush1, "east00", Mush2, 81);
        Walk(Mush2, "east00", Mush3, 81);
        Walk(Mush3, "east00", Village);
        Walk(Village, "east00", Mush4, 81);
        Walk(Mush4, "east00", Mush5, 81);
        Walk(Mush5, "east00", Mush6, 81);
        Walk(Mush6, "east00", IlliardIn);
        Walk(IlliardIn, "east00", Illiard1, 81);
        Walk(Illiard1, "east00", Illiard2, 81);
        Walk(Illiard2, "east00", Illiard3, 81);
        Walk(Illiard3, "east00", IlliardSome);
        Walk(IlliardSome, "west00", Illiard3, 81);
        Walk(Entrance, "west00", BackSkywhale);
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
            (Mush2, 8642050, 42, 8642051, 39, 284_043L),
            (Mush5, 8642050, 33, 8642051, 48, 284_043L),
            (Illiard2, 8642052, 39, 8642053, 42, 296_653L),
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

    [TestMethod]
    public void Monkeyrog8642050_FiresBallOnRealMap()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(Mush1);
        var mob = world.MobsOn(Mush1).First(m => m.Mob == 8642050);
        var players = new List<(int id, int map, float x, float y)> { (1, Mush1, mob.X - 200f, mob.Y) };
        bool sawAttack = false;
        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 30 && shot == null; i++)
        {
            world.Tick(100, players);
            if (world.Events.Take<MobActionEvent>().Any(a => a.Uid == mob.Uid && a.Action == "attack1"))
                sawAttack = true;
            shot = world.Events.Take<HazardSpawnEvent>().Cast<HazardSpawnEvent?>()
                .FirstOrDefault(h => h!.Value.ArtKey.StartsWith("mobball/8642050/attack1", StringComparison.Ordinal));
        }
        Assert.IsTrue(sawAttack, "8642050 plays attack1");
        Assert.IsNotNull(shot, "8642050 fires type=2 ball");
        Assert.AreEqual(300f, shot!.Value.FallSpeed, "8642050 bulletSpeed 300");
    }
}
