using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxEyeAndJewelTests
{
    private const int Head = GolluxData.HeadMap;

    private static MobData CreateP2Data() => new()
    {
        MobId = GolluxData.P2EyesMob,
        MaxHp = 350_000_000_000L,
        Def = 1.5,
        Speed = 200,
        Attacks = new()
        {
            new() { Index = 0, Action = 1, Cooltime = 30000, AfterDelay = 3000, AttackAfter = 540, FixDamR = 30, Knockback = true, TrembleForce = 300, Range = new() { LtX = -1000, LtY = -770, RbX = 1000, RbY = 90 } },
            new() { Index = 1, Action = 2, AfterDelay = 2000, AttackAfter = 900, FixDamR = 30, Magic = true, Knockback = true, OnlyFsm = true, Range = new() { LtX = -350, LtY = -527, RbX = 250, RbY = -351 } },
            new() { Index = 2, Action = 3, Type = 3, Cooltime = 7000, AfterDelay = 2000, AttackAfter = 1200, FixDamR = 50, Range = new() { LtX = -54, LtY = -235, RbX = 64, RbY = 1, Start = -3, AreaCount = 13, AttackCount = 9 } },
            new() { Index = 3, Action = 4, Type = 6, Cooltime = 15000, AfterDelay = 1000, AttackAfter = 1080, FixDamR = 50, NotMissAttack = true, TrembleForce = 350, Range = new() { LtX = -1000, LtY = -770, RbX = 1000, RbY = 90 } },
            new() { Index = 4, Action = 5, Cooltime = 15000, AfterDelay = 5000, AttackAfter = 1290, EffectAfter = 270, FixDamR = 100, OneWay = -1, Range = new() { LtX = -530, LtY = -495, RbX = -90, RbY = -310 } },
            new() { Index = 5, Action = 6, Cooltime = 15000, AfterDelay = 5000, AttackAfter = 1290, EffectAfter = 270, FixDamR = 100, OneWay = 1, Range = new() { LtX = -530, LtY = -495, RbX = -90, RbY = -310 } },
            new() { Index = 6, Action = 7, Cooltime = 20000, AfterDelay = 5000, AttackAfter = 1290, EffectAfter = 270, FixDamR = 100, OneWay = -1, Range = new() { LtX = -500, LtY = -130, RbX = -40, RbY = 70 } },
            new() { Index = 7, Action = 8, Cooltime = 20000, AfterDelay = 5000, AttackAfter = 1290, EffectAfter = 270, FixDamR = 100, OneWay = 1, Range = new() { LtX = -500, LtY = -130, RbX = -40, RbY = 70 } },
            new() { Index = 8, Action = 9, Cooltime = 20000, AfterDelay = 5000, AttackAfter = 1290, EffectAfter = 270, FixDamR = 100, OneWay = -1, Range = new() { LtX = -940, LtY = -150, RbX = -470, RbY = 30 } },
            new() { Index = 9, Action = 10, Cooltime = 20000, AfterDelay = 5000, AttackAfter = 1290, EffectAfter = 270, FixDamR = 100, OneWay = 1, Range = new() { LtX = -940, LtY = -150, RbX = -470, RbY = 30 } },
        },
    };

    private static MobData CreateP3Data() => new()
    {
        MobId = GolluxData.P3JewelMob,
        MaxHp = 70_000_000_000L,
        Def = 1.5,
        Speed = 200,
        Touch = 8500,
        Attacks = new()
        {
            new() { Index = 0, Action = 1, Cooltime = 5000, AfterDelay = 2000, AttackAfter = 360, Knockback = true, TrembleForce = 300, Range = new() { LtX = -600, LtY = -910, RbX = 600, RbY = 100 } },
        },
    };

    private static MobSkillTable CreateSkills() => new()
    {
        Skills = new()
        {
            new() { SkillId = 171, Level = 7, Interval = 20, Time = 3, FixDamRBT = 99, IgnoreResist = true },
            new() { SkillId = 145, Level = 26, Interval = 30, Time = 4, HpDeltaR = 5, X = 100000, Y = 500 },
            new() { SkillId = 142, Level = 8, Interval = 1, Time = 10, Hp = 10, X = 1 },
        },
    };

    [TestMethod]
    public void P2_ReverseBomb3s_QueuesPoisonGas_Blasts99Pct_AndClearsOnOut00()
    {
        var ai = new GolluxEyeAi(CreateP2Data(), CreateSkills());
        var p = new List<(int id, int map, float x, float y)>
        {
            (1, Head, -280, GolluxData.P2PlatformY),
            (2, Head, -120, GolluxData.P2PlatformY), // inside bombInfo (-220..220)
            (3, Head, 400, GolluxData.P2PlatformY),  // outside bombInfo
        };
        var start = ai.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 16, p);
        Assert.AreEqual("skill2", start.StartedAction!.Value.Action);
        Assert.AreEqual(GolluxData.BombTimeMs, start.Bombs[0].LeftMs, "WZ 171/7 time=3s overrides old 10s text");
        Assert.IsTrue(start.Hits.Any(h => h.Owner == 1 && h.Pct == 0 && h.Status == PlayerStatus.Reverse && h.IgnoreResist && h.IgnoreShield && h.StatusMs == GolluxData.BombTimeMs),
            "Reverse must apply immediately when bomb is planted and bypass Elemental Adaptation shield");
        Assert.IsTrue(ai.PoisonGasQueued, "Poison Gas onlyFsm=1 must follow Skill 171/7");
        Assert.AreEqual(20_000, ai.BombCooldownLeft);

        // Next tick after afterDelay triggers Poison Gas (attack2)
        var gas = ai.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 1000, p);
        Assert.AreEqual("attack2", gas.StartedAction!.Value.Action);
        Assert.IsFalse(ai.PoisonGasQueued);

        // At t=3000ms (2000ms more), BOTH Poison Gas (900ms -> 30% + KB on p1,p2) AND Reverse Bomb (3000ms -> 99% + 2s Stun on p1,p2) fire!
        var boom = ai.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 2000, p);
        var bombHits = boom.Hits.Where(h => h.Pct == 99).ToList();
        var gasHits = boom.Hits.Where(h => h.Pct == 30).ToList();
        Assert.AreEqual(2, gasHits.Count, "Poison Gas hits p1 & p2 for 30%");
        Assert.AreEqual(2, bombHits.Count, "Reverse Bomb blasts p1 & p2 for 99%");
        Assert.IsTrue(bombHits.All(h => h.Stun && h.Status == null && h.IgnoreResist && h.IgnoreShield && h.StatusMs == 2000),
            "Bomb explosion deals 99% + 2s Stun (bypassing Elemental Adaptation shield) without re-applying Reverse");
        Assert.IsFalse(boom.Hits.Any(h => h.Owner == 3));

        // out00 exit clears active bomb without detonation damage.
        Assert.IsTrue(ai.TryPlantBombForTest(Head, 1, 3000, out _));
        var cleared = ai.ClearPlayerBomb(Head, 1);
        Assert.IsNotNull(cleared);
        Assert.AreEqual(0, cleared!.Value.LeftMs);
        Assert.AreEqual(0, ai.Bombs.Count);
    }

    [TestMethod]
    public void P2_Reflect_GroundShaker_Explosions_AndHands()
    {
        var ai = new GolluxEyeAi(CreateP2Data(), CreateSkills());
        var platformPlayer = new List<(int id, int map, float x, float y)> { (1, Head, -280, GolluxData.P2PlatformY) };

        // 145/26 Reflect triggers after HP drops >= 5% (HPDeltaR=5)
        var refRes = ai.Tick(Head, 10, 0, 62, 330_000_000_000L, 350_000_000_000L, 16, platformPlayer);
        Assert.IsTrue(refRes.ReflectActivated);
        Assert.AreEqual("skill1", refRes.StartedAction!.Value.Action);
        Assert.AreEqual(30_000, ai.ReflectCooldownLeft);

        // Ground explosions spawn 9 AreaWarningEvents and hit players inside warning columns for 50% HP.
        var warns = new List<AreaWarningEvent>();
        ai.ForceStartAttack(10, 2, false, warns);
        Assert.AreEqual(9, warns.Count);
        var expHit = ai.Tick(Head, 10, 0, 62, 330_000_000_000L, 350_000_000_000L, 1200,
            new List<(int, int, float, float)> { (1, Head, warns[0].X, GolluxData.GroundY) });
        Assert.AreEqual(1, expHit.Hits.Count);
        Assert.AreEqual(50, expHit.Hits[0].Pct);

        // Upper Right Hand (attack 5, oneWay=+1) flips range from -530..-90 to +90..+530.
        var ai2 = new GolluxEyeAi(CreateP2Data(), CreateSkills());
        ai2.ForceStartAttack(10, 5, facingRight: true);
        var handRes = ai2.Tick(Head, 10, 0, 62, 330_000_000_000L, 350_000_000_000L, 1290,
            new List<(int, int, float, float)> { (1, Head, 300, -350), (2, Head, -300, -350) });
        Assert.AreEqual(1, handRes.Hits.Count);
        Assert.AreEqual(1, handRes.Hits[0].Owner);
        Assert.AreEqual(100, handRes.Hits[0].Pct);

        // attack 0: full-map WZ range (-1000..1000) and attackAfter=540ms
        var ai3 = new GolluxEyeAi(CreateP2Data(), CreateSkills());
        ai3.ForceStartAttack(10, 0, facingRight: false);
        Assert.AreEqual(0, ai3.Tick(Head, 10, 0, 62, 330_000_000_000L, 350_000_000_000L, 539,
            new List<(int, int, float, float)> { (1, Head, -950, 62), (2, Head, 950, 62) }).Hits.Count);
        var swHit = ai3.Tick(Head, 10, 0, 62, 330_000_000_000L, 350_000_000_000L, 1,
            new List<(int, int, float, float)> { (1, Head, -950, 62), (2, Head, 950, 62) });
        Assert.AreEqual(2, swHit.Hits.Count);
        Assert.IsTrue(swHit.Hits.All(h => h.Pct == 30 && h.KnockDir != 0));

        // attack 3 (Ground Shaker): must NOT auto-trigger when nobody stands on the ground.
        var onlyAttack3 = new MobData
        {
            MobId = GolluxData.P2EyesMob,
            MaxHp = 350_000_000_000L,
            Def = 1.5,
            Speed = 200,
            Attacks = new() { CreateP2Data().Attacks![3] },
        };
        var ai4 = new GolluxEyeAi(onlyAttack3, CreateSkills());
        ai4.TryPlantBombForTest(Head, 99, 99_000, out _); // bypass bomb skill
        var airOnly = new List<(int, int, float, float)> { (1, Head, -280, GolluxData.P2PlatformY) };
        Assert.IsNull(ai4.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 16, airOnly).StartedAction,
            "Ground Shaker must not trigger when no player stands on ground");
        var ai5 = new GolluxEyeAi(onlyAttack3, CreateSkills());
        // Verify Ground Shaker fires once a player IS on the ground (after skills on cooldown).
        var groundShakerReady = new List<(int, int, float, float)> { (1, Head, -280, GolluxData.GroundY) };
        var skTick = ai5.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 16, groundShakerReady); // fires bomb first
        Assert.AreEqual("skill2", skTick.StartedAction!.Value.Action);
        var gasSkip = ai5.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 1000, groundShakerReady);
        Assert.IsNull(gasSkip.StartedAction); // attack 1 not in onlyAttack3
        var gs = ai5.Tick(Head, 10, 0, 62, 350_000_000_000L, 350_000_000_000L, 16, groundShakerReady);
        Assert.AreEqual("attack4", gs.StartedAction!.Value.Action);
    }

    [TestMethod]
    public void P3_WeakShockwaveUsesPADamage_AndHardSkinActivatesAt10PctHp()
    {
        var ai = new GolluxJewelAi(CreateP3Data());
        var topPlayer = new List<(int id, int map, float x, float y)> { (1, Head, -100, GolluxData.P3PlatformY) };

        // Above 10% HP: weak shockwave fires (PADamage=8500, no fixDamR), HardSkin OFF.
        var start = ai.Tick(Head, 20, 0, 62, 70_000_000_000L, 70_000_000_000L, 16, topPlayer);
        Assert.IsFalse(start.HardSkinActivated);
        Assert.AreEqual("attack1", start.StartedAction!.Value.Action);
        var hit = ai.Tick(Head, 20, 0, 62, 70_000_000_000L, 70_000_000_000L, 360, topPlayer);
        Assert.AreEqual(1, hit.Hits.Count);
        Assert.AreEqual(0, hit.Hits[0].Pct);
        Assert.AreEqual(8500, hit.Hits[0].FlatDamage);

        // At 10% HP while attack1 ActiveCast is still playing: HardSkin activates silently without interrupting attack1.
        var hsDuringCast = ai.Tick(Head, 20, 0, 62, 7_000_000_000L, 70_000_000_000L, 16, topPlayer, hadHardSkin: false);
        Assert.IsTrue(hsDuringCast.HardSkinActivated);
        Assert.IsNull(hsDuringCast.StartedAction, "must not interrupt active attack1 with skill1");

        // After attack1 finishes and cooldown resets, first activation (hadHardSkin: false) emits skill1.
        ai.Tick(Head, 20, 0, 62, 7_000_000_000L, 70_000_000_000L, 400, topPlayer, hadHardSkin: false);
        var hs = ai.Tick(Head, 20, 0, 62, 7_000_000_000L, 70_000_000_000L, 1000, topPlayer, hadHardSkin: false);
        Assert.IsTrue(hs.HardSkinActivated);
        Assert.AreEqual("skill1", hs.StartedAction!.Value.Action);

        // Refresh while already active (hadHardSkin: true) must NOT re-emit skill1.
        var refresh = ai.Tick(Head, 20, 0, 62, 7_000_000_000L, 70_000_000_000L, 1000, topPlayer, hadHardSkin: true);
        Assert.IsTrue(refresh.HardSkinActivated);
        Assert.IsNull(refresh.StartedAction);
    }

    [TestMethod]
    public void MobWorld_HardSkinReflect_AndPhase2To3ClearsBomb()
    {
        using var assets = new TempAssets();
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 1000L, def: 0);
        assets.AddMob(GolluxData.P2EyesMob, 1000L, def: 0);
        assets.AddMob(GolluxData.P3JewelMob, 1000L, def: 0);
        assets.AddMob(GolluxData.VeilstoneHardMob, 1000L, def: 0, speed: 30);
        var skills = CreateSkills();
        File.WriteAllText(Path.Combine(assets.Dir, "mobskill.json"), System.Text.Json.JsonSerializer.Serialize(skills));

        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var p = new List<(int id, int map, float x, float y)> { (1, Head, 0, 62) };
        world.Tick(16, p);

        // HardSkin non-crit reduction vs crit full damage through real MobWorld.Strike -> HitPipeline.
        var g = world.GolluxOf(Head)!;
        var p1Boss = world.Lives.First(m => m.Uid == g.BossUid);
        p1Boss.Hp = p1Boss.MaxHp = 10_000_000L;
        var nonCritBuild = Progression.Beginner with { WeaponAtk = 500, CritPct = 0, CritDamage = 100 };
        var critBuild = Progression.Beginner with { WeaponAtk = 500, CritPct = 100, CritDamage = 100 };

        long nonCritNoHs = world.Strike(Head, 0, 62, true, new Random(1), nonCritBuild, attacker: 1).Single().Damage;
        long critNoHs = world.Strike(Head, 0, 62, true, new Random(1), critBuild, attacker: 1).Single().Damage;
        p1Boss.Statuses.Add(MobStatusKind.HardSkin, GolluxData.HardSkinNonCritFactor, 10_000);
        long nonCritHs = world.Strike(Head, 0, 62, true, new Random(1), nonCritBuild, attacker: 1).Single().Damage;
        long critHs = world.Strike(Head, 0, 62, true, new Random(1), critBuild, attacker: 1).Single().Damage;
        Assert.AreEqual(Math.Max(1L, (long)(nonCritNoHs * GolluxData.HardSkinNonCritFactor)), nonCritHs, "non-crit hit reduced under HardSkin");
        Assert.AreEqual(critNoHs, critHs, "crit hit stays full damage under HardSkin");

        // Reflect fires on live strike, does NOT fire on lethal strike (m.Hp == 0).
        p1Boss.Statuses.Add(MobStatusKind.Reflect, GolluxData.ReflectDamagePct, 4000);
        world.Events.Take<FixedHurtEvent>();
        world.Strike(Head, 0, 62, true, new Random(1), nonCritBuild, attacker: 1);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(e => e.Pct == GolluxData.ReflectDamagePct), "live Reflect strike reflects damage");

        // Killing P1 advances to P2; lethal strike must NOT trigger Reflect.
        p1Boss.Statuses.Add(MobStatusKind.Reflect, GolluxData.ReflectDamagePct, 4000);
        p1Boss.Hp = 1;
        world.Events.Take<FixedHurtEvent>();
        world.Strike(Head, 0, 62, true, new Random(1), nonCritBuild, attacker: 1);
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(e => e.Pct == GolluxData.ReflectDamagePct), "lethal blow must not trigger Reflect");
        Assert.AreEqual(2, g.Phase);

        // Killing P2 while bomb is active clears the bomb (LeftMs=0) and advances to P3.
        var eye = world.GolluxEyeOf(Head)!;
        eye.TryPlantBombForTest(Head, 1, 3000, out _);
        var p2Boss = world.Lives.First(m => m.Uid == g.BossUid);
        p2Boss.Hp = 1;
        world.Events.Take<GolluxBombEvent>();
        world.Strike(Head, 0, 62, true, new Random(1), nonCritBuild, attacker: 1);
        Assert.AreEqual(3, g.Phase);
        Assert.IsTrue(world.Events.Take<GolluxBombEvent>().Any(b => b.Owner == 1 && b.LeftMs == 0), "P2->P3 clears active bomb");
    }
}
