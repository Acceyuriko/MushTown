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

    private static List<MobWorld.Hit> KillMob(MobWorld world, int mobUid, int attacker = 1, bool expectDeathHit = true)
    {
        var m = world.FindMob(mobUid)!;
        Assert.IsNotNull(m);
        m.Hp = 1;
        var b = m.AimBounds ?? (m.X - 20, m.Y - 60, m.X + 20, m.Y);
        float strikeX = (b.Left + b.Right) / 2f - 20f;
        float strikeY = b.Bottom - 20f;
        var hits = world.Strike(PinkBeanData.BattleMap, strikeX, strikeY, true, new Random(1), Progression.Beginner, attacker: attacker);
        Assert.IsTrue(hits.Any(h => h.Uid == mobUid && (expectDeathHit ? h.HpLeft == 0 : h.HpLeft > 0)),
            $"expected Strike at ({strikeX:F0},{strikeY:F0}) to clear mob {m.MobId} (uid={mobUid}, expectDeathHit={expectDeathHit}, bounds={b})");
        return hits;
    }

    [TestMethod]
    public void Statues_SingleHitAndFlameSweep_DeductHpByUid()
    {
        var (world, fight, _) = NewFight();
        const int map = PinkBeanData.BattleMap;
        var left = world.FindMob(fight.StatueUids[PinkBeanData.SolomonMob])!;
        var bird = world.FindMob(fight.StatueUids[PinkBeanData.HuginMob])!;
        var rng = new Random(1);
        var single = world.Strike(map, -700, -200, true, rng, Progression.Beginner, attacker: 1).Single();
        Assert.AreEqual(left.Uid, single.Uid);
        Assert.IsTrue(single.Damage > 0);
        Assert.AreEqual(left.MaxHp - single.Damage, left.Hp);
        Assert.AreEqual(bird.MaxHp, bird.Hp);

        long before = left.Hp;
        world.SkillStrike(map, -700, -200, true, rng, Progression.Beginner, WzSkillData.FlameSweep, 200, attacker: 1);
        var hits = world.Tick(500, [(1, map, -700, -200)]).Strikes.Select(s => s.hit).ToList();
        CollectionAssert.AreEquivalent(new[] { left.Uid, bird.Uid }, hits.Where(h => h.Settle).Select(h => h.Uid).ToArray());
        Assert.IsTrue(left.Hp < before && bird.Hp < bird.MaxHp);
        Assert.AreEqual(before - hits.Where(h => h.Uid == left.Uid).Sum(h => h.Damage), left.Hp);
        Assert.AreEqual(bird.MaxHp - hits.Where(h => h.Uid == bird.Uid).Sum(h => h.Damage), bird.Hp);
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
        int kills = 0;
        world.BonusDrops = (_, _) => { kills++; return []; };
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

        // Bar 1 defeated -> stage 2 (23.1B), NO drops, NOT ended, NO die1/cpb_body_die (HpLeft > 0 + MobTake).
        var bar1Hits = KillMob(world, bar1.Uid, expectDeathHit: false);
        Assert.AreEqual(0L, bar1.Hp);
        Assert.AreEqual(0, kills);
        Assert.AreEqual(0, world.TakeDrops().Count);
        Assert.IsTrue(bar1Hits.All(h => h.Uid != bar1.Uid || h.HpLeft > 0), "bar 1->2 must NOT emit HpLeft=0 (no die1/cpb_body_die)");
        Assert.AreEqual(2, fight.BodyStage);
        Assert.IsFalse(room.Ended, "bar 1 defeat must NOT end the room");
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count, "bar 1 defeat must NOT drop loot");
        var bar2 = world.FindMob(fight.BodyUid)!;
        Assert.AreEqual(PinkBeanData.BodyPhaseHps[1], bar2.MaxHp);
        var take1 = world.Tick(16, [(1, PinkBeanData.BattleMap, 0, PinkBeanData.BattleGroundY)]).MobTakes;
        Assert.IsTrue(take1.Contains((bar1.Uid, PinkBeanData.BattleMap)), "bar 1 entity must depart silently via MobTake");

        // Re-joining BattleMap during body phase (e.g. returning from banish room) must NOT reset room.Started or respawn throne.
        world.RequireBossReady = true;
        room.Started = true;
        world.JoinRoom(PinkBeanData.BattleMap, 2);
        Assert.IsTrue(room.Started, "body-phase JoinRoom must keep room.Started true");
        Assert.AreEqual(0, fight.ThroneUid, "body-phase JoinRoom must not respawn throne");
        Assert.AreEqual(2, fight.BodyStage);

        // Bar 2 defeated -> stage 3 (33.6B), NO drops, NOT ended, NO die1/cpb_body_die (HpLeft > 0 + MobTake).
        var bar2Hits = KillMob(world, bar2.Uid, expectDeathHit: false);
        Assert.AreEqual(0L, bar2.Hp);
        Assert.AreEqual(0, kills);
        Assert.AreEqual(0, world.TakeDrops().Count);
        Assert.IsTrue(bar2Hits.All(h => h.Uid != bar2.Uid || h.HpLeft > 0), "bar 2->3 must NOT emit HpLeft=0 (no die1/cpb_body_die)");
        Assert.AreEqual(3, fight.BodyStage);
        Assert.IsFalse(room.Ended, "bar 2 defeat must NOT end the room");
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count, "bar 2 defeat must NOT drop loot");
        var bar3 = world.FindMob(fight.BodyUid)!;
        Assert.AreEqual(PinkBeanData.BodyPhaseHps[2], bar3.MaxHp);
        var take2 = world.Tick(16, [(1, PinkBeanData.BattleMap, 0, PinkBeanData.BattleGroundY)]).MobTakes;
        Assert.IsTrue(take2.Contains((bar2.Uid, PinkBeanData.BattleMap)), "bar 2 entity must depart silently via MobTake");

        // Bar 3 defeated -> real death hit (HpLeft == 0), 5m loot countdown, Ended=true, fight cleaned up.
        world.Events.Take<BossStateEvent>();
        var bar3Hits = KillMob(world, bar3.Uid, expectDeathHit: true);
        Assert.AreEqual(1, kills);
        Assert.AreEqual(world.Rates.Drop, world.TakeDrops().Count(d => d.Id == 4001886));
        Assert.IsTrue(bar3Hits.Any(h => h.Uid == bar3.Uid && h.HpLeft == 0), "bar 3 true kill must emit HpLeft=0 for die1 + cpb_body_die");
        Assert.IsTrue(room.Ended, "bar 3 defeat must set Ended=true");
        Assert.AreEqual(BossRoomState.ClearedMs, room.LeftMs, "bar 3 defeat must set 5m loot countdown");
        Assert.IsNull(world.PinkBeanFightOf(PinkBeanData.BattleMap));
        Assert.AreEqual(0, world.MobsOn(PinkBeanData.BattleMap).Count);
        var states = world.Events.Take<BossStateEvent>();
        Assert.IsTrue(states.Any(s => s.Map == PinkBeanData.BattleMap && s.MobId == 0 && s.Stage == 0));
    }

    [TestMethod]
    public void Body_DotsDueTogetherAndStaleHits_CannotPayForRetiredBars()
    {
        const int map = PinkBeanData.BattleMap;
        var (world, fight, room) = NewFight();
        foreach (int sid in PinkBeanData.StatueIds) KillMob(world, fight.StatueUids[sid]);
        int kills = 0;
        world.BonusDrops = (_, _) => { kills++; return []; };
        for (int stage = 1; stage <= 3; stage++)
        {
            var body = world.FindMob(fight.BodyUid)!;
            body.Hp = 1;
            foreach (int skill in new[] { WzSkillData.FlameSweep, WzSkillData.Ignite })
                body.Statuses.AddDot(new Dot
                {
                    Skill = skill,
                    Build = Progression.Beginner,
                    Attacker = 1,
                    Pct = 100,
                    Element = AttackElement.Fire,
                    Rng = new Random(1),
                    Map = map,
                    IntervalMs = 100,
                    MsLeft = 1000
                });
            var tick = world.Tick(100, [(1, map, 0, -42)]);
            var hit = tick.Strikes.Single(s => s.hit.Uid == body.Uid).hit;
            Assert.AreEqual(stage == 3 ? 0L : 1L, hit.HpLeft);
            Assert.AreEqual(0L, body.Hp);
            Assert.AreEqual(0, world.Pipeline.Resolve([body], new HitPipeline.Attack
            {
                Map = map,
                Attacker = 1,
                Build = Progression.Beginner,
                Rng = new Random(2)
            }).Count);
            Assert.AreEqual(stage == 3, room.Ended);
            Assert.AreEqual(stage == 3 ? 1 : 0, kills);
            var drops = world.TakeDrops();
            if (stage == 3) Assert.AreEqual(world.Rates.Drop, drops.Count(d => d.Id == 4001886));
            else Assert.AreEqual(0, drops.Count);
        }
    }

    [TestMethod]
    public void Body_PoisonChainAfterBarChange_DoesNotKillTheOldUidAgain()
    {
        const int map = PinkBeanData.BattleMap;
        var (world, fight, _) = NewFight();
        foreach (int sid in PinkBeanData.StatueIds) KillMob(world, fight.StatueUids[sid]);
        var body = world.FindMob(fight.BodyUid)!;
        const int chain = WzSkillData.PoisonChain;
        var build = Progression.Beginner.WithPassive(WzSkillData.LevelKey(chain), 1);
        world.SkillStrike(map, body.X - 20, body.Y, true, new Random(1), build, chain, 260, attacker: 1);
        world.Tick(600, [(1, map, 0, -42)]);
        Assert.IsTrue(world.Events.Take<ChainPoisonEvent>().Any(e => e.Uid == body.Uid));
        KillMob(world, body.Uid, expectDeathHit: false);
        var after = world.Tick(2000, [(1, map, 0, -42)]);
        Assert.IsFalse(after.Strikes.Any(s => s.hit.Uid == body.Uid));
        Assert.AreEqual(2, fight.BodyStage);
        Assert.AreEqual(0, world.TakeDrops().Count);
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
    public void BodyS1_Summons12x8820107_S4ReverseNoReflect_AndHealUsesAttackerMinusOne()
    {
        var (world, fight, _) = NewFight();
        var solomon = world.FindMob(fight.StatueUids[PinkBeanData.SolomonMob])!;
        solomon.Hp -= 100_000_000L;
        var strikes = new List<(MobWorld.Hit hit, int attacker)>();
        Assert.AreEqual(1, world.HealAlivePinkBeanStatues(fight, PinkBeanData.ArielHealAmount, strikes));
        Assert.AreEqual(-1, strikes[0].attacker, "heal Hit sync must pass attacker: -1 to avoid stray '0' on solo id=0");

        var body = world.SpawnPinkBeanBody(fight, stage: 2, PinkBeanData.StatueSpawnX, PinkBeanData.BattleGroundY, facingRight: false);
        int spawned = world.CastBodySummonChaosMiniBeans(fight, body, [(1, PinkBeanData.BattleMap, 600, PinkBeanData.BattleGroundY)]);
        Assert.AreEqual(PinkBeanData.ChaosMiniBeanCount, spawned);
        Assert.AreEqual(12, fight.ChaosMiniBeanUids.Count);
        Assert.IsTrue(fight.ChaosMiniBeanUids.All(uid => world.FindMob(uid)!.MobId == PinkBeanData.ChaosMiniBeanMob));
        Assert.IsTrue(fight.ChaosMiniBeanUids.All(uid => world.FindMob(uid)!.FacingRight), "mini beans must face nearest player (right)");

        // Kill one 8820107: removed cleanly with no grave and no drop.
        int firstUid = fight.ChaosMiniBeanUids[0];
        KillMob(world, firstUid);
        Assert.AreEqual(11, fight.ChaosMiniBeanUids.Count);
        Assert.AreEqual(0, world.DropsOn(PinkBeanData.BattleMap).Count);

        // S4 Reverse 10s ONLY (no WZ 145 reflect on ground body 8820212).
        world.Events.Take<FixedHurtEvent>();
        world.ActivateBodyS4Reverse(fight, body, [(1, PinkBeanData.BattleMap, 0, PinkBeanData.BattleGroundY)]);
        Assert.IsFalse(body.Statuses.Has(MobStatusKind.Reflect), "ground body 8820212 S4 must NOT apply Reflect");
        Assert.AreEqual(0, fight.BossFlags & PinkBeanData.FlagReflectBody);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Status == PlayerStatus.Reverse && h.StatusMs == PinkBeanData.BodyS4ReverseMs));

        // EndPinkBeanFight cleans 8820212 and all 8820107.
        world.EndPinkBeanFight(fight, failed: true);
        Assert.AreEqual(0, world.MobsOn(PinkBeanData.BattleMap).Count);
    }

    [TestMethod]
    public void BodyAnimLock_BlocksChaseAndRecast_TurnsBeforeCast_AndA3ResolvesAfterLock()
    {
        var (world, fight, _) = NewFight(seed: 5);
        var body = world.SpawnPinkBeanBody(fight, stage: 1, 0, PinkBeanData.BattleGroundY, facingRight: false);

        // Move lock check: scheduling A3 locks movement for 2400ms, yet A3 hit settles at 4250ms.
        var pending = world.ScheduleBodyAttack(fight, body, 3);
        Assert.AreEqual(2400, fight.BodyAnimLockMs);
        float startX = body.X;
        world.Tick(1500, [(1, PinkBeanData.BattleMap, 500, PinkBeanData.BattleGroundY)]);
        Assert.AreEqual(startX, body.X, "body must NOT slide/chase while BodyAnimLockMs > 0");
        Assert.AreEqual(900, fight.BodyAnimLockMs);

        // After lock ends (2400ms), A3 pending hit still fires at 4250ms.
        world.Events.Take<FixedHurtEvent>();
        world.Tick(3000, [(1, PinkBeanData.BattleMap, pending.ColumnXs[0], PinkBeanData.BattleGroundY)]);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == PinkBeanData.BodyA3Pct));

        // Turn before casting: clear prior tick's in-flight attack and place player within the 40px chase deadzone
        // so ONLY the pre-cast facing update flips FacingRight from false -> true.
        body.X = 480;
        body.FacingRight = false;
        fight.PendingAttacks.Clear();
        fight.BodyAnimLockMs = 0;
        fight.BodyActionCdMs = 0;
        fight.BodyS1CdMs = 999_999;
        fight.BodyS3CdMs = 999_999;
        fight.BodyS4CdMs = 999_999;
        fight.BodyS5CdMs = 999_999;
        fight.BodyS6CdMs = 999_999;
        fight.BodyS7CdMs = 999_999;
        fight.BodyA4CdMs = 999_999;
        world.Events.Take<MobActionEvent>();
        world.Tick(50, [(1, PinkBeanData.BattleMap, 500, PinkBeanData.BattleGroundY)]);
        Assert.IsTrue(body.FacingRight, "ground body must turn toward nearest player BEFORE casting");
        Assert.IsTrue(fight.BodyAnimLockMs > 0, "new cast must set BodyAnimLockMs");
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(e => e.Uid == body.Uid && e.Facing == 1), "cast MobActionEvent must carry updated Facing=1");
    }

    [TestMethod]
    public void BodyA3_ExpiresWhileOnlyPlayerIsDead_WithoutHittingOnRevive()
    {
        var (world, fight, _) = NewFight(seed: 5);
        var body = world.SpawnPinkBeanBody(fight, stage: 1, 0, PinkBeanData.BattleGroundY, facingRight: false);
        var pending = world.ScheduleBodyAttack(fight, body, 3);
        int x = pending.ColumnXs[0];
        Assert.IsTrue(world.Events.Take<AreaWarningEvent>().Any(w => w.X == x));
        var players = new List<(int, int, float, float)> { (1, PinkBeanData.BattleMap, x, PinkBeanData.BattleGroundY) };

        world.CountDeath(PinkBeanData.BattleMap, 1);
        world.SetDead(1, true);
        world.Tick(pending.DelayMs, players);
        Assert.AreSame(body, world.FindMob(fight.BodyUid));
        Assert.AreEqual(0, fight.PendingAttacks.Count);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count);

        world.SetDead(1, false);
        world.Tick(50, players);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count);
    }

    [TestMethod]
    public void RexA3_InflictsPoison_ArielReflects_RexDoesNot_AndTransitionClearsGreenMist()
    {
        var (world, fight, _) = NewFight();
        var rex = world.FindMob(fight.StatueUids[PinkBeanData.RexMob])!;
        var ariel = world.FindMob(fight.StatueUids[PinkBeanData.ArielMob])!;

        // Rex A3 inflicts Poison (WZ 125/9), not Weakness.
        fight.PendingAttacks.Add(new PinkBeanFight.PendingAttack
        {
            SourceUid = rex.Uid,
            SourceMobId = PinkBeanData.RexMob,
            Action = "attack3",
            DelayMs = 100,
            OriginX = (int)rex.X,
            OriginY = (int)rex.Y,
        });
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(200, [(1, PinkBeanData.BattleMap, 200, PinkBeanData.BattleGroundY)]);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Status == PlayerStatus.Poison));
        Assert.IsFalse(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Kind == Net.DebuffWeakness));

        // Rex S1 gives Reverse ONLY (no Reflect); Ariel S2 triggers Reflect (145/13).
        fight.StatueSkillCds[PinkBeanData.RexMob] = 0;
        fight.StatueSkillCds[PinkBeanData.ArielMob] = 0;
        fight.ArielHealCdMs = 999_999;
        fight.ArielMistCdMs = 999_999;
        fight.ArielPullCdMs = 999_999;
        fight.PendingAttacks.Clear();
        world.Tick(100, [(1, PinkBeanData.BattleMap, 200, PinkBeanData.BattleGroundY)]);
        Assert.IsFalse(rex.Statuses.Has(MobStatusKind.Reflect), "Rex must NOT gain Reflect");
        Assert.IsTrue(ariel.Statuses.Has(MobStatusKind.Reflect), "Ariel must gain 145/13 Reflect");
        Assert.AreNotEqual(0, fight.BossFlags & PinkBeanData.FlagReflectAriel);

        // Striking a reflecting Pink Bean statue inflicts lethal 100% MaxHP FixedHurtEvent.
        world.Events.Take<FixedHurtEvent>();
        var ab = ariel.AimBounds ?? (ariel.X - 20, ariel.Y - 60, ariel.X + 20, ariel.Y);
        world.Strike(PinkBeanData.BattleMap, (ab.Left + ab.Right) / 2f - 20f, ab.Bottom - 20f, true, new Random(1), Progression.Beginner, attacker: 1);
        var reflects = world.Events.Take<FixedHurtEvent>();
        Assert.IsTrue(reflects.Any(h => h.Owner == 1 && h.Pct == PinkBeanData.StatueReflectDamagePct && h.Pct == 100),
            "reflecting Pink Bean statue must deal lethal 100% MaxHP FixedHurtEvent");

        // Transitioning to ground body 8820212 clears lingering Ariel green mists.
        var mist = world.SpawnArielGreenMist(fight);
        Assert.IsTrue(mist.HazardUids.Count > 0);
        world.Events.Take<HazardClearEvent>();
        world.SpawnPinkBeanBody(fight, stage: 1, PinkBeanData.StatueSpawnX, PinkBeanData.BattleGroundY, facingRight: false);
        Assert.AreEqual(0, fight.GreenMists.Count);
        var clears = world.Events.Take<HazardClearEvent>();
        Assert.IsTrue(mist.HazardUids.All(uid => clears.Any(c => c.Uid == uid)));
    }

    [TestMethod]
    public void All16CpbSfxKeys_AreMappedAndRegisteredInSoundKey()
    {
        var expected = SoundKey.Sfx.Where(k => k.StartsWith("cpb_", StringComparison.Ordinal)).ToHashSet();
        Assert.AreEqual(16, expected.Count, "expected exactly 16 cpb_* SFX keys in SoundKey.Sfx");

        var mapped = new HashSet<string?>
        {
            PinkBeanData.DieSfxKey(PinkBeanData.ThroneMob),
            PinkBeanData.DieSfxKey(PinkBeanData.BodyMob),
            PinkBeanData.ActionSfxKey(PinkBeanData.BodyMob, "attack1"),
            PinkBeanData.ActionSfxKey(PinkBeanData.BodyMob, "attack2"),
            PinkBeanData.ActionSfxKey(PinkBeanData.BodyMob, "attack3"),
            PinkBeanData.ActionSfxKey(PinkBeanData.BodyMob, "attack4"),
            PinkBeanData.ActionSfxKey(PinkBeanData.SolomonMob, "attack1"),
            PinkBeanData.DieSfxKey(PinkBeanData.SolomonMob),
            PinkBeanData.ActionSfxKey(PinkBeanData.RexMob, "attack1"),
            PinkBeanData.DieSfxKey(PinkBeanData.RexMob),
            PinkBeanData.ActionSfxKey(PinkBeanData.HuginMob, "attack1"),
            PinkBeanData.DieSfxKey(PinkBeanData.HuginMob),
            PinkBeanData.ActionSfxKey(PinkBeanData.MuninMob, "attack1"),
            PinkBeanData.DieSfxKey(PinkBeanData.MuninMob),
            PinkBeanData.ActionSfxKey(PinkBeanData.ArielMob, "attack1"),
            PinkBeanData.DieSfxKey(PinkBeanData.ArielMob),
        };
        CollectionAssert.AreEquivalent(expected.ToList(), mapped.Where(k => k != null).Cast<string>().ToList());
    }

    private sealed class FixedRandom(int value) : Random
    {
        public override int Next(int maxValue) => Math.Min(value, Math.Max(0, maxValue - 1));
    }
}
