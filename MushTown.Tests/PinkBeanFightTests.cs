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

    private sealed class FixedRandom(int value) : Random
    {
        public override int Next(int maxValue) => Math.Min(value, Math.Max(0, maxValue - 1));
    }
}
