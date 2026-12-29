using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusRouletteTests
{
    private static readonly Build Huge = new Build(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartExportedP1()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MushTown.sln"))) root = root.Parent!;
        return StartP1(Path.Combine(root.FullName, "assets"));
    }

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
        return assets;
    }

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartP1(TempAssets assets) => StartP1(assets.Dir);

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartP1(string dir)
    {
        var world = new MobWorld(dir);
        world.EnterMap(PapulatusData.BattleMap);
        world.JoinRoom(PapulatusData.BattleMap, 1);
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        world.Tick(PapulatusData.OrbRemoveAfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });
        var fight = world.PapulatusFightOf(PapulatusData.BattleMap)!;
        fight.Rng = new Random(42);
        var boss = world.Lives.Single(m => m.Uid == fight.Phase1Uid);
        return (world, fight, boss);
    }

    [TestMethod]
    public void TriggerAt20Pct_EntersSleepInvincible_PausesLaserAndAlarm_KeepsCranes_SpawnsDarkstars()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        world.ActivatePapulatusLaserPair(fight, 0);
        fight.AlarmLeftMs = 15_000;
        boss.Hp = boss.MaxHp * 20 / 100;

        world.Events.Take<MobActionEvent>();
        world.Tick(100, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });

        Assert.IsTrue(fight.SleepRouletteActive);
        Assert.AreEqual(120_000, fight.RouletteCooldownMs);
        Assert.IsTrue(fight.PauseLaserAndAlarm);
        Assert.IsTrue(boss.Untouchable, "boss must be invincible while sleeping");
        Assert.AreEqual(PapulatusData.RouletteDurationMs, fight.RouletteLeftMs);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(e => e.Uid == boss.Uid && e.Action == "sleep"));

        Assert.AreEqual(6, fight.RoulettePcts.Length);
        CollectionAssert.Contains(fight.RoulettePcts, (byte)0);
        CollectionAssert.Contains(fight.RoulettePcts, (byte)100);
        Assert.IsTrue(fight.RoulettePcts.All(p => PapulatusData.RouletteHealPool.Contains(p)));
        Assert.AreEqual(PapulatusData.DarkstarSpawns.Length, fight.RouletteMobUids.Count);

        // Next tick pauses lasers & alarm while cranes still move.
        float cranePhaseBefore = fight.Cranes[0].PhaseMs;
        world.Tick(500, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });
        Assert.AreEqual(-1, fight.ActiveLaserPair);
        Assert.AreEqual(0, fight.AlarmLeftMs);
        Assert.IsTrue(fight.Cranes[0].PhaseMs > cranePhaseBefore, "cranes must continue running during sleep roulette");
    }

    [TestMethod]
    public void SealGate_ValidatesRangeAndDuplicate_AndFullSealHealsZeroAndWakes()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        boss.Hp = boss.MaxHp * 15 / 100;
        long hpBefore = boss.Hp;
        world.StartPapulatusRoulette(fight, boss);
        fight.RouletteMinutes = 0;

        // Too far from timeGate00 -> rejected.
        Assert.IsFalse(world.TrySealPapulatusSector(PapulatusData.BattleMap, 1, -500, PapulatusData.GroundY));

        // Dead player -> rejected.
        world.Players.SetDead(1, true);
        Assert.IsFalse(world.TrySealPapulatusSector(PapulatusData.BattleMap, 1, PapulatusData.TimeGateX, PapulatusData.TimeGateY));
        world.Players.SetDead(1, false);

        // Seal sector 0 at timeGate00, then reject duplicate.
        Assert.IsTrue(world.TrySealPapulatusSector(PapulatusData.BattleMap, 1, PapulatusData.TimeGateX, PapulatusData.TimeGateY));
        Assert.AreEqual(0b00_0001, fight.RouletteSealedMask);
        Assert.IsFalse(world.TrySealPapulatusSector(PapulatusData.BattleMap, 1, PapulatusData.TimeGateX, PapulatusData.TimeGateY));

        // Seal remaining 5 sectors -> immediate wake, 0% heal, darkstars cleared, laser/alarm resumed.
        world.Events.Take<MobActionEvent>();
        for (int s = 1; s < 6; s++)
        {
            fight.RouletteMinutes = (short)(s * 120);
            Assert.IsTrue(world.TrySealPapulatusSector(PapulatusData.BattleMap, 1, PapulatusData.TimeGateX, PapulatusData.TimeGateY));
        }
        Assert.IsFalse(fight.SleepRouletteActive);
        Assert.IsFalse(fight.PauseLaserAndAlarm);
        Assert.IsFalse(boss.Untouchable);
        Assert.AreEqual(hpBefore, boss.Hp, "full seal must heal 0%");
        Assert.AreEqual(0, fight.RouletteMobUids.Count);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(e => e.Uid == boss.Uid && e.Action == "wakeup"));
    }

    [TestMethod]
    public void Darkstars_DropTimeTravelItems_AndItemsAdvanceShortHandClockwise()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        boss.Hp = boss.MaxHp * 15 / 100;
        world.StartPapulatusRoulette(fight, boss);
        fight.RouletteMinutes = 0;

        int[] expectedDelta = { 10, 30, 50, 120, 240, 540 };
        int total = 0;
        for (int i = 0; i < 6; i++)
        {
            int itemId = PapulatusData.TimeTravelItemMin + i;
            Assert.IsTrue(PapulatusData.IsInstantPickupItem(itemId));
            Assert.IsTrue(world.ApplyPapulatusTimeItem(1, PapulatusData.BattleMap, itemId));
            total = (total + expectedDelta[i]) % PapulatusData.RouletteTotalMinutes;
            Assert.AreEqual(total, fight.RouletteMinutes);
        }

        // Kill one low and one high darkstar -> drop 2437659..2437661 and 2437662..2437664.
        int lowUid = fight.RouletteMobUids.First(u => world.Lives.FirstOrDefault(m => m.Uid == u)?.MobId == PapulatusData.LowDarkstarMob);
        var low = world.Lives.Single(m => m.Uid == lowUid);
        low.Hp = 1;
        world.Strike(PapulatusData.BattleMap, low.X, low.Y, false, new Random(1), Huge, attacker: 1);
        Assert.IsTrue(world.DropsOn(PapulatusData.BattleMap).Any(d => d.Id is >= 2437659 and <= 2437661));

        int highUid = fight.RouletteMobUids.First(u => world.Lives.FirstOrDefault(m => m.Uid == u)?.MobId == PapulatusData.HighDarkstarMob);
        var high = world.Lives.Single(m => m.Uid == highUid);
        high.Hp = 1;
        world.Strike(PapulatusData.BattleMap, high.X, high.Y, false, new Random(1), Huge, attacker: 1);
        Assert.IsTrue(world.DropsOn(PapulatusData.BattleMap).Any(d => d.Id is >= 2437662 and <= 2437664));
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Alarm_HoldsPositionTakesHitsAndFinishesBeforeChasing(bool phase2)
    {
        var (world, fight, boss) = StartExportedP1();
        const int map = PapulatusData.BattleMap;
        MobWorld.TickEvents Step(int ms) => world.Tick(ms, [(1, map, -600, 179)]);
        if (phase2)
        {
            boss.Hp = 1;
            world.Strike(map, boss.Aim.X, boss.Aim.Y, false, new Random(1), Huge, attacker: 1);
            boss = world.FindMob(fight.Phase2Uid)!;
        }
        fight.AlarmCooldownMs = 1;
        fight.P1ActionCdMs = fight.P2ActionCdMs = 0;
        var start = (boss.X, boss.Y);
        string cast = phase2 ? "skill5" : "skill3", finish = phase2 ? "skill6" : "skill4";
        world.Events.Take<MobActionEvent>();
        Step(1);
        Assert.AreEqual(cast, world.Events.Take<MobActionEvent>().Single().Action);
        Step(6000);
        var snap = world.MobsOn(map).Single(m => m.Uid == boss.Uid);
        Assert.AreEqual(cast, snap.FirstAction);
        Assert.AreEqual(6000, snap.RegenElapsedMs);
        Assert.IsTrue(world.Strike(map, boss.Aim.X, boss.Aim.Y, false, new Random(1), Progression.Beginner, attacker: 1).Any(h => h.Uid == boss.Uid));
        Assert.AreEqual(cast, boss.Pose!.Action);
        Step(23999);
        Assert.AreEqual(start, (boss.X, boss.Y));
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count);
        Step(1);
        Assert.AreEqual(finish, world.Events.Take<MobActionEvent>().Single().Action);
        Assert.AreEqual(120000, fight.AlarmCooldownMs);
        Step(2159);
        Assert.AreEqual(start, (boss.X, boss.Y));
        Assert.AreEqual(finish, boss.Pose.Action);
        fight.P1ActionCdMs = fight.P2ActionCdMs = 100;
        Step(1);
        Assert.IsFalse(fight.CastingAlarm);
        Assert.AreNotEqual(start, (boss.X, boss.Y));
        Assert.AreEqual(120000 - 2160, fight.AlarmCooldownMs);
        Step(100);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(e => e.Uid == boss.Uid));
    }

    [DataTestMethod]
    [DataRow(false, "skill5")]
    [DataRow(true, "skill6")]
    public void Alarm_PhaseChangeOnCastBoundarySpawnsCorrectAction(bool ending, string expected)
    {
        var (world, fight, boss) = StartExportedP1();
        const int map = PapulatusData.BattleMap;
        fight.AlarmCooldownMs = 1;
        if (ending)
        {
            world.Tick(1, [(1, map, -500, 179)]);
            world.Tick(29900, [(1, map, -500, 179)]);
        }
        boss.Hp = 1;
        world.Strike(map, boss.Aim.X, boss.Aim.Y, false, new Random(1), Huge, attacker: 1);
        var spawn = world.Tick(100, [(1, map, -500, 179)]).Spawns.Single(m => m.Uid == fight.Phase2Uid);
        Assert.AreEqual(expected, spawn.FirstAction);
        Assert.AreEqual(0, spawn.RegenElapsedMs);
    }

    [TestMethod]
    public void Alarm_PhaseChangeKeepsElapsedTime_SleepCancelsImmediately()
    {
        var (world, fight, boss) = StartExportedP1();
        const int map = PapulatusData.BattleMap;
        fight.AlarmCooldownMs = 1;
        world.Tick(1, [(1, map, -500, 179)]);
        world.Tick(5000, [(1, map, -500, 179)]);
        boss.Hp = 1;
        world.Strike(map, boss.Aim.X, boss.Aim.Y, false, new Random(1), Huge, attacker: 1);
        var spawn = world.Tick(100, [(1, map, -500, 179)]).Spawns.Single(m => m.Uid == fight.Phase2Uid);
        Assert.AreEqual("skill5", spawn.FirstAction);
        Assert.AreEqual(5000, spawn.RegenElapsedMs);
        Assert.AreEqual(24900, fight.AlarmLeftMs);
        world.EndPapulatusFight(fight, true);
        Assert.IsFalse(fight.CastingAlarm);
        Assert.AreEqual(0, fight.ClockworkHazardUids.Count);

        (world, fight, boss) = StartExportedP1();
        fight.AlarmCooldownMs = 1;
        world.Tick(1, [(1, map, -500, 179)]);
        world.Tick(5000, [(1, map, -500, 179)]);
        Assert.IsTrue(fight.ClockworkHazardUids.Count > 0);
        world.Events.Take<MobActionEvent>();
        boss.Hp = boss.MaxHp / 5;
        world.Tick(1, [(1, map, -500, 179)]);
        Assert.IsTrue(fight.SleepRouletteActive);
        Assert.IsFalse(fight.CastingAlarm);
        Assert.AreEqual(0, fight.ClockworkHazardUids.Count);
        Assert.AreEqual("sleep", world.Events.Take<MobActionEvent>().Single().Action);
    }

    [TestMethod]
    public void Cooldown_FromCast_ReopensThreeTimesAtLowHp_ThenWaitsForHealthAndBind()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        const int map = PapulatusData.BattleMap;
        void Step(int ms) => world.Tick(ms, [(1, map, -600, 179)]);
        boss.Hp = boss.MaxHp / 5;
        Step(1);
        for (int cast = 1; cast <= 3; cast++)
        {
            Assert.IsTrue(fight.SleepRouletteActive, $"cast {cast}");
            Assert.AreEqual(120000, fight.RouletteCooldownMs);
            Assert.AreEqual(11, fight.RouletteMobUids.Count);
            if (cast < 3) Array.Clear(fight.RoulettePcts);
            Step(60000);
            Assert.IsFalse(fight.SleepRouletteActive);
            Assert.AreEqual(60000, fight.RouletteCooldownMs);
            Assert.AreEqual(0, fight.RouletteMobUids.Count);
            Step(59999);
            Assert.IsFalse(fight.SleepRouletteActive);
            Assert.AreEqual(1, fight.RouletteCooldownMs);
            Step(1);
        }
        Assert.AreEqual(boss.MaxHp, boss.Hp);
        Assert.IsFalse(fight.SleepRouletteActive);
        boss.Hp = boss.MaxHp / 5;
        boss.Statuses.Add(MobStatusKind.Bind, 1, 500);
        Step(499);
        Assert.IsFalse(fight.SleepRouletteActive);
        Step(1);
        Assert.IsTrue(fight.SleepRouletteActive);
    }

    [TestMethod]
    public void Darkstars_RefillOnlyVacantSlotsAtTwoSeconds_AndClearOnWakeAndLeave()
    {
        var (world, fight, boss) = StartExportedP1();
        const int map = PapulatusData.BattleMap;
        MobWorld.TickEvents Step(int ms) => world.Tick(ms, [(1, map, -500, 179)]);
        boss.Hp = boss.MaxHp / 5;
        Step(100);
        void Kill(int x)
        {
            var mob = world.Lives.Single(m => fight.IsRouletteMobUid(m.Uid) && m.X == x);
            Assert.IsTrue(mob.Boss);
            mob.Hp = 1;
            world.Strike(map, mob.X, mob.Y, false, new Random(1), Huge, attacker: 1);
            Assert.IsNull(world.FindMob(mob.Uid));
            Assert.IsFalse(fight.IsRouletteMobUid(mob.Uid));
        }
        for (int cycle = 1; cycle <= 2; cycle++)
        {
            Kill(-671);
            Step(500);
            Kill(-446);
            Assert.AreEqual(9, fight.RouletteMobUids.Count);
            Assert.AreEqual(0, Step(1499).Spawns.Count);
            Assert.AreEqual((-671f, 179f), Step(1).Spawns.Select(m => (m.X, m.Y)).Single());
            Assert.AreEqual(10, fight.RouletteMobUids.Count);
            Assert.AreEqual((-446f, -11f), Step(500).Spawns.Select(m => (m.X, m.Y)).Single());
            var live = world.Lives.Where(m => fight.IsRouletteMobUid(m.Uid)).ToArray();
            Assert.AreEqual(6, live.Count(m => m.MobId == PapulatusData.LowDarkstarMob));
            Assert.AreEqual(5, live.Count(m => m.MobId == PapulatusData.HighDarkstarMob));
            CollectionAssert.AreEquivalent(PapulatusData.DarkstarSpawns, live.Select(m => (m.MobId, (int)m.X, (int)m.Y)).ToArray());
            Assert.AreEqual(cycle, world.DropsOn(map).Count(d => d.Id is >= 2437659 and <= 2437661));
            Assert.AreEqual(cycle, world.DropsOn(map).Count(d => d.Id is >= 2437662 and <= 2437664));
        }
        Kill(-671);
        fight.RouletteLeftMs = 1;
        Array.Clear(fight.RoulettePcts);
        Assert.AreEqual(5, Step(1).Takes.Count);
        Assert.AreEqual(0, world.DropsOn(map).Count);
        Assert.AreEqual(0, fight.RouletteMobUids.Count);
        Assert.IsTrue(fight.DarkstarDueMs.All(t => t == 0));
        Step(fight.RouletteCooldownMs);
        Kill(-671);
        world.Tick(1, []);
        Assert.IsNull(world.PapulatusFightOf(map));
        Assert.AreEqual(0, world.DropsOn(map).Count);
        Assert.AreEqual(0, fight.RouletteMobUids.Count);
        Assert.IsTrue(fight.DarkstarDueMs.All(t => t == 0));
        Assert.AreEqual(0, fight.RouletteCooldownMs);
        Assert.AreEqual(0, world.Tick(300000, []).Spawns.Count);
    }

    [TestMethod]
    public void Timeout_HealsOnlyMaxUnsealedSector_ResumesMechanisms_AndWaitsForCooldown()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, boss) = StartP1(assets);
        boss.Hp = boss.MaxHp * 10 / 100;
        long hpBefore = boss.Hp;
        world.StartPapulatusRoulette(fight, boss);
        fight.RoulettePcts = new byte[] { 100, 10, 1, 0, 100, 1 };
        fight.RouletteSealedMask = 0b01_0001; // seal both 100% sectors (0 and 4); remaining max is 10% (NOT 12%!)

        world.Tick(PapulatusData.RouletteDurationMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });

        Assert.IsFalse(fight.SleepRouletteActive);
        Assert.IsFalse(fight.PauseLaserAndAlarm);
        Assert.IsFalse(boss.Untouchable);
        Assert.AreEqual(0, fight.RouletteMobUids.Count);
        Assert.AreEqual(hpBefore + boss.MaxHp * 10 / 100, boss.Hp, "timeout must heal ONLY the max unsealed sector (10%)");

        // Still on cooldown even though HP stays <= 20%.
        world.Tick(500, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });
        Assert.IsFalse(fight.SleepRouletteActive);
    }
}
