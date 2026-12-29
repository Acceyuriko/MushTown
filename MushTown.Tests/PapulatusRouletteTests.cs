using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusRouletteTests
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
        return assets;
    }

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartP1(TempAssets assets)
    {
        var world = new MobWorld(assets.Dir);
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
        Assert.IsTrue(fight.RouletteUsed);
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
        var huge = new Build(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);
        int lowUid = fight.RouletteMobUids.First(u => world.Lives.FirstOrDefault(m => m.Uid == u)?.MobId == PapulatusData.LowDarkstarMob);
        var low = world.Lives.Single(m => m.Uid == lowUid);
        low.Hp = 1;
        world.Strike(PapulatusData.BattleMap, low.X, low.Y, false, new Random(1), huge, attacker: 1);
        Assert.IsTrue(world.DropsOn(PapulatusData.BattleMap).Any(d => d.Id is >= 2437659 and <= 2437661));

        int highUid = fight.RouletteMobUids.First(u => world.Lives.FirstOrDefault(m => m.Uid == u)?.MobId == PapulatusData.HighDarkstarMob);
        var high = world.Lives.Single(m => m.Uid == highUid);
        high.Hp = 1;
        world.Strike(PapulatusData.BattleMap, high.X, high.Y, false, new Random(1), huge, attacker: 1);
        Assert.IsTrue(world.DropsOn(PapulatusData.BattleMap).Any(d => d.Id is >= 2437662 and <= 2437664));
    }

    [TestMethod]
    public void Timeout_HealsOnlyMaxUnsealedSector_ResumesMechanisms_AndDoesNotRetrigger()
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

        // Must not re-trigger when HP stays <= 20%.
        world.Tick(500, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -500, PapulatusData.GroundY) });
        Assert.IsFalse(fight.SleepRouletteActive);
    }
}
