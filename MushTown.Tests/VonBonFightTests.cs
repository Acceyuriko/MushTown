using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class VonBonFightTests
{
    private static string RepoAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (File.Exists(Path.Combine(candidate, "mob", "8910000.json"))) return candidate;
        }
        Assert.Inconclusive("no exported assets/mob/8910000.json found");
        return "";
    }

    private static (MobWorld World, VonBonFight Fight) CreateVonBonWorld()
    {
        var world = new MobWorld(RepoAssetsDir());
        world.EnterMap(CraData.VonBonMap);
        world.EnterMap(CraData.VonBonRealmMap);
        Assert.IsNotNull(world.JoinRoom(CraData.VonBonMap, 1));
        Assert.IsNull(world.VonBonFightOf(CraData.VonBonMap), "Von Bon must wait for Reactor 1058017 trigger");
        Assert.IsTrue(world.TryTriggerVonBonReactor(CraData.VonBonMap, CraData.VonBonReactorX, CraData.VonBonReactorY));
        var fight = world.VonBonFightOf(CraData.VonBonMap);
        Assert.IsNotNull(fight);
        return (world, fight!);
    }

    [TestMethod]
    public void ReactorSummon_AndSharedRoomKeyWithRealm_AndTemporalCrackModifiesTimer()
    {
        var (world, fight) = CreateVonBonWorld();
        Assert.AreSame(fight, world.VonBonFightOf(CraData.VonBonRealmMap), "105200520 shares the same room fight as 105200510");
        Assert.IsTrue(world.IsBossBattleMap(CraData.VonBonRealmMap));
        Assert.AreEqual(CraData.VonBonTimeLimitMs, world.RoomLeftMs(CraData.VonBonMap));
        Assert.AreEqual(CraData.VonBonTimeLimitMs, world.RoomLeftMs(CraData.VonBonRealmMap));

        // Seed a -15s/s crack right under boss and tick 1s while boss stands inside.
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        fight.Cracks.Add(new VonBonFight.ActiveCrack { X = boss.X, LeftMs = 20_000, DeltaSecPerSec = -CraData.VonBonCrackDeltaSec });
        int before = world.RoomLeftMs(CraData.VonBonMap);
        world.Tick(1_000, new() { (1, CraData.VonBonMap, -400, CraData.VonBonGroundY) });
        Assert.AreEqual(before - 1_000 - CraData.VonBonCrackDeltaSec * 1_000, world.RoomLeftMs(CraData.VonBonMap));

        // Entering 105200520 keeps the room alive and applies isFixDec 20%/s drain.
        world.Events.Take<FixedHurtEvent>();
        world.Tick(1_000, new() { (1, CraData.VonBonRealmMap, -200, CraData.VonBonRealmGroundY) });
        Assert.IsNotNull(world.VonBonFightOf(CraData.VonBonMap), "entering Realm must not close the Von Bon room");
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Map == CraData.VonBonRealmMap && h.Pct == 20 && h.Owner == 1));
    }

    [TestMethod]
    public void GroundStomp_IsInvincibleAndDodgeableByJump()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Hp = 65_000_000_000L; // Phase 2 (<=71%)
        fight.ActionBusyMs = 0;
        fight.ShadowCdMs = 99_000;
        fight.CrackCdMs = 99_000;
        fight.StompCdMs = 0;

        // Player 1 stands on ground (hit), Player 2 jumps above ground (dodges).
        var players = new List<(int id, int map, float x, float y)>
        {
            (1, CraData.VonBonMap, boss.X - 200, CraData.VonBonGroundY),
            (2, CraData.VonBonMap, boss.X - 200, CraData.VonBonGroundY - 60),
        };
        world.Tick(100, players);
        Assert.IsTrue(boss.Invincible, "Von Bon must be invincible during Ground Stomp");
        Assert.IsTrue(fight.StompInvincibleLeftMs > 0);

        world.Events.Take<FixedHurtEvent>();
        world.Tick(CraData.VonBonStompAfterMs, players);
        var hurts = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsTrue(hurts.Any(h => h.Owner == 1 && h.Pct == 100), "grounded player must take 100% stomp");
        Assert.IsFalse(hurts.Any(h => h.Owner == 2), "jumping player must dodge stomp");
    }

    [TestMethod]
    public void SpaceTimeCollapse_SpawnsSoulInRealm_KillingSoulReturnsAndStunsBoss()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Hp = 35_000_000_000L; // Phase 3 (<=41%)
        fight.ActionBusyMs = 0;
        fight.CollapseCdMs = 0;

        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -400, CraData.VonBonGroundY) };
        world.Tick(100, players);
        Assert.IsTrue(fight.CollapseActive);
        Assert.IsTrue(fight.SoulUid > 0);
        Assert.IsTrue((fight.BossFlags & CraData.VonBonFlagCollapse) != 0);
        Assert.IsTrue(CraData.VonBonCollapsePortalIdx(fight.BossFlags) is >= 1 and <= 9);
        Assert.IsTrue(boss.Invincible);

        // Player enters Realm 105200520 and kills Soul 8910001 (800M HP).
        var realmPlayers = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonRealmMap, -200, CraData.VonBonRealmGroundY) };
        world.Tick(100, realmPlayers);
        var soul = world.Lives.First(m => m.Uid == fight.SoulUid);
        Assert.AreEqual(800_000_000L, soul.MaxHp);
        world.Events.Take<BossLeaveEvent>();
        soul.Hp = 1;
        world.Pipeline.Resolve(new[] { soul }, new HitPipeline.Attack { Build = new Build(1000, 1000, 1000, 0, 0, Level: 200), Rng = new Random(1), Attacker = 1, Map = CraData.VonBonRealmMap, Pct = 100 });

        Assert.IsFalse(fight.CollapseActive);
        Assert.AreEqual(CraData.VonBonFlagVulnerable, fight.BossFlags, "collapse flag clears and 5s vulnerable skillFail flag turns on");
        Assert.IsFalse(boss.Invincible);
        Assert.AreEqual(CraData.VonBonCollapseVulnerableMs, fight.VulnerableLeftMs);
        Assert.IsTrue(world.Events.Take<BossLeaveEvent>().Any(e => e.Map == CraData.VonBonRealmMap && e.TargetMap == CraData.VonBonMap));
    }

    [TestMethod]
    public void Phase4_TornadoFiveHit_FallingClocks_AndClearOnDeath()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Hp = 10_000_000_000L; // Phase 4 (<=11%)
        fight.ActionBusyMs = 0;
        fight.ClockDropCdMs = 50;

        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, boss.X - 150, CraData.VonBonGroundY) };
        world.Events.Take<MobActionEvent>();
        world.Tick(100, players);
        Assert.AreEqual(4, fight.Phase);
        Assert.IsNotNull(fight.ActiveTornado, "<=11% must enter 5-hit Wing Tornado");
        Assert.IsTrue(world.ActiveHazardCount(CraData.VonBonMap) >= 1, "Phase 4 must drop clocks 22/23/24");

        // Run through all 5 hits (attack4..8).
        int tornadoHits = 0;
        for (int i = 0; i < 10; i++)
        {
            world.Tick(300, players);
            tornadoHits += world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 50 && h.Status == PlayerStatus.Slow);
            if (fight.ActiveTornado == null) break;
        }
        Assert.AreEqual(5, tornadoHits, "Wing Tornado must deal all 5 hits with Slow");

        // Killing boss clears all lingering hazards (clearAtomOnDead=1).
        boss.Hp = 1;
        world.Pipeline.Resolve(new[] { boss }, new HitPipeline.Attack { Build = new Build(1000, 1000, 1000, 0, 0, Level: 200), Rng = new Random(2), Attacker = 1, Map = CraData.VonBonMap, Pct = 100 });
        Assert.IsTrue(fight.Cleared);
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.VonBonMap), "clearAtomOnDead must remove clocks on death");
    }

    [TestMethod]
    public void Teleports_170_11_And_170_14_And_CollapseClearsOrbsAndShadows()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);

        // 170/11 (Phase 1-3, 6s CD, skill3 + skillForbid 1200ms) when player is > 180px away.
        fight.ActionBusyMs = 0;
        fight.CrackCdMs = 99_000;
        fight.BallCdMs = 99_000;
        fight.TeleportCdMs = 0;
        float startX = boss.X;
        var far = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, startX + 400, CraData.VonBonGroundY) };
        world.Events.Take<MobActionEvent>();
        world.Tick(100, far);
        Assert.AreNotEqual(startX, boss.X, "170/11 must teleport boss toward distant player");
        Assert.AreEqual(CraData.VonBonTeleportCdMs, fight.TeleportCdMs);
        Assert.AreEqual(1_200, fight.ActionBusyMs);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "skill3"));

        // Seed stale orb + shadow + pending attack, then trigger Space-Time Collapse -> all must clear with HazardClearEvent.
        fight.Orbs.Add(new VonBonFight.ActiveOrb { HazardUid = 777, X = 0, Y = 400, Dir = -1, LeftMs = 5_000 });
        fight.Shadows.Add(new VonBonFight.ShadowMark { HazardUid = 778, PlayerId = 1, MarkX = 0, LeftMs = 5_000 });
        fight.PendingAttacks.Add(new VonBonFight.PendingAttack { MobUid = boss.Uid, AttackIndex = 0, DelayMs = 500, X = 0, Y = 455 });
        fight.Cracks.Add(new VonBonFight.ActiveCrack { HazardUid = 779, X = 900, LeftMs = 500, DeltaSecPerSec = 15 });
        boss.Hp = 35_000_000_000L; // Phase 3
        fight.ActionBusyMs = 0;
        fight.CollapseCdMs = 0;
        world.Events.Take<HazardClearEvent>();
        world.Tick(100, far);
        Assert.IsTrue(fight.CollapseActive);
        Assert.AreEqual(0, fight.Orbs.Count, "collapse must clear stale orbs");
        Assert.AreEqual(0, fight.Shadows.Count, "collapse must clear stale shadows");
        Assert.AreEqual(0, fight.PendingAttacks.Count, "collapse must clear pending attacks");
        var clears = world.Events.Take<HazardClearEvent>().Select(c => c.Uid).ToList();
        CollectionAssert.Contains(clears, 777);
        CollectionAssert.Contains(clears, 778);

        // Cracks continue ticking down during collapse and expire cleanly instead of freezing.
        world.Tick(600, far);
        Assert.AreEqual(0, fight.Cracks.Count, "cracks must expire even while CollapseActive");

        // Phase 4 170/14 (10s CD, skill6 + skillForbid 1200ms).
        fight.CollapseActive = false;
        boss.Invincible = false;
        boss.Untouchable = false;
        boss.Hp = 9_000_000_000L;
        fight.ActionBusyMs = 0;
        fight.TeleportCdMs = 0;
        world.Events.Take<MobActionEvent>();
        world.Tick(100, far);
        Assert.AreEqual(CraData.VonBonP4TeleportCdMs, fight.TeleportCdMs);
        Assert.AreEqual(1_200, fight.ActionBusyMs);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "skill6"));
    }

    [TestMethod]
    public void SoulKillWithoutPriorTick_And_StartPreservesBossReady_And_CollapseTimeout_And_Attack1AndOrbDodge()
    {
        // P1-3: RequireBossReady=true + room.Started=true must NOT be reset when Reactor summons Von Bon.
        var readyWorld = new MobWorld(RepoAssetsDir()) { RequireBossReady = true };
        readyWorld.EnterMap(CraData.VonBonMap);
        readyWorld.EnterMap(CraData.VonBonRealmMap);
        var room = readyWorld.JoinRoom(CraData.VonBonMap, 1)!;
        readyWorld.MarkBossReady(CraData.VonBonMap, 1);
        readyWorld.Tick(100, new() { (1, CraData.VonBonMap, CraData.VonBonReactorX, CraData.VonBonReactorY) });
        Assert.IsTrue(room.Started);
        var readyFight = readyWorld.StartVonBonFight(CraData.VonBonMap);
        Assert.IsTrue(room.Started, "StartVonBonFight must preserve already-completed BossReady handshake");

        // P1-2: Killing soul 8910001 right after entering 105200520 (no Tick yet) still emits BossLeaveEvent(105200520 -> 105200510).
        var boss = readyWorld.Lives.First(m => m.Uid == readyFight.BossUid);
        boss.Hp = 35_000_000_000L;
        readyFight.ActionBusyMs = 0;
        readyFight.CollapseCdMs = 0;
        readyFight.TeleportCdMs = 99_000;
        readyWorld.Tick(100, new() { (1, CraData.VonBonMap, -300, CraData.VonBonGroundY) });
        Assert.IsTrue(readyFight.CollapseActive);
        readyWorld.Players.SetPos(1, CraData.VonBonRealmMap, -100, CraData.VonBonRealmGroundY, true);
        readyWorld.Players.SetPos(2, CraData.VonBonMap, -300, CraData.VonBonGroundY, true);
        readyWorld.Events.Take<BossLeaveEvent>();
        var soul = readyWorld.Lives.First(m => m.Uid == readyFight.SoulUid);
        soul.Hp = 1;
        readyWorld.Pipeline.Resolve(new[] { soul }, new HitPipeline.Attack { Build = new Build(1000, 1000, 1000, 0, 0, Level: 200), Rng = new Random(9), Attacker = 1, Map = CraData.VonBonRealmMap, Pct = 100 });
        var leaves = readyWorld.Events.Take<BossLeaveEvent>().ToList();
        Assert.IsTrue(leaves.Any(e => e.Map == CraData.VonBonRealmMap && e.TargetMap == CraData.VonBonMap && e.Owner == 1), "realm killer must be sent back without needing a prior Tick");
        Assert.IsFalse(leaves.Any(e => e.Owner == 2), "player on main arena must not receive realm leave event");

        // P2-6a: Collapse timeout wipes everyone (100% ignoreInvincible).
        var (world, fight) = CreateVonBonWorld();
        var b2 = world.Lives.First(m => m.Uid == fight.BossUid);
        b2.Hp = 35_000_000_000L;
        fight.ActionBusyMs = 0;
        fight.CollapseCdMs = 0;
        var pArena = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -300, CraData.VonBonGroundY) };
        world.Tick(100, pArena);
        Assert.IsTrue(fight.CollapseActive);
        world.Events.Take<FixedHurtEvent>();
        world.Tick(CraData.VonBonCollapseDurationMs, pArena);
        Assert.IsFalse(fight.CollapseActive);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.Pct == 100 && h.IgnoreInvincible));

        // P2-6b: attack1 (150% + Stun 3s) and energy orb (standing hit, prone/jump dodge).
        fight.ActionBusyMs = 0;
        fight.CrackCdMs = 99_000;
        fight.ShadowCdMs = 99_000;
        fight.StompCdMs = 99_000;
        fight.BallCdMs = 99_000;
        fight.CollapseCdMs = 99_000;
        fight.TeleportCdMs = 99_000;
        fight.SwingCdMs = 0;
        var close = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, b2.X - 80, CraData.VonBonGroundY) };
        world.Tick(100, close);
        world.Events.Take<FixedHurtEvent>();
        world.Tick(CraData.VonBonSwingAfterMs, close);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.Pct == 150 && h.Status == PlayerStatus.Stun));

        // Orb dodge (prone & jump dodge, standing takes 100%).
        world.Players.SetProne(2, true);
        fight.Orbs.Add(new VonBonFight.ActiveOrb { HazardUid = 900, X = 0, Y = CraData.VonBonGroundY - 50, Dir = -1, LeftMs = 4_000 });
        world.Events.Take<FixedHurtEvent>();
        world.Tick(100, new()
        {
            (1, CraData.VonBonMap, -25, CraData.VonBonGroundY),       // standing -> hit
            (2, CraData.VonBonMap, -25, CraData.VonBonGroundY),       // prone -> dodge
            (3, CraData.VonBonMap, -25, CraData.VonBonGroundY - 100), // jumping -> dodge
        });
        var orbHits = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsTrue(orbHits.Any(h => h.Owner == 1 && h.Pct == 100));
        Assert.IsFalse(orbHits.Any(h => h.Owner == 2));
        Assert.IsFalse(orbHits.Any(h => h.Owner == 3));
    }

    [TestMethod]
    public void ChaseUsesVonBonGroundAndBounds_And_Attack2OrbRoundTripsNet_And_ReactorClickStartsOnce()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);

        // Req 1: Player on left half (x=-800) -> boss chases with Y=455 (NOT Pierre 551) and crosses past -402.
        fight.ActionBusyMs = 0;
        fight.CrackCdMs = 99_000;
        fight.BallCdMs = 99_000;
        fight.TeleportCdMs = 99_000;
        fight.SwingCdMs = 99_000;
        var leftPlayer = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -800f, CraData.VonBonGroundY) };
        for (int i = 0; i < 30; i++) world.Tick(100, leftPlayer);
        Assert.AreEqual(CraData.VonBonGroundY, boss.Y, "Von Bon must stay on ground Y=455, not sink to Pierre Y=551");
        Assert.IsTrue(boss.X < -402f, $"Von Bon must chase into left half past -402, got {boss.X}");

        // Req 3: TickVonBon attack2 -> Net.Frame -> NetReader decode produces HazardSpawnEvent(HazardOrb, "vonbon_ball").
        fight.ActionBusyMs = 0;
        fight.BallCdMs = 0;
        world.Events.Take<HazardSpawnEvent>();
        world.Tick(100, leftPlayer);
        world.Tick(CraData.VonBonBallAfterMs, leftPlayer);
        var orbEv = world.Events.Take<HazardSpawnEvent>().FirstOrDefault(e => e.Kind == Net.HazardOrb && e.ArtKey == "vonbon_ball");
        Assert.AreEqual("vonbon_ball", orbEv.ArtKey, "attack2 must raise HazardSpawnEvent(vonbon_ball)");
        byte[] wire = Net.Frame(orbEv);
        byte[] payload = new NetReader().Feed(wire, wire.Length).Single();
        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var br = new BinaryReader(ms);
        Assert.AreEqual(orbEv, HazardSpawnEvent.Decode(br));

        // Req 4: Net.ReactorClick starts Von Bon fight once and rejects repeat click.
        using var assets = new TempAssets();
        assets.AddMap(CraData.VonBonMap);
        using var server = new GameServer(_ => { }, RepoAssetsDir(), 0);
        server.Start();
        using var c = new NetClient(_ => { });
        c.Connect("127.0.0.1", server.Port);
        var end = Environment.TickCount64 + 3000;
        while (Environment.TickCount64 < end && c.PlayerId == 0) Thread.Sleep(15);
        Assert.IsTrue(c.PlayerId > 0);
        c.SendState(CraData.VonBonMap, -200, CraData.VonBonGroundY, Net.ActStand, 0, false);
        end = Environment.TickCount64 + 3000;
        while (Environment.TickCount64 < end)
        {
            var w = (MobWorld)typeof(GameServer).GetMethod("WorldOf", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(server, new object[] { c.PlayerId })!;
            if (w.HasRoomMap(CraData.VonBonMap)) break;
            Thread.Sleep(15);
        }
        c.SendReactorClick(CraData.VonBonReactor);
        end = Environment.TickCount64 + 3000;
        MobWorld? room = null;
        while (Environment.TickCount64 < end)
        {
            room = (MobWorld)typeof(GameServer).GetMethod("WorldOf", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(server, new object[] { c.PlayerId })!;
            if (room.VonBonFightOf(CraData.VonBonMap) != null) break;
            Thread.Sleep(15);
        }
        Assert.IsNotNull(room?.VonBonFightOf(CraData.VonBonMap), "Net.ReactorClick must start Von Bon fight");
        Assert.IsFalse(room!.TryClickReactor(CraData.VonBonMap, CraData.VonBonReactor), "repeat click after fight started must return false");
    }

    [TestMethod]
    public void VonBon_AndSoul_RespectBind_AndLastDeathKeepsFight()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        fight.ActionBusyMs = 0;
        fight.BallCdMs = 0;
        fight.CrackCdMs = 0;
        fight.TeleportCdMs = 0;
        fight.SwingCdMs = 0;
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        float startX = boss.X;
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -700f, CraData.VonBonGroundY) };
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();
        var tick = world.Tick(500, players);
        Assert.AreEqual(startX, boss.X, "Bound Von Bon must not move");
        Assert.AreEqual(0, tick.Moves.Count(m => m.Uid == boss.Uid), "Bound Von Bon emits no move");
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count(), "Bound Von Bon starts no action");
        Assert.AreEqual(0, world.Events.Take<HazardSpawnEvent>().Count(), "Bound Von Bon spawns no hazard");

        // Realm soul respects Bind.
        boss.Statuses.Step(5_000);
        boss.Hp = 40_000_000_000L; // <=41% triggers collapse + soul
        fight.CollapseCdMs = 0;
        world.Tick(100, players);
        Assert.IsTrue(fight.CollapseActive);
        var soul = world.Lives.First(m => m.Uid == fight.SoulUid);
        soul.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        float soulX = soul.X;
        var realmPlayers = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonRealmMap, -500f, CraData.VonBonRealmGroundY) };
        world.Events.Take<MobActionEvent>();
        world.Tick(500, realmPlayers);
        Assert.AreEqual(soulX, soul.X, "Bound Von Bon soul must not move");
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count(), "Bound Von Bon soul must not swing");

        var room = world.JoinRoom(CraData.VonBonMap, 1)!;
        world.SetDead(1, true);
        room.Deaths[1] = 0;
        soul.Statuses.Step(5_000);
        fight.SoulSwingWindupMs = 700;
        world.Tick(100, realmPlayers);
        Assert.AreEqual(600, fight.SoulSwingWindupMs);
        world.Tick(600, realmPlayers);
        Assert.AreEqual(0, fight.SoulSwingWindupMs);
        Assert.AreEqual(soulX, soul.X);
        Assert.IsFalse(room.Ended);
        Assert.IsNotNull(world.FindMob(fight.BossUid));
        Assert.IsFalse(world.TryClickReactor(CraData.VonBonMap, CraData.VonBonReactor));
        Assert.IsFalse(world.TryTriggerVonBonReactor(CraData.VonBonMap, CraData.VonBonReactorX, CraData.VonBonReactorY));
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(CraData.VonBonMap));
    }

    [TestMethod]
    public void CollapseOpensSingleRandomPortal_And_P4SpawnsDenseClockWaves()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -400f, CraData.VonBonGroundY) };

        // Collapse encodes exactly ONE open portal (1..9) in BossFlags bits 1..4.
        boss.Hp = 40_000_000_000L;
        fight.ActionBusyMs = 0;
        fight.CollapseCdMs = 0;
        world.Tick(100, players);
        Assert.IsTrue(fight.CollapseActive);
        int idx = CraData.VonBonCollapsePortalIdx(fight.BossFlags);
        Assert.IsTrue(idx is >= 1 and <= 9, $"expected single portal idx 1..9, got {idx}");
        int openCount = Enumerable.Range(1, 9).Count(i => CraData.IsVonBonPortalOpen($"Pt0{i}", fight.BossFlags));
        Assert.AreEqual(1, openCount, "Space-Time Collapse must open exactly ONE portal");

        // Phase 4 clock interval <= 1000ms and each wave spawns 2..3 clocks.
        Assert.IsTrue(CraData.VonBonClockIntervalMs <= 1_000);
        var (w2, f2) = CreateVonBonWorld();
        var b2 = w2.Lives.First(m => m.Uid == f2.BossUid);
        b2.Hp = 9_000_000_000L; // 9% -> Phase 4
        f2.CollapseActive = false;
        f2.ActionBusyMs = 0;
        f2.ClockDropCdMs = 0;
        w2.Events.Take<HazardSpawnEvent>();
        w2.Tick(100, players);
        var clocks = w2.Events.Take<HazardSpawnEvent>().Where(e => e.Kind == Net.HazardAtom).ToList();
        Assert.IsTrue(clocks.Count is >= CraData.VonBonClockWaveMin and <= CraData.VonBonClockWaveMax, $"expected 2..3 clocks per wave, got {clocks.Count}");
    }

    [TestMethod]
    public void Collapse_WithoutPreEnteringRealm_SpawnsSoul8910001_AndKillStunsBoss()
    {
        string assets = RepoAssetsDir();
        var world = new MobWorld(assets);
        world.EnterMap(CraData.VonBonMap);
        // Deliberately DO NOT call world.EnterMap(CraData.VonBonRealmMap)!
        world.JoinRoom(CraData.VonBonMap, 1);
        var fight = world.StartVonBonFight(CraData.VonBonMap);
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Hp = 35_000_000_000L;
        fight.ActionBusyMs = 0;
        fight.CollapseCdMs = 0;

        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -300f, CraData.VonBonGroundY) };
        world.Tick(100, players);
        Assert.IsTrue(fight.CollapseActive);
        Assert.IsTrue(fight.SoulUid > 0, "collapse must spawn 8910001 even when realm map was never entered");
        Assert.IsTrue(world.MobsOn(CraData.VonBonRealmMap).Any(m => m.Mob == CraData.VonBonSoulMob));

        var soul = world.FindMob(fight.SoulUid)!;
        soul.Hp = 1;
        var realmPlayers = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonRealmMap, soul.X, CraData.VonBonRealmGroundY) };
        world.Events.Take<BossLeaveEvent>();
        world.Strike(CraData.VonBonRealmMap, soul.X, soul.Y, true, new Random(1), Progression.Beginner with { Level = 200, WeaponAtk = 10_000 }, attacker: 1);
        Assert.IsFalse(fight.CollapseActive);
        Assert.IsTrue(fight.VulnerableLeftMs > 0);
        Assert.IsTrue(world.Events.Take<BossLeaveEvent>().Any(e => e.Map == CraData.VonBonRealmMap && e.TargetMap == CraData.VonBonMap));
    }

    [TestMethod]
    public void Soul_Has2sEntryBuffer_700msAttackWindup_AndFixDecSkipsInvincible()
    {
        var (world, fight) = CreateVonBonWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Hp = 35_000_000_000L;
        fight.ActionBusyMs = 0;
        fight.CollapseCdMs = 0;
        world.Tick(100, new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -300f, CraData.VonBonGroundY) });
        Assert.IsTrue(fight.CollapseActive);
        var soul = world.FindMob(fight.SoulUid)!;
        var nextToSoul = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonRealmMap, soul.X + 40f, CraData.VonBonRealmGroundY) };

        // First entry sets 2s grace buffer: NO attack or damage in first 1500ms.
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<MobActionEvent>();
        world.Tick(500, nextToSoul);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count(e => e.Uid == soul.Uid && e.Action == "attack1"));
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 150));

        // After full 2s buffer expires, soul starts attack1 with 700ms windup (NO immediate 0ms damage!).
        world.Tick(2_100, nextToSoul);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(e => e.Uid == soul.Uid && e.Action == "attack1"));
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 150), "soul attack1 must wind up before dealing damage");
        Assert.IsTrue(fight.SoulSwingWindupMs > 0);

        // After 700ms windup completes, damage + seal land.
        world.Tick(700, nextToSoul);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == 150 && h.Owner == 1));

        // Invincible player (post-revive) must NOT take periodic isFixDec 20% drain.
        world.Players.SetInvincible(1, true);
        world.Events.Take<FixedHurtEvent>();
        world.Tick(1_500, nextToSoul);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 20), "invincible player must skip TickFixDec drain");
    }
}
