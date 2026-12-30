using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Lachelein east segment & Nightmare Clocktower (T-20261230002438): 450003400-450
// and 450003500-540, 7 new mobs (8643000, 8643007-12), auto-enabled 450003000 in02
// -> 3400, newly wired 3000 in03 -> 3500 and 3500/3510/3520 top00 exits (3530 top00
// -> 3540 bottom00 is fixed; 3540 top00 -> 450004000 stays closed), pt=3 contact
// portals on 3500-3540, 450003500 life exception (118), and 8643007 dual-slot Stun.
[TestClass]
public sealed class LacheleinEastTests
{
    private const int MainStreet = 450003000;
    private const int Rev1 = 450003400;
    private const int Rev2 = 450003410;
    private const int Rev3 = 450003420;
    private const int Ballroom = 450003430;
    private const int Dance1 = 450003440;
    private const int Dance2 = 450003450;
    private const int Tower1 = 450003500;
    private const int Tower2 = 450003510;
    private const int Tower3 = 450003520;
    private const int Tower4 = 450003530;
    private const int Tower5 = 450003540;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (Rev1, 210, new[] { ("west00", MainStreet, "in02"), ("east00", Rev2, "west00") }, new[] { (8643008, 93) }),
        (Rev2, 210, new[] { ("west00", Rev1, "east00"), ("east00", Rev3, "west00") }, new[] { (8643009, 81) }),
        (Rev3, 210, new[] { ("west00", Rev2, "east00"), ("east00", Ballroom, "west00") }, new[] { (8643008, 36), (8643009, 39) }),
        (Ballroom, 0, new[] { ("west00", Rev3, "east00"), ("east00", Dance1, "west00") }, Array.Empty<(int, int)>()),
        (Dance1, 210, new[] { ("west00", Ballroom, "east00"), ("east00", Dance2, "west00") }, new[] { (8643012, 87) }),
        (Dance2, 210, new[] { ("west00", Dance1, "east00") }, new[] { (8643007, 93) }),
        (Tower1, 240, new[] { ("bottom00", MainStreet, "in03"), ("top00", Tower2, "bottom00") }, new[] { (8643000, 118) }),
        (Tower2, 240, new[] { ("bottom00", Tower1, "top00"), ("top00", Tower3, "bottom00") }, new[] { (8643000, 120) }),
        (Tower3, 240, new[] { ("bottom00", Tower2, "top00"), ("top00", Tower4, "bottom00") }, new[] { (8643010, 120) }),
        (Tower4, 240, new[] { ("bottom00", Tower3, "top00"), ("top00", Tower5, "bottom00") }, new[] { (8643011, 120) }),
        (Tower5, 240, new[] { ("bottom00", Tower4, "top00") }, new[] { (8643010, 60), (8643011, 60) }),
    };

    [TestMethod]
    public void EastMaps_DoorsArcReturnsLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [MainStreet] = LoadMap(MainStreet) };
        foreach (var spec in Specs) maps[spec.Map] = LoadMap(spec.Map);

        foreach (var spec in Specs)
        {
            var map = maps[spec.Map];
            Assert.AreEqual(spec.Arc, map.Info.BarrierArc, $"map {spec.Map} ARC");
            Assert.AreEqual(MainStreet, map.Info.ReturnMap, $"map {spec.Map} return map");
            Assert.AreEqual(PortalRules.NoTarget, map.Info.ForcedReturn, $"map {spec.Map} forced return");
            Assert.AreEqual(MainStreet, DeathState.ReviveMap(map.Info), $"map {spec.Map} revive map");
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
                // 450003500 keeps raw WZ (270,-852) on a 2 px slope [269,270], 1 px above foothold y=-851.
                bool keptSlope = spec.Map == Tower1 && life.X == 270 && life.Cy == -852;
                var ground = SceneMath.GroundBelow(map.Footholds, life.X, keptSlope ? life.Cy - 1 : life.Cy);
                Assert.IsNotNull(ground, $"map {spec.Map}: life at ({life.X},{life.Cy}) has no ground");
                int fy = SceneMath.FootholdY(ground!, life.X);
                if (keptSlope)
                    Assert.IsTrue(Math.Abs(life.Cy - fy) <= 1, $"map {spec.Map}: life at ({life.X},{life.Cy}) off ground y={fy}");
                else
                    Assert.AreEqual(life.Cy, fy, $"map {spec.Map}: life at ({life.X},{life.Cy}) not on ground");
            }
        }

        // 450003540 top00 (Lucid entry -> 450004000) stays closed with no dead art.
        var lucidDoor = maps[Tower5].Portals.Single(q => q.Pn == "top00");
        Assert.AreEqual(PortalRules.NoTarget, lucidDoor.Tm, "450003540 top00 stays closed");
        Assert.AreEqual(0, lucidDoor.Frames.Count, "450003540 top00 has no dead art");
    }

    // All five Nightmare Clocktower base pt=3 contact portals have their center Y below
    // VrBottom=0, yet their top edge (Y - vRange/2) sits at -19..-21 px above VrBottom.
    // Verify a falling player enters the rectangle and triggers Travel before FellOut.
    [TestMethod]
    public void Clocktower_BaseContactPortalsTriggerAboveVrBottom()
    {
        var expected = new[]
        {
            (Tower1, "ph00", 1200, 300),
            (Tower2, "ph00", 1200, 330),
            (Tower3, "ph00", 1200, 320),
            (Tower4, "ph00", 1200, 270),
            (Tower5, "down00", 1200, 270),
        };
        foreach (var (mapId, tn, hRange, vRange) in expected)
        {
            var map = LoadMap(mapId);
            Assert.AreEqual(0, map.Info.VrBottom, $"map {mapId} VrBottom");
            var baseDoor = map.Portals.Single(p => p.Pn == "base");
            Assert.AreEqual(PortalRules.Contact, baseDoor.Pt, $"map {mapId} base pt");
            Assert.AreEqual((mapId, tn, hRange, vRange), (baseDoor.Tm, baseDoor.Tn, baseDoor.HRange, baseDoor.VRange),
                $"map {mapId} base target/range");
            Assert.AreEqual(0, baseDoor.Frames.Count, $"map {mapId} base has no art");

            int top = baseDoor.Y - baseDoor.VRange / 2;
            Assert.IsTrue(top < map.Info.VrBottom, $"map {mapId} base top ({top}) must sit above VrBottom ({map.Info.VrBottom})");

            // Drop a PlayerMover at base.X from just above top edge at terminal velocity.
            var mover = new PlayerMover { Map = map, X = baseDoor.X, Y = top - 10, Vy = PlayerMover.MaxFall };
            mover.Input = new PlayerInput { Walk = PlayerMover.WalkSpeed, Jump = PlayerMover.JumpV0 };
            PortalItem? traveled = null;
            bool fellOut = false;
            for (int tick = 0; tick < 30 && traveled == null && !fellOut; tick++)
            {
                mover.Update(1f / 60f);
                traveled = mover.Travel;
                fellOut = mover.FellOut;
            }
            Assert.IsFalse(fellOut, $"map {mapId}: player fell out before base contact portal triggered");
            Assert.AreSame(baseDoor, traveled, $"map {mapId}: falling player triggered base contact portal");

            var landing = map.Portals.Single(p => p.Pn == tn);
            Assert.IsNotNull(SceneMath.ArrivalGround(map.Footholds, landing.X, landing.Y),
                $"map {mapId}: base landing '{tn}' has no ground");
        }
    }

    [TestMethod]
    public void EastMobs_DropTablesStatsAnd8643007StunSlot()
    {
        var expected = new[]
        {
            (Id: 8643000, Level: 226, Hp: 216_357_400L, Exp: 349_836L, Slots: 1),
            (Id: 8643007, Level: 225, Hp: 211_494_140L, Exp: 342_720L, Slots: 2),
            (Id: 8643008, Level: 223, Hp: 201_925_300L, Exp: 329_417L, Slots: 1),
            (Id: 8643009, Level: 224, Hp: 206_683_440L, Exp: 335_675L, Slots: 1),
            (Id: 8643010, Level: 227, Hp: 221_273_220L, Exp: 356_216L, Slots: 1),
            (Id: 8643011, Level: 228, Hp: 226_241_600L, Exp: 363_430L, Slots: 1),
            (Id: 8643012, Level: 224, Hp: 206_683_440L, Exp: 335_675L, Slots: 1),
        };
        var mobSkills = JsonSerializer.Deserialize<MobSkillTable>(
            File.ReadAllText(Path.Combine(Root, "assets", "mobskill.json")))!;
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
            Assert.AreEqual(e.Slots, mob.Attacks!.Count, $"mob {e.Id} attack slots");
            Assert.IsTrue(mob.Attacks.All(a => a.Type == 0), $"mob {e.Id} type=0 melee");

            var kit = MobAttackKit.Read(mob, () => mobSkills);
            Assert.IsNotNull(kit, $"mob {e.Id} reads a MobAttackKit");
            if (e.Id == 8643007)
            {
                Assert.AreEqual((95, 5), (kit!.Moves[0].AttackRatio, kit.Moves[1].AttackRatio));
                Assert.IsNull(kit.Moves[0].Status, "slot 0 has no status");
                Assert.AreEqual((PlayerStatus.Stun, 3000), (kit.Moves[1].Status, kit.Moves[1].StatusMs), "slot 1 applies Stun 3000 ms");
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

        Walk(MainStreet, "in02", Rev1, 93);
        Walk(Rev1, "east00", Rev2, 81);
        Walk(Rev2, "east00", Rev3, 75);
        Walk(Rev3, "east00", Ballroom);
        Walk(Ballroom, "east00", Dance1, 87);
        Walk(Dance1, "east00", Dance2, 93);
        Walk(Dance2, "west00", Dance1, 87);
        Walk(Dance1, "west00", Ballroom);
        Walk(Ballroom, "west00", Rev3, 75);
        Walk(Rev3, "west00", Rev2, 81);
        Walk(Rev2, "west00", Rev1, 93);
        Walk(Rev1, "west00", MainStreet);

        Walk(MainStreet, "in03", Tower1, 118);
        Walk(Tower1, "top00", Tower2, 120);
        Walk(Tower2, "top00", Tower3, 120);
        Walk(Tower3, "top00", Tower4, 120);
        Walk(Tower4, "top00", Tower5, 120);
        Walk(Tower5, "bottom00", Tower4, 120);
        Walk(Tower4, "bottom00", Tower3, 120);
        Walk(Tower3, "bottom00", Tower2, 120);
        Walk(Tower2, "bottom00", Tower1, 118);
        Walk(Tower1, "bottom00", MainStreet);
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
            (Rev3, 8643008, 36, 8643009, 39, 335_675L),
            (Tower5, 8643010, 60, 8643011, 60, 363_430L),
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
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712003), $"map {mapId} symbol 1712003");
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
}
