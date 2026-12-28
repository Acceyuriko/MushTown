using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PrincessNoP4Tests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return Path.Combine(d.FullName, "assets");
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static (MobWorld World, PrincessNoFight Fight, Mob Boss) Setup()
    {
        var world = new MobWorld(AssetsDir());
        world.EnterMap(PrincessNoData.BattleMap);
        world.JoinRoom(PrincessNoData.BattleMap, 1);
        var fight = world.PrincessNoFightOf(PrincessNoData.BattleMap)!;
        fight.Rng = new Random(7);
        fight.GlobalCdMs = 600_000; // isolate mechanics unless explicitly triggered
        fight.TrigramActivateCdMs = 600_000;
        var boss = world.FindMob(fight.BossUid)!;
        world.Events.Take<PnoTrigramEvent>();
        world.Events.Take<BossStateEvent>();
        world.Events.Take<MobActionEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        world.Events.Take<HazardSpawnEvent>();
        world.Events.Take<HazardClearEvent>();
        return (world, fight, boss);
    }

    [TestMethod]
    public void HpThresholds_70_50_30_ForceNonBlackTrigrams_OnceEach_AndSkipWhileBound()
    {
        var (world, fight, boss) = Setup();
        boss.Hp = (long)(boss.MaxHp * 0.69);

        // Bound: 70% must NOT trigger yet.
        boss.Statuses.Add(MobStatusKind.Bind, 1, 500);
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, fight.HpRatesTriggered.Count);
        Assert.AreEqual(0, fight.PackedTrigramStates());

        // Let Bind expire -> 70% fires once, picking a non-black trigram (0..3) for 60s with notice 2.
        world.Tick(500, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(fight.HpRatesTriggered.Contains(70));
        int active70 = Enumerable.Range(0, 4).Single(i => fight.TrigramStates[i] == PrincessNoData.TrigramActive);
        Assert.AreEqual(PrincessNoData.TrigramInactive, fight.TrigramStates[4], "black trigram must never be picked by HP threshold");
        Assert.AreEqual(60_000, fight.TrigramTimersMs[active70]);
        Assert.IsTrue(world.Events.Take<PnoTrigramEvent>().Any(e => e.NoticeIndex == 2));

        // 50% and 30% each activate a distinct non-black trigram.
        boss.Hp = (long)(boss.MaxHp * 0.50);
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(2, Enumerable.Range(0, 4).Count(i => fight.TrigramStates[i] == PrincessNoData.TrigramActive));

        boss.Hp = (long)(boss.MaxHp * 0.30);
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(3, Enumerable.Range(0, 4).Count(i => fight.TrigramStates[i] == PrincessNoData.TrigramActive));
        Assert.AreEqual(PrincessNoData.TrigramInactive, fight.TrigramStates[4]);

        // Re-ticking below 30% does not re-trigger the 4th non-black trigram.
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(3, Enumerable.Range(0, 4).Count(i => fight.TrigramStates[i] == PrincessNoData.TrigramActive));
    }

    [TestMethod]
    public void StopableTimeout_Spawns3Eels_10PctAttack_ExpiresAt15s_AndBurySkipsGrave()
    {
        var (world, fight, boss) = Setup();
        boss.Statuses.Add(MobStatusKind.Bind, 1, 60_000);
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 4, PrincessNoData.TrigramStopable));

        // Timeout 12s -> Active + 3 penalty eels 9450053.
        world.Tick(12_000, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        var eels = fight.Summons.Where(s => s.MobId == PrincessNoData.EelMob).ToList();
        Assert.AreEqual(3, eels.Count);
        Assert.IsTrue(eels.All(e => e.LifeLeftMs == PrincessNoData.EelRemoveAfterMs));

        // Kill one eel: must NOT create a Grave or drop loot.
        int victimUid = eels[0].Uid;
        var victim = world.FindMob(victimUid)!;
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 100_000_000 };
        victim.Hp = 1;
        world.Strike(PrincessNoData.BattleMap, victim.X, victim.Y, victim.FacingRight, new Random(1), build, attacker: 1);
        Assert.IsNull(world.FindMob(victimUid));
        Assert.IsFalse(fight.Summons.Any(s => s.Uid == victimUid));
        Assert.AreEqual(2, fight.Summons.Count(s => s.MobId == PrincessNoData.EelMob));

        // Advance past remaining 2 eels' attack (cd <= 1500ms + attackAfter 450ms) -> 10% FixedHurtEvent.
        var playerX = world.FindMob(fight.Summons[0].Uid)!.X - 140f;
        world.Events.Take<FixedHurtEvent>();
        for (int t = 0; t < 3_000; t += 100)
            world.Tick(100, [(1, PrincessNoData.BattleMap, playerX, PrincessNoData.BossGroundY)]);
        var hurts = world.Events.Take<FixedHurtEvent>();
        Assert.IsTrue(hurts.Any(h => h.Pct == PrincessNoData.EelDamPct && h.Owner == 1), "eel must deal 10% fixDamR");

        // After 15s total life: remaining eels expire cleanly.
        world.Tick(13_000, [(1, PrincessNoData.BattleMap, playerX, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, fight.Summons.Count(s => s.MobId == PrincessNoData.EelMob));
    }

    [TestMethod]
    public void ActiveTrigrams_0_To_3_SummonGenerals_WithExactDamageAndDebuffs()
    {
        // 0: Mikagami (9450004) -> orb 20% + Stun 3s
        {
            var (world, fight, _) = Setup();
            world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 0, PrincessNoData.TrigramActive);
            world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
            var s = fight.Summons.Single(x => x.MobId == PrincessNoData.GoldfishMob);
            var fish = world.FindMob(s.Uid)!;
            float targetX = fish.X < 0 ? fish.X + 220f : fish.X - 220f;
            world.Events.Take<HazardSpawnEvent>();
            world.Events.Take<FixedHurtEvent>();
            for (int t = 0; t < 3_000; t += 100)
                world.Tick(100, [(1, PrincessNoData.BattleMap, targetX, PrincessNoData.BossGroundY)]);
            Assert.IsTrue(world.Events.Take<HazardSpawnEvent>().Any(h => h.Kind == Net.HazardOrb && h.ArtKey == PrincessNoData.GoldfishBallArt));
            var hurt = world.Events.Take<FixedHurtEvent>().FirstOrDefault(h => h.Owner == 1);
            Assert.AreEqual(PrincessNoData.GoldfishFixDamR, hurt.Pct, "Mikagami must deal WZ 20%");
            Assert.IsFalse(hurt.Stun, "must not set Zakum explosion Stun=true alongside Status=Stun");
            Assert.AreEqual(PlayerStatus.Stun, hurt.Status);
            Assert.AreEqual(PrincessNoData.GoldfishStunMs, hurt.StatusMs);
        }

        // 1: Renka (9450010) -> 50% + Weakness 4s
        {
            var (world, fight, _) = Setup();
            world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 1, PrincessNoData.TrigramActive);
            world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
            var s = fight.Summons.Single(x => x.MobId == PrincessNoData.RenkaMob);
            var renka = world.FindMob(s.Uid)!;
            float targetX = renka.FacingRight ? renka.X + 200f : renka.X - 200f;
            world.Events.Take<FixedHurtEvent>();
            world.Events.Take<PlayerDebuffEvent>();
            for (int t = 0; t < 2_500; t += 100)
                world.Tick(100, [(1, PrincessNoData.BattleMap, targetX, PrincessNoData.BossGroundY)]);
            Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.Pct == 50));
            Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Owner == 1 && d.Kind == Net.DebuffWeakness && d.Ms == PrincessNoData.RenkaWeaknessMs));
        }

        // 2: Oura Shogun (9450014) -> 70%
        {
            var (world, fight, _) = Setup();
            world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 2, PrincessNoData.TrigramActive);
            world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
            Assert.IsTrue(fight.Summons.Any(x => x.MobId == PrincessNoData.OuraShogunMob));
            world.Events.Take<FixedHurtEvent>();
            for (int t = 0; t < 3_500; t += 100)
                world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
            Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.Pct == 70));
        }

        // 3: Miroku (9450020) -> 20% + IgnoreResist Stun 4s
        {
            var (world, fight, _) = Setup();
            world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 3, PrincessNoData.TrigramActive);
            world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
            var s = fight.Summons.Single(x => x.MobId == PrincessNoData.MirokuMob);
            var miroku = world.FindMob(s.Uid)!;
            float targetX = miroku.FacingRight ? miroku.X + 200f : miroku.X - 200f;
            world.Events.Take<FixedHurtEvent>();
            for (int t = 0; t < 2_500; t += 100)
                world.Tick(100, [(1, PrincessNoData.BattleMap, targetX, PrincessNoData.BossGroundY)]);
            var hurt = world.Events.Take<FixedHurtEvent>().FirstOrDefault(h => h.Owner == 1);
            Assert.AreEqual(20, hurt.Pct);
            Assert.IsFalse(hurt.Stun, "must not set Zakum explosion Stun=true alongside Status=Stun");
            Assert.AreEqual(PlayerStatus.Stun, hurt.Status);
            Assert.IsTrue(hurt.IgnoreResist, "Miroku stun must ignore status resistance");
            Assert.AreEqual(PrincessNoData.MirokuStunMs, hurt.StatusMs);
        }
    }

    [TestMethod]
    public void BlackTrigram4_UnlocksSakura004_Deals200Pct_SetsBossFixedDamage1_AndRestoresAfter()
    {
        var (world, fight, boss) = Setup();
        fight.GlobalCdMs = 0;
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 4, PrincessNoData.TrigramActive));

        world.Tick(100, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Uid == boss.Uid && a.Action == "skill5"));
        Assert.AreEqual(1, boss.FixedDamage, "Princess No must take 1 damage per hit during 004 Sakura Shower");
        Assert.AreEqual(60_000, fight.PatternCds["004"]);

        // At +1000ms: full-screen sakura effect spawns.
        world.Tick(1_000, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<HazardSpawnEvent>().Any(h => h.ArtKey == "pno/fx_004_screen"));

        // At +3000ms: full-screen 200% damage hits even far-away player.
        world.Tick(2_000, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.Pct == 200));

        // At +4000ms: cast finishes and FixedDamage returns to 0.
        world.Tick(1_000, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, boss.FixedDamage);
        Assert.AreEqual(0, fight.SakuraLeftMs);
    }

    [TestMethod]
    public void Bind_DuringSakura004_CancelsCast_ClearsScreenHazard_AndRestoresFixedDamage0()
    {
        var (world, fight, boss) = Setup();
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 4, PrincessNoData.TrigramActive));
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "004"));
        Assert.AreEqual(1, boss.FixedDamage);

        // Advance past +1000ms so fx_004_screen has spawned, but before +3000ms hit.
        world.Tick(1_100, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        int screenUid = fight.SakuraScreenHazardUid;
        Assert.AreNotEqual(0, screenUid);
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<HazardClearEvent>();

        // Bind interrupts 004 immediately: FixedDamage -> 0, screen hazard cleared, no 200% hit.
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        world.Tick(100, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, boss.FixedDamage);
        Assert.AreEqual(0, fight.SakuraLeftMs);
        Assert.AreEqual(0, fight.SakuraScreenHazardUid);
        Assert.IsTrue(world.Events.Take<HazardClearEvent>().Any(h => h.Uid == screenUid));

        // Even after advancing past original 3000ms mark, no 200% sakura damage resolves.
        world.Tick(3_000, [(1, PrincessNoData.BattleMap, -400, PrincessNoData.BossGroundY)]);
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == 200));
    }

    [TestMethod]
    public void Trigram0_ExpiringToInactive_ClearsInFlightGoldfishOrbs()
    {
        var (world, fight, _) = Setup();
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 0, PrincessNoData.TrigramActive));
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        // Tick until Mikagami fires its orb (cd 400ms + attackAfter 1050ms).
        for (int t = 0; t < 1_700 && fight.Orbs.Count == 0; t += 100)
            world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(fight.Orbs.Count > 0, "expected in-flight goldfish orb");
        int orbUid = fight.Orbs[0].HazardUid;
        world.Events.Take<HazardClearEvent>();

        // Force trigram 0 timer to expire naturally -> Active -> Inactive clears in-flight orb.
        fight.TrigramTimersMs[0] = 50;
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(PrincessNoData.TrigramInactive, fight.TrigramStates[0]);
        Assert.AreEqual(0, fight.Orbs.Count);
        Assert.IsTrue(world.Events.Take<HazardClearEvent>().Any(h => h.Uid == orbUid));
    }

    [TestMethod]
    public void FightEnd_CleansAllSummons_Orbs_SakuraHazards_AndResetsBossFixedDamage()
    {
        var (world, fight, boss) = Setup();
        world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 0, PrincessNoData.TrigramActive);
        world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 4, PrincessNoData.TrigramActive);
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "004"));
        world.Tick(1_100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(fight.Summons.Count > 0);
        Assert.AreEqual(1, boss.FixedDamage);

        // Leave room -> EndPrincessNoFight runs and cleans everything.
        world.Tick(100, new List<(int id, int map, float x, float y)>());
        Assert.IsNull(world.PrincessNoFightOf(PrincessNoData.BattleMap));
        Assert.IsTrue(world.Events.Take<PnoTrigramEvent>().Any(e => e.States == 0 && e.HolderId == -1));
        Assert.IsTrue(world.Events.Take<HazardClearEvent>().Count > 0);
    }
}
