using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusMechanismsTests
{
    private static TempAssets CreatePapulatusAssets()
    {
        var assets = new TempAssets();
        string fhJson = """[{"X1":-999,"Y1":179,"X2":1106,"Y2":179,"Layer":4}]""";
        assets.AddMap(PapulatusData.BattleMap, fhJson: fhJson, bossMobId: PapulatusData.Phase1Mob);
        string mapPath = Path.Combine(assets.Dir, "maps", $"{PapulatusData.BattleMap}.json");
        var map = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(mapPath))!;
        map.Reactors.Add(new ReactorItem
        {
            Id = PapulatusData.ReactorId,
            X = PapulatusData.ReactorX,
            Y = PapulatusData.ReactorY,
            ItemId = PapulatusData.CrackedPieceItemId,
            Count = 1,
            LtX = PapulatusData.ReactorLtX,
            LtY = PapulatusData.ReactorLtY,
            RbX = PapulatusData.ReactorRbX,
            RbY = PapulatusData.ReactorRbY,
        });
        File.WriteAllText(mapPath, System.Text.Json.JsonSerializer.Serialize(map));

        assets.AddMob(PapulatusData.OrbMob, PapulatusData.OrbMaxHp, def: 0);
        assets.AddMob(PapulatusData.Phase1Mob, PapulatusData.Phase1MaxHp, def: PapulatusData.BossDef);
        assets.AddMob(PapulatusData.Phase2Mob, PapulatusData.Phase2MaxHp, def: PapulatusData.BossDef);
        assets.AddMob(PapulatusData.CrackInTimeMob, 1_000_000_000L, def: 0);
        assets.AddMob(PapulatusData.CurseTimerMobA, 1_079_850L, def: 0);
        assets.AddMob(PapulatusData.CurseTimerMobB, 8_098_875L, def: 0);
        assets.AddMob(PapulatusData.LowDarkstarMob, 50_000_000L, def: 0);
        assets.AddMob(PapulatusData.HighDarkstarMob, 100_000_000L, def: 0);
        assets.AddMob(PapulatusData.MirrorImageMob, 100_000_000L, def: 0);
        return assets;
    }

    private static (MobWorld world, PapulatusFight fight) StartPhase1(TempAssets assets)
    {
        var world = new MobWorld(assets.Dir);
        world.EnterMap(PapulatusData.BattleMap);
        world.JoinRoom(PapulatusData.BattleMap, 1);
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        world.Tick(PapulatusData.OrbRemoveAfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });
        return (world, world.PapulatusFightOf(PapulatusData.BattleMap)!);
    }

    [TestMethod]
    public void Cranes_GrabFor2000ms_ReleaseGives700msProtection_AndRunWhilePaused()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight) = StartPhase1(assets);
        fight.PauseLaserAndAlarm = true; // cranes must continue running!

        // Crane E0: x=930, y=-423, moveBoundY=270, idleUp=3000, moveDown=900, idleDown=800, hold=2000, release=700
        var spec = PapulatusData.Cranes[0];
        float targetY = spec.Head(spec.MoveBoundY).Y + 80; // inside crane claw box (lt.y=35..rb.y=125)
        var players = new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, spec.X, targetY + 30) };

        world.Tick(spec.IdleUpMs, players);
        Assert.IsFalse(fight.IsPlayerGrabbed(1));

        world.Tick(spec.MoveDownMs, players);
        Assert.IsTrue(fight.IsPlayerGrabbed(1), "crane E0 must grab player when descending onto him even while PauseLaserAndAlarm is true");
        Assert.AreEqual(1, fight.Cranes[0].HolderPlayerId);

        // Player stays grabbed until 2000ms expire, then gains 700ms immunity.
        world.Tick(1500, players);
        Assert.IsTrue(fight.IsPlayerGrabbed(1));
        world.Tick(500, players);
        Assert.IsFalse(fight.IsPlayerGrabbed(1));
        Assert.IsTrue(fight.CraneReleaseCds.TryGetValue(1, out int cd) && cd == spec.ReleaseMs);

        // Inside 700ms release cooldown, crane must not immediately re-grab.
        world.Tick(300, players);
        Assert.IsFalse(fight.IsPlayerGrabbed(1), "700ms release protection prevents immediate re-grab");
    }

    [TestMethod]
    public void Lasers_ClipAtBlocker_AndUnblockedCrossTriggersSingle100PctExplosion()
    {
        var obj0 = PapulatusData.LaserObjs[4]; // (-560, 146) angle 0 deg -> horizontal right to +353
        var clip = PapulatusData.LaserRayClip(obj0, 0f, new List<(int, float, float)> { (2, -100, 176), (1, -300, 176) });
        Assert.AreEqual(1, clip.BlockerId, "closest player along the beam must block first");
        Assert.AreEqual(260f, clip.EndLen, 1f);

        // Cross explosion: use pair 0 where rays intersect when unblocked.
        using var assets = CreatePapulatusAssets();
        var (world, fight) = StartPhase1(assets);
        world.ActivatePapulatusLaserPair(fight, 2);
        fight.LaserAngle0 = -15f;
        fight.LaserAngle1 = 190f;
        // After 100ms tick (-12 deg vs 189 deg), the two rays cleanly cross near x=+50, y=+17 inside [92..913].
        world.Tick(100, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -950, PapulatusData.GroundY) });
        var hurts = world.Events.Take<FixedHurtEvent>().Where(e => e.Owner == 1 && e.Pct == PapulatusData.LaserExplosionDamagePct).ToList();
        Assert.AreEqual(1, hurts.Count, "crossing unblocked laser pair must trigger exactly one 100% MaxHP FixedHurtEvent");
        Assert.AreEqual(-1, fight.ActiveLaserPair, "pair deactivates after crossing explosion");
        Assert.IsTrue(fight.LaserExplosionMs > 0);
    }

    [TestMethod]
    public void Alarm_Ticks10PctPerSec_SpawnsClockwork_PersistsAcrossP1ToP2_AndPausesWithFlag()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight) = StartPhase1(assets);
        var players = new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) };

        // Advance 120s to activate alarm.
        world.Tick(PapulatusData.AlarmIntervalMs, players);
        Assert.AreEqual(PapulatusData.AlarmDurationMs, fight.AlarmLeftMs);

        // Tick 2.1s in 100ms steps -> two 10% FixedHurtEvents + clockwork atom_60/61 hazards spawned.
        world.Events.Take<FixedHurtEvent>();
        for (int t = 0; t < 2100; t += 100)
            world.Tick(100, players);
        var alarmHurts = world.Events.Take<FixedHurtEvent>().Where(e => e.Owner == 1 && e.Pct == PapulatusData.AlarmDamagePct).ToList();
        Assert.AreEqual(2, alarmHurts.Count, "alarm must deal 10% MaxHP every 1000ms");
        Assert.IsTrue(fight.ClockworkHazardUids.Count >= 2, $"alarm must spawn atom_60/61 clockwork rain (got {fight.ClockworkHazardUids.Count})");

        int leftBeforeTransition = fight.AlarmLeftMs;
        var p1 = world.Lives.Single(m => m.Uid == fight.Phase1Uid);
        p1.Hp = 1;
        var huge = new Build(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);
        world.Strike(PapulatusData.BattleMap, p1.X, p1.Y, false, new Random(1), huge, attacker: 1);
        Assert.AreEqual(2, fight.BossStage);
        Assert.AreEqual(leftBeforeTransition, fight.AlarmLeftMs, "remaining alarm time must persist across P1 -> P2");

        // PauseLaserAndAlarm cancels active laser & alarm and clears clockwork rain.
        world.ActivatePapulatusLaserPair(fight, 0);
        fight.PauseLaserAndAlarm = true;
        world.Tick(100, players);
        Assert.AreEqual(-1, fight.ActiveLaserPair);
        Assert.AreEqual(0, fight.AlarmLeftMs);
        Assert.AreEqual(0, fight.ClockworkHazardUids.Count);
    }

    [TestMethod]
    public void PapulatusRoomEvent_RoundTripsThroughBinaryEncoding()
    {
        var ev = new PapulatusRoomEvent(
            PapulatusData.BattleMap,
            new short[] { 10, 20, 30, 40, 50, 60 },
            new[] { 1, -1, 2, -1, -1, -1 },
            2, 12.5f, 240.0f, 300.5f, 913.0f, 1, -1, 18500, 1200,
            BossCurseMs: 24_000,
            CurseKind: PapulatusData.CurseSeal,
            CursePlayerIds: new[] { 1, 2 },
            CursePlayerMs: new[] { 12_000, 8_500 },
            RouletteLeftMs: 45_000,
            RouletteMinutes: 150,
            RouletteSealedMask: 0b00_1001,
            RoulettePcts: new byte[] { 100, 10, 1, 0, 100, 1 },
            BombLeftMs: 3_200,
            BombResult: PapulatusData.BombResultSuccess);
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            ev.Encode(w);
        ms.Position = 0;
        using var r = new BinaryReader(ms);
        var back = PapulatusRoomEvent.Decode(r);
        Assert.AreEqual(ev.Map, back.Map);
        CollectionAssert.AreEqual(ev.CraneYs, back.CraneYs);
        CollectionAssert.AreEqual(ev.CraneHolders, back.CraneHolders);
        Assert.AreEqual(ev.LaserPair, back.LaserPair);
        Assert.AreEqual(ev.LaserBlock0, back.LaserBlock0);
        Assert.AreEqual(ev.AlarmLeftMs, back.AlarmLeftMs);
        Assert.AreEqual(ev.ExplosionMs, back.ExplosionMs);
        Assert.AreEqual(ev.BossCurseMs, back.BossCurseMs);
        Assert.AreEqual(ev.CurseKind, back.CurseKind);
        CollectionAssert.AreEqual(ev.CursePlayerIds, back.CursePlayerIds);
        CollectionAssert.AreEqual(ev.CursePlayerMs, back.CursePlayerMs);
        Assert.AreEqual(ev.RouletteLeftMs, back.RouletteLeftMs);
        Assert.AreEqual(ev.RouletteMinutes, back.RouletteMinutes);
        Assert.AreEqual(ev.RouletteSealedMask, back.RouletteSealedMask);
        CollectionAssert.AreEqual(ev.RoulettePcts, back.RoulettePcts);
        Assert.AreEqual(ev.BombLeftMs, back.BombLeftMs);
        Assert.AreEqual(ev.BombResult, back.BombResult);
    }

    [TestMethod]
    public void AllSixCranes_UseTweezerBaseAndInclusiveCharacterBox_AtBothExtremes()
    {
        foreach (var spec in PapulatusData.Cranes)
            foreach (int offset in new[] { 0, spec.MoveBoundY })
            {
                var (x, y) = spec.Head(offset);
                Assert.AreEqual((spec.X, spec.Y + offset + 50), (x, y));
                Assert.AreEqual((x + 5, y + 105), spec.HeldFeet(offset));
                Assert.IsTrue(spec.Catches(offset, CharaBox.At(x - 54 - CharaBox.StandHalfW, y + 35)));
                Assert.IsFalse(spec.Catches(offset, CharaBox.At(x - 55 - CharaBox.StandHalfW, y + 35)));
                Assert.IsFalse(spec.Catches(offset, CharaBox.At(x, y + 34)));
                Assert.IsTrue(spec.Catches(offset, CharaBox.At(x + 64 + CharaBox.ProneHalfW, y + 125 + CharaBox.ProneH, true)));
                Assert.IsFalse(spec.Catches(offset, CharaBox.At(x, y + 126 + CharaBox.ProneH, true)));
            }
    }

    [TestMethod]
    public void Crane_GrabsAtBodyEdge_AndReleasesOnDeath()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight) = StartPhase1(assets);
        var (x, y) = PapulatusData.Cranes[0].Head(0);
        var players = new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, x + 72, y + 170) };
        world.Tick(50, players);
        Assert.IsTrue(fight.IsPlayerGrabbed(1));
        world.SetDead(1, true);
        world.Tick(50, players);
        Assert.IsFalse(fight.IsPlayerGrabbed(1));
        Assert.AreEqual(-1, fight.ToRoomEvent().CraneHolders[0]);
    }

    [TestMethod]
    public void ActivePair_RotatesAndClipsAtFirstBody_ThenTimesOut()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight) = StartPhase1(assets);
        world.ActivatePapulatusLaserPair(fight, 2);
        var origin = PapulatusData.LaserObjs[4];
        world.Tick(100, [(1, PapulatusData.BattleMap, origin.X + 150, origin.Y + 38)]);
        Assert.AreEqual(3f, fight.LaserAngle0, 0.01f);
        Assert.AreEqual(299f, fight.LaserAngle1, 0.01f);
        Assert.AreEqual(1, fight.LaserBlock0);
        var ray = PapulatusData.LaserWorldSegment(origin, fight.LaserAngle0, fight.LaserLen0);
        Assert.AreEqual(origin.X + 150, ray.EndX, 1f);
        Assert.AreEqual(origin.Y + 8, ray.EndY, 1f);
        fight.LaserTimeLeftMs = 100;
        world.Tick(100, [(1, PapulatusData.BattleMap, origin.X + 150, origin.Y + 38)]);
        Assert.AreEqual(-1, fight.ActiveLaserPair);
        Assert.AreEqual(-1, fight.LaserBlock0);
    }
}
