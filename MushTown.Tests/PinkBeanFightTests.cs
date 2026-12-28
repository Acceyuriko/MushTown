using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PinkBeanFightTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return Path.Combine(d.FullName, "assets");
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static (MobWorld World, PinkBeanFight Fight, BossRoomState Room) NewFight(int seed = 42)
    {
        var world = new MobWorld(AssetsDir());
        world.EnterMap(PinkBeanData.BattleMap);
        var room = world.JoinRoom(PinkBeanData.BattleMap, 1)!;
        var fight = world.PinkBeanFightOf(PinkBeanData.BattleMap)!;
        Assert.IsNotNull(fight);
        fight.Rng = new Random(seed);
        return (world, fight, room);
    }

    private static void KillMob(MobWorld world, int mobUid, int attacker = 1)
    {
        var m = world.FindMob(mobUid)!;
        Assert.IsNotNull(m);
        m.Hp = 1;
        var b = m.AimBounds ?? (m.X - 20, m.Y - 60, m.X + 20, m.Y);
        float strikeX = (b.Left + b.Right) / 2f - 20f;
        float strikeY = b.Bottom - 20f;
        var hits = world.Strike(PinkBeanData.BattleMap, strikeX, strikeY, true, new Random(1), Progression.Beginner, attacker: attacker);
        Assert.IsTrue(hits.Any(h => h.Uid == mobUid && h.HpLeft == 0), $"expected Strike at ({strikeX:F0},{strikeY:F0}) to kill mob {m.MobId} (uid={mobUid}, bounds={b})");
    }

    [TestMethod]
    public void CoLocatedStatues_HaveDistinctFrameHitboxes_ThroneInvincible_AndBurySkipsGraveAndDrops()
    {
        var (world, fight, _) = NewFight();
        var throne = world.FindMob(fight.ThroneUid)!;
        Assert.IsTrue(throne.Invincible);
        Assert.IsTrue(throne.Untouchable);

        // Total HP across all 5 terminal statues matches 130.2B.
        long totalHp = fight.StatueUids.Values.Sum(uid => world.FindMob(uid)!.MaxHp);
        Assert.AreEqual(PinkBeanData.StatueTotalHp, totalHp);

        // Each statue lives at (5, -46) yet owns its own non-overlapping frame Box.
        var solomon = world.FindMob(fight.StatueUids[PinkBeanData.SolomonMob])!;
        var rex = world.FindMob(fight.StatueUids[PinkBeanData.RexMob])!;
        var ariel = world.FindMob(fight.StatueUids[PinkBeanData.ArielMob])!;
        Assert.AreEqual(PinkBeanData.StatueSpawnX, (int)solomon.X);
        Assert.AreEqual(PinkBeanData.StatueSpawnY, (int)solomon.Y);
        Assert.AreEqual(solomon.X, rex.X);
        Assert.IsTrue(solomon.Overlaps(-700, -300, -650, -200), "Solomon box on far left");
        Assert.IsFalse(rex.Overlaps(-700, -300, -650, -200), "Rex must NOT share Solomon hitbox");
        Assert.IsTrue(rex.Overlaps(650, -300, 720, -200), "Rex box on far right");
        Assert.IsTrue(ariel.Overlaps(-20, -400, 20, -350), "Ariel box high center");
        Assert.IsFalse(ariel.Overlaps(-20, -100, 20, -40), "Ariel must NOT be hit at floor level");

        // Kill all 5 statues via real hit path: no graves, no drops, StatuesCleared flips on the last one.
        foreach (int sid in PinkBeanData.StatueIds)
        {
            Assert.IsFalse(fight.StatuesCleared);
            KillMob(world, fight.StatueUids[sid]);
        }
        Assert.IsTrue(fight.StatuesCleared, "all 5 statues dead must set StatuesCleared=true");
        Assert.AreEqual(0, fight.StatueUids.Count);
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count, "statues must never drop items");
        Assert.IsTrue(throne.Invincible, "throne stays invincible until CPB-3 drops 8820212");

        // Verify Bury skips Grave replant even after advancing well past normal respawn window.
        world.Tick(60_000, [(1, PinkBeanData.BattleMap, 0, -42)]);
        Assert.AreEqual(0, fight.StatueUids.Count);
    }

    [TestMethod]
    public void Throne200_102_Summons6x8820007_Not8820107_AndBurySkipsGrave()
    {
        var (world, fight, _) = NewFight();
        var throne = world.FindMob(fight.ThroneUid)!;
        int count = world.CastThroneSummonMiniBeans(fight, throne);
        Assert.AreEqual(PinkBeanData.ThroneMiniBeanCount, count);
        Assert.AreEqual(6, fight.MiniBeanUids.Count);
        foreach (int uid in fight.MiniBeanUids)
        {
            var mb = world.FindMob(uid)!;
            Assert.AreEqual(PinkBeanData.ThroneMiniBeanMob, mb.MobId, "must spawn 8820007, NOT ground 8820107");
        }

        // Kill one mini bean: removed cleanly with no drops and no grave respawn.
        int firstUid = fight.MiniBeanUids[0];
        KillMob(world, firstUid);
        Assert.AreEqual(5, fight.MiniBeanUids.Count);
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count);
        world.Tick(10_000, [(1, PinkBeanData.BattleMap, 0, -42)]);
        Assert.AreEqual(5, fight.MiniBeanUids.Count);
    }

    [TestMethod]
    public void Ariel_HealMistPull_WorkWithExpectedEventContracts()
    {
        var (world, fight, _) = NewFight();
        var ariel = world.FindMob(fight.StatueUids[PinkBeanData.ArielMob])!;
        var solomon = world.FindMob(fight.StatueUids[PinkBeanData.SolomonMob])!;
        solomon.Hp -= 200_000_000L;
        long beforeHp = solomon.Hp;

        // 114/60 Heal alive statues (+70M).
        int healed = world.HealAlivePinkBeanStatues(fight, PinkBeanData.ArielHealAmount);
        Assert.AreEqual(1, healed);
        Assert.AreEqual(beforeHp + PinkBeanData.ArielHealAmount, solomon.Hp);

        // 131/4 Green mist spawns vellum_poison hazards using _nextHazardUid++ and Audience == Everyone.
        world.Events.Take<HazardSpawnEvent>();
        var mist = world.SpawnArielGreenMist(fight);
        Assert.IsTrue(mist.HazardUids.Count >= 3);
        var spawnEvs = world.Events.Take<HazardSpawnEvent>();
        Assert.IsTrue(spawnEvs.All(e => ((IWorldEvent)e).Audience == IWorldEvent.Everyone));
        Assert.IsTrue(spawnEvs.All(e => e.ArtKey == "vellum_poison"));
        Assert.AreEqual(spawnEvs.Count, spawnEvs.Select(e => e.Uid).Distinct().Count());

        // Player inside mist takes tick damage; outside mist takes none.
        world.Events.Take<FixedHurtEvent>();
        world.Tick(PinkBeanData.ArielMistTickMs, [(1, PinkBeanData.BattleMap, 250, -42), (2, PinkBeanData.BattleMap, -500, -42)]);
        var mistHurts = world.Events.Take<FixedHurtEvent>();
        Assert.IsTrue(mistHurts.Any(h => h.Owner == 1 && h.FlatDamage == PinkBeanData.ArielMistDamage));
        Assert.IsFalse(mistHurts.Any(h => h.Owner == 2));

        // 181/2 Pull uses Net.DebuffPull with Value = 1 (counterable wind) targeting statue anchor X.
        world.Events.Take<PlayerDebuffEvent>();
        int pulled = world.TriggerArielPull(fight, ariel, [(1, PinkBeanData.BattleMap, -600, -42), (2, PinkBeanData.BattleMap, 600, -42)]);
        Assert.AreEqual(2, pulled);
        var pullEvs = world.Events.Take<PlayerDebuffEvent>();
        Assert.AreEqual(2, pullEvs.Count);
        Assert.IsTrue(pullEvs.All(e => e.Kind == Net.DebuffPull && e.Value == 1 && e.Ms == PinkBeanData.ArielPullDurationMs));
        Assert.IsTrue(pullEvs.All(e => e.TargetX == PinkBeanData.StatueSpawnX));
    }

    [TestMethod]
    public void Munin_Banish_IsolatesTargetPlayer_AndReflectSetsFlag()
    {
        var (world, fight, _) = NewFight(seed: 1);
        fight.Rng = new FixedRandom(0); // guarantees prop roll 0 < 80
        var munin = world.FindMob(fight.StatueUids[PinkBeanData.MuninMob])!;

        // Player 1 inside (-64,-150)..(58,44) relative to (5,-46); player 2 outside.
        world.Events.Take<BossLeaveEvent>();
        bool banished = world.TryScheduleMuninBanish(fight, munin, [(1, PinkBeanData.BattleMap, 10, -60), (2, PinkBeanData.BattleMap, -500, -42)]);
        Assert.IsTrue(banished);
        var leaves = world.Events.Take<BossLeaveEvent>();
        Assert.AreEqual(1, leaves.Count);
        Assert.AreEqual(1, leaves[0].Owner);
        Assert.AreEqual(PinkBeanData.BanishMap, leaves[0].TargetMap);

        // Reflect sets MobStatusKind.Reflect + BossFlags bit.
        world.Events.Take<BossStateEvent>();
        world.ActivateStatueReflect(fight, munin, [(2, PinkBeanData.BattleMap, -500, -42)]);
        Assert.IsTrue(munin.Statuses.Has(MobStatusKind.Reflect));
        Assert.AreNotEqual(0, fight.BossFlags & PinkBeanData.FlagReflectMunin);
        var states = world.Events.Take<BossStateEvent>();
        Assert.IsTrue(states.All(s => ((IWorldEvent)s).Audience == IWorldEvent.Everyone));
        Assert.IsTrue(states.Any(s => (s.BossFlags & PinkBeanData.FlagReflectMunin) != 0));
    }

    [TestMethod]
    public void Bind_FreezesStatueSchedulingAndPendingAttacks_AndNoDoubleStunFlag()
    {
        var (world, fight, _) = NewFight(seed: 7);
        var solomon = world.FindMob(fight.StatueUids[PinkBeanData.SolomonMob])!;
        solomon.Statuses.Add(MobStatusKind.Bind, 1, 10_000);

        // Push a pending attack onto Solomon and advance time while bound: must stay frozen.
        fight.PendingAttacks.Add(new PinkBeanFight.PendingAttack
        {
            SourceUid = solomon.Uid,
            SourceMobId = PinkBeanData.SolomonMob,
            Action = "attack1",
            DelayMs = 200,
            OriginX = (int)solomon.X,
            OriginY = (int)solomon.Y,
        });
        world.Events.Take<FixedHurtEvent>();
        world.Tick(2_000, [(1, PinkBeanData.BattleMap, -500, -42)]);
        Assert.AreEqual(1, fight.PendingAttacks.Count(p => p.SourceUid == solomon.Uid), "bound statue pending attack must freeze");
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(e => e.Owner == 1 && e.Pct == PinkBeanData.DeadlyAttackPct));

        // After Bind expires, statue attack resolves cleanly with Stun: false and Status: PlayerStatus.Stun.
        world.Tick(9_000, [(1, PinkBeanData.BattleMap, -500, -42)]);
        var hurts = world.Events.Take<FixedHurtEvent>();
        Assert.IsFalse(hurts.Any(h => h.Stun && h.Status == PlayerStatus.Stun), "NEVER pass Stun: true alongside Status: PlayerStatus.Stun");
        Assert.IsTrue(hurts.Any(h => !h.Stun && h.Status == PlayerStatus.Stun && h.Pct == PinkBeanData.DeadlyAttackPct));
    }

    [TestMethod]
    public void EndPinkBeanFight_CleansEverything_AndBroadcastsZeroStateToBothMaps()
    {
        var (world, fight, _) = NewFight();
        var throne = world.FindMob(fight.ThroneUid)!;
        world.CastThroneSummonMiniBeans(fight, throne);
        world.SpawnArielGreenMist(fight);
        fight.PendingAttacks.Add(new PinkBeanFight.PendingAttack { SourceUid = throne.Uid, DelayMs = 500 });

        world.Events.Take<BossStateEvent>();
        world.Events.Take<HazardClearEvent>();
        world.EndPinkBeanFight(fight, failed: true);

        Assert.IsNull(world.PinkBeanFightOf(PinkBeanData.BattleMap));
        Assert.AreEqual(0, world.MobsOn(PinkBeanData.BattleMap).Count);
        Assert.IsFalse(world.IsPinkBeanThroneAlive);
        Assert.AreEqual(0, world.PinkBeanStatueUids.Count);
        var clears = world.Events.Take<HazardClearEvent>();
        Assert.IsTrue(clears.Count > 0 && clears.All(c => ((IWorldEvent)c).Audience == IWorldEvent.Everyone));
        var states = world.Events.Take<BossStateEvent>();
        Assert.IsTrue(states.Any(s => s.Map == PinkBeanData.BattleMap && s.MobId == 0 && s.Stage == 0));
        Assert.IsTrue(states.Any(s => s.Map == PinkBeanData.BanishMap && s.MobId == 0 && s.Stage == 0));
    }

    [TestMethod]
    public void AllStatuesDead_SpawnsBody8820212_ThreeBarsAdvanceWithoutEarlyLoot_Bar3ClearsWith5mCountdown()
    {
        var (world, fight, room) = NewFight();
        foreach (int sid in PinkBeanData.StatueIds)
            KillMob(world, fight.StatueUids[sid]);

        // Throne gone, ground body 8820212 spawned at stage 1 (12.6B).
        Assert.IsTrue(fight.StatuesCleared);
        Assert.AreEqual(0, fight.ThroneUid);
        Assert.IsFalse(world.IsPinkBeanThroneAlive);
        Assert.AreEqual(1, fight.BodyStage);
        Assert.AreEqual(PinkBeanData.BodyMob, fight.BossMobId);
        var bar1 = world.FindMob(fight.BodyUid)!;
        Assert.AreEqual(PinkBeanData.BodyMob, bar1.MobId);
        Assert.AreEqual(PinkBeanData.BodyPhaseHps[0], bar1.MaxHp);

        // Bar 1 defeated -> stage 2 (23.1B), NO drops, NOT ended.
        KillMob(world, bar1.Uid);
        Assert.AreEqual(2, fight.BodyStage);
        Assert.IsFalse(room.Ended, "bar 1 defeat must NOT end the room");
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count, "bar 1 defeat must NOT drop loot");
        var bar2 = world.FindMob(fight.BodyUid)!;
        Assert.AreEqual(PinkBeanData.BodyPhaseHps[1], bar2.MaxHp);

        // Re-joining BattleMap during body phase (e.g. returning from banish room) must NOT reset room.Started or respawn throne.
        world.RequireBossReady = true;
        room.Started = true;
        world.JoinRoom(PinkBeanData.BattleMap, 2);
        Assert.IsTrue(room.Started, "body-phase JoinRoom must keep room.Started true");
        Assert.AreEqual(0, fight.ThroneUid, "body-phase JoinRoom must not respawn throne");
        Assert.AreEqual(2, fight.BodyStage);

        // Bar 2 defeated -> stage 3 (33.6B), NO drops, NOT ended.
        KillMob(world, bar2.Uid);
        Assert.AreEqual(3, fight.BodyStage);
        Assert.IsFalse(room.Ended, "bar 2 defeat must NOT end the room");
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count, "bar 2 defeat must NOT drop loot");
        var bar3 = world.FindMob(fight.BodyUid)!;
        Assert.AreEqual(PinkBeanData.BodyPhaseHps[2], bar3.MaxHp);

        // Bar 3 defeated -> 5m loot countdown, Ended=true, fight cleaned up.
        world.Events.Take<BossStateEvent>();
        KillMob(world, bar3.Uid);
        Assert.IsTrue(room.Ended, "bar 3 defeat must set Ended=true");
        Assert.AreEqual(BossRoomState.ClearedMs, room.LeftMs, "bar 3 defeat must set 5m loot countdown");
        Assert.IsNull(world.PinkBeanFightOf(PinkBeanData.BattleMap));
        Assert.AreEqual(0, world.MobsOn(PinkBeanData.BattleMap).Count);
        var states = world.Events.Take<BossStateEvent>();
        Assert.IsTrue(states.Any(s => s.Map == PinkBeanData.BattleMap && s.MobId == 0 && s.Stage == 0));
    }

    [TestMethod]
    public void BodyA3_Emits11Pick5Warnings_ClearsOnBind_AndNeverUsesDoubleStun()
    {
        var (world, fight, _) = NewFight(seed: 12);
        var body = world.SpawnPinkBeanBody(fight, stage: 1, PinkBeanData.StatueSpawnX, PinkBeanData.BattleGroundY, facingRight: false);

        world.Events.Take<AreaWarningEvent>();
        var pending = world.ScheduleBodyAttack(fight, body, 3);
        var warns = world.Events.Take<AreaWarningEvent>();
        Assert.AreEqual(5, warns.Count, "A3 must pick 5 columns out of 11");
        Assert.IsTrue(warns.All(w => w.Action == "attack3" && w.Uid == body.Uid));
        Assert.AreEqual(5, pending.ColumnXs.Length);

        // Bind immediately clears in-flight A3 (clearAreaWarningOnBind = 1).
        body.Statuses.Add(MobStatusKind.Bind, 1, 10_000);
        world.Events.Take<FixedHurtEvent>();
        world.Tick(5_000, [(1, PinkBeanData.BattleMap, pending.ColumnXs[0], PinkBeanData.BattleGroundY)]);
        Assert.AreEqual(0, fight.PendingAttacks.Count(p => p.SourceUid == body.Uid && p.Action == "attack3"), "Bind must cancel pending A3");
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == PinkBeanData.BodyA3Pct));

        // A1 must use Stun: false, Status: PlayerStatus.Stun.
        world.ScheduleBodyAttack(fight, body, 1);
        world.Tick(11_000, [(1, PinkBeanData.BattleMap, body.X, PinkBeanData.BattleGroundY)]);
        var a1Hurts = world.Events.Take<FixedHurtEvent>();
        Assert.IsFalse(a1Hurts.Any(h => h.Stun && h.Status == PlayerStatus.Stun));
        Assert.IsTrue(a1Hurts.Any(h => !h.Stun && h.Status == PlayerStatus.Stun && h.Pct == PinkBeanData.BodyA1Pct));
    }

    [TestMethod]
    public void BodyS1_Summons12x8820107_S4ActivatesReflect_AndHealUsesAttackerMinusOne()
    {
        var (world, fight, _) = NewFight();
        var solomon = world.FindMob(fight.StatueUids[PinkBeanData.SolomonMob])!;
        solomon.Hp -= 100_000_000L;
        var strikes = new List<(MobWorld.Hit hit, int attacker)>();
        Assert.AreEqual(1, world.HealAlivePinkBeanStatues(fight, PinkBeanData.ArielHealAmount, strikes));
        Assert.AreEqual(-1, strikes[0].attacker, "heal Hit sync must pass attacker: -1 to avoid stray '0' on solo id=0");

        var body = world.SpawnPinkBeanBody(fight, stage: 2, PinkBeanData.StatueSpawnX, PinkBeanData.BattleGroundY, facingRight: false);
        int spawned = world.CastBodySummonChaosMiniBeans(fight, body);
        Assert.AreEqual(PinkBeanData.ChaosMiniBeanCount, spawned);
        Assert.AreEqual(12, fight.ChaosMiniBeanUids.Count);
        Assert.IsTrue(fight.ChaosMiniBeanUids.All(uid => world.FindMob(uid)!.MobId == PinkBeanData.ChaosMiniBeanMob));

        // Kill one 8820107: removed cleanly with no grave and no drop.
        int firstUid = fight.ChaosMiniBeanUids[0];
        KillMob(world, firstUid);
        Assert.AreEqual(11, fight.ChaosMiniBeanUids.Count);
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count);

        // S4 Reflect 10s + Reverse 10s.
        world.Events.Take<BossStateEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.ActivateBodyReflect(fight, body, [(1, PinkBeanData.BattleMap, 0, PinkBeanData.BattleGroundY)], [(1, PinkBeanData.BattleMap, 0, PinkBeanData.BattleGroundY)]);
        Assert.IsTrue(body.Statuses.Has(MobStatusKind.Reflect));
        Assert.AreNotEqual(0, fight.BossFlags & PinkBeanData.FlagReflectBody);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Status == PlayerStatus.Reverse && h.StatusMs == PinkBeanData.BodyS4ReverseMs));

        // EndPinkBeanFight cleans 8820212, all 8820107, and reflect flag.
        world.EndPinkBeanFight(fight, failed: true);
        Assert.AreEqual(0, world.MobsOn(PinkBeanData.BattleMap).Count);
    }

    private sealed class FixedRandom(int value) : Random
    {
        public override int Next(int maxValue) => Math.Min(value, Math.Max(0, maxValue - 1));
    }
}
