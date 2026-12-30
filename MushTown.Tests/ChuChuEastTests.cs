using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Chu Chu Island east segment (T-20261230002433): 450002004-010, 450002016-020
// (including single-point exception 450002019 with 28 Patriarch Crilia),
// 5 new type=0 mobs (8642003-07), and 4 dual-slot 0+2 mobs (8642012-15).
// 8642002 already owns drops/8642002.json from CC1.
[TestClass]
public sealed class ChuChuEastTests
{
    private const int Village = 450002000;
    private const int Forest2 = 450002003;
    private const int Forest3 = 450002004;
    private const int FiveColor = 450002005;
    private const int Dealie1 = 450002006;
    private const int Dealie2 = 450002007;
    private const int Bitty1 = 450002008;
    private const int Bitty2 = 450002009;
    private const int Slurpy = 450002010;
    private const int Mouth = 450002016;
    private const int Side1 = 450002017;
    private const int Side2 = 450002018;
    private const int Peak = 450002019;
    private const int Tail = 450002020;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Forest3, 100, new[] { ("in00", Forest2, "out00"), ("out00", FiveColor, "in00") }, new[] { (8642002, 48), (8642003, 48) }),
        (FiveColor, 100, new[] { ("in00", Forest3, "out00"), ("out00", Dealie1, "in00") }, new[] { (8642003, 93) }),
        (Dealie1, 100, new[] { ("in00", FiveColor, "out00"), ("out00", Dealie2, "in00") }, new[] { (8642006, 84) }),
        (Dealie2, 100, new[] { ("in00", Dealie1, "out00"), ("out00", Bitty1, "in00") }, new[] { (8642007, 87) }),
        (Bitty1, 100, new[] { ("in00", Dealie2, "out00"), ("out00", Bitty2, "in00") }, new[] { (8642004, 75) }),
        (Bitty2, 100, new[] { ("in00", Bitty1, "out00"), ("out00", Slurpy, "in00") }, new[] { (8642005, 90) }),
        (Slurpy, 100, new[] { ("in00", Bitty2, "out00") }, new[] { (8642005, 42), (8642007, 42) }),
        (Mouth, 160, new[] { ("in00", Village, "out04"), ("out01", Side1, "in00"), ("out02", Side2, "in00") }, new[] { (8642012, 87) }),
        (Side1, 160, new[] { ("in00", Mouth, "out01"), ("out00", Peak, "in00") }, new[] { (8642012, 57), (8642013, 27) }),
        (Side2, 160, new[] { ("in00", Mouth, "out02"), ("out00", Tail, "in00") }, new[] { (8642014, 90) }),
        (Peak, 160, new[] { ("in00", Side1, "out00") }, new[] { (8642013, 28) }),
        (Tail, 160, new[] { ("in00", Side2, "out00") }, new[] { (8642015, 90) }),
    };

    [TestMethod]
    public void EastMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Village] = LoadMap(Village), [Forest2] = LoadMap(Forest2) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // CC1 cross-ticket links restored.
        Assert.AreEqual((Mouth, "in00"), (maps[Village].Portals.Single(p => p.Pn == "out04").Tm, maps[Village].Portals.Single(p => p.Pn == "out04").Tn));
        Assert.AreEqual((Forest3, "in00"), (maps[Forest2].Portals.Single(p => p.Pn == "out00").Tm, maps[Forest2].Portals.Single(p => p.Pn == "out00").Tn));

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
                // 450002019 keeps raw WZ (x, cy); 5 slope points sit ±1 px off their foothold line.
                var ground = SceneMath.GroundBelow(map.Footholds, life.X, spec.Map == Peak ? life.Cy - 1 : life.Cy);
                Assert.IsNotNull(ground, $"map {spec.Map}: life at ({life.X},{life.Cy}) has no ground");
                int fy = SceneMath.FootholdY(ground!, life.X);
                if (spec.Map == Peak)
                    Assert.IsTrue(Math.Abs(life.Cy - fy) <= 1, $"map {spec.Map}: life at ({life.X},{life.Cy}) off ground y={fy}");
                else
                    Assert.AreEqual(life.Cy, fy, $"map {spec.Map}: life at ({life.X},{life.Cy}) not on ground");
            }
        }

        // 450002010 pt_out00 has no target in WZ: stays closed with no dead art.
        var slurpyOut = maps[Slurpy].Portals.Single(p => p.Pn == "pt_out00");
        Assert.AreEqual(PortalRules.NoTarget, slurpyOut.Tm, "450002010 pt_out00 closed");
        Assert.AreEqual(0, slurpyOut.Frames.Count, "450002010 pt_out00 has no dead art");
    }

    [TestMethod]
    public void EastMobs_DropTablesAndStats()
    {
        var expected = new[]
        {
            (Id: 8642003, Level: 211, Hp: 122_820_000L, Exp: 253_673L, Dual: false),
            (Id: 8642004, Level: 212, Hp: 126_219_600L, Exp: 260_047L, Dual: false),
            (Id: 8642005, Level: 213, Hp: 129_519_600L, Exp: 265_808L, Dual: false),
            (Id: 8642006, Level: 212, Hp: 126_219_600L, Exp: 260_047L, Dual: false),
            (Id: 8642007, Level: 213, Hp: 129_519_600L, Exp: 265_808L, Dual: false),
            (Id: 8642012, Level: 217, Hp: 143_560_800L, Exp: 290_679L, Dual: true),
            (Id: 8642013, Level: 219, Hp: 150_754_800L, Exp: 303_394L, Dual: true),
            (Id: 8642014, Level: 218, Hp: 147_060_000L, Exp: 296_653L, Dual: true),
            (Id: 8642015, Level: 219, Hp: 150_754_800L, Exp: 303_394L, Dual: true),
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
            if (e.Dual)
            {
                Assert.AreEqual(2, mob.Attacks!.Count, $"mob {e.Id} dual slots");
                Assert.AreEqual((0, 2), (mob.Attacks[0].Type, mob.Attacks[1].Type), $"mob {e.Id} 0+2");
            }
            else
            {
                Assert.AreEqual(1, mob.Attacks!.Count, $"mob {e.Id} single slot");
                Assert.AreEqual(0, mob.Attacks[0].Type, $"mob {e.Id} type=0");
            }
        }
    }

    [TestMethod]
    public void EastChain_RoundTripAndNoDoubleSpawn()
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

        Walk(Forest2, "out00", Forest3, 96);
        Walk(Forest3, "out00", FiveColor, 93);
        Walk(FiveColor, "out00", Dealie1, 84);
        Walk(Dealie1, "out00", Dealie2, 87);
        Walk(Dealie2, "out00", Bitty1, 75);
        Walk(Bitty1, "out00", Bitty2, 90);
        Walk(Bitty2, "out00", Slurpy, 84);
        Walk(Slurpy, "in00", Bitty2, 90);
        Walk(Bitty2, "in00", Bitty1, 75);
        Walk(Bitty1, "in00", Dealie2, 87);
        Walk(Dealie2, "in00", Dealie1, 84);
        Walk(Dealie1, "in00", FiveColor, 93);
        Walk(FiveColor, "in00", Forest3, 96);
        Walk(Forest3, "in00", Forest2, 102);

        Walk(Village, "out04", Mouth, 87);
        Walk(Mouth, "out01", Side1, 84);
        Walk(Side1, "out00", Peak, 28);
        Walk(Peak, "in00", Side1, 84);
        Walk(Side1, "in00", Mouth, 87);
        Walk(Mouth, "out02", Side2, 90);
        Walk(Side2, "out00", Tail, 90);
        Walk(Tail, "in00", Side2, 90);
        Walk(Side2, "in00", Mouth, 87);
        Walk(Mouth, "in00", Village);
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    [TestMethod]
    public void EastMixedMaps_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        foreach (var (mapId, mobA, countA, mobB, countB, expB) in new[]
        {
            (Forest3, 8642002, 48, 8642003, 48, 253_673L),
            (Slurpy, 8642005, 42, 8642007, 42, 265_808L),
            (Side1, 8642012, 57, 8642013, 27, 303_394L),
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

    // All 4 dual-slot mobs (8642012-15) fire both slot-0 melee (attack1) at close
    // range and slot-1 ball (attack2) when the player leaves the melee box.
    [DataTestMethod]
    [DataRow(8642012)]
    [DataRow(8642013)]
    [DataRow(8642014)]
    [DataRow(8642015)]
    public void DualSlotMobs_FireBothMeleeAndBall(int mobId)
    {
        using var assets = new TempAssets();
        const string flat = """[{"Id":1,"X1":0,"Y1":100,"X2":1200,"Y2":100}]""";
        assets.AddMap(7, $$"""[{"MobId":{{mobId}},"X":500,"Cy":100}]""", flat);
        File.Copy(Path.Combine(Root, "assets", "mob", $"{mobId}.json"), Path.Combine(assets.Dir, "mob", $"{mobId}.json"));
        assets.AddDrops(mobId, "[]");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        var close = new List<(int id, int map, float x, float y)> { (1, 7, 400f, 100f) };
        world.Tick(100, close);
        Assert.AreEqual("attack1", world.Events.Take<MobActionEvent>().Single().Action, $"mob {mobId} melee");
        MobWorld.Hurt? melee = null;
        for (int i = 0; i < 12 && melee == null; i++)
            melee = world.Tick(100, close).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(melee, $"mob {mobId} melee hits");

        world.Events.Take<MobActionEvent>();
        var far = new List<(int id, int map, float x, float y)> { (1, 7, 250f, 100f) };
        bool sawShotAction = false;
        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 30 && shot == null; i++)
        {
            world.Tick(100, far);
            if (world.Events.Take<MobActionEvent>().Any(a => a.Action == "attack2")) sawShotAction = true;
            shot = world.Events.Take<HazardSpawnEvent>().Cast<HazardSpawnEvent?>()
                .FirstOrDefault(h => h!.Value.ArtKey.StartsWith($"mobball/{mobId}/attack2", StringComparison.Ordinal));
        }
        Assert.IsTrue(sawShotAction, $"mob {mobId} plays attack2");
        Assert.IsNotNull(shot, $"mob {mobId} fires ball");
    }
}
