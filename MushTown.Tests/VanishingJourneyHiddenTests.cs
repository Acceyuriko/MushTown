using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Vanishing Journey hidden segment & Chu Chu entry (T-20261230002428):
// 450001003, 450001230, 450001240, 450001250, 450001262, with Arma's Follower
// 8641012 (230: 35 raw -> 105 spread) and 8641015 (262: 36 raw -> 108 spread).
// 450001260/261 and 8641013/8641014 belong to T-20261229222629 and are only
// confirmed reachable here.
[TestClass]
public sealed class VanishingJourneyHiddenTests
{
    private const int Town = 450001000;
    private const int ThreeDoors = 270000000;
    private const int Entrance = 450001003;
    private const int SplitRoad = 450001219;
    private const int Hideout = 450001230;
    private const int CavesEnd = 450001240;
    private const int DampFalls = 450001250;
    private const int HiddenCave = 450001262;
    private const int Follower230 = 8641012;
    private const int Follower262 = 8641015;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Entrance, 0, new[] { ("PV00", ThreeDoors, "in02"), ("PV01", Town, "PV00") }, Array.Empty<(int, int)>()),
        (Hideout, 60, new[] {
            ("PV00", SplitRoad, "PS00"), ("PS00", HiddenCave, "PV00"),
            ("PH00", Hideout, "PH01"), ("PH01", Hideout, "PH00") },
            new[] { (Follower230, 105) }),
        (CavesEnd, 0, new[] { ("PV00", SplitRoad, "PS01"), ("PS00", DampFalls, "PV00") }, Array.Empty<(int, int)>()),
        (DampFalls, 0, new[] { ("PV00", CavesEnd, "PS00"), ("PCS00", 450002015, "pt_BackToArc1") }, Array.Empty<(int, int)>()),
        (HiddenCave, 80, new[] {
            ("PV00", Hideout, "PS00"),
            ("PH00", HiddenCave, "PH01"), ("PH01", HiddenCave, "PH00"),
            ("PH02", HiddenCave, "PH03"), ("PH03", HiddenCave, "PH02") },
            new[] { (Follower262, 108) }),
    };

    [TestMethod]
    public void HiddenSegmentMaps_DoorsArcLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData>
        {
            [Town] = LoadMap(Town),
            [ThreeDoors] = LoadMap(ThreeDoors),
            [SplitRoad] = LoadMap(SplitRoad),
            [450002015] = LoadMap(450002015),
        };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        // Town PV00 -> 450001003 PV01 is now open.
        var townPv00 = maps[Town].Portals.Single(p => p.Pn == "PV00");
        Assert.AreEqual((Entrance, "PV01"), (townPv00.Tm, townPv00.Tn));
        Assert.IsTrue(townPv00.Frames.Count > 0, "450001000 PV00 has art");

        // Split Road (450001219) PS00/PS01 opened to 230/240.
        foreach (var (pn, target) in new[] { ("PS00", Hideout), ("PS01", CavesEnd) })
        {
            var door = maps[SplitRoad].Portals.Single(p => p.Pn == pn);
            Assert.AreEqual((target, "PV00"), (door.Tm, door.Tn));
            Assert.IsTrue(door.Frames.Count > 0, $"450001219 {pn} has art");
        }

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(Town, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(Town, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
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

        // CC1 (T-20261230002432) enabled 450001250 PCS00 -> 450002015 pt_BackToArc1
        // at the relocated cliff spot x=-630 (inside VrTop..VrBottom, clear of PV00/NPC 3003143).
        var falls = maps[DampFalls];
        var toChuChu = falls.Portals.Single(p => p.Pn == "PCS00");
        Assert.AreEqual((450002015, "pt_BackToArc1"), (toChuChu.Tm, toChuChu.Tn), "450001250 PCS00 -> 450002015");
        Assert.AreEqual(-630, toChuChu.X, "450001250 PCS00 relocated x");
        Assert.IsTrue(toChuChu.Frames.Count > 0, "450001250 PCS00 has art");
        var presetGround = SceneMath.GroundBelow(falls.Footholds, -630, falls.Info.VrTop);
        Assert.IsNotNull(presetGround, "450001250 PCS00 ground at x=-630");
        int presetY = SceneMath.FootholdY(presetGround!, -630);
        Assert.IsTrue(presetY > falls.Info.VrTop && presetY < falls.Info.VrBottom, $"450001250 y={presetY} inside VR");
        Assert.IsTrue(Math.Abs(-630 - falls.Portals.Single(p => p.Pn == "PV00").X) > 100, "clear of PV00");
        Assert.IsTrue(Math.Abs(-630 - falls.Npcs.Single(n => n.NpcId == 3003143).X) > 100, "clear of NPC 3003143");
    }

    [TestMethod]
    public void HiddenMobs_DropTablesAndStats()
    {
        foreach (var (id, exp) in new[] { (Follower230, 124_322L), (Follower262, 207_204L) })
        {
            var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{id}.json")))!;
            Assert.AreEqual(id, data.MobId);
            Assert.AreEqual((1200, 1800), (data.MesoMin, data.MesoMax), $"mob {id} gold");
            var medal = data.Items.Single(i => i.Item == 2431174);
            Assert.AreEqual((0.1, 1), (medal.Chance, medal.Count), $"mob {id} medal");
            Assert.IsFalse(data.Items.Any(i => i.Item == ItemData.Nodestone), $"mob {id} no stone row");

            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{id}.json")))!;
            Assert.AreEqual(209, mob.Level, $"mob {id} level");
            Assert.AreEqual(exp, mob.Exp, $"mob {id} exp");
        }
    }

    [TestMethod]
    public void HiddenSegment_RoundTripAndNoDoubleSpawn()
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

        // Entrance chain: 000 <-> 003 -> 270000000
        Walk(Town, "PV00", Entrance);
        Walk(Entrance, "PV01", Town);
        Walk(Town, "PV00", Entrance);
        Walk(Entrance, "PV00", ThreeDoors);

        // Cave ends chain: 219 <-> 230 <-> 262 and 219 <-> 240 <-> 250
        Walk(SplitRoad, "PS00", Hideout, 105);
        Walk(Hideout, "PS00", HiddenCave, 108);
        Walk(HiddenCave, "PV00", Hideout, 105);
        Walk(Hideout, "PV00", SplitRoad);
        Walk(SplitRoad, "PS01", CavesEnd);
        Walk(CavesEnd, "PS00", DampFalls);
        Walk(DampFalls, "PV00", CavesEnd);
        Walk(CavesEnd, "PV00", SplitRoad);

        // Existing hidden links from T-20261229222629 remain intact.
        Walk(450001016, "PS00", 450001260, 111);
        Walk(450001260, "PV00", 450001016, 78);
        Walk(450001114, "PS00", 450001261, 87);
        Walk(450001261, "PV00", 450001114, 78);
    }

    // 水平可达 6 条实走，上层台/隐门（如 219 PS01、230 PS00、250 PV00）已验目标与落点平台。
    [DataTestMethod]
    [DataRow(Entrance, "PV01", "PV00", ThreeDoors)]
    [DataRow(Entrance, "PV00", "PV01", Town)]
    [DataRow(SplitRoad, "PV00", "PS00", Hideout)]
    [DataRow(CavesEnd, "PV00", "PS00", DampFalls)]
    [DataRow(CavesEnd, "PS00", "PV00", SplitRoad)]
    [DataRow(Hideout, "PV00", "PV00", SplitRoad)]
    public void HiddenPassage_WalkFromArrivalToExit(int id, string landing, string exit, int target)
    {
        var map = LoadMap(id);
        var start = map.Portals.Single(p => p.Pn == landing);
        var door = map.Portals.Single(p => p.Pn == exit);
        Assert.IsTrue(door.Frames.Count > 0);
        var ground = SceneMath.ArrivalGround(map.Footholds, start.X, start.Y)!;
        var mover = new PlayerMover { Map = map };
        mover.Land(start.X, SceneMath.FootholdY(ground, start.X), ground);
        mover.OnTravel();
        for (int frame = 0; frame < 2400; frame++)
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

    [TestMethod]
    public void HiddenMaps230And262_KillDropsAndRespawnAtTwoSeconds()
    {
        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        foreach (var (mapId, mobId, count, exp) in new[]
        {
            (Hideout, Follower230, 105, 124_322L),
            (HiddenCave, Follower262, 108, 207_204L),
        })
        {
            var world = new MobWorld(Path.Combine(Root, "assets"), new WorldRates(10, 10, 100));
            world.EnterMap(mapId);
            Assert.AreEqual(count, world.MobsOn(mapId).Count(m => m.Mob == mobId), $"map {mapId} count");

            var victim = world.MobsOn(mapId).First();
            float homeX = victim.X, homeY = victim.Y;
            var hit = world.Strike(mapId, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
            Assert.AreEqual(0, hit.HpLeft, $"map {mapId} victim died");
            Assert.AreEqual(exp, hit.Exp, $"map {mapId} EXP");
            var drops = world.TakeDrops();
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos), $"map {mapId} gold");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 2431174), $"map {mapId} medal 2431174");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001), $"map {mapId} symbol 1712001");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone), $"map {mapId} nodestone");

            int killed = count - world.MobsOn(mapId).Count;
            var players = new List<(int id, int map, float x, float y)> { (1, mapId, homeX + 2000f, homeY) };
            Assert.AreEqual(0, world.Tick(1999, players).Spawns.Count, $"map {mapId} no respawn at 1999 ms");
            var respawns = world.Tick(1, players).Spawns;
            Assert.AreEqual(killed, respawns.Count, $"map {mapId} respawns at 2 s");
            Assert.IsTrue(respawns.Any(s => s.Mob == mobId && s.X == homeX && s.Y == homeY), $"map {mapId} home spot");
            Assert.AreEqual(count, world.MobsOn(mapId).Count, $"map {mapId} count restored");
        }
    }
}
