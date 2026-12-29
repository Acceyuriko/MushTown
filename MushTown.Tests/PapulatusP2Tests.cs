using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusP2Tests
{
    private static readonly Build Huge = new(
        Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000,
        CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100,
        Level: 250, Job: StatTables.FirePoisonMage);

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

    private static (MobWorld world, PapulatusFight fight, Mob boss) StartP2(TempAssets assets, bool withP1Residue = false)
    {
        var world = new MobWorld(assets.Dir);
        world.EnterMap(PapulatusData.BattleMap);
        world.JoinRoom(PapulatusData.BattleMap, 1);
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        world.Tick(PapulatusData.OrbRemoveAfterMs, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -400, PapulatusData.GroundY) });
        var fight = world.PapulatusFightOf(PapulatusData.BattleMap)!;
        fight.Rng = new Random(7);
        var p1 = world.Lives.Single(m => m.Uid == fight.Phase1Uid);
        if (withP1Residue)
        {
            world.CastPapulatusCracks(fight, p1);
            world.CastPapulatusCurse(fight, p1, new List<(int id, float x, float y)> { (1, -400, PapulatusData.GroundY) }, PapulatusData.CurseSeal);
            world.StartPapulatusRoulette(fight, p1);
            var star = world.Lives.Single(m => fight.IsRouletteMobUid(m.Uid) && m.X == -671);
            star.Hp = 1;
            world.Strike(fight.Map, star.X, star.Y, false, new Random(1), Huge, attacker: 1);
            Assert.IsTrue(fight.DarkstarDueMs.Any(t => t > 0));
            Assert.IsTrue(world.DropsOn(fight.Map).Any(d => PapulatusData.IsTimeTravelItem(d.Id)));
            p1.Untouchable = false; // simulate P1 dying while roulette/residue existed
            world.ActivatePapulatusLaserPair(fight, 1);
            fight.AlarmLeftMs = 19_000;
        }
        p1.Hp = 1;
        world.Strike(PapulatusData.BattleMap, p1.X, p1.Y, false, new Random(1), Huge, attacker: 1);
        var p2 = world.Lives.Single(m => m.Uid == fight.Phase2Uid);
        return (world, fight, p2);
    }

    [TestMethod]
    public void P1ToP2_InheritsMechanisms_AndClearsP1Residue()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, p2) = StartP2(assets, withP1Residue: true);

        Assert.AreEqual(2, fight.BossStage);
        Assert.AreEqual(PapulatusData.Phase2Mob, p2.MobId);
        Assert.AreEqual(1, fight.ActiveLaserPair, "active laser must persist across P1 -> P2");
        Assert.AreEqual(19_000, fight.AlarmLeftMs, "remaining alarm time must persist across P1 -> P2");
        Assert.AreEqual(0, fight.Cracks.Count);
        Assert.AreEqual(0, fight.CurseMobUids.Count);
        Assert.AreEqual(0, fight.CursePlayerMs.Count);
        Assert.AreEqual(0, fight.RouletteMobUids.Count);
        Assert.IsTrue(fight.DarkstarDueMs.All(t => t == 0));
        Assert.AreEqual(0, fight.RouletteCooldownMs);
        Assert.IsFalse(world.DropsOn(fight.Map).Any(d => PapulatusData.IsTimeTravelItem(d.Id)));
        Assert.IsFalse(fight.SleepRouletteActive);
        Assert.IsFalse(fight.PauseLaserAndAlarm);
    }

    [TestMethod]
    public void A1_ClockworkOrb_S1_Mirrors_And_S2_AbsorbHeals()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, p2) = StartP2(assets);

        // A1 clockwork orb damages player by 30% MaxHP on impact.
        world.Events.Take<HazardSpawnEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.CastPapulatusClockworkOrb(fight, p2, -160, PapulatusData.GroundY);
        Assert.IsTrue(world.Events.Take<HazardSpawnEvent>().Any(e => e.Kind == Net.HazardOrb && e.ArtKey == PapulatusData.ClockworkOrbArt));
        world.Tick(600, new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -160, PapulatusData.GroundY) });
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(e => e.Owner == 1 && e.Pct == PapulatusData.P2A1DamagePct));

        // S1 summons 4 mirror images (8500013); re-casting keeps cap at 4.
        Assert.AreEqual(4, world.CastPapulatusMirrors(fight, p2));
        Assert.AreEqual(4, fight.MirrorImageUids.Count);
        Assert.AreEqual(0, world.CastPapulatusMirrors(fight, p2));

        // Kill 1 mirror image manually -> 3 remain.
        var m0 = world.Lives.Single(m => m.Uid == fight.MirrorImageUids[0]);
        m0.Hp = 1;
        world.Strike(PapulatusData.BattleMap, m0.X, m0.Y, false, new Random(1), Huge, attacker: 1);
        Assert.AreEqual(3, fight.MirrorImageUids.Count);

        // S2 absorbs remaining 3 mirrors -> heals 3 * 5% = 15% MaxHP.
        p2.Hp = p2.MaxHp / 2;
        long before = p2.Hp;
        Assert.AreEqual(3, world.CastPapulatusAbsorb(fight, p2));
        Assert.AreEqual(0, fight.MirrorImageUids.Count);
        Assert.AreEqual(before + p2.MaxHp * (3 * PapulatusData.MirrorAbsorbHealPct) / 100L, p2.Hp);
    }

    [TestMethod]
    public void S4_Bomb_SuccessClearsWithoutPenalty_FailDeals80PctAndTeleports()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, p2) = StartP2(assets);
        var players = new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -300, PapulatusData.GroundY) };

        // Success branch: dealing >= 1% MaxHP within 5s clears bomb cleanly.
        world.CastPapulatusBomb(fight, p2);
        Assert.AreEqual(PapulatusData.BombDurationMs, fight.BombLeftMs);
        p2.Hp -= p2.MaxHp * PapulatusData.BombDamageThresholdPct / 100L;
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(200, players);
        Assert.AreEqual(0, fight.BombLeftMs);
        Assert.AreEqual(PapulatusData.BombResultSuccess, fight.BombResult);
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(e => e.Pct == PapulatusData.BombFailDamagePct));
        Assert.IsFalse(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Kind == Net.DebuffTeleport));

        // Fail branch: timer expires without threshold -> 80% FixedHurtEvent + random teleport to move00..05.
        world.CastPapulatusBomb(fight, p2);
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(PapulatusData.BombDurationMs, players);
        Assert.AreEqual(0, fight.BombLeftMs);
        Assert.AreEqual(PapulatusData.BombResultFail, fight.BombResult);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(e => e.Owner == 1 && e.Pct == PapulatusData.BombFailDamagePct));
        var tp = world.Events.Take<PlayerDebuffEvent>().Single(e => e.Kind == Net.DebuffTeleport && e.Owner == 1);
        Assert.IsTrue(PapulatusData.TeleportSpots.Any(s => Math.Abs(s.X - tp.TargetX) < 0.5f && s.Y == tp.Value));
    }

    [TestMethod]
    public void Phase2Kill_ClearsAllResidue_AndBroadcasts5mCountdown()
    {
        using var assets = CreatePapulatusAssets();
        var (world, fight, p2) = StartP2(assets);
        world.ActivatePapulatusLaserPair(fight, 0);
        fight.AlarmLeftMs = 15_000;
        fight.Cranes[0].HolderPlayerId = 1;
        world.CastPapulatusMirrors(fight, p2);
        world.CastPapulatusClockworkOrb(fight, p2, -100, PapulatusData.GroundY);
        world.CastPapulatusBomb(fight, p2);

        world.Events.Take<BossStateEvent>();
        p2.Hp = 1;
        world.Strike(PapulatusData.BattleMap, p2.X, p2.Y, false, new Random(1), Huge, attacker: 1);

        Assert.IsTrue(fight.Cleared);
        Assert.AreEqual(0, fight.Phase2Uid);
        Assert.AreEqual(-1, fight.ActiveLaserPair);
        Assert.AreEqual(0, fight.AlarmLeftMs);
        Assert.AreEqual(0, fight.BombLeftMs);
        Assert.AreEqual(0, fight.MirrorImageUids.Count);
        Assert.AreEqual(0, fight.Projectiles.Count);
        Assert.IsTrue(fight.Cranes.All(c => c.HolderPlayerId == -1 && c.OffsetY == 0f));

        var bs = world.Events.Take<BossStateEvent>().Last();
        Assert.AreEqual(PapulatusData.PostKillCountdownMs, bs.LeftMs);
        Assert.AreEqual(0, bs.MobId);
    }
}
