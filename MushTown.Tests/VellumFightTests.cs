using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class VellumFightTests
{
    private static string RepoAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string assets = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(assets) && File.Exists(Path.Combine(assets, "mob", "8930000.json")))
                return assets;
        }
        Assert.Inconclusive("exported Vellum assets not found above test output");
        return "";
    }

    private static (MobWorld world, VellumFight fight, Mob boss) CreateVellumWorld()
    {
        var world = new MobWorld(RepoAssetsDir());
        world.EnterMap(CraData.VellumMap);
        Assert.IsNotNull(world.JoinRoom(CraData.VellumMap, 1));
        var fight = world.StartVellumFight(CraData.VellumMap);
        var boss = world.FindMob(fight.BossUid)!;
        return (world, fight, boss);
    }

    [TestMethod]
    public void Reactor1058021_ClickAndStrikeSummon_AndLastDeathKeepsFight()
    {
        var w1 = new MobWorld(RepoAssetsDir());
        w1.EnterMap(CraData.VellumMap);
        var p = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -400, CraData.VellumGroundY) };
        w1.Tick(100, p);

        Assert.IsTrue(w1.TryClickReactor(CraData.VellumMap, CraData.VellumReactor));
        var f1 = w1.VellumFightOf(CraData.VellumMap);
        Assert.IsNotNull(f1);
        Assert.AreEqual(CraData.VellumMaxHp, w1.FindMob(f1!.BossUid)!.MaxHp);
        Assert.IsFalse(w1.TryClickReactor(CraData.VellumMap, CraData.VellumReactor));

        var room = w1.JoinRoom(CraData.VellumMap, 1)!;
        w1.SetDead(1, true);
        room.Deaths[1] = 0;
        w1.Tick(100, p);
        Assert.IsFalse(room.Ended);
        Assert.IsNotNull(w1.FindMob(f1.BossUid));
        Assert.IsFalse(w1.TryClickReactor(CraData.VellumMap, CraData.VellumReactor));
        w1.Tick(100, []);
        Assert.IsFalse(w1.HasRoomMap(CraData.VellumMap));

        // Strike near Reactor 1058021 also summons Vellum.
        var w2 = new MobWorld(RepoAssetsDir());
        w2.EnterMap(CraData.VellumMap);
        Assert.IsNotNull(w2.JoinRoom(CraData.VellumMap, 1));
        var build = new Build(1000, 1000, 1000, 0, 0, Level: 200);
        w2.Strike(CraData.VellumMap, CraData.VellumReactorX, CraData.VellumReactorY, true, new Random(1), build, attacker: 1);
        Assert.IsNotNull(w2.VellumFightOf(CraData.VellumMap));
    }

    [TestMethod]
    public void BurrowInvincible_AndStalactitesEvery5s()
    {
        var (world, fight, boss) = CreateVellumWorld();
        Assert.IsTrue(fight.Burrowed);
        Assert.IsTrue(boss.Invincible && boss.Untouchable, "burrowed Vellum must be invincible & untouchable");
        Assert.IsFalse(world.Lives.Any(m => m.Uid == boss.Uid), "burrowed Vellum must be excluded from attackable _targets");

        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -500, CraData.VellumGroundY) };
        world.Events.Take<HazardSpawnEvent>();
        world.Tick(CraData.VellumStoneIntervalMs, players);
        var stones = world.Events.Take<HazardSpawnEvent>().Where(e => e.ArtKey == "debuff_stone").ToList();
        Assert.IsTrue(stones.Count >= 2, "5s stalactites must spawn DropStone hazards");
        Assert.IsTrue(stones.All(s => s.Kind == Net.HazardDebuff && s.Status == (int)PlayerStatus.Stun));

        // Once emerged via attack, boss becomes targetable.
        world.StartVellumAttack(fight, boss, 0, players, new List<MobWorld.Move>());
        Assert.IsFalse(fight.Burrowed);
        Assert.IsFalse(boss.Invincible || boss.Untouchable, "emerged Vellum must be targetable");
        Assert.IsTrue(world.Lives.Any(m => m.Uid == boss.Uid), "emerged Vellum must appear in attackable _targets");
    }

    [TestMethod]
    public void FireballChain_FollowsWzAfterAttack_AndEndsWith200PctFinisher()
    {
        var (world, fight, boss) = CreateVellumWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -400, CraData.VellumGroundY) };
        var moves = new List<MobWorld.Move>();
        boss.X = -250;
        boss.FacingRight = false;

        world.StartVellumAttack(fight, boss, 1, players, moves);
        Assert.AreEqual(4, fight.NextChainIndex, "WZ attack index 1 chains to 4 (action 5)");
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "attack2"));

        world.StartVellumAttack(fight, boss, 4, players, moves);
        Assert.AreEqual(2, fight.NextChainIndex, "WZ attack index 4 chains to 2 (action 3)");

        world.StartVellumAttack(fight, boss, 2, players, moves);
        Assert.AreEqual(3, fight.NextChainIndex, "WZ attack index 2 chains to 3 (action 4)");

        world.StartVellumAttack(fight, boss, 3, players, moves);
        Assert.AreEqual(5, fight.NextChainIndex, "WZ attack index 3 chains to 5 (action 6 finisher)");

        // Finisher index 5 deals 200% + knockback.
        var closePlayer = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -300, CraData.VellumGroundY) };
        world.Events.Take<FixedHurtEvent>();
        world.StartVellumAttack(fight, boss, 5, closePlayer, moves);
        Assert.AreEqual(-1, fight.NextChainIndex);
        world.Tick(1_680, closePlayer);
        var hurts = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsTrue(hurts.Any(h => h.Pct == 200 && h.KnockDir != 0), "fireball finisher attack6 must deal 200% + knockback");
    }

    [TestMethod]
    public void PoisonSpray_WarnsSpawns4sPools_AndBindClearsWarningsAndTails()
    {
        var (world, fight, boss) = CreateVellumWorld();
        boss.Hp = CraData.VellumMaxHp * 55 / 100;
        boss.X = -200;
        boss.FacingRight = false;
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -200, CraData.VellumGroundY) };
        var moves = new List<MobWorld.Move>();

        // Trigger poison warning attack index 13 (action 14).
        world.Events.Take<AreaWarningEvent>();
        world.Events.Take<HazardSpawnEvent>();
        world.StartVellumAttack(fight, boss, 13, players, moves);
        var warns = world.Events.Take<AreaWarningEvent>().ToList();
        Assert.AreEqual(9, warns.Count, "WZ attack14 AttackCount=9 spawns 9 area warnings");
        Assert.IsTrue(warns.All(w => w.Action == "attack14"));
        Assert.IsTrue(fight.PendingTails.Count >= 2, "poison spray queues 2 tails");

        // Let pending tails spawn so we can verify bindRemoveMob=8930001.
        world.Tick(CraData.VellumTailSummonDelayMs + 50, players);
        Assert.IsTrue(fight.Tails.Count >= 2, "tails 8930001 must spawn");

        // Binding本体 immediately clears ALL tails (bindRemoveMob=8930001) AND cancels pending poison warnings (clearAreaWarningOnBind=1)!
        boss.Statuses.Add(MobStatusKind.Bind, 1, 10_000);
        world.Tick(100, players);
        Assert.AreEqual(0, fight.Tails.Count, "bindRemoveMob=8930001 must remove all live tails on bind");
        Assert.AreEqual(0, fight.PendingTails.Count, "bind must cancel pending tails");
        Assert.AreEqual(0, fight.PendingAttacks.Count(a => a.IsPoisonWarning), "clearAreaWarningOnBind must cancel pending poison warnings");
        Assert.AreEqual(-1, fight.NextChainIndex, "stopByBossBind must halt poison chain");

        // Unbound poison spray resolves into 4s vellum_poison ground hazards (8,000 dmg).
        var (w2, f2, b2) = CreateVellumWorld();
        b2.Hp = CraData.VellumMaxHp * 55 / 100;
        b2.X = -200;
        w2.Events.Take<HazardSpawnEvent>();
        w2.StartVellumAttack(f2, b2, 13, players, moves);
        w2.Tick(3_240, players);
        var pools = w2.Events.Take<HazardSpawnEvent>().Where(e => e.ArtKey == "vellum_poison").ToList();
        Assert.AreEqual(9, pools.Count, "poison spray must spawn 9 4s poison pools");
        Assert.IsTrue(pools.All(pl => pl.Kind == Net.HazardGround && pl.WarnMs == CraData.VellumPoisonDurationMs));
    }

    [TestMethod]
    public void DeepBreath_CornerTeleport_WarningFlag_Pull_SafeZone_AndLethalLaser()
    {
        var (world, fight, boss) = CreateVellumWorld();
        boss.Hp = CraData.VellumMaxHp * 35 / 100;
        fight.Burrowed = true;
        fight.BurrowLeftMs = 0;
        fight.DeepBreathCdMs = 0;
        fight.ActionBusyMs = 0;

        // Player at +400 is farthest from left corner -1710 -> Vellum teleports to -1710 facing right.
        var players = new List<(int id, int map, float x, float y)>
        {
            (1, CraData.VellumMap, -1400, CraData.VellumGroundY), // SAFE ZONE (|dx|=310 < 635)
            (2, CraData.VellumMap, 400, CraData.VellumGroundY),   // DANGER ZONE (|dx|=2110 >= 635)
        };
        world.Events.Take<BossStateEvent>();
        world.Tick(100, players);
        Assert.AreEqual(CraData.VellumLeftCornerX, boss.X, "must teleport to left corner -1710");
        Assert.IsTrue(boss.FacingRight, "left corner beam must face right");
        Assert.IsTrue(fight.DeepBreathWarn, "Deep Breath warning flag must be active");
        Assert.IsTrue(world.Events.Take<BossStateEvent>().Any(s => (s.BossFlags & CraData.VellumFlagDeepBreathWarn) != 0));

        // Verify symmetric safe zone math for both corners.
        Assert.IsTrue(MobWorld.InVellumBeamSafeZone(CraData.VellumLeftCornerX, CraData.VellumLeftCornerX + 400));
        Assert.IsFalse(MobWorld.InVellumBeamSafeZone(CraData.VellumLeftCornerX, CraData.VellumLeftCornerX + 700));
        Assert.IsTrue(MobWorld.InVellumBeamSafeZone(CraData.VellumRightCornerX, CraData.VellumRightCornerX - 400));
        Assert.IsFalse(MobWorld.InVellumBeamSafeZone(CraData.VellumRightCornerX, CraData.VellumRightCornerX - 700));

        // Trigger attack index 9 (beam fire + 186/6 pull).
        world.Events.Take<PlayerDebuffEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.StartVellumAttack(fight, boss, 9, players, new List<MobWorld.Move>());
        var pulls = world.Events.Take<PlayerDebuffEvent>().Where(d => d.Kind == Net.DebuffPull).ToList();
        Assert.AreEqual(2, pulls.Count, "both sides of mouth receive bidirectional DebuffPull");
        Assert.IsTrue(pulls.All(p => Math.Abs(p.TargetX - CraData.VellumMouthX(boss.X, boss.FacingRight)) < 0.01f));

        // Advance to laser hit resolution.
        world.Tick(800, players);
        var beamHits = world.Events.Take<FixedHurtEvent>().Where(h => h.FlatDamage == CraData.VellumDeepBreathDamage).ToList();
        Assert.AreEqual(1, beamHits.Count, "safe-zone player takes 0 beam damage; outside player takes 99,999,999");
        Assert.AreEqual(2, beamHits[0].Owner);

        // Finisher attack index 11 clears warning flag.
        world.StartVellumAttack(fight, boss, 11, players, new List<MobWorld.Move>());
        world.Tick(1_380, players);
        Assert.IsFalse(fight.DeepBreathWarn, "Deep Breath warning flag must clear after attack12");

        // Mid-deep-breath Bind immediately clears pending breath attacks and VellumFlagDeepBreathWarn.
        var (w2, f2, b2) = CreateVellumWorld();
        b2.Hp = CraData.VellumMaxHp * 35 / 100;
        f2.Burrowed = true;
        f2.BurrowLeftMs = 0;
        f2.DeepBreathCdMs = 0;
        f2.ActionBusyMs = 0;
        w2.Tick(100, players);
        Assert.IsTrue(f2.DeepBreathWarn, "Deep Breath warning must be active before bind");
        w2.Events.Take<BossStateEvent>();
        b2.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        w2.Tick(100, players);
        Assert.IsFalse(f2.DeepBreathWarn, "Bind during Deep Breath must clear DeepBreathWarn");
        Assert.AreEqual(0, f2.PendingAttacks.Count(a => a.IsDeepBreath), "Bind must cancel pending Deep Breath laser");
        Assert.IsTrue(w2.Events.Take<BossStateEvent>().Any(s => (s.BossFlags & CraData.VellumFlagDeepBreathWarn) == 0));
    }

    [TestMethod]
    public void Victory_CleansUpTailsHazards_AndMarksRoomEnded()
    {
        var (world, fight, boss) = CreateVellumWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -300, CraData.VellumGroundY) };
        world.StartVellumAttack(fight, boss, 0, players, new List<MobWorld.Move>());
        world.Tick(CraData.VellumTailSummonDelayMs + 50, players);
        world.SpawnHazard(CraData.VellumMap, Net.HazardGround, "vellum_poison", -300, CraData.VellumGroundY, warnMs: 4000);
        Assert.IsTrue(fight.Tails.Count >= 1);
        Assert.IsTrue(world.ActiveHazardCount(CraData.VellumMap) >= 1);

        var build = new Build(10_000_000_000L, 1000, 1000, 0, 0, Level: 200);
        boss.Hp = 1;
        boss.X = -300;
        boss.Y = CraData.VellumGroundY;
        world.Strike(CraData.VellumMap, -300, CraData.VellumGroundY, true, new Random(1), build, attacker: 1);

        Assert.IsNull(world.VellumFightOf(CraData.VellumMap));
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.VellumMap));
        Assert.IsTrue(world.JoinRoom(CraData.VellumMap, 1)!.Ended);
    }

    [TestMethod]
    public void KillingTail_ReturnsWithoutGraveOrDropKill()
    {
        var (world, fight, boss) = CreateVellumWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -300, CraData.VellumGroundY) };
        world.StartVellumAttack(fight, boss, 0, players, new List<MobWorld.Move>());
        world.Tick(CraData.VellumTailSummonDelayMs + 50, players);
        Assert.AreEqual(1, fight.Tails.Count);

        bool dropKillCalled = false;
        world.BonusDrops = (_, _) => { dropKillCalled = true; return new(); };

        var tail = world.FindMob(fight.Tails[0].Uid)!;
        // Advance tail attack1 past underground telegraph frames (0..24, 2430ms) to frame 25 where its hitbox exists.
        tail.Hp = 1;
        tail.X = -300;
        tail.Y = CraData.VellumGroundY;
        for (int i = 0; i < 25; i++) world.Tick(100, players);
        Assert.AreEqual(1, fight.Tails.Count, "tail must still be live at emerged frame 25");

        var build = new Build(10_000_000_000L, 1000, 1000, 0, 0, Level: 200);
        world.Strike(CraData.VellumMap, -300, CraData.VellumGroundY, true, new Random(1), build, attacker: 1);

        Assert.AreEqual(0, fight.Tails.Count, "killed tail must be removed from fight.Tails");
        Assert.IsFalse(dropKillCalled, "killing tail 8930001 must not fall through to DropKill");
        Assert.AreEqual(0, world.DropsOn(CraData.VellumMap).Count, "killing tail 8930001 must drop nothing");

        // Keep boss bound and tick well past MobWorld grave respawn window; no orphan tail may respawn.
        boss.Statuses.Add(MobStatusKind.Bind, 1, 600_000);
        world.Tick(600_000, players);
        Assert.IsFalse(world.MobsOn(CraData.VellumMap).Any(m => m.Mob == CraData.VellumTailMob), "no orphan tail Grave may respawn");
    }

    [TestMethod]
    public void DeepBreath_PullsBothSidesTowardMouth_Continuously()
    {
        var (world, fight, boss) = CreateVellumWorld();
        boss.X = CraData.VellumLeftCornerX;
        boss.FacingRight = true;
        float expectedMouthX = CraData.VellumMouthX(boss.X, boss.FacingRight);
        // One player in the safe zone left of the mouth, one player far right in the beam.
        var players = new List<(int id, int map, float x, float y)>
        {
            (1, CraData.VellumMap, expectedMouthX - 80f, CraData.VellumGroundY),
            (2, CraData.VellumMap, expectedMouthX + 900f, CraData.VellumGroundY),
        };
        world.Events.Take<PlayerDebuffEvent>();
        world.StartVellumAttack(fight, boss, 9, players, new List<MobWorld.Move>());
        var pulls = world.Events.Take<PlayerDebuffEvent>().Where(d => d.Kind == Net.DebuffPull).ToList();
        Assert.AreEqual(2, pulls.Count, "both left and right sides of the mouth must receive DebuffPull");
        Assert.IsTrue(pulls.All(d => d.Value == 1 && Math.Abs(d.TargetX - expectedMouthX) < 0.01f));

        // Periodic tick refreshes pull for both sides during the 4210ms loop.
        world.Tick(500, players);
        var refresh = world.Events.Take<PlayerDebuffEvent>().Where(d => d.Kind == Net.DebuffPull).ToList();
        Assert.IsTrue(refresh.Count >= 2, "deep breath must refresh pull periodically across the loop");
    }
}
