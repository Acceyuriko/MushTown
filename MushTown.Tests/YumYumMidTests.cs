using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Yum Yum Island mid segment (T-20261230002435): 450015150-230, with 2 new mobs
// (8642054 Kumpider type=0; 8642055 Squirrelnon type=7 rotating shots), script
// gate 450015170 east00 -> 450015180 west00 (skipping story map 993176803), and
// restored YY1 link 450015100 east01 -> 450015150 west00. 8642052/2053 reuse YY1 drops.
[TestClass]
public sealed class YumYumMidTests
{
    private const int Village = 450015060;
    private const int IlliardIn = 450015100;
    private const int Illiard4 = 450015150;
    private const int Illiard5 = 450015160;
    private const int Illiard6 = 450015170;
    private const int IlliardEdge = 450015180;
    private const int FungosIn = 450015190;
    private const int Fungos1 = 450015200;
    private const int Fungos2 = 450015210;
    private const int Fungos3 = 450015220;
    private const int FungosSome = 450015230;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Illiard4, 160, new[] { ("west00", IlliardIn, "east01"), ("east00", Illiard5, "west00") }, new[] { (8642052, 81) }),
        (Illiard5, 160, new[] { ("west00", Illiard4, "east00"), ("east00", Illiard6, "west00") }, new[] { (8642052, 45), (8642053, 36) }),
        (Illiard6, 160, new[] { ("west00", Illiard5, "east00"), ("east00", IlliardEdge, "west00") }, new[] { (8642053, 81) }),
        (IlliardEdge, 0, new[] { ("west00", Illiard6, "east00"), ("east00", FungosIn, "up00") }, Array.Empty<(int, int)>()),
        (FungosIn, 0, new[] { ("up00", IlliardEdge, "east00"), ("west00", Fungos1, "east00"), ("east00", 450015240, "west00") }, Array.Empty<(int, int)>()),
        (Fungos1, 160, new[] { ("east00", FungosIn, "west00"), ("west00", Fungos2, "east00") }, new[] { (8642054, 81) }),
        (Fungos2, 160, new[] { ("east00", Fungos1, "west00"), ("west00", Fungos3, "east00") }, new[] { (8642054, 45), (8642055, 36) }),
        (Fungos3, 160, new[] { ("east00", Fungos2, "west00"), ("west00", FungosSome, "east00") }, new[] { (8642055, 81) }),
        (FungosSome, 0, new[] { ("east00", Fungos3, "west00") }, Array.Empty<(int, int)>()),
    };

    [TestMethod]
    public void MidMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Village] = LoadMap(Village), [IlliardIn] = LoadMap(IlliardIn), [450015240] = LoadMap(450015240) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // YY1 cross-ticket link restored.
        var fromYy1 = maps[IlliardIn].Portals.Single(p => p.Pn == "east01");
        Assert.AreEqual((Illiard4, "west00"), (fromYy1.Tm, fromYy1.Tn));
        Assert.IsTrue(fromYy1.Frames.Count > 0, "450015100 east01 has art");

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

        // 450015230 hid00/01/02 stay closed with no dead art.
        foreach (string pn in new[] { "hid00", "hid01", "hid02" })
        {
            var p = maps[FungosSome].Portals.Single(q => q.Pn == pn);
            Assert.AreEqual(PortalRules.NoTarget, p.Tm, $"450015230 {pn} closed");
            Assert.AreEqual(0, p.Frames.Count, $"450015230 {pn} no dead art");
        }
    }

    [TestMethod]
    public void MidMobs_DropTablesAndStats()
    {
        var expected = new[]
        {
            (Id: 8642054, Level: 219, Hp: 150_754_800L, Exp: 303_394L, AtkType: 0),
            (Id: 8642055, Level: 219, Hp: 150_754_800L, Exp: 303_394L, AtkType: 7),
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
            world.EnterMap(to);
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        Walk(IlliardIn, "east01", Illiard4, 81);
        Walk(Illiard4, "east00", Illiard5, 81);
        Walk(Illiard5, "east00", Illiard6, 81);
        Walk(Illiard6, "east00", IlliardEdge);
        Walk(IlliardEdge, "east00", FungosIn);
        Walk(FungosIn, "west00", Fungos1, 81);
        Walk(Fungos1, "west00", Fungos2, 81);
        Walk(Fungos2, "west00", Fungos3, 81);
        Walk(Fungos3, "west00", FungosSome);
        Walk(FungosSome, "east00", Fungos3, 81);
        Walk(Fungos3, "east00", Fungos2, 81);
        Walk(Fungos2, "east00", Fungos1, 81);
        Walk(Fungos1, "east00", FungosIn);
        Walk(FungosIn, "up00", IlliardEdge);
        Walk(IlliardEdge, "west00", Illiard6, 81);
        Walk(Illiard6, "west00", Illiard5, 81);
        Walk(Illiard5, "west00", Illiard4, 81);
        Walk(Illiard4, "west00", IlliardIn);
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
            (Illiard5, 8642052, 45, 8642053, 36, 296_653L),
            (Fungos2, 8642054, 45, 8642055, 36, 303_394L),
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

    // 8642054 triggers type=0 melee; 8642055 triggers type=7 rotating shot on Fungos 2.
    [DataTestMethod]
    [DataRow(Fungos2, 8642054, 120f)]
    [DataRow(Fungos2, 8642055, 180f)]
    public void MidMobs_TriggerAttacksOnRealMap(int mapId, int mobId, float dx)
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
