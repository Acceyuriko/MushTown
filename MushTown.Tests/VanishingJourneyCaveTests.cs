using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Vanishing Journey cave segment (T-20261230002427): 450001200 and 450001210-219,
// connected from 450001100 PS00, with Tranquil Erda (8641007, 15 raw -> 45 spread
// per field) and its death child Lantern Erda (8641008, NoGrave, EXP 121,453).
[TestClass]
public sealed class VanishingJourneyCaveTests
{
    private const int Town = 450001000;
    private const int Cliff = 450001100;
    private const int CaveEntrance = 450001200;
    private const int Fork1 = 450001210;
    private const int SplitRoad = 450001219;
    private const int TranquilErda = 8641007;
    private const int LanternErda = 8641008;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    // Per cave map: ARC, every exported door (pn -> tm/tn), and exported life counts.
    // 450001219 PS00/PS01 opened in T-20261230002428 (V2) to 450001230/450001240.
    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (450001200, 0, new[] { ("PV01", 450001100, "PS00"), ("PV00", 450001210, "PV00") }, Array.Empty<(int, int)>()),
        (450001210, 60, new[] {
            ("PV00", 450001200, "PV00"), ("PV01", 450001211, "PV00"), ("PV02", 450001213, "PV00"),
            ("PS00", 450001215, "PV00"), ("PH00", 450001210, "PH01"), ("PH01", 450001210, "PH00") },
            new[] { (TranquilErda, 45) }),
        (450001211, 60, new[] {
            ("PV00", 450001210, "PV01"), ("PV01", 450001212, "PV00"),
            ("PH00", 450001211, "PH01"), ("PH01", 450001211, "PH00") },
            new[] { (TranquilErda, 45) }),
        (450001212, 60, new[] {
            ("PV00", 450001211, "PV01"), ("PH00", 450001212, "PH01"), ("PH01", 450001212, "PH00") },
            new[] { (TranquilErda, 45) }),
        (450001213, 60, new[] {
            ("PV00", 450001210, "PV02"), ("PV01", 450001214, "PV00"),
            ("PH00", 450001213, "PH01"), ("PH01", 450001213, "PH00") },
            new[] { (TranquilErda, 45) }),
        (450001214, 60, new[] {
            ("PV00", 450001213, "PV01"), ("PH00", 450001214, "PH01"), ("PH01", 450001214, "PH00") },
            new[] { (TranquilErda, 45) }),
        (450001215, 60, new[] {
            ("PV00", 450001210, "PS00"), ("PV01", 450001216, "PV00"), ("PV02", 450001217, "PV00"),
            ("PS00", 450001218, "PV00"),
            ("PH00", 450001215, "PH01"), ("PH01", 450001215, "PH00"),
            ("PH02", 450001215, "PH03"), ("PH03", 450001215, "PH02") },
            new[] { (TranquilErda, 45) }),
        (450001216, 60, new[] {
            ("PV00", 450001215, "PV01"),
            ("PH00", 450001216, "PH01"), ("PH01", 450001216, "PH00"), ("PH03", 450001216, "PH00") },
            new[] { (TranquilErda, 45) }),
        (450001217, 60, new[] {
            ("PV00", 450001215, "PV02"),
            ("PH00", 450001217, "PH01"), ("PH01", 450001217, "PH00"),
            ("PH02", 450001217, "PH03"), ("PH03", 450001217, "PH02") },
            new[] { (TranquilErda, 45) }),
        (450001218, 60, new[] {
            ("PV00", 450001215, "PS00"), ("PS00", 450001219, "PV00"),
            ("PH00", 450001218, "PH01"), ("PH01", 450001218, "PH00"),
            ("PH02", 450001218, "PH03"), ("PH03", 450001218, "PH02") },
            new[] { (TranquilErda, 45) }),
        (450001219, 0, new[] { ("PV00", 450001218, "PS00"), ("PS00", 450001230, "PV00"), ("PS01", 450001240, "PV00") }, Array.Empty<(int, int)>()),
    };

    [TestMethod]
    public void CaveMaps_DoorsArcLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Town] = LoadMap(Town), [Cliff] = LoadMap(Cliff), [450001230] = LoadMap(450001230), [450001240] = LoadMap(450001240) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        var cliffExit = maps[Cliff].Portals.Single(p => p.Pn == "PS00");
        Assert.AreEqual((CaveEntrance, "PV01"), (cliffExit.Tm, cliffExit.Tn));
        Assert.IsTrue(cliffExit.Frames.Count > 0, "450001100 PS00 has art");
        Assert.IsNotNull(SceneMath.ArrivalGround(maps[Cliff].Footholds, cliffExit.X, cliffExit.Y));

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

        // 450001219 exits opened to V2 (450001230/450001240).
        Assert.AreEqual((450001230, "PV00"), (maps[SplitRoad].Portals.Single(p => p.Pn == "PS00").Tm, maps[SplitRoad].Portals.Single(p => p.Pn == "PS00").Tn));
        Assert.AreEqual((450001240, "PV00"), (maps[SplitRoad].Portals.Single(p => p.Pn == "PS01").Tm, maps[SplitRoad].Portals.Single(p => p.Pn == "PS01").Tn));
    }

    [TestMethod]
    public void CaveMobs_DropTablesAndSymbolMapping()
    {
        foreach (int id in new[] { TranquilErda, LanternErda })
        {
            var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{id}.json")))!;
            Assert.AreEqual(id, data.MobId);
            Assert.AreEqual((1200, 1800), (data.MesoMin, data.MesoMax), $"mob {id} gold");
            var medal = data.Items.Single(i => i.Item == 2431174);
            Assert.AreEqual((0.1, 1), (medal.Chance, medal.Count), $"mob {id} medal");
            Assert.IsFalse(data.Items.Any(i => i.Item == ItemData.Nodestone), $"mob {id} no stone row");
        }
        var child = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{LanternErda}.json")))!;
        Assert.AreEqual(208, child.Level);
        Assert.AreEqual(121_453L, child.Exp);
    }

    [TestMethod]
    public void CaveSegment_WalkAllMapsRoundTrip_NoDoubleSpawn()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        int current = Cliff;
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

        Walk("PS00", 450001200);
        Walk("PV00", 450001210, 45);
        Walk("PV01", 450001211, 45);
        Walk("PV01", 450001212, 45);
        Walk("PV00", 450001211, 45);
        Walk("PV00", 450001210, 45);
        Walk("PV02", 450001213, 45);
        Walk("PV01", 450001214, 45);
        Walk("PV00", 450001213, 45);
        Walk("PV00", 450001210, 45);
        Walk("PS00", 450001215, 45);
        Walk("PV01", 450001216, 45);
        Walk("PV00", 450001215, 45);
        Walk("PV02", 450001217, 45);
        Walk("PV00", 450001215, 45);
        Walk("PS00", 450001218, 45);
        Walk("PS00", 450001219);
        Walk("PV00", 450001218, 45);
        Walk("PV00", 450001215, 45);
        Walk("PV00", 450001210, 45);
        Walk("PV00", 450001200);
        Walk("PV01", Cliff);
    }

    // 水平可达 10 条实走，上层台/隐门已验目标与落点平台。
    [DataTestMethod]
    [DataRow(Cliff, "PV01", "PS00", CaveEntrance)]
    [DataRow(CaveEntrance, "PV01", "PV00", Fork1)]
    [DataRow(CaveEntrance, "PV00", "PV01", Cliff)]
    [DataRow(Fork1, "PV00", "PV02", 450001213)]
    [DataRow(450001213, "PV00", "PV00", Fork1)]
    [DataRow(450001211, "PV00", "PV00", Fork1)]
    [DataRow(450001215, "PV00", "PV00", Fork1)]
    [DataRow(450001218, "PV00", "PV00", 450001215)]
    [DataRow(450001218, "PV00", "PS00", SplitRoad)]
    [DataRow(SplitRoad, "PV00", "PV00", 450001218)]
    public void CavePassage_WalkFromArrivalToExit(int id, string landing, string exit, int target)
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

    // Real map 450001210: Tranquil Erda dies into exactly one Lantern Erda
    // (NoGrave, EXP 121,453), pays gold + symbol 1712001 + curve nodestone at
    // high drop, respawns parent at 2 s (not 1999 ms) without doubling count,
    // and actively melee-attacks the player in-range (X3 live map check).
    [TestMethod]
    public void Fork1_RealKillChildDropsRespawnAndActiveMelee()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), new WorldRates(10, 10, 100));
        world.EnterMap(Fork1);
        Assert.AreEqual(45, world.MobsOn(Fork1).Count(m => m.Mob == TranquilErda));
        Assert.AreEqual(0, world.MobsOn(Fork1).Count(m => m.Mob == LanternErda));

        var rng = new AlwaysZero();
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        var victim = world.MobsOn(Fork1).First();
        float homeX = victim.X, homeY = victim.Y;
        var parentHit = world.Strike(Fork1, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
        Assert.AreEqual(0, parentHit.HpLeft, "big hit kills Tranquil Erda");
        Assert.AreEqual(118_598L, parentHit.Exp, "Tranquil Erda EXP");
        var parentDrops = world.TakeDrops();
        Assert.IsTrue(parentDrops.Any(d => d.Kind == DropKind.Mesos), "parent gold");
        Assert.IsTrue(parentDrops.Any(d => d.Kind == DropKind.Item && d.Id == 2431174), "parent medal 2431174");
        Assert.IsTrue(parentDrops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001), "parent symbol 1712001");
        Assert.IsTrue(parentDrops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone), "parent nodestone");

        var afterKill = world.MobsOn(Fork1);
        int parentsKilled = 45 - afterKill.Count(m => m.Mob == TranquilErda);
        Assert.IsTrue(parentsKilled >= 1, "at least one parent died");
        Assert.AreEqual(parentsKilled, afterKill.Count(m => m.Mob == LanternErda), "exact 1 Lantern Erda per killed parent");
        var players = new List<(int id, int map, float x, float y)> { (1, Fork1, homeX + 2000f, homeY) };
        var earlyTick = world.Tick(1999, players);
        Assert.AreEqual(parentsKilled, earlyTick.Spawns.Count(s => s.Mob == LanternErda), "pending child spawns flush on first tick");
        Assert.AreEqual(0, earlyTick.Spawns.Count(s => s.Mob == TranquilErda), "no parent respawn at 1999 ms");
        var respawns = world.Tick(1, players).Spawns;
        Assert.AreEqual(parentsKilled, respawns.Count(s => s.Mob == TranquilErda), "every killed parent respawns at 2 s");
        Assert.IsTrue(respawns.Any(s => s.Mob == TranquilErda && s.X == homeX && s.Y == homeY), "victim respawns at home spot");
        Assert.AreEqual(45, world.MobsOn(Fork1).Count(m => m.Mob == TranquilErda), "spawn count stays 45");
        Assert.AreEqual(parentsKilled, world.MobsOn(Fork1).Count(m => m.Mob == LanternErda), "children do not double");

        // Isolate one spawned child so the swing cannot splash nearby parents:
        // it pays EXP 121,453 and leaves no grave or respawn at 2 s.
        var childObj = world.Lives.First(m => m.MobId == LanternErda);
        childObj.X = homeX + 5000f;
        var childHit = world.Strike(Fork1, childObj.X, childObj.Y, true, rng, big).Single(h => h.Uid == childObj.Uid);
        Assert.AreEqual(0, childHit.HpLeft, "child dies");
        Assert.AreEqual(121_453L, childHit.Exp, "Lantern Erda EXP");
        var childDrops = world.TakeDrops();
        Assert.IsTrue(childDrops.Any(d => d.Kind == DropKind.Mesos), "child gold");
        Assert.IsTrue(childDrops.Any(d => d.Kind == DropKind.Item && d.Id == 2431174), "child medal 2431174");
        Assert.IsTrue(childDrops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001), "child symbol 1712001");
        Assert.IsTrue(childDrops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone), "child nodestone");
        Assert.AreEqual(0, world.Tick(2000, players).Spawns.Count, "child leaves no grave");
        Assert.AreEqual(45, world.MobsOn(Fork1).Count(m => m.Mob == TranquilErda));
        Assert.AreEqual(parentsKilled - 1, world.MobsOn(Fork1).Count(m => m.Mob == LanternErda));

        // Active melee on real 450001210: stand just inside 8641007's attack1 range (lt=-400, rb=0).
        var meleeWorld = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        meleeWorld.EnterMap(Fork1);
        var attacker = meleeWorld.MobsOn(Fork1).First();
        var meleeTarget = new List<(int id, int map, float x, float y)> { (1, Fork1, attacker.X - 150f, attacker.Y) };
        MobWorld.Hurt? meleeHurt = null;
        bool sawAttackAction = false;
        for (int t = 0; t < 30 && meleeHurt == null; t++)
        {
            var tick = meleeWorld.Tick(100, meleeTarget);
            if (meleeWorld.Events.Take<MobActionEvent>().Any(e => e.Uid == attacker.Uid && e.Action == "attack1"))
                sawAttackAction = true;
            meleeHurt = tick.Hurts.FirstOrDefault(h => h.Uid == attacker.Uid && h.Victim == 1);
        }
        Assert.IsTrue(sawAttackAction, "8641007 plays attack1 on real 450001210");
        Assert.IsNotNull(meleeHurt, "8641007 active melee lands hurt on real 450001210");
        Assert.IsTrue(meleeHurt!.Damage > 0);
    }
}
