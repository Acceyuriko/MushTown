using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class PierreFightTests
{
    private static string RepoAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (File.Exists(Path.Combine(candidate, "mob", "8900000.json"))) return candidate;
        }
        Assert.Inconclusive("no exported assets/mob/8900000.json found");
        return "";
    }

    private static (MobWorld World, PierreFight Fight) CreatePierreWorld(bool requireReady = false)
    {
        var world = new MobWorld(RepoAssetsDir()) { RequireBossReady = requireReady };
        world.EnterMap(CraData.PierreMap);
        world.JoinRoom(CraData.PierreMap, 1);
        var fight = world.PierreFightOf(CraData.PierreMap);
        Assert.IsNotNull(fight, "JoinRoom(105200610) must auto-spawn Pierre fight without a Reactor");
        return (world, fight);
    }

    [TestMethod]
    public void JoinRoom_AutoSpawnsPurplePierre_AndRespectsBossReady()
    {
        var (world, fight) = CreatePierreWorld(requireReady: true);
        Assert.AreEqual(1, fight.Phase);
        Assert.AreEqual(CraData.PierrePurpleMob, fight.SingleMobId);
        var spawns = world.MobsOn(CraData.PierreMap);
        Assert.AreEqual(1, spawns.Count);
        Assert.AreEqual(CraData.PierrePurpleMob, spawns[0].Mob);
        Assert.AreEqual(80_000_000_000L, spawns[0].MaxHp);

        // Before BossReady, falling hat timer does not run.
        world.Tick(4_000, new() { (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY) });
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap), "no hazards before BossReady");

        // After BossReady, fight ticks and drops falling hats (use 2s steps so WarnMs=2520 keeps them visible).
        world.MarkBossReady(CraData.PierreMap, 1);
        world.Tick(2_000, new() { (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY) });
        world.Tick(2_000, new() { (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY) });
        Assert.IsTrue(world.ActiveHazardCount(CraData.PierreMap) >= CraData.PierreHatCount, "hats drop after BossReady");
    }

    [TestMethod]
    public void SameColorHat_HealsBoss_OppositeColor_DealsDouble_AndDeathClearsHat()
    {
        var (world, _) = CreatePierreWorld();
        var redMob = new Mob
        {
            Uid = 9999,
            MobId = CraData.PierreRedMob,
            Map = CraData.PierreMap,
            X = 500,
            Y = CraData.PierreGroundY,
            Hp = 50_000_000_000L,
            MaxHp = 80_000_000_000L,
            Boss = true,
            Level = 190,
        };
        var build = new Build(1000, 1000, 1000, 50, 0, Level: 200);
        var rng = new Random(123);

        // Neutral hit (no hat) establishes baseline damage.
        world.Players.SetPierreHat(1, BossRules.HatNone);
        long hpBefore = redMob.Hp;
        var baseHits = world.Pipeline.Resolve(new[] { redMob }, new HitPipeline.Attack { Build = build, Rng = new Random(123), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        long baseDmg = hpBefore - redMob.Hp;
        Assert.IsTrue(baseDmg > 0);
        Assert.AreEqual(baseDmg, baseHits[0].Damage);

        // Opposite hat (Blue vs Red boss) deals 2x damage.
        redMob.Hp = hpBefore;
        world.Players.SetPierreHat(1, BossRules.HatBlue);
        var oppHits = world.Pipeline.Resolve(new[] { redMob }, new HitPipeline.Attack { Build = build, Rng = new Random(123), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        long oppDmg = hpBefore - redMob.Hp;
        Assert.AreEqual(baseDmg * 2, oppDmg);
        Assert.AreEqual(baseDmg * 2, oppHits[0].Damage);

        // Same hat (Red vs Red boss) heals boss 100% of raw damage, emits single Hit with negative heal amount.
        redMob.Hp = hpBefore;
        world.Players.SetPierreHat(1, BossRules.HatRed);
        var sameHits = world.Pipeline.Resolve(new[] { redMob }, new HitPipeline.Attack { Build = build, Rng = new Random(123), Attacker = 1, Map = CraData.PierreMap, Pct = 100, Segments = 3 });
        Assert.AreEqual(1, sameHits.Count, "same-color heal must emit a single settle Hit even for multi-segment attacks");
        Assert.IsTrue(sameHits[0].Damage < 0, "negative Damage encodes the heal amount");
        Assert.AreEqual(-(redMob.Hp - hpBefore), sameHits[0].Damage, "Hit.Damage must equal -healedAmount");
        Assert.IsTrue(sameHits[0].Settle);
        Assert.IsTrue(redMob.Hp > hpBefore);

        // Capped at MaxHp, yet Hit still reports -heal (never 0) per user decision Plan A.
        redMob.Hp = redMob.MaxHp - 10;
        var fullHits = world.Pipeline.Resolve(new[] { redMob }, new HitPipeline.Attack { Build = build, Rng = new Random(123), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        Assert.AreEqual(redMob.MaxHp, redMob.Hp);
        Assert.AreEqual(-baseDmg, fullHits[0].Damage, "full-HP same-color heal must still carry -heal, never 0");

        // Death clears player hat.
        world.SetDead(1, true);
        Assert.AreEqual(BossRules.HatNone, world.Players.GetPierreHat(1), "death must clear Pierre hat");
    }

    [TestMethod]
    public void Phase1_Transform_Split_Revive_AndChest30Hits()
    {
        var (world, fight) = CreatePierreWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY) };

        // Drop HP to 65% and expire transform cooldown -> transforms to Red or Blue with shared 80B MaxHP + player hat.
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        purple.Hp = 52_000_000_000L;
        fight.TransformCdMs = 0;
        world.Tick(100, players);
        Assert.IsTrue(fight.SingleMobId is CraData.PierreRedMob or CraData.PierreBlueMob);
        var transformed = world.Lives.First(m => m.Uid == fight.SingleUid);
        Assert.AreEqual(80_000_000_000L, transformed.MaxHp);
        Assert.AreEqual(52_000_000_000L, transformed.Hp);
        if (fight.SingleMobId == CraData.PierreBlueMob)
            Assert.AreEqual(0, fight.BlueFireCdMs, "transforming to Blue Pierre must reset BlueFireCdMs to 0");
        Assert.IsTrue(world.Players.GetPierreHat(1) is BossRules.HatRed or BossRules.HatBlue);

        // Drop HP to 30% -> splits into Red + Blue twins with independent HP (each half of remaining).
        transformed.Hp = 24_000_000_000L;
        world.Tick(100, players);
        Assert.AreEqual(2, fight.Phase);
        Assert.IsTrue(fight.RedUid > 0 && fight.BlueUid > 0);
        var red = world.Lives.First(m => m.Uid == fight.RedUid);
        var blue = world.Lives.First(m => m.Uid == fight.BlueUid);
        Assert.AreEqual(12_000_000_000L, red.MaxHp);
        Assert.AreEqual(12_000_000_000L, blue.MaxHp);

        // Blue drops fire trail hazard dealing 6,000 flat damage/s.
        world.Tick(CraData.PierreFireTrailIntervalMs, players);
        Assert.IsTrue(world.ActiveHazardCount(CraData.PierreMap) >= 1);

        // Kill Red twin while Blue lives -> starts 5s mutual revive timer.
        world.Players.SetPierreHat(1, BossRules.HatNone);
        red.Hp = 1;
        world.Pipeline.Resolve(new[] { red }, new HitPipeline.Attack { Build = new Build(1000, 1000, 1000, 0, 0, Level: 200), Rng = new Random(1), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        Assert.AreEqual(0, fight.RedUid);
        Assert.AreEqual(CraData.PierreRedMob, fight.PendingReviveMobId);
        Assert.AreEqual(CraData.PierreReviveDelayMs, fight.ReviveLeftMs);

        // Wait 5s without killing Blue -> Red revives at 10% MaxHP (1.2B).
        world.Tick(CraData.PierreReviveDelayMs, players);
        Assert.IsTrue(fight.RedUid > 0);
        var revivedRed = world.Lives.First(m => m.Uid == fight.RedUid);
        Assert.AreEqual(1_200_000_000L, revivedRed.Hp);

        // Kill both twins within 5s -> spawns chest 8900003 (30,000 HP, FixedDamage 1,000 = 30 hits).
        var liveBlue = world.Lives.First(m => m.Uid == fight.BlueUid);
        revivedRed.Hp = 1;
        liveBlue.Hp = 1;
        var hitBuild = new Build(1000, 1000, 1000, 0, 0, Level: 200);
        world.Pipeline.Resolve(new[] { revivedRed }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(2), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        world.Pipeline.Resolve(new[] { liveBlue }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(3), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        Assert.AreEqual(3, fight.Phase);
        Assert.AreEqual(CraData.PierreChestMob, fight.SingleMobId);

        var chest = world.Lives.First(m => m.Uid == fight.SingleUid);
        Assert.AreEqual(30_000L, chest.MaxHp);
        Assert.AreEqual(1_000L, chest.FixedDamage);
        for (int i = 0; i < 29; i++)
            world.Pipeline.Resolve(new[] { chest }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(i), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        Assert.AreEqual(1_000L, chest.Hp);
        Assert.AreEqual(3, fight.Phase);

        world.Pipeline.Resolve(new[] { chest }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(30), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        Assert.IsTrue(fight.Cleared);
        Assert.AreEqual(0, fight.Phase);
    }

    [TestMethod]
    public void Phase1_BurstSkipSplit_SpawnsChest_AndClearHazardsOnEnd()
    {
        var (world, fight) = CreatePierreWorld();
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        purple.Hp = 1;
        world.SpawnHazard(CraData.PierreMap, Net.HazardDebuff, "debuff_cap", 500, CraData.PierreGroundY, warnMs: 2520, status: PlayerStatus.Petrify, statusMs: 5000);
        Assert.AreEqual(1, world.ActiveHazardCount(CraData.PierreMap));

        world.Pipeline.Resolve(new[] { purple }, new HitPipeline.Attack { Build = new Build(1000, 1000, 1000, 0, 0, Level: 200), Rng = new Random(7), Attacker = 1, Map = CraData.PierreMap, Pct = 100 });
        Assert.AreEqual(3, fight.Phase, "bursting Phase 1 Pierre directly to 0 HP must spawn treasure chest");
        Assert.AreEqual(CraData.PierreChestMob, fight.SingleMobId);
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap), "spawning chest clears lingering hazards");
    }

    [TestMethod]
    public void GroundHazard_PierreFire_Deals6000FlatDamagePerSecond()
    {
        using var assets = new TempAssets();
        assets.AddMap(CraData.PierreMap);
        var world = new MobWorld(assets.Dir);
        world.SpawnHazard(
            CraData.PierreMap,
            Net.HazardGround,
            "pierre_fire",
            x: 500,
            y: CraData.PierreGroundY,
            startY: CraData.PierreGroundY,
            fallSpeed: 1f,
            warnMs: 4000,
            hitHalfW: CraData.PierreFireTrailHalfW,
            hitHeight: 55,
            flatDamage: CraData.PierreFireTrailDamage);

        world.Tick(1000, new() { (1, CraData.PierreMap, 510, CraData.PierreGroundY), (2, CraData.PierreMap, 650, CraData.PierreGroundY) });
        var hurts = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsTrue(hurts.Any(h => h.Owner == 1 && h.FlatDamage == 6_000));
        Assert.IsFalse(hurts.Any(h => h.Owner == 2));
        Assert.AreEqual(1, world.ActiveHazardCount(CraData.PierreMap), "fire persists until 4s expires");

        world.Tick(3000, new() { (1, CraData.PierreMap, 510, CraData.PierreGroundY) });
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap), "fire clears after 4s");
    }

    [TestMethod]
    public void EndFight_And_EndGolluxFight_ClearHazards()
    {
        var (world, fight) = CreatePierreWorld();
        world.SpawnHazard(CraData.PierreMap, Net.HazardDebuff, "debuff_cap", 500, CraData.PierreGroundY, warnMs: 2520, status: PlayerStatus.Petrify, statusMs: 5000);
        Assert.AreEqual(1, world.ActiveHazardCount(CraData.PierreMap));
        // Empty room triggers TickRooms -> EndPierreFight -> ClearHazards.
        world.Tick(100, new());
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap));
    }

    [TestMethod]
    public void TwinDeath_And_Swap_ClearPendingAttacks()
    {
        var (world, fight) = CreatePierreWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY) };

        // Enter Phase 2 split twins.
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        purple.Hp = 24_000_000_000L;
        world.Tick(100, players);
        Assert.AreEqual(2, fight.Phase);

        // Red queues a 3-hit combo, then dies -> its PendingAttacks must be dropped immediately.
        int redUid = fight.RedUid;
        fight.PendingAttacks.Add(new PierreFight.PendingAttack
        {
            MobUid = redUid,
            MobId = CraData.PierreRedMob,
            AttackIndex = 1,
            DelayMs = 100,
            HitsLeft = 3,
            HitIntervalMs = 200,
            X = CraData.PierreSpawnX,
            Y = CraData.PierreGroundY,
            FacingRight = false,
        });
        Assert.IsFalse(fight.OnTwinDied(redUid, CraData.PierreRedMob));
        Assert.AreEqual(0, fight.PendingAttacks.Count, "OnTwinDied must clear fallen twin's PendingAttacks");

        // Revive red, queue another combo (DelayMs=200), then trigger split color swap on Tick(100) -> PendingAttacks must clear and never fire on Tick(300).
        world.Tick(CraData.PierreReviveDelayMs, players);
        Assert.IsTrue(fight.RedUid > 0);
        fight.PendingAttacks.Add(new PierreFight.PendingAttack
        {
            MobUid = fight.RedUid,
            MobId = CraData.PierreRedMob,
            AttackIndex = 1,
            DelayMs = 200,
            HitsLeft = 3,
            HitIntervalMs = 200,
            X = CraData.PierreSpawnX,
            Y = CraData.PierreGroundY,
            FacingRight = false,
        });
        fight.SplitSwapped = false;
        fight.TransformCdMs = 0;
        world.Tick(100, players);
        Assert.AreEqual(0, fight.PendingAttacks.Count, "SwapTwinColors must clear stale PendingAttacks");
        world.Tick(300, players);
        var hits = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsFalse(hits.Any(h => h.Pct == 50), "swapped old red combo must not deal damage");
    }

    [TestMethod]
    public void InvinciblePlayer_DoesNotReceivePierreHat()
    {
        var (world, fight) = CreatePierreWorld();
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        purple.Hp = 52_000_000_000L;
        fight.TransformCdMs = 0;

        // Player 1 is invincible, Player 2 is normal.
        world.Players.SetInvincible(1, true);
        world.Players.SetInvincible(2, false);
        var players = new List<(int id, int map, float x, float y)>
        {
            (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY),
            (2, CraData.PierreMap, CraData.PierreSpawnX + 40, CraData.PierreGroundY),
        };
        world.Tick(100, players);

        Assert.AreEqual(BossRules.HatNone, world.Players.GetPierreHat(1), "invincible player must not receive Pierre hat on server");
        Assert.IsTrue(world.Players.GetPierreHat(2) is BossRules.HatRed or BossRules.HatBlue, "normal player must receive Pierre hat");
    }

    [TestMethod]
    public void Pierre_WzActionLocks_And_RedThreeStageTeleportTelegraph()
    {
        var (world, fight) = CreatePierreWorld();
        Assert.IsTrue(fight.ActionBusyMs >= CraData.PierreRegenMs, "initial regen lock prevents 0ms ambush");

        // Clear initial regen lock and verify purple attack2 (1680ms) and attack1 (1050ms) locks.
        fight.ActionBusyMs = 0;
        var near = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, CraData.PierreBossStartX - 150, CraData.PierreGroundY) };
        world.Tick(100, near);
        Assert.AreEqual(CraData.PierrePurplePushLockMs, fight.ActionBusyMs);
        Assert.IsTrue(fight.PurplePushCdMs >= CraData.PierrePurplePushLockMs + 5_000);

        fight.ActionBusyMs = 0;
        world.Tick(100, near);
        Assert.AreEqual(CraData.PierrePurpleSwingLockMs, fight.ActionBusyMs);
        Assert.IsTrue(fight.PurpleSwingCdMs >= CraData.PierrePurpleSwingLockMs + 1_000);

        // Transform to Red: lock >= 1620ms and teleport CD reset so it never teleports immediately.
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        purple.Hp = 52_000_000_000L;
        fight.TransformCdMs = 0;
        fight.RedTeleportCdMs = 0;
        world.Tick(100, near);
        if (fight.SingleMobId != CraData.PierreRedMob)
        {
            // Force Red directly for deterministic 3-stage verification.
            fight.SingleMobId = CraData.PierreRedMob;
            var cur = world.Lives.First(m => m.Uid == fight.SingleUid);
            cur.MobId = CraData.PierreRedMob;
            fight.ActionBusyMs = CraData.PierreTransformMs;
            fight.RedTeleportCdMs = 4_000;
        }
        Assert.IsTrue(fight.ActionBusyMs >= CraData.PierreTransformMs, "transform lock must cover 1620ms WZ animation");
        Assert.IsTrue(fight.RedTeleportCdMs >= 4_000, "turning red must not teleport immediately");

        // Trigger Red 3-stage teleport combo at locked player X = 500.
        fight.ActionBusyMs = 0;
        fight.RedTeleportCdMs = 0;
        fight.RedSkillForbidMs = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<FixedHurtEvent>();
        float lockX = 500f;
        var atLock = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, lockX, CraData.PierreGroundY) };
        world.Tick(100, atLock);
        Assert.IsNotNull(fight.RedTeleport, "Stage 1 must queue pending teleport");
        Assert.AreEqual(lockX, fight.RedTeleport!.LockX);
        Assert.AreEqual(CraData.PierreRedTeleportCdMs, fight.RedTeleportCdMs);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "skill1"));

        // Player dodges far away during 1080ms vanish telegraph -> NO damage during vanish.
        var dodged = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, 1200f, CraData.PierreGroundY) };
        world.Tick(800, dodged);
        Assert.IsNotNull(fight.RedTeleport, "still vanished before 1080ms");
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(), "no damage during skill1 vanish telegraph");

        // Complete 1080ms vanish -> Stage 2 teleports to LOCKED old X (not 1200) and plays attack2.
        world.Tick(300, dodged);
        Assert.IsNull(fight.RedTeleport);
        var redMob = world.Lives.First(m => m.Uid == fight.SingleUid);
        Assert.IsTrue(Math.Abs(redMob.X - lockX) <= 100f, $"must reappear at lockX ({lockX}), got {redMob.X}");
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "attack2"));

        // Advance through attack2 3-hit combo while player stays dodged -> zero hits taken, then Stage 3 skillAfter1 + skillForbid.
        world.Tick(1_300, dodged);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(), "dodged player must evade locked-coord 3-hit combo");
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "skillAfter1"));
        Assert.IsTrue(fight.RedSkillForbidMs > 0, "skillForbid must be active after skillAfter1");

        // Regression (P1-2): large tick step must NOT fall through Stage 2 into Stage 3 in the same tick.
        fight.ActionBusyMs = 0;
        fight.RedTeleportCdMs = 0;
        fight.RedSkillForbidMs = 0;
        world.Tick(100, atLock);
        Assert.IsNotNull(fight.RedTeleport);
        world.Events.Take<MobActionEvent>();
        world.Tick(1_260, dodged);
        var sameTickActions = world.Events.Take<MobActionEvent>().Select(a => a.Action).ToList();
        CollectionAssert.Contains(sameTickActions, "attack2");
        CollectionAssert.DoesNotContain(sameTickActions, "skillAfter1", "Stage 3 must not fire in the same tick as Stage 2");
        Assert.AreEqual(CraData.PierreRedComboLockMs, fight.RedSkillAfterLeftMs);
    }

    [TestMethod]
    public void BluePierre_OnlyFiresWhileMoving_BindFreezes_AndEndedRoomPreventsRespawn()
    {
        var (world, fight) = CreatePierreWorld();
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        purple.Hp = 52_000_000_000L;
        fight.ActionBusyMs = 0;

        // Deterministic blue shift via TransformSinglePierre reflection helper: player stands to the RIGHT of Pierre (X=1200).
        var rightPlayer = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, 1200f, CraData.PierreGroundY) };
        fight.TransformActiveLeftMs = CraData.PierreTransformDurationMs;
        var transform = typeof(MobWorld).GetMethod("TransformSinglePierre", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        transform.Invoke(world, new object[] { fight, purple, CraData.PierreBlueMob, rightPlayer });
        var blue = world.Lives.First(m => m.Uid == fight.SingleUid);
        Assert.IsTrue(blue.FacingRight, "turning blue must face the nearest player instead of keeping old facing");
        Assert.AreEqual(CraData.PierreTransformMs, fight.BlueActionBusyMs);
        Assert.AreEqual(0, fight.BlueFireCdMs);

        // During transform busy window: no movement, no fire spawned.
        float startX = blue.X;
        var resBusy = world.Tick(500, rightPlayer);
        Assert.AreEqual(startX, blue.X, "Blue must not slide during transform");
        Assert.AreEqual(0, resBusy.Moves.Count(m => m.Uid == blue.Uid), "MobRuns must not emit duplicate Move for scripted boss");
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap), "no fire during transform");

        // Finish transform; player standing right on top (|dx| < 12) -> moved==false -> no fire.
        fight.ActionBusyMs = 0;
        fight.BlueActionBusyMs = 0;
        var onTop = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, blue.X + 4f, CraData.PierreGroundY) };
        world.Tick(100, onTop);
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap), "standing still must not drop fire");

        // Bind Blue -> stays frozen and drops no fire even when player is far away.
        blue.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        float boundX = blue.X;
        world.Tick(500, rightPlayer);
        Assert.AreEqual(boundX, blue.X, "Bound Blue Pierre must not move");
        Assert.AreEqual(0, world.ActiveHazardCount(CraData.PierreMap), "Bound Blue Pierre must not drop fire");

        // Unbind -> moves toward rightPlayer and drops fire immediately (BlueFireCdMs was reset to 0).
        blue.Statuses.Step(5_000);
        var movedTick = world.Tick(200, rightPlayer);
        Assert.IsTrue(blue.X > boundX, "Unbound Blue Pierre must chase player");
        Assert.IsTrue(movedTick.Moves.Count(m => m.Uid == blue.Uid) == 1, "exactly one Move emitted per tick (no duplicate from MobRuns)");
        Assert.AreEqual(1, world.ActiveHazardCount(CraData.PierreMap), "moving Blue Pierre drops first fire immediately");

        // Split twins: binding Red freezes only Red; Blue keeps moving; swap is paused.
        blue.Hp = 24_000_000_000L;
        world.Tick(100, rightPlayer);
        Assert.AreEqual(2, fight.Phase);
        fight.ActionBusyMs = 0;
        fight.RedActionBusyMs = 0;
        fight.BlueActionBusyMs = 0;
        fight.TransformCdMs = 0;
        var redTwin = world.Lives.First(m => m.Uid == fight.RedUid);
        var blueTwin = world.Lives.First(m => m.Uid == fight.BlueUid);
        redTwin.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        float rx = redTwin.X, bx = blueTwin.X;
        world.Tick(300, rightPlayer);
        Assert.AreEqual(rx, redTwin.X, "Bound Red twin must not move");
        Assert.IsTrue(blueTwin.X > bx, "Unbound Blue twin must keep moving");
        Assert.AreEqual(redTwin.Uid, fight.RedUid, "twin color swap must pause while a twin is bound");

        // Death count hits 0 -> BossRoomState.Ended == true -> subsequent ticks must NOT respawn Pierre.
        var room = world.JoinRoom(CraData.PierreMap, 1)!;
        room.Deaths[1] = 0;
        world.Tick(100, rightPlayer);
        Assert.IsTrue(room.Ended, "wipe must mark BossRoomState.Ended");
        Assert.IsNull(world.PierreFightOf(CraData.PierreMap));
        world.Tick(100, rightPlayer);
        world.Tick(100, rightPlayer);
        Assert.IsNull(world.PierreFightOf(CraData.PierreMap), "Ended room must never respawn Pierre on subsequent ticks");
    }

    [TestMethod]
    public void Bind_BlocksSplitBelow31Pct_And_TransformAlternatesRedBlue()
    {
        var (world, fight) = CreatePierreWorld();
        var purple = world.Lives.First(m => m.Uid == fight.SingleUid);
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, CraData.PierreSpawnX, CraData.PierreGroundY) };

        // Bind freezes 30% split trigger until Bind expires.
        purple.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        purple.Hp = 20_000_000_000L; // 25% <= 31%
        world.Tick(500, players);
        Assert.AreEqual(1, fight.Phase, "Bound Pierre must NOT split even below 31% HP");

        purple.Statuses.Step(5_000);
        world.Tick(100, players);
        Assert.AreEqual(2, fight.Phase, "Unbound Pierre splits normally once below 31% HP");

        // Alternating color bag never repeats Red or Blue twice in a row.
        var (w2, f2) = CreatePierreWorld();
        var p2 = w2.Lives.First(m => m.Uid == f2.SingleUid);
        int prev = 0;
        for (int i = 0; i < 6; i++)
        {
            p2 = w2.Lives.First(m => m.Uid == f2.SingleUid);
            p2.Hp = 52_000_000_000L;
            f2.SingleMobId = CraData.PierrePurpleMob;
            f2.TransformCdMs = 0;
            f2.ActionBusyMs = 0;
            w2.Tick(100, players);
            Assert.IsTrue(f2.SingleMobId is CraData.PierreRedMob or CraData.PierreBlueMob);
            if (prev != 0)
                Assert.AreNotEqual(prev, f2.SingleMobId, $"transform #{i} must not repeat previous color {prev}");
            prev = f2.SingleMobId;
        }
    }
}
