using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PrincessNoFightTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return Path.Combine(d.FullName, "assets");
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static (MobWorld World, PrincessNoFight Fight, Mob Boss) Setup(bool requireReady = false)
    {
        var world = new MobWorld(AssetsDir()) { RequireBossReady = requireReady };
        world.EnterMap(PrincessNoData.BattleMap);
        world.JoinRoom(PrincessNoData.BattleMap, 1);
        var fight = world.PrincessNoFightOf(PrincessNoData.BattleMap)!;
        var boss = world.FindMob(fight.BossUid)!;
        world.Events.Take<BossStateEvent>();
        world.Events.Take<MobActionEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<HazardSpawnEvent>();
        world.Events.Take<HazardClearEvent>();
        return (world, fight, boss);
    }

    [TestMethod]
    public void Scheduler_UsesRealPatternsJson_Start3s_Global4s_AndSoundKeysRegistered()
    {
        var (world, fight, _) = Setup(requireReady: true);
        Assert.AreEqual(3000, fight.Table.StartCooltimeMs);
        Assert.AreEqual(4000, fight.Table.GlobalCooltimeMs);
        Assert.AreEqual(12000, fight.PatternCds["003"]);

        // Before BossReady: nothing ticks or casts.
        world.Tick(5000, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count);

        world.MarkBossReady(PrincessNoData.BattleMap, 1);
        world.Tick(2900, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count, "must wait full 3s startDelay");

        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(1, world.Events.Take<MobActionEvent>().Count, "casts after 3s startDelay");
        Assert.AreEqual(4000, fight.GlobalCdMs);

        // Verify every mapped SFX key is registered in SoundKey.Sfx.
        foreach (string action in new[] { "skill1", "skill2", "skill3", "skill4", "skillAfter4", "skill5" })
            CollectionAssert.Contains(SoundKey.Sfx, PrincessNoData.ActionSfxKey(action));
        CollectionAssert.Contains(SoundKey.Sfx, PrincessNoData.PatternSfxKey("002", "End"));
        CollectionAssert.Contains(SoundKey.Sfx, "pno_die");
    }

    [TestMethod]
    public void Pattern000_Flamethrower_Deals10PctSixHits_AndMirrorsFacing()
    {
        var (world, fight, boss) = Setup();
        boss.X = 0;
        boss.Y = PrincessNoData.BossGroundY;
        float px = -200; // left of boss
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "000", targetX: px));
        Assert.IsFalse(boss.FacingRight);
        Assert.AreEqual("skill1", world.Events.Take<MobActionEvent>().Single().Action);

        // 1400 + 5*250 = 2650ms total.
        int totalHurts = 0;
        int totalHitFx = 0;
        for (int t = 0; t < 28; t++)
        {
            world.Tick(100, [(1, PrincessNoData.BattleMap, px, PrincessNoData.BossGroundY)]);
            var hurts = world.Events.Take<FixedHurtEvent>();
            foreach (var h in hurts)
            {
                Assert.AreEqual(10, h.Pct);
                Assert.AreEqual(1, h.Owner);
                totalHurts++;
            }
            totalHitFx += world.Events.Take<HazardSpawnEvent>().Count(e => e.ArtKey == "pno/fx_000_hit");
        }
        Assert.AreEqual(6, totalHurts);
        Assert.AreEqual(6, totalHitFx);
    }

    [TestMethod]
    public void Pattern001_WaterStrike_Deals20PctThreeHits_AndCoversBehindBoss()
    {
        var (world, _, boss) = Setup();
        boss.X = 0;
        boss.Y = PrincessNoData.BossGroundY;
        float px = 200; // right side: boss flips right, Water Strike box [-300, 400] hits up to 300px behind
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "001", targetX: px));
        Assert.IsTrue(boss.FacingRight);
        Assert.AreEqual("skill2", world.Events.Take<MobActionEvent>().Single().Action);

        int hurtsBehind = 0;
        for (int t = 0; t < 25; t++)
        {
            world.Tick(100, [(1, PrincessNoData.BattleMap, -100, PrincessNoData.BossGroundY)]);
            hurtsBehind += world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 20 && h.Owner == 1);
        }
        Assert.AreEqual(3, hurtsBehind);
    }

    [TestMethod]
    public void Pattern002_PurpleExplosions_ThreeSequentialWarningsAndDetonations()
    {
        var (world, fight, _) = Setup();
        float px = -120;
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "002", targetX: px));
        Assert.AreEqual("skill3", world.Events.Take<MobActionEvent>().Single().Action);

        int warns = world.Events.Take<HazardSpawnEvent>().Count(e => e.ArtKey == "pno/fx_002_pre");
        int blasts = 0;
        int hurts = 0;
        int clears = 0;
        for (int t = 0; t < 47; t++)
        {
            world.Tick(100, [(1, PrincessNoData.BattleMap, px, PrincessNoData.BossGroundY)]);
            var sp = world.Events.Take<HazardSpawnEvent>();
            warns += sp.Count(e => e.ArtKey == "pno/fx_002_pre");
            blasts += sp.Count(e => e.ArtKey == "pno/fx_002_attack");
            clears += world.Events.Take<HazardClearEvent>().Count;
            hurts += world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 40 && h.Owner == 1);
        }
        Assert.AreEqual(3, warns);
        Assert.AreEqual(3, blasts);
        Assert.AreEqual(3, clears);
        Assert.AreEqual(3, hurts);
        Assert.AreEqual(0, fight.ActiveHazardUids.Count);
    }

    [TestMethod]
    public void Pattern003_TeleportAttack_ClampsFloor_SwitchesToSkillAfter4_AndDodgesByJump()
    {
        var (world, _, boss) = Setup();
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "003", targetX: 9999f));
        Assert.AreEqual("skill4", world.Events.Take<MobActionEvent>().Single().Action);

        // 800ms -> teleport clamped to BattleGroundRightX (677), emits skillAfter4.
        world.Tick(800, [(1, PrincessNoData.BattleMap, 677, PrincessNoData.BossGroundY - 60)]);
        Assert.AreEqual(PrincessNoData.BattleGroundRightX, boss.X);
        Assert.AreEqual("skillAfter4", world.Events.Take<MobActionEvent>().Single().Action);

        // Player jumping 60px above ground dodges the 20px-tall 100% band.
        world.Tick(800, [(1, PrincessNoData.BattleMap, 677, PrincessNoData.BossGroundY - 60)]);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count);

        // Repeat with grounded player: takes 100% FixedHurtEvent.
        world.Events.Take<MobActionEvent>();
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "003", targetX: -9999f));
        world.Tick(800, [(1, PrincessNoData.BattleMap, -687, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(PrincessNoData.BattleGroundLeftX, boss.X);
        world.Tick(800, [(1, PrincessNoData.BattleMap, -687, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(1, world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == 100 && h.Owner == 1));
    }

    [TestMethod]
    public void Bind_PausesSchedulerAndPendingAttacks_AndKillClearsActiveHazards()
    {
        var (world, fight, boss) = Setup();
        Assert.IsTrue(world.StartPrincessNoPatternForTest(PrincessNoData.BattleMap, "002", targetX: 0));
        int warnUid = fight.ActiveHazardUids.Single();
        world.Events.Take<HazardSpawnEvent>();
        world.Events.Take<HazardClearEvent>();

        boss.Statuses.Add(MobStatusKind.Bind, 1, 5000);
        world.Tick(3000, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count, "Bind must prevent pending detonation");
        Assert.AreEqual(1, fight.PendingAttacks.Count, "pending attack remains paused while bound");

        // Kill boss while warning is active: pending cleared and HazardClearEvent sent for warnUid.
        boss.Hp = 1;
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        world.Strike(PrincessNoData.BattleMap, boss.X - 20, boss.Y, true, new Random(1), build, attacker: 1);
        Assert.AreEqual(0, fight.PendingAttacks.Count);
        Assert.AreEqual(0, fight.ActiveHazardUids.Count);
        Assert.IsTrue(world.Events.Take<HazardClearEvent>().Any(c => c.Uid == warnUid && c.Map == PrincessNoData.BattleMap));
    }
}
