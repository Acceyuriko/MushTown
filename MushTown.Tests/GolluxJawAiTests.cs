using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxJawAiTests
{
    private const int Head = GolluxData.HeadMap;

    private static MobData CreateP1Data() => new()
    {
        MobId = GolluxData.P1JawMob,
        MaxHp = 350_000_000_000L,
        Def = 1.5,
        Speed = 200,
        Attacks = new()
        {
            new() { Index = 0, Action = 1, Cooltime = 5000, AfterDelay = 3000, AttackAfter = 800, FixDamR = 50, Disease = 123, Level = 52, MpBurn = 800, Tremble = true, Range = new() { LtX = -620, LtY = -315, RbX = 14, RbY = 55 } },
            new() { Index = 1, Action = 2, Cooltime = 5000, AfterDelay = 3000, AttackAfter = 1000, FixDamR = 50, Disease = 188, Level = 3, MpBurn = 800, Tremble = true, Range = new() { LtX = -850, LtY = -435, RbX = 90, RbY = 5 } },
            new() { Index = 2, Action = 3, Type = 6, Cooltime = 30000, AfterDelay = 2000, AttackAfter = 1230, EffectAfter = 300, FixDamR = 100, NotMissAttack = true, Tremble = true, TrembleForce = 400, Text = "Exclude", Range = new() { LtX = -525, LtY = -145, RbX = 50, RbY = 140 } },
            new() { Index = 3, Action = 3, Cooltime = 15000, AfterDelay = 5000, AttackAfter = 1230, EffectAfter = 300, FixDamR = 100, Knockback = true, IgnoreStance = 1, OneWay = -1, TrembleForce = 200, Range = new() { LtX = -525, LtY = -145, RbX = 50, RbY = 140 } },
            new() { Index = 4, Action = 4, Cooltime = 15000, AfterDelay = 5000, AttackAfter = 1230, EffectAfter = 300, FixDamR = 100, Knockback = true, IgnoreStance = 1, OneWay = 1, TrembleForce = 200, Range = new() { LtX = -525, LtY = -145, RbX = 50, RbY = 140 } },
            new() { Index = 5, Action = 6, Cooltime = 7000, AfterDelay = 5000, AttackAfter = 1050, EffectAfter = 400, FixDamR = 100, Knockback = true, IgnoreStance = 1, OneWay = -1, TrembleForce = 200, Range = new() { LtX = -980, LtY = -265, RbX = -400, RbY = 100 } },
            new() { Index = 6, Action = 6, Cooltime = 7000, AfterDelay = 5000, AttackAfter = 1050, EffectAfter = 400, FixDamR = 100, Knockback = true, IgnoreStance = 1, OneWay = 1, TrembleForce = 200, Range = new() { LtX = -980, LtY = -265, RbX = -400, RbY = 100 } },
        },
    };

    private static MobSkillTable CreateSkills() => new()
    {
        Skills = new()
        {
            new() { SkillId = 123, Level = 52, Time = 2, IgnoreResist = true },
            new() { SkillId = 188, Level = 3, BossHeal = 10, IgnoreResist = true },
        },
    };

    [TestMethod]
    public void PurpleGas_SafeOppositeSide_StunIgnoreResistAndMpBurn()
    {
        var ai = new GolluxJawAi(CreateP1Data(), CreateSkills());
        var start = ai.ForceStart(1, 0, facingRight: false)!.Value;
        Assert.AreEqual("attack1", start.Action);
        Assert.AreEqual((sbyte)-1, start.Facing);
        Assert.AreEqual(5000, ai.CooldownLeft(0));

        var players = new List<(int id, int map, float x, float y)>
        {
            (1, Head, -300, 62), // left (danger)
            (2, Head, 300, 62),  // right (safe opposite side)
        };
        var res = ai.Tick(Head, 1, 0, 62, 800, players);
        Assert.AreEqual(1, res.Hits.Count, "only player on attacked side is hit");
        var hit = res.Hits[0];
        Assert.AreEqual(1, hit.Owner);
        Assert.AreEqual(50, hit.Pct);
        Assert.IsTrue(hit.Stun);
        Assert.IsTrue(hit.IgnoreResist);
        Assert.AreEqual(2000, hit.StatusMs);
        Assert.AreEqual(800, hit.MpBurn);
    }

    [TestMethod]
    public void OrangeInhale_PullsAndKillsWith10PctBossHealOnJawContact()
    {
        var ai = new GolluxJawAi(CreateP1Data(), CreateSkills());
        ai.ForceStart(1, 1, facingRight: false);

        var far = new List<(int id, int map, float x, float y)>
        {
            (1, Head, -400, 62), // danger side
            (2, Head, 300, 62),  // safe side
        };
        var r1 = ai.Tick(Head, 1, 0, 62, 1000, far);
        Assert.AreEqual(1, r1.Hits.Count);
        Assert.AreEqual(50, r1.Hits[0].Pct);
        Assert.AreEqual(0, r1.Hits[0].PullToX);
        Assert.IsTrue(r1.Hits[0].PullMs > 0);
        Assert.AreEqual(800, r1.Hits[0].MpBurn);
        Assert.AreEqual(0, r1.HealPct);

        // Player gets pulled into jaw center (x=0) -> grace window holds 250ms, then 100% lethal + 10% heal!
        var close = new List<(int id, int map, float x, float y)>
        {
            (1, Head, -30, 62),
            (2, Head, 300, 62),
        };
        var grace = ai.Tick(Head, 1, 0, 62, 100, close);
        Assert.AreEqual(0, grace.Hits.Count, "grace window protects <=50% HP death sync");
        Assert.AreEqual(0, grace.HealPct);
        var r2 = ai.Tick(Head, 1, 0, 62, 200, close);
        Assert.AreEqual(1, r2.Hits.Count);
        Assert.AreEqual(100, r2.Hits[0].Pct);
        Assert.AreEqual(10, r2.HealPct);
        Assert.AreEqual(0, ai.Pulls.Count, "pull clears after jaw touch");
    }

    [TestMethod]
    public void ExcludeAndHandSmacks_ExactRangesAndOneWayFlip()
    {
        var data = CreateP1Data();
        var ai = new GolluxJawAi(data, CreateSkills());

        // Attack 2: Exclude (type=6, 100% fixDamR, trembleForce=400, cooltime=30s, no stun/mpBurn/oneWay)
        var excStart = ai.ForceStart(1, 2, facingRight: false)!.Value;
        Assert.AreEqual("attack3", excStart.Action);
        Assert.AreEqual(30000, ai.CooldownLeft(2));
        var excRes = ai.Tick(Head, 1, 0, 62, 1230, new List<(int, int, float, float)> { (1, Head, -200, 62), (2, Head, 200, 62) });
        Assert.AreEqual(1, excRes.Hits.Count);
        Assert.AreEqual(100, excRes.Hits[0].Pct);
        Assert.AreEqual(400, excRes.Hits[0].ShakeForce);
        Assert.IsFalse(excRes.Hits[0].Stun);
        Assert.AreEqual(0, excRes.Hits[0].MpBurn);

        // Inner Right Hand Smack (attack 4, oneWay=+1, flips range to [-50..+525])
        Assert.IsTrue(GolluxJawAi.InRange(0, 62, facingRight: true, data.Attacks![4].Range, 250, 62));
        Assert.IsFalse(GolluxJawAi.InRange(0, 62, facingRight: true, data.Attacks![4].Range, -250, 62));

        // Outer Left Hand Smack (attack 5, -980..-400) & Outer Right (attack 6, +400..+980)
        Assert.IsTrue(GolluxJawAi.InRange(0, 62, facingRight: false, data.Attacks![5].Range, -650, 62));
        Assert.IsFalse(GolluxJawAi.InRange(0, 62, facingRight: false, data.Attacks![5].Range, -200, 62));
        Assert.IsTrue(GolluxJawAi.InRange(0, 62, facingRight: true, data.Attacks![6].Range, 650, 62));
        Assert.IsFalse(GolluxJawAi.InRange(0, 62, facingRight: true, data.Attacks![6].Range, 200, 62));

        // Knockback & 100% lethal on outer right hand smack (prone does not shrink standing box check)
        var ai2 = new GolluxJawAi(data, CreateSkills());
        ai2.ForceStart(1, 6, facingRight: true);
        var smRes = ai2.Tick(Head, 1, 0, 62, 1050, new List<(int, int, float, float)> { (1, Head, 650, 62) });
        Assert.AreEqual(1, smRes.Hits.Count);
        Assert.AreEqual(100, smRes.Hits[0].Pct);
        Assert.AreEqual((sbyte)1, smRes.Hits[0].KnockDir);
        Assert.AreEqual(5950, ai2.CooldownLeft(6), "7000ms cooltime minus 1050ms cast time");
    }

    [TestMethod]
    public void Tick_AutoRotatesAndIgnoresOtherMaps_AndImmuneOrDeadNeverTriggersPullHeal()
    {
        var ai = new GolluxJawAi(CreateP1Data(), CreateSkills());
        // Player 99 is on another map and must be ignored by ChooseFacing; player 1 stands on the left.
        var mixed = new List<(int id, int map, float x, float y)>
        {
            (99, 100000000, 500, 62),
            (1, Head, -300, 62),
        };
        var first = ai.Tick(Head, 1, 0, 62, 16, mixed);
        Assert.IsNotNull(first.StartedAction);
        Assert.AreEqual("attack1", first.StartedAction!.Value.Action);
        Assert.AreEqual((sbyte)-1, first.StartedAction!.Value.Facing);

        // Dead/invincible player hit by orange inhale must NOT enter _pulls or trigger KO / +10% heal.
        var ai2 = new GolluxJawAi(CreateP1Data(), CreateSkills());
        var immuneSet = new HashSet<int> { 1 };
        ai2.ForceStart(1, 1, facingRight: false);
        var inhale = ai2.Tick(Head, 1, 0, 62, 1000, new List<(int, int, float, float)> { (1, Head, -300, 62) }, isImmune: immuneSet.Contains);
        Assert.AreEqual(1, inhale.Hits.Count);
        Assert.AreEqual(0, inhale.Hits[0].PullMs, "immune/dead player must not receive pull");
        Assert.AreEqual(0, ai2.Pulls.Count);
        var touch = ai2.Tick(Head, 1, 0, 62, 200, new List<(int, int, float, float)> { (1, Head, -10, 62) }, isImmune: immuneSet.Contains);
        Assert.AreEqual(0, touch.Hits.Count);
        Assert.AreEqual(0, touch.HealPct);

        // Normal player enters _pulls, then becomes dead/invincible mid-pull -> evicted without KO/heal.
        var ai3 = new GolluxJawAi(CreateP1Data(), CreateSkills());
        var laterImmune = new HashSet<int>();
        ai3.ForceStart(1, 1, facingRight: false);
        ai3.Tick(Head, 1, 0, 62, 1000, new List<(int, int, float, float)> { (1, Head, -300, 62) }, isImmune: laterImmune.Contains);
        Assert.AreEqual(1, ai3.Pulls.Count);
        laterImmune.Add(1);
        var midTouch = ai3.Tick(Head, 1, 0, 62, 200, new List<(int, int, float, float)> { (1, Head, -10, 62) }, isImmune: laterImmune.Contains);
        Assert.AreEqual(0, ai3.Pulls.Count);
        Assert.AreEqual(0, midTouch.HealPct);
        Assert.AreEqual(0, midTouch.Hits.Count);
    }

    [TestMethod]
    public void MobWorld_InhaleJawContactHealsBoss10PctCappedAndEmitsSilentSync()
    {
        using var assets = new TempAssets();
        assets.AddMap(Head, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 70_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 3_510_000L, def: 0.2, speed: 30);
        // Write full 9390600 attacks + mobskill 188/3 into temp assets so MobWorld loads real JSON.
        string mobPath = Path.Combine(assets.Dir, "mob", $"{GolluxData.P1JawMob}.json");
        File.WriteAllText(mobPath, System.Text.Json.JsonSerializer.Serialize(CreateP1Data()));
        File.WriteAllText(Path.Combine(assets.Dir, "mobskill.json"), System.Text.Json.JsonSerializer.Serialize(CreateSkills()));

        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var far = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };
        world.Tick(16, far);
        var g = world.GolluxOf(Head)!;
        var boss = world.Lives.First(m => m.Uid == g.BossUid);
        boss.Hp = boss.MaxHp * 70 / 100; // 70% HP before heal

        var jaw = world.GolluxJawOf(Head)!;
        jaw.ForceStart(g.BossUid, 1, facingRight: false);
        world.Tick(1000, far); // inhale lands & pulls player 1
        var ev = world.Tick(300, new List<(int id, int map, float x, float y)> { (1, Head, -20, 62) });

        Assert.AreEqual(boss.MaxHp * 80 / 100, boss.Hp, "jaw contact heals +10% MaxHp");
        Assert.IsTrue(ev.Strikes.Any(s => s.hit.Uid == boss.Uid && s.hit.Damage == 0 && s.hit.Dot && s.hit.HpLeft == boss.Hp));
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(e => e.Owner == 1 && e.Pct == 100));

        // Now verify dead player touching jaw does NOT heal Boss again.
        world.Players.SetDead(1, true);
        jaw.ForceStart(g.BossUid, 1, facingRight: false);
        world.Tick(1000, far);
        world.Tick(100, new List<(int id, int map, float x, float y)> { (1, Head, -20, 62) });
        Assert.AreEqual(boss.MaxHp * 80 / 100, boss.Hp, "dead player must not heal Boss");
    }
}
