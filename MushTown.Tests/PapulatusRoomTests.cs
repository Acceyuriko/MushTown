using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusRoomTests
{
    private static TempAssets CreatePapulatusAssets()
    {
        var assets = new TempAssets();
        string fhJson = """[{"X1":-999,"Y1":179,"X2":1106,"Y2":179,"Layer":4}]""";
        assets.AddMap(PapulatusData.LobbyMap, fhJson: fhJson);
        assets.AddMap(PapulatusData.BattleMap, fhJson: fhJson, bossMobId: PapulatusData.Phase1Mob);
        // Inject Reactor 2201004 directly into battle map JSON.
        string mapPath = Path.Combine(assets.Dir, "maps", $"{PapulatusData.BattleMap}.json");
        var map = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(mapPath))!;
        map.Info.ConsumeItemCoolTime = PapulatusData.ConsumeItemCoolTimeSec;
        map.Info.ReviveCurFieldOfNoTransfer = true;
        map.Info.ReviveX = PapulatusData.ReviveX;
        map.Info.ReviveY = PapulatusData.ReviveY;
        map.Info.ReviveNotDamagedMs = PapulatusData.ReviveInvincibleMs;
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
        return assets;
    }

    private static Build HugeBuild() => new(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);

    [TestMethod]
    public void Constants_MatchChaosPapulatusSpec_AndExcludeSoulShard()
    {
        Assert.AreEqual(22, PapulatusData.Family);
        Assert.AreEqual(3, PapulatusData.ChaosDifficulty);
        Assert.AreEqual(220080000, PapulatusData.LobbyMap);
        Assert.AreEqual(220080300, PapulatusData.BattleMap);
        Assert.AreEqual(20 * 60 * 1000, PapulatusData.TimeLimitMs);
        Assert.AreEqual(5, PapulatusData.MaxDeaths);
        Assert.AreEqual(5, PapulatusData.ConsumeItemCoolTimeSec);
        Assert.AreEqual(539_925L, PapulatusData.OrbMaxHp);
        Assert.AreEqual(259_686_000_000L, PapulatusData.Phase1MaxHp);
        Assert.AreEqual(86_562_000_000L, PapulatusData.Phase2MaxHp);
        CollectionAssert.DoesNotContain(PapulatusData.ConsumeItemIds, 2437478);
        CollectionAssert.DoesNotContain(PapulatusData.EtcItemIds, 2437478);
        CollectionAssert.DoesNotContain(PapulatusData.EquipIds, 2437478);
    }

    [TestMethod]
    public void Reactor2201004_BoxCheck_TimeoutAndKillSpawnExactlyOnePhase1()
    {
        using var assets = CreatePapulatusAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(PapulatusData.BattleMap);
        var room = world.JoinRoom(PapulatusData.BattleMap, 1)!;
        Assert.AreEqual(PapulatusData.TimeLimitMs, room.LeftMs);
        Assert.AreEqual(PapulatusData.MaxDeaths, room.Deaths[1]);
        Assert.AreEqual(0, world.MobsOn(PapulatusData.BattleMap).Count, "no boss spawns before Reactor 2201004 triggers");

        // Outside box or wrong item/tab -> refused.
        Assert.IsFalse(world.TryAltarSacrifice(PapulatusData.BattleMap, 0, PapulatusData.GroundY, "etc", PapulatusData.CrackedPieceItemId, 1));
        Assert.IsFalse(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "use", PapulatusData.CrackedPieceItemId, 1));
        Assert.IsFalse(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", 4031176, 1));
        Assert.AreEqual(0, world.MobsOn(PapulatusData.BattleMap).Count);

        // Inside box (281 + [-9..71] = [272..352], 59 + [-114..-39] = [-55..20]) -> spawns 8500020 orb.
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        Assert.IsFalse(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1), "second drop must not re-trigger");
        Assert.AreEqual(PapulatusData.OrbMob, world.MobsOn(PapulatusData.BattleMap).Single().Mob);

        // SummonBossBody must be a no-op for Papulatus (reactor already spawned the orb).
        Assert.IsNull(world.SummonBossBody(PapulatusData.BattleMap));

        // 6s expiry spawns exactly one 8500021.
        world.Tick(PapulatusData.OrbRemoveAfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, 0, PapulatusData.GroundY) });
        Assert.AreEqual(PapulatusData.Phase1Mob, world.MobsOn(PapulatusData.BattleMap).Single().Mob);
        Assert.AreEqual(1, world.MobsOn(PapulatusData.BattleMap).Count(m => m.Mob == PapulatusData.Phase1Mob));

        // Kill branch in a fresh room: killing 8500020 AND ticking past 6s still yields exactly one 8500021.
        using var assets2 = CreatePapulatusAssets();
        var world2 = new MobWorld(assets2.Dir);
        world2.EnterMap(PapulatusData.BattleMap);
        world2.JoinRoom(PapulatusData.BattleMap, 1);
        Assert.IsTrue(world2.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        var orb = world2.MobsOn(PapulatusData.BattleMap).Single(m => m.Mob == PapulatusData.OrbMob);
        world2.Strike(PapulatusData.BattleMap, orb.X, orb.Y, false, new Random(1), HugeBuild(), attacker: 1);
        world2.Tick(PapulatusData.OrbRemoveAfterMs + 1000, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, 0, PapulatusData.GroundY) });
        Assert.AreEqual(1, world2.MobsOn(PapulatusData.BattleMap).Count(m => m.Mob == PapulatusData.Phase1Mob));
    }

    [TestMethod]
    public void OrbKilledDuringReadyWait_CranesAndLaserStayStillUntilReady()
    {
        using var assets = CreatePapulatusAssets();
        const int map = PapulatusData.BattleMap;
        var world = new MobWorld(assets.Dir) { RequireBossReady = true };
        world.EnterMap(map);
        world.JoinRoom(map, 1);
        Assert.IsTrue(world.TryAltarSacrifice(map, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        var orb = world.MobsOn(map).Single();
        world.Strike(map, orb.X, orb.Y, false, new Random(1), HugeBuild(), attacker: 1);
        var fight = world.PapulatusFightOf(map)!;
        Assert.IsTrue(fight.Phase1Started);
        world.ActivatePapulatusLaserPair(fight, 2);
        int left = fight.LaserTimeLeftMs;
        world.Tick(100, [(1, map, 0, 179)]);
        Assert.AreEqual(0, fight.Cranes[0].PhaseMs);
        Assert.AreEqual(left, fight.LaserTimeLeftMs);
        world.MarkBossReady(map, 1);
        world.Tick(100, [(1, map, 0, 179)]);
        Assert.AreEqual(100, fight.Cranes[0].PhaseMs);
        Assert.IsTrue(fight.LaserTimeLeftMs < left);
    }

    [TestMethod]
    public void Phase1ToPhase2_AndPhase2KillSets5MinCountdownAndEnded()
    {
        using var assets = CreatePapulatusAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(PapulatusData.BattleMap);
        var room = world.JoinRoom(PapulatusData.BattleMap, 1)!;
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        world.Tick(PapulatusData.OrbRemoveAfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, 0, PapulatusData.GroundY) });

        var p1 = world.MobsOn(PapulatusData.BattleMap).Single(m => m.Mob == PapulatusData.Phase1Mob);
        var liveP1 = world.Lives.Single(m => m.Uid == p1.Uid);
        liveP1.Hp = 1;
        world.Strike(PapulatusData.BattleMap, p1.X, p1.Y, false, new Random(2), HugeBuild(), attacker: 1);

        var p2 = world.MobsOn(PapulatusData.BattleMap).Single(m => m.Mob == PapulatusData.Phase2Mob);
        Assert.AreEqual(PapulatusData.Phase2MaxHp, p2.MaxHp);

        var liveP2 = world.Lives.Single(m => m.Uid == p2.Uid);
        liveP2.Hp = 1;
        world.Strike(PapulatusData.BattleMap, p2.X, p2.Y, false, new Random(3), HugeBuild(), attacker: 1);

        Assert.IsTrue(room.Ended);
        Assert.AreEqual(PapulatusData.PostKillCountdownMs, room.LeftMs);
        Assert.IsTrue(world.PapulatusFightOf(PapulatusData.BattleMap)!.Cleared);
    }
}
