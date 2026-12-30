using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Chu Chu Island west segment (T-20261230002432): 450002000-003, 450002011-015,
// 450002021, 450002023, 450002025, with 7 new type=0 melee mobs (8642000-02,
// 8642008-11), V2<->CC1 link 450001250 PCS00 <-> 450002015 pt_BackToArc1,
// 021 pt_muto -> 023 out00, and preset 025 out00 -> 450015020 (closed until YY1).
[TestClass]
public sealed class ChuChuWestTests
{
    private const int DampFalls = 450001250;
    private const int Village = 450002000;
    private const int HillPath = 450002001;
    private const int Forest1 = 450002002;
    private const int Forest2 = 450002003;
    private const int Entrance = 450002011;
    private const int Torrent1 = 450002012;
    private const int Torrent2 = 450002013;
    private const int Torrent3 = 450002014;
    private const int BelowFalls = 450002015;
    private const int MutoDescent = 450002021;
    private const int QuietPath = 450002023;
    private const int BackSkywhale = 450002025;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Village, 0, new[] {
            ("out01", HillPath, "in00"),
            ("out02", QuietPath, "in00"),
            ("out03", Entrance, "in00"),
            ("out04", 450002016, "in00"),
            ("out05", BackSkywhale, "in00"),
        }, Array.Empty<(int, int)>()),
        (HillPath, 100, new[] { ("in00", Village, "out01"), ("out00", Forest1, "in00") }, new[] { (8642000, 102) }),
        (Forest1, 100, new[] { ("in00", HillPath, "out00"), ("out00", Forest2, "in00") }, new[] { (8642001, 96) }),
        (Forest2, 100, new[] { ("in00", Forest1, "out00"), ("out00", 450002004, "in00") }, new[] { (8642002, 102) }),
        (Entrance, 130, new[] { ("in00", Village, "out03"), ("out00", Torrent1, "in00") }, new[] { (8642008, 93) }),
        (Torrent1, 130, new[] { ("in00", Entrance, "out00"), ("out00", Torrent2, "in00") }, new[] { (8642009, 84) }),
        (Torrent2, 130, new[] { ("in00", Torrent1, "out00"), ("out00", Torrent3, "in00") }, new[] { (8642010, 87) }),
        (Torrent3, 130, new[] { ("in00", Torrent2, "out00"), ("out00", BelowFalls, "in00") }, new[] { (8642010, 42), (8642011, 42) }),
        (BelowFalls, 130, new[] { ("in00", Torrent3, "out00"), ("pt_BackToArc1", DampFalls, "PCS00") }, new[] { (8642011, 84) }),
        (MutoDescent, 0, new[] { ("pt_muto", QuietPath, "out00"), ("toLach", 450003000, "out00") }, Array.Empty<(int, int)>()),
        (QuietPath, 0, new[] { ("in00", Village, "out02"), ("out00", MutoDescent, "pt_muto") }, Array.Empty<(int, int)>()),
        (BackSkywhale, 0, new[] { ("in00", Village, "out05"), ("out00", 450015020, "west00") }, Array.Empty<(int, int)>()),
    };

    [TestMethod]
    public void WestMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [DampFalls] = LoadMap(DampFalls), [450002004] = LoadMap(450002004), [450002016] = LoadMap(450002016), [450003000] = LoadMap(450003000), [450015020] = LoadMap(450015020) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // V2 -> CC1 preset link now enabled.
        var fromV2 = maps[DampFalls].Portals.Single(p => p.Pn == "PCS00");
        Assert.AreEqual((BelowFalls, "pt_BackToArc1"), (fromV2.Tm, fromV2.Tn));
        Assert.IsTrue(fromV2.Frames.Count > 0, "450001250 PCS00 has art");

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

        // YY1 (T-20261230002434) enabled 450002025 out00 -> 450015020 west00.
        var toYumYum = maps[BackSkywhale].Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual((450015020, "west00"), (toYumYum.Tm, toYumYum.Tn), "450002025 out00 -> 450015020");
        Assert.IsTrue(toYumYum.Frames.Count > 0, "450002025 out00 has art");

        // StreamUp pt=9 triggers stay untouched with no art on 450002011-015.
        foreach (int id in new[] { Entrance, Torrent1, Torrent2, Torrent3, BelowFalls })
        {
            var streams = maps[id].Portals.Where(p => p.Pn.StartsWith("pt_StreamUp", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(3, streams.Count, $"map {id} pt_StreamUp count");
            foreach (var s in streams)
            {
                Assert.AreEqual(9, s.Pt, $"map {id} {s.Pn} pt");
                Assert.AreEqual(PortalRules.NoTarget, s.Tm, $"map {id} {s.Pn} tm");
                Assert.AreEqual(0, s.Frames.Count, $"map {id} {s.Pn} no art");
            }
        }
    }

    [TestMethod]
    public void WestMobs_DropTablesAndStats()
    {
        var expected = new[]
        {
            (Id: 8642000, Level: 210, Hp: 119_599_200L, Exp: 248_003L),
            (Id: 8642001, Level: 211, Hp: 122_820_000L, Exp: 253_673L),
            (Id: 8642002, Level: 210, Hp: 119_599_200L, Exp: 248_003L),
            (Id: 8642008, Level: 214, Hp: 133_003_200L, Exp: 271_621L),
            (Id: 8642009, Level: 216, Hp: 139_950_000L, Exp: 284_043L),
            (Id: 8642010, Level: 215, Hp: 136_530_000L, Exp: 278_138L),
            (Id: 8642011, Level: 216, Hp: 139_950_000L, Exp: 284_043L),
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
            Assert.IsTrue(mob.Actions.Count >= 5, $"mob {e.Id} actions present");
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
            world.EnterMap(to); // re-entry never doubles mobs
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        // V2 <-> CC1 <-> Village
        Walk(DampFalls, "PCS00", BelowFalls, 84);
        Walk(BelowFalls, "pt_BackToArc1", DampFalls);
        Walk(DampFalls, "PCS00", BelowFalls, 84);
        Walk(BelowFalls, "in00", Torrent3, 84);
        Walk(Torrent3, "in00", Torrent2, 87);
        Walk(Torrent2, "in00", Torrent1, 84);
        Walk(Torrent1, "in00", Entrance, 93);
        Walk(Entrance, "in00", Village);
        // Village -> Hill/Forest, Quiet/Muto, Back of Skywhale
        Walk(Village, "out01", HillPath, 102);
        Walk(HillPath, "out00", Forest1, 96);
        Walk(Forest1, "out00", Forest2, 102);
        Walk(Forest2, "in00", Forest1, 96);
        Walk(Forest1, "in00", HillPath, 102);
        Walk(HillPath, "in00", Village);
        Walk(Village, "out02", QuietPath);
        Walk(QuietPath, "out00", MutoDescent);
        Walk(MutoDescent, "pt_muto", QuietPath);
        Walk(QuietPath, "in00", Village);
        Walk(Village, "out05", BackSkywhale);
        Walk(BackSkywhale, "in00", Village);
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    [TestMethod]
    public void Torrent3_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        var world = new MobWorld(Path.Combine(Root, "assets"), new WorldRates(10, 10, 100));
        world.EnterMap(Torrent3);
        Assert.AreEqual(42, world.MobsOn(Torrent3).Count(m => m.Mob == 8642010));
        Assert.AreEqual(42, world.MobsOn(Torrent3).Count(m => m.Mob == 8642011));

        var victim = world.MobsOn(Torrent3).First(m => m.Mob == 8642011);
        float homeX = victim.X, homeY = victim.Y;
        var hit = world.Strike(Torrent3, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
        Assert.AreEqual(0, hit.HpLeft);
        Assert.AreEqual(284_043L, hit.Exp);
        var drops = world.TakeDrops();
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos), "gold");
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 2431174), "medal 2431174");
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712002), "symbol 1712002");
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone), "nodestone");

        int killed = 84 - world.MobsOn(Torrent3).Count;
        var players = new List<(int id, int map, float x, float y)> { (1, Torrent3, homeX + 2000f, homeY) };
        Assert.AreEqual(0, world.Tick(1999, players).Spawns.Count, "no respawn at 1999 ms");
        var respawns = world.Tick(1, players).Spawns;
        Assert.AreEqual(killed, respawns.Count, "respawns at 2 s");
        Assert.IsTrue(respawns.Any(s => s.Mob == 8642011 && s.X == homeX && s.Y == homeY), "home spot");
        Assert.AreEqual(84, world.MobsOn(Torrent3).Count, "total restored");
    }
}
