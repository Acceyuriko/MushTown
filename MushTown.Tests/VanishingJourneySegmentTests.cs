using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The ARC30/40 segment maps (450001013-016, 450001110-114) and their Erda
// (8641001-8641006). Each map uses its own scene and footholds.
// Doors and quotas are plans/arcane-river-portals.csv and -maps.csv per map; the
// exported life count is the raw WZ count times three (the Wheel spread).
[TestClass]
public sealed class VanishingJourneySegmentTests
{
    private const int Town = 450001000, Field = 450001010, Rage = 450001012;
    private const int Mixed013 = 450001013;

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- vanishing): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    // Per map: ARC, every exported door (pn -> tm/tn), and the exported life counts
    // per mob. The hidden maps 260/261 opened in T-20261229222629.
    private static readonly (int Map, int Arc, (string Pn, int Tm, string Tn)[] Doors, (int Mob, int Count)[] Life)[] Specs =
    {
        (450001013, 30, new[] { ("PV00", 450001012, "PV01"), ("PH00", 450001013, "PH01"), ("PH01", 450001013, "PH00") },
            new[] { (8641001, 45), (8641002, 42) }),
        (450001014, 30, new[] { ("PV00", 450001012, "PV02"), ("PV01", 450001015, "PV00"), ("PV02", 450001016, "PV00"), ("PH00", 450001014, "PH01"), ("PH01", 450001014, "PH00") },
            new[] { (8641002, 78) }),
        (450001015, 30, new[] { ("PV00", 450001014, "PV01"), ("PH00", 450001015, "PH01"), ("PH01", 450001015, "PH00") },
            new[] { (8641002, 42), (8641003, 45) }),
        (450001016, 30, new[] { ("PV00", 450001014, "PV02"), ("PS00", 450001260, "PV00"), ("PH00", 450001016, "PH01"), ("PH01", 450001016, "PH00") },
            new[] { (8641003, 78) }),
        (450001110, 40, new[] { ("PV00", 450001100, "PV01"), ("PV01", 450001111, "PV00"), ("PV02", 450001112, "PV00") },
            new[] { (8641004, 87) }),
        (450001111, 40, new[] { ("PV00", 450001110, "PV01"), ("PH00", 450001111, "PH01"), ("PH01", 450001111, "PH00") },
            new[] { (8641004, 45), (8641005, 42) }),
        (450001112, 40, new[] { ("PV00", 450001110, "PV02"), ("PV01", 450001113, "PV00"), ("PV02", 450001114, "PV00"), ("PH00", 450001112, "PH01"), ("PH01", 450001112, "PH00") },
            new[] { (8641005, 84) }),
        (450001113, 40, new[] { ("PV00", 450001112, "PV01"), ("PH00", 450001113, "PH01"), ("PH01", 450001113, "PH00"), ("PH02", 450001113, "PH03"), ("PH03", 450001113, "PH02") },
            new[] { (8641005, 45), (8641006, 42) }),
        (450001114, 40, new[] { ("PV00", 450001112, "PV02"), ("PS00", 450001261, "PV00") },
            new[] { (8641006, 78) }),
        (450001260, 80, new[] { ("PV00", 450001016, "PS00"), ("PH00", 450001260, "PH01"), ("PH01", 450001260, "PH00"), ("PH02", 450001260, "PH03"), ("PH03", 450001260, "PH02"), ("PH04", 450001260, "PH05"), ("PH05", 450001260, "PH04") },
            new[] { (8641013, 111) }),
        (450001261, 80, new[] { ("PV00", 450001114, "PS00"), ("PH00", 450001261, "PH01"), ("PH01", 450001261, "PH00") },
            new[] { (8641014, 87) }),
    };

    // Every door lands on an existing portal with ground under it, ARC and the
    // return map are the CSV values, the spawn stands on ground, every life point
    // sits on its foothold, and the counts are the raw counts times three.
    // The first segment keeps its numbers: 010 = 66, 011 = 42+45, 012 = 78.
    [TestMethod]
    public void SegmentMaps_DoorsArcLifeAndGrounds()
    {
        var maps = new Dictionary<int, MapData> { [Town] = LoadMap(Town) };
        foreach (int id in new[] { Field, 450001011, Rage, 450001100 }.Concat(Specs.Select(s => s.Map))) maps[id] = LoadMap(id);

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
                var door = map.Portals.First(p => p.Pn == pn);
                Assert.AreEqual((tm, tn), (door.Tm, door.Tn), $"map {spec.Map} door {pn}");
                Assert.IsTrue(door.Frames.Count > 0, $"map {spec.Map} door {pn} has art");
                var land = maps[tm].Portals.FirstOrDefault(q => q.Pn == tn);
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
                Assert.AreEqual(life.Cy, SceneMath.FootholdY(ground!, life.X), $"map {spec.Map}: life at ({life.X},{life.Cy}) is not on its ground");
            }
        }

        Assert.AreEqual(66, maps[Field].Life.Count);
        Assert.AreEqual(42, maps[450001011].Life.Count(l => l.MobId == 8641000));
        Assert.AreEqual(45, maps[450001011].Life.Count(l => l.MobId == 8641001));
        Assert.AreEqual(78, maps[Rage].Life.Count);
    }

    // Each Erda's exported numbers are its own WZ row (level/HP/EXP/defenses/touch/
    // MAD/speed/acc/eva/idle box), the attack slot is the CSV's single slot, the art
    // is its own WZ frames (T-20261229222629), and the table pays the first field's
    // gold and medal with no stone row (the curve judges the stone, T-20261229213208).
    [TestMethod]
    public void SegmentMobs_StatsAttacksArtAndTables()
    {
        var expected = new (int Id, string Name, int Level, long Hp, long Exp, long Mad, long Touch, int Speed, int Acc, int Eva, MobTouchBox Box)[] {
            (8641001, "Raging Erda", 201, 46_056_000, 101_389, 12_825, 12_938, 90, 832, 240, new MobTouchBox(-82, -175, 82, -1)),
            (8641002, "Sad Erda", 202, 47_491_200, 104_101, 12_938, 13_050, 80, 832, 240, new MobTouchBox(-66, -186, 61, 0)),
            (8641003, "Joyful Erda", 203, 48_945_600, 107_125, 13_050, 13_163, 70, 832, 240, new MobTouchBox(-49, -189, 40, 0)),
            (8641004, "Stone Erda", 204, 50_419_200, 109_886, 13_163, 13_275, 80, 832, 240, new MobTouchBox(-78, -184, 75, 0)),
            (8641005, "Blazing Erda", 205, 51_973_800, 112_662, 13_275, 13_388, 80, 832, 240, new MobTouchBox(-80, -164, 103, 0)),
            (8641006, "Soulful Erda", 206, 53_487_000, 115_470, 13_388, 13_500, 90, 832, 240, new MobTouchBox(-77, -106, 84, 0)),
            (8641013, "Joyful Erda", 209, 100_894_560, 207_204, 13_725, 13_838, 70, 930, 270, new MobTouchBox(-49, -189, 40, 0)),
            (8641014, "Soulful Erda", 209, 100_894_560, 207_204, 13_725, 13_838, 90, 930, 270, new MobTouchBox(-77, -106, 84, 0)),
        };
        // The single attack slot per mob: (type, magic, conMP, attackAfter, lt, rb, r, sp).
        var attacks = new Dictionary<int, (int Type, bool Magic, int ConMp, int After, (int X, int Y)? Lt, (int X, int Y)? Rb, int R, (int X, int Y)? Sp)>
        {
            [8641001] = (0, false, 2, 1140, (-192, -172), (192, 13), 0, null),
            [8641002] = (2, true, 0, 1260, null, null, 1000, (34, -118)),
            [8641003] = (0, false, 2, 840, (-178, -155), (170, 0), 0, null),
            [8641004] = (0, false, 2, 1080, (-234, -159), (0, 0), 0, null),
            [8641005] = (0, false, 2, 720, (-150, -250), (150, 0), 0, null),
            [8641006] = (0, false, 2, 1200, (-162, -121), (179, 0), 0, null),
            [8641013] = (0, false, 2, 840, (-178, -155), (170, 0), 0, null),
            [8641014] = (0, false, 2, 1200, (-162, -121), (179, 0), 0, null),
        };
        var happyPng = File.ReadAllBytes(Path.Combine(Root, "assets", "mob", "8641000", "stand", "0.png"));

        foreach (var (id, name, level, hp, exp, mad, touch, speed, acc, eva, box) in expected)
        {
            var stats = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{id}.json")))!;
            Assert.AreEqual(name, stats.Name, $"mob {id} name");
            Assert.AreEqual((level, hp, exp, mad, touch, speed), (stats.Level, stats.MaxHp, stats.Exp, stats.Mad, stats.Touch, stats.Speed), $"mob {id} numbers");
            Assert.AreEqual(35_000L, stats.MaxMp, $"mob {id} MP");
            Assert.AreEqual((0.1, 0.1), (stats.Def, stats.MDef), $"mob {id} defenses");
            Assert.AreEqual((acc, eva), (stats.Acc, stats.Eva), $"mob {id} acc/eva");
            Assert.IsFalse(stats.Boss, $"mob {id} boss");
            Assert.AreEqual(box, stats.TouchBox, $"mob {id} idle box");
            foreach (string need in new[] { "stand", "move", "attack1", "hit1", "die1" })
                Assert.IsTrue(stats.Actions.Any(a => a.Name == need), $"mob {id} missing action {need}");
            foreach (var frame in stats.Actions.SelectMany(a => a.Frames))
            {
                Assert.IsTrue(frame.Image.StartsWith($"mob/{id}/"), $"mob {id} frame {frame.Image}");
                Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", frame.Image.Replace('/', Path.DirectorySeparatorChar))), $"mob {id} frame file {frame.Image}");
            }
            var ownPng = File.ReadAllBytes(Path.Combine(Root, "assets", "mob", $"{id}", "stand", "0.png"));
            Assert.IsFalse(happyPng.SequenceEqual(ownPng), $"mob {id} stand frame is its own WZ art, not a copy");

            var want = attacks[id];
            var slot = stats.Attacks is { Count: 1 } ? stats.Attacks[0] : null;
            Assert.IsNotNull(slot, $"mob {id} has its single attack slot");
            Assert.AreEqual((0, 1, want.Type, want.Magic, 100, want.ConMp, want.After),
                (slot!.Index, slot.Action, slot.Type, slot.Magic, slot.AttackRatio, slot.ConMp, slot.AttackAfter), $"mob {id} attack slot");
            Assert.IsNotNull(slot.Range, $"mob {id} attack range");
            Assert.AreEqual(want.Lt, slot.Range!.LtX is { } lx ? (lx, slot.Range.LtY!.Value) : default((int, int)?), $"mob {id} range lt");
            Assert.AreEqual(want.Rb, slot.Range.RbX is { } rx ? (rx, slot.Range.RbY!.Value) : default((int, int)?), $"mob {id} range rb");
            Assert.AreEqual(want.R, slot.Range.R, $"mob {id} range r");
            Assert.AreEqual(want.Sp, slot.Range.SpX is { } sx ? (sx, slot.Range.SpY!.Value) : default((int, int)?), $"mob {id} range sp");

            var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(Root, "drops", $"{id}.json")))!;
            Assert.AreEqual((1200, 1800), (data.MesoMin, data.MesoMax), $"mob {id} gold");
            Assert.AreEqual(0.1, data.Items.Single(i => i.Item == 2431174).Chance, $"mob {id} medal chance");
            Assert.AreEqual(1, data.Items.Single(i => i.Item == 2431174).Count, $"mob {id} medal count");
            Assert.IsFalse(data.Items.Any(i => i.Item == ItemData.Nodestone), $"mob {id} no stone row");
        }
    }

    // The six Erda and the two hidden-map mobs draw their own WZ frames: each
    // action's frame count and stand frame 0's origin/delay come from its own img,
    // not Happy Erda's (stand 8, move 8, attack1 13; stand0 origin 39,107).
    [TestMethod]
    public void ErdaMobs_UseOwnWzFramesOriginsAndDelays()
    {
        var expected = new (int Id, int Stand, int Move, int Attack1, int Hit1, int Die1, int OriginX, int OriginY, int Delay)[]
        {
            (8641001, 6, 6, 16, 1, 14, 82, 175, 180),
            (8641002, 8, 6, 15, 1, 13, 66, 186, 150),
            (8641003, 6, 6, 14, 1, 14, 49, 189, 150),
            (8641004, 6, 6, 18, 1, 14, 78, 184, 180),
            (8641005, 8, 8, 16, 1, 16, 80, 249, 180),
            (8641006, 6, 6, 18, 1, 15, 77, 106, 150),
            (8641013, 6, 6, 14, 1, 14, 49, 189, 150),
            (8641014, 6, 6, 18, 1, 15, 77, 106, 150),
        };
        foreach (var e in expected)
        {
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{e.Id}.json")))!;
            var counts = mob.Actions.ToDictionary(a => a.Name, a => a.Frames.Count);
            Assert.AreEqual((e.Stand, e.Move, e.Attack1, e.Hit1, e.Die1),
                (counts["stand"], counts["move"], counts["attack1"], counts["hit1"], counts["die1"]), $"mob {e.Id} frame counts");
            var stand0 = mob.Actions.Single(a => a.Name == "stand").Frames[0];
            Assert.AreEqual((e.OriginX, e.OriginY, e.Delay), (stand0.OriginX, stand0.OriginY, stand0.Delay), $"mob {e.Id} stand frame 0");
            foreach (var frame in mob.Actions.SelectMany(a => a.Frames))
            {
                Assert.IsTrue(frame.Image.StartsWith($"mob/{e.Id}/"), $"mob {e.Id} frame {frame.Image}");
                Assert.IsTrue(File.Exists(Path.Combine(Root, "assets", frame.Image.Replace('/', Path.DirectorySeparatorChar))),
                    $"mob {e.Id} frame file {frame.Image}");
            }
        }
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0.0;
    }

    // The mixed map 450001013 end to end: re-entry spawns no second crowd, a kill
    // pays its EXP, gold, the first-island symbol and a curve stone at high drop,
    // and every grave re-plants its own spot at 2 s (not at 1999 ms).
    [TestMethod]
    public void MixedMap013_KillsPayExpSymbolAndStone_RespawnAtTwoSeconds()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        world.EnterMap(Mixed013);
        world.EnterMap(Mixed013); // re-entry: no second crowd
        var mixed = world.MobsOn(Mixed013);
        Assert.AreEqual(87, mixed.Count);
        Assert.AreEqual(45, mixed.Count(m => m.Mob == 8641001));
        Assert.AreEqual(42, mixed.Count(m => m.Mob == 8641002));

        world.Rates = new WorldRates(10, 10, 100);
        var victim = mixed.First(m => m.Mob == 8641002);
        float homeX = victim.X, homeY = victim.Y;
        var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
            .WithPassive(RewardStats.DropPct, 100_000);
        var rng = new AlwaysZero();
        long left = victim.Hp;
        MobWorld.Hit? killingHit = null;
        for (int i = 0; i < 1000 && left > 0; i++)
        {
            var victimHit = world.Strike(Mixed013, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
            left = victimHit.HpLeft;
            if (left == 0) killingHit = victimHit;
        }
        Assert.AreEqual(0, left);
        Assert.AreEqual(104_101L, killingHit!.Exp, "the killing hit carries Sad Erda's EXP");
        var drops = world.TakeDrops();
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos), "gold pays");
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001), "the first-island symbol pays");
        Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone),
            "the level-202 curve stone pays at this drop factor (the 0.0 roll pays the remainder)");
        int killed = mixed.Count - world.MobsOn(Mixed013).Count;
        Assert.IsTrue(killed >= 1, "the victim died");

        var players = new List<(int id, int map, float x, float y)> { (1, Mixed013, 0f, 47f) };
        Assert.AreEqual(0, world.Tick(1999, players).Spawns.Count);
        Assert.AreEqual(mixed.Count - killed, world.MobsOn(Mixed013).Count);
        var spawns = world.Tick(1, players).Spawns;
        Assert.AreEqual(killed, spawns.Count);
        Assert.IsTrue(spawns.Any(s => s.Mob == 8641002 && s.X == homeX && s.Y == homeY),
            "the victim re-plants at its home spot");
        Assert.AreEqual(87, world.MobsOn(Mixed013).Count);
    }

    // The two hidden fields (T-20261229222629): re-entry spawns no second crowd,
    // a kill pays its EXP, gold, the first-island symbol and a curve stone at high
    // drop, and every grave re-plants its own spot at 2 s.
    [TestMethod]
    public void HiddenMaps_SpawnKillDropAndRespawn()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        var rng = new AlwaysZero();
        foreach (var (mapId, mobId, count, exp) in new[]
        {
            (450001260, 8641013, 111, 207_204L),
            (450001261, 8641014, 87, 207_204L),
        })
        {
            var map = LoadMap(mapId);
            world.EnterMap(mapId);
            world.EnterMap(mapId); // re-entry: no second crowd
            var mobs = world.MobsOn(mapId);
            Assert.AreEqual(count, mobs.Count, $"map {mapId} lives");
            Assert.IsTrue(mobs.All(m => m.Mob == mobId), $"map {mapId} mobs");

            world.Rates = new WorldRates(10, 10, 100);
            var victim = mobs.First();
            float homeX = victim.X, homeY = victim.Y;
            var big = new Build(1_000_000, 1_000_000, 1_000_000_000, 0, 0, Level: 200)
                .WithPassive(RewardStats.DropPct, 100_000);
            long left = victim.Hp;
            MobWorld.Hit? killingHit = null;
            for (int i = 0; i < 1000 && left > 0; i++)
            {
                var hit = world.Strike(mapId, victim.X, victim.Y, true, rng, big).First(h => h.Uid == victim.Uid);
                left = hit.HpLeft;
                if (left == 0) killingHit = hit;
            }
            Assert.AreEqual(0, left, $"map {mapId} victim died");
            Assert.AreEqual(exp, killingHit!.Exp, $"map {mapId} killing hit EXP");
            var drops = world.TakeDrops();
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Mesos), $"map {mapId} gold pays");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == 1712001), $"map {mapId} first-island symbol pays");
            Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Item && d.Id == ItemData.Nodestone),
                $"map {mapId} level-209 curve stone pays at this drop factor");
            int killed = mobs.Count - world.MobsOn(mapId).Count;
            Assert.IsTrue(killed >= 1, $"map {mapId} the victim died");

            var players = new List<(int id, int map, float x, float y)> { (1, mapId, map.Info.SpawnX, map.Info.SpawnY) };
            Assert.AreEqual(0, world.Tick(1999, players).Spawns.Count, $"map {mapId} no respawn at 1999 ms");
            Assert.AreEqual(mobs.Count - killed, world.MobsOn(mapId).Count, $"map {mapId} after 1999 ms");
            var spawns = world.Tick(1, players).Spawns;
            Assert.AreEqual(killed, spawns.Count, $"map {mapId} respawns at 2 s");
            Assert.IsTrue(spawns.Any(s => s.Mob == mobId && s.X == homeX && s.Y == homeY), $"map {mapId} re-plants its spot");
            Assert.AreEqual(count, world.MobsOn(mapId).Count, $"map {mapId} lives restored");
        }
    }

    // One whole walking chain, there and back: town -> field -> 450001011 -> field
    // -> 450001012 -> 450001013 -> back -> 450001014 -> 450001015 -> back ->
    // 450001016 -> 450001260 and back, re-entered once with no second crowd, and
    // death on 450001016 revives to the town (DeathState.ReviveMap reads its ReturnMap).
    [TestMethod]
    public void Chain_TownTo016AndBack_DeathRevivesToTown()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        var maps = new[] { Town, Field, 450001011, Rage, 450001013, 450001014, 450001015, 450001016, 450001260 }
            .ToDictionary(id => id, LoadMap);

        void Walk(int from, string pn, int to)
        {
            var door = maps[from].Portals.First(p => p.Pn == pn);
            Assert.AreEqual(to, door.Tm, $"map {from} door {pn}");
            world.EnterMap(to);
        }

        world.EnterMap(Town);
        Assert.AreEqual(0, world.MobsOn(Town).Count);
        Walk(Town, "PV02", Field);
        Assert.AreEqual(66, world.MobsOn(Field).Count);
        Walk(Field, "PV01", 450001011);
        Assert.AreEqual(87, world.MobsOn(450001011).Count);
        Walk(450001011, "PV00", Field);
        Walk(Field, "PV02", Rage);
        Assert.AreEqual(78, world.MobsOn(Rage).Count);
        Walk(Rage, "PV01", 450001013);
        Assert.AreEqual(87, world.MobsOn(450001013).Count);
        Walk(450001013, "PV00", Rage);
        Walk(Rage, "PV02", 450001014);
        Assert.AreEqual(78, world.MobsOn(450001014).Count);
        Walk(450001014, "PV01", 450001015);
        Assert.AreEqual(87, world.MobsOn(450001015).Count);
        Walk(450001015, "PV00", 450001014);
        Walk(450001014, "PV02", 450001016);
        Assert.AreEqual(78, world.MobsOn(450001016).Count);
        world.EnterMap(450001016); // re-entry: no second crowd
        Assert.AreEqual(78, world.MobsOn(450001016).Count);

        Walk(450001016, "PS00", 450001260);
        Assert.AreEqual(111, world.MobsOn(450001260).Count);
        world.EnterMap(450001260); // re-entry: no second crowd
        Assert.AreEqual(111, world.MobsOn(450001260).Count);
        Walk(450001260, "PV00", 450001016);

        Walk(450001016, "PV00", 450001014);
        Walk(450001014, "PV00", Rage);
        Walk(Rage, "PV00", Field);
        Walk(Field, "PV00", Town);
        Assert.AreEqual(0, world.MobsOn(Town).Count);

        Assert.AreEqual(Town, DeathState.ReviveMap(maps[450001016].Info), "death on 450001016 revives to the town");
    }

    // Check the live mob population along both branches, entering only via doors.
    [TestMethod]
    public void Arc40Segment_WalkTownTo114AndBack()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"), WorldRates.Default);
        int current = Town;
        world.EnterMap(current);

        void Walk(string pn, int to, int expect = 0)
        {
            var door = LoadMap(current).Portals.Single(p => p.Pn == pn);
            Assert.AreEqual(to, door.Tm, $"map {current} door {pn}");
            var target = LoadMap(to);
            var land = target.Portals.Single(p => p.Pn == door.Tn);
            Assert.IsNotNull(SceneMath.ArrivalGround(target.Footholds, land.X, land.Y), $"map {to} {door.Tn}");
            world.EnterMap(door.Tm);
            current = door.Tm;
            Assert.AreEqual(expect, world.MobsOn(to).Count, $"map {to} live mobs");
        }

        Walk("PV01", 450001005);
        Walk("PS00", 450001007);
        Walk("PCS011", 450001105);
        Walk("PS01", 450001107);
        Walk("PCS01", 450001100);
        Walk("PV01", 450001110, 87);
        Walk("PV01", 450001111, 87);
        Walk("PV00", 450001110, 87);
        Walk("PV02", 450001112, 84);
        Walk("PV01", 450001113, 87);
        Walk("PV00", 450001112, 84);
        Walk("PV02", 450001114, 78);
        Walk("PS00", 450001261, 87);
        Walk("PV00", 450001114, 78);
        Walk("PV00", 450001112, 84);
        Walk("PV00", 450001110, 87);
        Walk("PV00", 450001100);
        Walk("PV00", 450001107);
        Walk("PCS00", 450001105);
        Walk("PS00", 450001007);
        Walk("PCS00", 450001005);
        Walk("PV00", Town);
    }

    // Start at each original landing and use the same walk, drop and Up inputs
    // as the client. In particular PI01 on 107 is 1320 px above PI00, no ladder.
    // 016's PS00 drops down to PV00 like 107; 114's PS00 walks down to PV00.
    // Every door of the two hidden maps (260/261) is used from its own landing,
    // plus the reverse side of their cross-map doors from 016/114 PS00.
    [DataTestMethod]
    [DataRow(Town, "sp", "PV01", 450001005)]
    [DataRow(450001005, "PV00", "PS00", 450001007)]
    [DataRow(450001005, "PS00", "PV00", Town)]
    [DataRow(450001007, "PI00", "PCS011", 450001105)]
    [DataRow(450001007, "PI01", "PCS00", 450001005)]
    [DataRow(450001105, "PS00", "PS01", 450001107)]
    [DataRow(450001105, "PS01", "PS00", 450001007)]
    [DataRow(450001107, "PI00", "PCS01", 450001100)]
    [DataRow(450001107, "PI00", "PCS00", 450001105)]
    [DataRow(450001107, "PI01", "PCS01", 450001100)]
    [DataRow(450001107, "PI01", "PCS00", 450001105)]
    [DataRow(450001100, "PV00", "PV01", 450001110)]
    [DataRow(450001100, "PV01", "PV00", 450001107)]
    [DataRow(450001110, "PV00", "PV02", 450001112)]
    [DataRow(450001110, "PV02", "PV00", 450001100)]
    [DataRow(450001112, "PV00", "PV02", 450001114)]
    [DataRow(450001112, "PV02", "PV00", 450001110)]
    [DataRow(450001114, "PV00", "PV00", 450001112)]
    [DataRow(450001016, "PS00", "PV00", 450001014)]
    [DataRow(450001114, "PS00", "PV00", 450001112)]
    [DataRow(450001016, "PS00", "PS00", 450001260)]
    [DataRow(450001114, "PS00", "PS00", 450001261)]
    [DataRow(450001260, "PV00", "PV00", 450001016)]
    [DataRow(450001260, "PH00", "PH00", 450001260)]
    [DataRow(450001260, "PH01", "PH01", 450001260)]
    [DataRow(450001260, "PH02", "PH02", 450001260)]
    [DataRow(450001260, "PH03", "PH03", 450001260)]
    [DataRow(450001260, "PH04", "PH04", 450001260)]
    [DataRow(450001260, "PH05", "PH05", 450001260)]
    [DataRow(450001261, "PV00", "PV00", 450001114)]
    [DataRow(450001261, "PH00", "PH00", 450001261)]
    [DataRow(450001261, "PH01", "PH01", 450001261)]
    public void Passage_WalkFromArrivalToExit(int id, string landing, string exit, int target)
    {
        var map = LoadMap(id);
        var start = map.Portals.Single(p => p.Pn == landing);
        var door = map.Portals.Single(p => p.Pn == exit);
        Assert.IsTrue(door.Frames.Count > 0);
        int startX = landing == "sp" ? map.Info.SpawnX : start.X;
        var ground = landing == "sp"
            ? SceneMath.GroundBelow(map.Footholds, startX, map.Info.SpawnY)!
            : SceneMath.ArrivalGround(map.Footholds, startX, start.Y)!;
        var mover = new PlayerMover { Map = map };
        mover.Land(startX, SceneMath.FootholdY(ground, startX), ground);
        mover.OnTravel();
        for (int frame = 0; frame < 1200; frame++)
        {
            bool drop = id is 450001107 or 450001016 && mover.Y < door.Y && mover.Ground != null;
            bool up = Math.Abs(mover.X - door.X) < 10 && mover.Ground != null;
            mover.Input = new PlayerInput
            {
                Walk = PlayerMover.WalkSpeed,
                Jump = PlayerMover.JumpV0,
                Dir = up || drop || mover.Ground == null ? 0 : Math.Sign(door.X - mover.X),
                Down = drop,
                JumpPressed = drop,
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
}
