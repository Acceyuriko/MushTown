using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261210111043: the Inner Ability's multi-target +1 (SkillBoost.AbilityTargets in the Build's passives, SkillBoost.TargetCount) lets a multi-target skill take one more mob, and a single-target skill
// (mobCount 1) or a zone with no cap (mobCount 0) none. One test for each place that reads a mobCount. Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private static Build PlusOneTarget(Build build) => build.WithPassive(SkillBoost.AbilityTargets, 1);

    [TestMethod]
    public void TargetCount_AddsOneOnlyToAMultiTargetSkill()
    {
        Assert.AreEqual(9, SkillBoost.TargetCount(PlusOneTarget(Mage), Sweep, 8));
        Assert.AreEqual(8, SkillBoost.TargetCount(Mage, Sweep, 8));
        Assert.AreEqual(1, SkillBoost.TargetCount(PlusOneTarget(Mage), Sweep, 1), "mobCount 1: no mob added");
        Assert.AreEqual(0, SkillBoost.TargetCount(PlusOneTarget(Mage), Sweep, 0));
        Assert.AreEqual(10, SkillBoost.TargetCount(PlusOneTarget(Noded(Sweep, SkillBoost.TargetPlus, 1)), Sweep, 8), "the boost node's one and the Inner Ability's one add");
    }

    // The generic cast (MobWorld): Flame Sweep, 8 mobs, 12 in the box: 9 hit; a mobCount 1 cast of the same box hits one mob with or without it.
    [TestMethod]
    public void AbilityTargets_GenericCast_HitsOneMoreMob_ButNotASingleTargetOne()
    {
        Assert.AreEqual(8, SweepHitMobs(Mage));
        Assert.AreEqual(9, SweepHitMobs(PlusOneTarget(Mage)));
        Assert.AreEqual(1, SweepHitMobs(Mage, mobCount: 1));
        Assert.AreEqual(1, SweepHitMobs(PlusOneTarget(Mage), mobCount: 1));
    }

    private static int SweepHitMobs(Build build, int mobCount)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData(mobCount: mobCount));
        var world = World(assets, Enumerable.Range(0, 12).Select(i => (100 + i, 100)).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Sweep, 200);
        return Ticks(world, 500).Where(h => !h.Dot).Select(h => h.Uid).Distinct().Count();
    }

    [TestMethod]
    public void AbilityTargets_MistEruption_HitsOneMoreMob() => Assert.AreEqual((12, 13), (EruptionHitMobs(Mage), EruptionHitMobs(PlusOneTarget(Mage))));

    [TestMethod]
    public void AbilityTargets_CreepingToxinBlast_HitsOneMoreMob() => Assert.AreEqual((10, 11), (ToxinHitMobs(Mage), ToxinHitMobs(PlusOneTarget(Mage))));

    // Ignite's wall (mobCount 8): nine mobs stand in the wall, the DoT of the wall reaches 8 of them, and 9 with the Inner Ability.
    [TestMethod]
    public void AbilityTargets_IgniteWall_HitsOneMoreMob()
    {
        int Reached(Build build)
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(IgniteData());
            assets.AddWzSkill(BoltData(false, "f", attackDelayMs: 0));
            var world = World(assets, Enumerable.Repeat((50, 100), 9).ToArray());
            world.SkillStrike(7, 60, 100, true, new Random(1), build.WithPassive(MushTown.Skills.Ignite.Prop, 100), Bolt, 78);
            for (int ms = 100; ms <= 3000; ms += 100)
                if (world.Tick(100, new()).Strikes.Where(s => s.hit.Dot && s.hit.Skill == Ignite).Select(s => s.hit.Uid).Distinct().Count() is > 0 and var beat) return beat; // the first beat of the wall
            return 0;
        }
        Assert.AreEqual((8, 9), (Reached(Mage), Reached(PlusOneTarget(Mage))));
    }

    // Ifrit's own attack (3 mobs) and Elemental Fury's volley (12 mobs) both read the cap of the Ifrit brain.
    [TestMethod]
    public void AbilityTargets_Ifrit_HitsOneMoreMob()
    {
        int Reached(Build build)
        {
            using var assets = new TempAssets();
            var world = IfritWorld(assets, (50, 100), (100, 100), (150, 100), (200, 100), (250, 100));
            CastIfrit(world, build);
            var (hits, _) = IfritRun(world, 3600, 0);
            return hits.Where(h => h.Skill == Ifrit && !h.Dot).Select(h => h.Uid).Distinct().Count();
        }
        Assert.AreEqual((3, 4), (Reached(Mage), Reached(PlusOneTarget(Mage))));
    }

    [TestMethod]
    public void AbilityTargets_ElementalFury_HitsOneMoreMob()
    {
        int Reached(Build build)
        {
            using var assets = new TempAssets();
            var world = FuryWorld(assets, Enumerable.Range(0, 14).Select(i => (-150 + i * 20, 100)).ToArray());
            CastIfrit(world);
            CastFury(world, build);
            return FuryRun(world, 1700).furyHits.Single().Value.Select(h => h.Uid).Distinct().Count();
        }
        Assert.AreEqual((12, 13), (Reached(FuryAt(30)), Reached(PlusOneTarget(FuryAt(30)))));
    }

    // Poison Nova: each cloud's explosion takes at most the child's mobCount (12) mobs; 20 mobs in every box and u 20: 15 clouds x 12 mobs x 12 hits, with the Inner Ability 15 x 13 x 12.
    [TestMethod]
    public void AbilityTargets_PoisonNovaCloud_TakesOneMoreMob()
    {
        int Hits(Build build)
        {
            using var assets = new TempAssets();
            var data = NovaData(1);
            data.Common["u"] = SkillFormula.Levels("20", 30);
            assets.AddWzSkill(data);
            assets.AddWzSkill(MistEruptionData());
            var world = World(assets, 300, Enumerable.Range(0, 20).Select(i => (i - 10, 100)).ToArray());
            CastNova(world, build);
            ZoneRun(world, 1700);
            CastEruptionAfterNova(world, build);
            return ZoneRun(world, 700).Count(h => h.Skill == Nova && !h.Dot);
        }
        Assert.AreEqual((15 * 12 * 12, 15 * 13 * 12), (Hits(NovaAt(30)), Hits(PlusOneTarget(NovaAt(30)))));
    }

    // Erda Fountain (mobCount 10 in WZ summon/attack1/info): 20 mobs in the box, the first attack hits 10 mobs x 4 segments = 40, with the Inner Ability 11 x 4 = 44.
    [TestMethod]
    public void AbilityTargets_ErdaFountain_HitsOneMoreMob()
    {
        int First(Build build)
        {
            using var assets = new TempAssets();
            var world = FountainWorld(assets, Enumerable.Range(0, 20).Select(i => (-190 + i * 30, 100)).ToArray());
            world.SkillStrike(7, 0, 100, true, new Random(1), build, WzSkillData.ErdaFountain, (int)FountainData().Value("damage", 30), attacker: 1);
            return FountainRun(world, 4000).hits.Count;
        }
        Assert.AreEqual((40, 44), (First(ShowerBuild()), First(PlusOneTarget(ShowerBuild()))));
    }
}
