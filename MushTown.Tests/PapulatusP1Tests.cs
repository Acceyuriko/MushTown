using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusP1Tests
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
        return assets;
    }

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartP1(TempAssets assets) => StartP1(assets.Dir);

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartP1(string dir)
    {
        var world = new MobWorld(dir);
        world.EnterMap(PapulatusData.BattleMap);
        world.JoinRoom(PapulatusData.BattleMap, 1);
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        world.Tick(PapulatusData.OrbRemoveAfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, 0, PapulatusData.GroundY) });
        var fight = world.PapulatusFightOf(PapulatusData.BattleMap)!;
        var boss = world.Lives.Single(m => m.Uid == fight.Phase1Uid);
        return (world, fight, boss);
    }

    [TestMethod]
    public void LastDeath_PreservesBossClockCranesAndPendingAttack_UntilDisconnect()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        var (other, otherFight, _) = StartP1(assets);
        const int map = PapulatusData.BattleMap;
        var room = world.JoinRoom(map, 1)!;
        int left = room.LeftMs;
        float startX = boss.X;
        world.CastPapulatusBlueClocks(fight, boss);
        for (int i = 0; i < PapulatusData.MaxDeaths; i++) world.CountDeath(map, 1);
        world.SetDead(1, true);
        var crane = PapulatusData.Cranes[0];
        var dead = new List<(int, int, float, float)> { (1, map, crane.X, crane.Y + crane.MoveBoundY + 110) };
        world.Tick(crane.IdleUpMs, dead);
        world.Tick(crane.MoveDownMs, dead);
        Assert.AreSame(fight, world.PapulatusFightOf(map));
        Assert.AreSame(boss, world.FindMob(fight.Phase1Uid));
        Assert.AreEqual(left - crane.IdleUpMs - crane.MoveDownMs, room.LeftMs);
        Assert.AreEqual(PapulatusFight.CranePhase.IdleDown, fight.Cranes[0].Phase);
        Assert.IsFalse(fight.IsPlayerGrabbed(1));
        Assert.AreEqual(0, fight.PendingP1Attacks.Count);
        Assert.AreEqual(startX, boss.X);
        Assert.AreEqual(0, world.Events.Take<BossLeaveEvent>().Count);
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(map));
        Assert.IsNull(world.PapulatusFightOf(map));
        Assert.AreSame(otherFight, other.PapulatusFightOf(map));
        Assert.AreEqual(PapulatusData.MaxDeaths, world.JoinRoom(map, 1)!.Deaths[1]);
    }

    [TestMethod]
    public void Chase_OnlyLivingPlayer_ThenStopAfterTheyLeave()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        const int map = PapulatusData.BattleMap;
        world.SetDead(1, true);
        fight.P1AnimLockMs = 0;
        fight.P1ActionCdMs = 5000;
        float x = boss.X;
        world.Tick(100, [(1, map, x - 100, 179), (2, map, x + 400, 179)]);
        Assert.IsTrue(boss.X > x);
        float after = boss.X;
        world.Tick(100, [(1, map, x - 100, 179)]);
        Assert.AreEqual(after, boss.X);
    }

    [TestMethod]
    public void A1_BlueClocks_Deals70Pct_AndBindClearsWarning()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        world.CastPapulatusBlueClocks(fight, boss);
        var warns = world.Events.Take<AreaWarningEvent>();
        Assert.AreEqual(4, warns.Count);
        Assert.AreEqual(4, fight.PendingP1Attacks[0].ColumnXs.Length);

        // Hit inside first warned column deals 70% MaxHP.
        int hitX = (int)warns[0].X;
        world.Events.Take<FixedHurtEvent>();
        world.Tick(PapulatusData.P1A1AfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, hitX, PapulatusData.GroundY) });
        var hurts = world.Events.Take<FixedHurtEvent>().Where(e => e.Owner == 1 && e.Pct == PapulatusData.P1A1DamagePct).ToList();
        Assert.AreEqual(1, hurts.Count);

        // Bind cancels in-flight A1 warning & damage.
        world.CastPapulatusBlueClocks(fight, boss);
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5000);
        world.Events.Take<FixedHurtEvent>();
        world.Tick(PapulatusData.P1A1AfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, hitX, PapulatusData.GroundY) });
        Assert.AreEqual(0, fight.PendingP1Attacks.Count);
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(e => e.Pct == PapulatusData.P1A1DamagePct));
    }

    [TestMethod]
    public void A2_Smash_DealsDamageAndKnockback()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        boss.FacingRight = false;
        world.CastPapulatusSmash(fight, boss);
        world.Events.Take<FixedHurtEvent>();
        world.Tick(PapulatusData.P1A2AfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -100, PapulatusData.GroundY) });
        var hit = world.Events.Take<FixedHurtEvent>().Single(e => e.Owner == 1 && e.Pct == PapulatusData.P1A2DamagePct);
        Assert.AreNotEqual(0, hit.KnockDir);
    }

    [TestMethod]
    public void S5_CrackCannotTakeHitsOrStealTargets_AndTimerMobsLandOnFirstPlatform()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MushTown.sln"))) root = root.Parent!;
        var (world, fight, boss) = StartP1(Path.Combine(root.FullName, "assets"));
        const int map = PapulatusData.BattleMap;
        world.CastPapulatusCracks(fight, boss);
        var crack = world.FindMob(fight.Cracks[0].Uid)!;
        Assert.AreEqual(263, crack.BodyH);
        Assert.IsTrue(crack.Overlaps(-600, -45, -375, -10), "the fallback rectangle reaches through the platform");
        Assert.IsFalse(world.Lives.Contains(crack), "exclude this ground mechanism from attack targets");
        Assert.IsTrue(crack.Invincible);
        Assert.AreEqual(0, world.Strike(map, crack.X, crack.Y, true, new Random(1), Progression.Beginner).Count);
        world.CastPapulatusCurse(fight, boss, new() { (1, 0, 179) }, PapulatusData.CurseSeal);
        var mobs = world.Lives.Where(m => fight.CurseMobUids.Contains(m.Uid)).ToArray();
        CollectionAssert.AreEquivalent(new (float, float)[] { (-446, -11), (-556, 179), (662, 179), (-377, 179), (325, -8), (721, 179), (995, 22) },
            mobs.Select(m => (m.X, m.Y)).ToArray());
        var hits = world.Strike(map, crack.X, crack.Y, true, new Random(1), Progression.Beginner);
        Assert.IsTrue(hits.Any(h => h.Mob == PapulatusData.CurseTimerMobA));
        Assert.IsFalse(hits.Any(h => h.Uid == crack.Uid));
        Assert.AreEqual(crack.MaxHp, crack.Hp, "no damage and no overhead HP bar");
    }

    [TestMethod]
    public void S5_Cracks_Deal100PctOnTouch_ExpireAt10s_AndBindRemovesThem()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        world.CastPapulatusCracks(fight, boss);
        Assert.AreEqual(3, fight.Cracks.Count);

        // Standing on first crack triggers 100% MaxHP FixedHurtEvent.
        var c0 = fight.Cracks[0];
        world.Events.Take<FixedHurtEvent>();
        world.Tick(100, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, c0.X, c0.Y) });
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(e => e.Owner == 1 && e.Pct == PapulatusData.P1S5DamagePct));

        // 10s expiry clears cracks.
        world.Tick(PapulatusData.P1S5LifetimeMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -900, PapulatusData.GroundY) });
        Assert.AreEqual(0, fight.Cracks.Count);

        // Bind removes live cracks immediately (bindRemoveMob=8500014).
        world.CastPapulatusCracks(fight, boss);
        Assert.AreEqual(3, fight.Cracks.Count);
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5000);
        world.Tick(100, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -900, PapulatusData.GroundY) });
        Assert.AreEqual(0, fight.Cracks.Count);
    }

    [TestMethod]
    public void S1_DualTimerCurse_IndependentPerPlayer_TimeItems_DeathClears_ZeroAppliesStatus()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        var players = new List<(int id, int map, float x, float y)>
        {
            (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY),
            (2, PapulatusData.BattleMap, 200, PapulatusData.GroundY),
        };
        var herePlayers = players.Select(p => (p.id, p.x, p.y)).ToList();
        world.CastPapulatusCurse(fight, boss, herePlayers, PapulatusData.CurseSeal);
        Assert.AreEqual(7, fight.CurseMobUids.Count);
        Assert.IsTrue(fight.CursePlayerMs.ContainsKey(1) && fight.CursePlayerMs.ContainsKey(2));

        // Time adjuster items affect only the picker.
        fight.CursePlayerMs[1] = 10_000;
        fight.CursePlayerMs[2] = 10_000;
        Assert.IsTrue(world.ApplyPapulatusTimeItem(1, PapulatusData.BattleMap, PapulatusData.TimeDoubleItemId));
        Assert.AreEqual(20_000, fight.CursePlayerMs[1]);
        Assert.AreEqual(10_000, fight.CursePlayerMs[2]);
        Assert.IsTrue(world.ApplyPapulatusTimeItem(2, PapulatusData.BattleMap, PapulatusData.TimeHalfItemId));
        Assert.AreEqual(5_000, fight.CursePlayerMs[2]);

        // Kill 8500007 -> drops 2437606.
        int mob7Uid = fight.CurseMobUids.First(u => world.Lives.FirstOrDefault(m => m.Uid == u)?.MobId == PapulatusData.CurseTimerMobA);
        var mob7 = world.Lives.Single(m => m.Uid == mob7Uid);
        mob7.Hp = 1;
        var huge = new Build(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);
        world.Strike(PapulatusData.BattleMap, mob7.X, mob7.Y, false, new Random(1), huge, attacker: 1);
        var ball = world.DropsOn(fight.Map).Single(d => d.Id == PapulatusData.TimeDoubleItemId);
        Assert.IsNull(world.PickupPet(ball.Uid, fight.Map, ball.X, ball.Y, 1));
        var picked = world.Pickup(ball.Uid, fight.Map, ball.X, ball.Y)!;
        Assert.IsTrue(world.ApplyPapulatusTimeItem(1, fight.Map, picked.Id));
        Assert.IsNull(world.Pickup(ball.Uid, fight.Map, ball.X, ball.Y));
        Assert.AreEqual(40_000, fight.CursePlayerMs[1]);

        // Player 2 expires -> Seal applied; Player 1 stays alive with remaining ms.
        fight.P1AnimLockMs = 0;
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(5_100, players);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Owner == 2 && e.Kind == Net.DebuffSeal));
        Assert.IsFalse(fight.CursePlayerMs.ContainsKey(2));
        Assert.IsTrue(fight.CursePlayerMs.ContainsKey(1));

        // Player 1 dies -> curse cleared immediately.
        world.Players.SetDead(1, true);
        world.Tick(100, players);
        Assert.IsFalse(fight.CursePlayerMs.ContainsKey(1));

        // Stun curse branch (241/1) applies PlayerStatus.Stun on zero.
        world.Players.SetDead(1, false);
        world.CastPapulatusCurse(fight, boss, new List<(int id, float x, float y)> { (1, -500, PapulatusData.GroundY) }, PapulatusData.CurseStun);
        fight.CursePlayerMs[1] = 1_000;
        fight.P1AnimLockMs = 0;
        world.Events.Take<FixedHurtEvent>();
        world.Tick(1_100, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(e => e.Owner == 1 && e.Status == PlayerStatus.Stun));

        // CPAP-4 hook check.
        fight.EnterSleepRoulette();
        Assert.IsTrue(fight.SleepRouletteActive);
        Assert.IsTrue(fight.PauseLaserAndAlarm);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Ready_GatesOrbAndCranes_UntilPartyOrTimeout(bool timeout)
    {
        using var assets = CreatePapulatusAssets();
        const int map = PapulatusData.BattleMap;
        var world = new MobWorld(assets.Dir) { RequireBossReady = true };
        world.EnterMap(map);
        var room = world.JoinRoom(map, 1)!;
        var players = new List<(int, int, float, float)> { (1, map, 0, 179), (2, map, 100, 179) };
        world.MarkBossReady(map, 1);
        Assert.IsTrue(world.TryAltarSacrifice(map, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        var fight = world.PapulatusFightOf(map)!;
        world.Tick(PapulatusData.OrbRemoveAfterMs, players);
        Assert.IsFalse(room.Started);
        Assert.AreEqual(PapulatusData.OrbRemoveAfterMs, fight.OrbTimerMs);
        Assert.IsFalse(fight.Phase1Started);
        if (timeout) world.Tick(BossRoomState.ReadyTimeoutMs - PapulatusData.OrbRemoveAfterMs - 1, players);
        else world.MarkBossReady(map, 2);
        Assert.IsFalse(room.Started);
        world.Tick(1, players);
        Assert.IsTrue(room.Started);
        Assert.AreEqual(PapulatusData.OrbRemoveAfterMs - 1, fight.OrbTimerMs);
        world.Tick(fight.OrbTimerMs, players);
        Assert.IsTrue(fight.Phase1Started);
        world.Tick(100, players);
        Assert.AreEqual(100, fight.Cranes[0].PhaseMs);
    }
}
