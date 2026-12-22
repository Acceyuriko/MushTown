using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

// The body action scripts (WZ Character 00002000.img/<action>): Poison Breath (poisonBreath: alert 2 for 180 ms, swingO2 0 for 240 ms, swingO2 2 for 360 ms), and the three
// of the actions ticket T-20261120212041: Energy Bolt, Poison Mist and Elemental Adaptation, Flame Orb and Explosion of T-20261119195811, Flame Sweep of T-20261119195815,
// and Mist Eruption of T-20261119195816, and Erda Nova of C9 (T-20261201163913) (the numbers below are the WZ steps; a negative WZ delay is before the attack frame), and Flame Haze, Creeping Toxin, Ifrit, Arcane Overdrive
// and Maple World Goddess's Blessing (T-20261222221008).
[TestClass]
public class ActionScriptTests
{
    // Every step of every body script is an action the game knows: the avatar art is loaded per Net.Actions and the net sends the code (Net.ActionCode), so a step
    // with an action missing from Net.Actions would throw at the cast (Flame Orb and Explosion use stabO2). SkillValidator checks the exported steps at the start of the Client.
    [TestMethod]
    public void EveryScriptStep_IsAKnownAction()
    {
        var scripts = new[] { PoisonBreath, EnergyBolt, PoisonMist, ElementalAdaptation, FlameOrb, Explosion, FlameSweep, MistEruption, MeteorShower, MegiddoFlame, DotPunisher, PoisonNova, ElementalFury, PoisonChain, ManaOverload, EtherealForm, ErdaNova, ErdaShower, RopeLift, FlameHaze, CreepingToxin, Ifrit, ArcaneOverdrive, GoddessBlessing };
        foreach (var step in scripts.SelectMany(script => script))
        {
            Assert.IsTrue(Net.Actions.Contains(step.Action), step.Action);
            Assert.AreEqual(step.Action, Net.ActionName(Net.ActionCode(step.Action)));
        }
        Assert.AreEqual(scripts.Length, SkillRegistry.Default.All.Count(def => def.Export.HasActionScript));
    }

    // DoT Punisher's 5thDotPunisher: a wind-up (alert, 360 ms) and the swing (swingT1, 150 ms).
    private static readonly List<ActionStep> DotPunisher = new()
    {
        new() { Action = "alert", Frame = 0, DelayMs = 360 },
        new() { Action = "swingT1", Frame = 1, DelayMs = 150 },
    };

    // Poison Nova's 5thPoisonNova: three alert frames run backwards (2, 1, 0; 180 ms each) and the swing (swingP1, 120 ms).
    private static readonly List<ActionStep> PoisonNova = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 180 },
        new() { Action = "alert", Frame = 1, DelayMs = 180 },
        new() { Action = "alert", Frame = 0, DelayMs = 180 },
        new() { Action = "swingP1", Frame = 2, DelayMs = 120 },
    };

    // Mana Overload's 5thOverloadMana: alert 120 ms and the swing (swingT1 1, 360 ms). A buff that does not lock plays it once (Mover.PoseAction).
    private static readonly List<ActionStep> ManaOverload = new()
    {
        new() { Action = "alert", Frame = 0, DelayMs = 120 },
        new() { Action = "swingT1", Frame = 1, DelayMs = 360 },
    };

    // Ethereal Form's 5thEtherealForm: alert 0, 1, 2 of 90 ms each.
    private static readonly List<ActionStep> EtherealForm = new()
    {
        new() { Action = "alert", Frame = 0, DelayMs = 90 },
        new() { Action = "alert", Frame = 1, DelayMs = 90 },
        new() { Action = "alert", Frame = 2, DelayMs = 90 },
    };

    // Poison Chain's 5thPoisonChain: alert 2, 1, 0 (240, 60 and 60 ms) and the swing (swingP1 2, 300 ms); the attack frame is at 360 ms.
    private static readonly List<ActionStep> PoisonChain = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 240 },
        new() { Action = "alert", Frame = 1, DelayMs = 60 },
        new() { Action = "alert", Frame = 0, DelayMs = 60 },
        new() { Action = "swingP1", Frame = 2, DelayMs = 300 },
    };

    // Erda Nova's 5thEldaNova: alert 2 (600 ms), swingO1 2 (150 ms), alert 0 (150 ms); the attack frame is at 600 ms.
    private static readonly List<ActionStep> ErdaNova = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 600 },
        new() { Action = "swingO1", Frame = 2, DelayMs = 150 },
        new() { Action = "alert", Frame = 0, DelayMs = 150 },
    };

    // Rope Lift's three names, DKropeConnect0..2: the hook throw (alert 2, 120 ms), the rise (rope 0, 90 ms) and the landing (alert 0, 150 ms). The client holds the first two for the
    // whole hook flight and rise itself.
    private static readonly List<ActionStep> RopeLift = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 120 },
        new() { Action = "rope", Frame = 0, DelayMs = 90 },
        new() { Action = "alert", Frame = 0, DelayMs = 150 },
    };

    // Flame Haze's flameHaze: swingO2 0 four times (90, 90, 90 and 270 ms) and stabO2 1 (120 ms); the attack frame is at 540 ms.
    private static readonly List<ActionStep> FlameHaze = new()
    {
        new() { Action = "swingO2", Frame = 0, DelayMs = 90 },
        new() { Action = "swingO2", Frame = 0, DelayMs = 90 },
        new() { Action = "swingO2", Frame = 0, DelayMs = 90 },
        new() { Action = "swingO2", Frame = 0, DelayMs = 270 },
        new() { Action = "stabO2", Frame = 1, DelayMs = 120 },
    };

    // Three alert frames of the same time each: Creeping Toxin's poisonRegion, Ifrit's alert2, Arcane Overdrive's 5thArcanaOverride and Goddess's Blessing's 5thGoddessBless.
    private static List<ActionStep> Alerts(int ms) => new()
    {
        new() { Action = "alert", Frame = 0, DelayMs = ms },
        new() { Action = "alert", Frame = 1, DelayMs = ms },
        new() { Action = "alert", Frame = 2, DelayMs = ms },
    };

    private static readonly List<ActionStep> CreepingToxin = Alerts(240), Ifrit = Alerts(200), ArcaneOverdrive = Alerts(240), GoddessBlessing = Alerts(210);

    // Erda Shower's 5thErdaShower: swingT1 1 (60 ms), swingT1 0 (420 ms), swingT1 2 (420 ms); the attack frame is at 0 ms.
    private static readonly List<ActionStep> ErdaShower = new()
    {
        new() { Action = "swingT1", Frame = 1, DelayMs = 60 },
        new() { Action = "swingT1", Frame = 0, DelayMs = 420 },
        new() { Action = "swingT1", Frame = 2, DelayMs = 420 },
    };

    // Elemental Fury's 5thFuryOfIfrit: three alert frames (120, 180 and 180 ms).
    private static readonly List<ActionStep> ElementalFury = new()
    {
        new() { Action = "alert", Frame = 0, DelayMs = 120 },
        new() { Action = "alert", Frame = 1, DelayMs = 180 },
        new() { Action = "alert", Frame = 2, DelayMs = 180 },
    };

    private static readonly List<ActionStep> PoisonBreath = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 180 },
        new() { Action = "swingO2", Frame = 0, DelayMs = 240 },
        new() { Action = "swingO2", Frame = 2, DelayMs = 360 },
    };

    // The exported skills hold the WZ steps (run `export`): the five casts of T-20261222221008, Rope Lift's three names and the child of Blink (alert2).
    [TestMethod]
    public void ExportedScripts_AreTheWzSteps()
    {
        var expected = new (int Id, List<ActionStep> Steps)[]
        {
            (WzSkillData.FlameHaze, FlameHaze), (WzSkillData.CreepingToxin, CreepingToxin), (WzSkillData.Ifrit, Ifrit), (WzSkillData.ArcaneOverdrive, ArcaneOverdrive),
            (WzSkillData.MapleWorldGoddessBlessing, GoddessBlessing), (WzSkillData.RopeLift, RopeLift), (WzSkillData.BlinkFloat, Alerts(200)),
        };
        static string Text(IEnumerable<ActionStep> steps) => string.Join(" ", steps.Select(s => $"{s.Action}[{s.Frame}]{s.DelayMs}"));
        var assets = AssetsDir();
        foreach (var (id, steps) in expected)
        {
            int file = id == WzSkillData.BlinkFloat ? WzSkillData.Blink : id;
            var wz = JsonSerializer.Deserialize<WzSkillData>(File.ReadAllText(Path.Combine(assets, "skill", "wz", $"{file}.json")))!;
            var data = id == WzSkillData.BlinkFloat ? wz.Children.Single(c => c.SkillId == id) : wz;
            Assert.AreEqual(Text(steps), Text(data.Script), $"skill {id}");
        }
    }

    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets", "skill", "wz"))) return Path.Combine(d.FullName, "assets");
        Assert.Inconclusive("no exported assets/ above the test output (run: dotnet run --project MushTown.Exporter -- export)");
        return "";
    }

    // The step on show follows the clock: a step lasts its time, the edges belong to the next step, and after the end the last step stays.
    [TestMethod]
    public void Current_FollowsTheClock_LastStepStays()
    {
        var script = new ActionScript();
        Assert.IsFalse(script.Active);
        script.Start(PoisonBreath);
        Assert.IsTrue(script.Active);
        void At(float ms, string action, int frame)
        {
            script.Start(PoisonBreath);
            script.Tick(ms);
            Assert.AreEqual((action, frame), (script.Current.Action, script.Current.Frame), $"at {ms} ms");
        }
        At(0, "alert", 2);
        At(179, "alert", 2);
        At(180, "swingO2", 0);
        At(419, "swingO2", 0);
        At(420, "swingO2", 2); // the attack frame: 180 + 240 ms (the same time WzSkillData.AttackDelayFrom gives)
        At(779, "swingO2", 2);
        At(5000, "swingO2", 2);
        Assert.AreEqual(420, WzSkillData.AttackDelayFrom(new int?[] { -180, -240, 360 }));
        Assert.AreEqual(780, PoisonBreath.Sum(s => s.DelayMs));
    }

    // The Client ticks it by the real time divided by the attack speed scale, so the whole script lasts as long as the cast lock (780 ms x scale).
    [TestMethod]
    public void Scaled_LastsAsLongAsTheLock()
    {
        var script = new ActionScript();
        var fighter = new Fighter();
        float scale = 0.5f;
        script.Start(PoisonBreath);
        fighter.StartAttack(PoisonBreath.Sum(s => s.DelayMs), scale);
        Assert.AreEqual(390f, fighter.AttackLock);
        float elapsed = 0;
        while (fighter.AttackLock > 0)
        {
            fighter.Tick(10);
            script.Tick(10 / fighter.AttackScale);
            elapsed += 10;
        }
        Assert.AreEqual(390f, elapsed);
        Assert.AreEqual(("swingO2", 2), (script.Current.Action, script.Current.Frame));
    }

    // A plain swing or a basic attack clears it; a new cast starts it from the first step.
    [TestMethod]
    public void Clear_And_Restart()
    {
        var script = new ActionScript();
        script.Start(PoisonBreath);
        script.Tick(500);
        script.Clear();
        Assert.IsFalse(script.Active);
        script.Start(PoisonBreath);
        Assert.AreEqual(("alert", 2), (script.Current.Action, script.Current.Frame));
    }

    private static readonly List<ActionStep> EnergyBolt = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 60 },
        new() { Action = "swingO3", Frame = 0, DelayMs = 330 },
        new() { Action = "swingO3", Frame = 1, DelayMs = 270 },
    };

    private static readonly List<ActionStep> PoisonMist = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 60 },
        new() { Action = "alert", Frame = 1, DelayMs = 60 },
        new() { Action = "alert", Frame = 0, DelayMs = 360 },
        new() { Action = "swingO1", Frame = 2, DelayMs = 180 },
    };

    private static readonly List<ActionStep> ElementalAdaptation = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 120 },
        new() { Action = "alert", Frame = 1, DelayMs = 120 },
        new() { Action = "alert", Frame = 0, DelayMs = 300 },
        new() { Action = "swingO1", Frame = 2, DelayMs = 360 },
        new() { Action = "alert", Frame = 2, DelayMs = 90 },
    };

    // Flame Orb (flameOrb) and Explosion (explosion): the WZ steps of ticket T-20261119195811. The judge time is the time of the steps before the attack frame (the first positive WZ delay).
    private static readonly List<ActionStep> FlameOrb = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 90 },
        new() { Action = "swingO2", Frame = 0, DelayMs = 210 },
        new() { Action = "stabO2", Frame = 1, DelayMs = 420 },
    };

    private static readonly List<ActionStep> Explosion = new()
    {
        new() { Action = "alert", Frame = 2, DelayMs = 30 },
        new() { Action = "swingO2", Frame = 1, DelayMs = 60 },
        new() { Action = "swingO2", Frame = 0, DelayMs = 270 },
        new() { Action = "stabO2", Frame = 1, DelayMs = 30 },
        new() { Action = "stabO2", Frame = 1, DelayMs = 480 },
    };

    // Flame Sweep (paralyze): swingO2 frame 0 for 330 ms, then swingO2 frame 2 for 330 ms (the attack frame at 330 ms).
    private static readonly List<ActionStep> FlameSweep = new()
    {
        new() { Action = "swingO2", Frame = 0, DelayMs = 330 },
        new() { Action = "swingO2", Frame = 2, DelayMs = 330 },
    };

    // Mist Eruption (mistEruption): alert frame 0 for 420 ms, then alert frame 1 and 2 for 120 ms each (the attack frame at 420 ms).
    private static readonly List<ActionStep> MistEruption = new()
    {
        new() { Action = "alert", Frame = 0, DelayMs = 420 },
        new() { Action = "alert", Frame = 1, DelayMs = 120 },
        new() { Action = "alert", Frame = 2, DelayMs = 120 },
    };

    // Meteor Shower (meteorNew): swingO2 frame 1 for 60 ms, swingO3 frame 0 for 720 ms, then swingO3 frame 1 for 120 ms (the attack frame at 780 ms, 900 ms in all).
    private static readonly List<ActionStep> MeteorShower = new()
    {
        new() { Action = "swingO2", Frame = 1, DelayMs = 60 },
        new() { Action = "swingO3", Frame = 0, DelayMs = 720 },
        new() { Action = "swingO3", Frame = 1, DelayMs = 120 },
    };

    // Megiddo Flame (HY212megiddoFlame): swingO1 frame 2 for 630 ms (WZ delay -630), then swingO2 frame 2 three times for 90 ms (the attack frame at 630 ms, 900 ms in all).
    private static readonly List<ActionStep> MegiddoFlame = new()
    {
        new() { Action = "swingO1", Frame = 2, DelayMs = 630 },
        new() { Action = "swingO2", Frame = 2, DelayMs = 90 },
        new() { Action = "swingO2", Frame = 2, DelayMs = 90 },
        new() { Action = "swingO2", Frame = 2, DelayMs = 90 },
    };

    [TestMethod]
    public void MegiddoFlame_TotalAndAttackFrame()
    {
        Assert.AreEqual(630, WzSkillData.AttackDelayFrom(new int?[] { -630, 90, 90, 90 }));
        Assert.AreEqual(900, MegiddoFlame.Sum(s => s.DelayMs));
        var script = new ActionScript();
        script.Start(MegiddoFlame);
        script.Tick(629);
        Assert.AreEqual(("swingO1", 2), (script.Current.Action, script.Current.Frame));
        script.Tick(1);
        Assert.AreEqual(("swingO2", 2), (script.Current.Action, script.Current.Frame));
    }

    // The scripts do not move the damage: Flame Orb judges at 300 ms (90 + 210), Explosion at 390 ms (30 + 60 + 270 + 30), the same times WzSkillData.AttackDelayFrom gave
    // for their actions before the scripts; the whole cast is 720 and 870 ms.
    [TestMethod]
    public void FlameOrb_And_Explosion_TotalsAndAttackFrames()
    {
        Assert.AreEqual(300, WzSkillData.AttackDelayFrom(new int?[] { -90, -210, 420 }));
        Assert.AreEqual(300, FlameOrb.Take(2).Sum(s => s.DelayMs));
        Assert.AreEqual(720, FlameOrb.Sum(s => s.DelayMs));
        Assert.AreEqual(390, WzSkillData.AttackDelayFrom(new int?[] { -30, -60, -270, -30, 480 }));
        Assert.AreEqual(390, Explosion.Take(4).Sum(s => s.DelayMs));
        Assert.AreEqual(870, Explosion.Sum(s => s.DelayMs));
    }

    [TestMethod]
    public void FlameOrb_And_Explosion_FollowTheirClocks()
    {
        var script = new ActionScript();
        void At(List<ActionStep> steps, float ms, string action, int frame)
        {
            script.Start(steps);
            script.Tick(ms);
            Assert.AreEqual((action, frame), (script.Current.Action, script.Current.Frame), $"at {ms} ms");
        }
        At(FlameOrb, 89, "alert", 2);
        At(FlameOrb, 90, "swingO2", 0);
        At(FlameOrb, 299, "swingO2", 0);
        At(FlameOrb, 300, "stabO2", 1); // the attack frame
        At(FlameOrb, 5000, "stabO2", 1);
        At(Explosion, 0, "alert", 2);
        At(Explosion, 30, "swingO2", 1);
        At(Explosion, 90, "swingO2", 0);
        At(Explosion, 360, "stabO2", 1);
        At(Explosion, 389, "stabO2", 1);
        At(Explosion, 390, "stabO2", 1); // the attack frame is the second stabO2 step: the pose is the same frame as the step before
        At(Explosion, 5000, "stabO2", 1);
        At(FlameSweep, 329, "swingO2", 0);
        At(FlameSweep, 330, "swingO2", 2); // the attack frame
        At(FlameSweep, 5000, "swingO2", 2);
        At(MistEruption, 0, "alert", 0);
        At(MistEruption, 419, "alert", 0);
        At(MistEruption, 420, "alert", 1); // the attack frame
        At(MistEruption, 539, "alert", 1);
        At(MistEruption, 540, "alert", 2);
        At(MistEruption, 5000, "alert", 2);
        At(MeteorShower, 59, "swingO2", 1);
        At(MeteorShower, 60, "swingO3", 0);
        At(MeteorShower, 779, "swingO3", 0);
        At(MeteorShower, 780, "swingO3", 1); // the attack frame
        At(MeteorShower, 5000, "swingO3", 1);
    }

    // Each script follows its clock like Poison Breath's, its total is the cast lock, and the attack frame (the first positive WZ delay: the time of the steps before it) is
    // where the exporter and the judge already put it (WzSkillData.AttackDelayFrom): Energy Bolt's ball flies at 390 ms, Poison Mist's zone starts at 480 ms.
    [TestMethod]
    public void NewScripts_TotalsAndAttackFrames()
    {
        Assert.AreEqual(660, EnergyBolt.Sum(s => s.DelayMs));
        Assert.AreEqual(390, WzSkillData.AttackDelayFrom(new int?[] { -60, -330, 270 }));
        Assert.AreEqual(390, EnergyBolt.Take(2).Sum(s => s.DelayMs));
        Assert.AreEqual(660, PoisonMist.Sum(s => s.DelayMs));
        Assert.AreEqual(480, WzSkillData.AttackDelayFrom(new int?[] { -60, -60, -360, 180 }));
        Assert.AreEqual(480, PoisonMist.Take(3).Sum(s => s.DelayMs));
        Assert.AreEqual(990, ElementalAdaptation.Sum(s => s.DelayMs));
        Assert.AreEqual(540, ElementalAdaptation.Take(3).Sum(s => s.DelayMs));
        Assert.AreEqual(660, FlameSweep.Sum(s => s.DelayMs));
        Assert.AreEqual(330, WzSkillData.AttackDelayFrom(new int?[] { -330, 330 }));
        Assert.AreEqual(330, FlameSweep.Take(1).Sum(s => s.DelayMs));
        Assert.AreEqual(660, MistEruption.Sum(s => s.DelayMs));
        Assert.AreEqual(420, WzSkillData.AttackDelayFrom(new int?[] { -420, 120, 120 }));
        Assert.AreEqual(420, MistEruption.Take(1).Sum(s => s.DelayMs));
        Assert.AreEqual(900, MeteorShower.Sum(s => s.DelayMs));
        Assert.AreEqual(780, WzSkillData.AttackDelayFrom(new int?[] { -60, -720, 120 }));
        Assert.AreEqual(780, MeteorShower.Take(2).Sum(s => s.DelayMs));
    }

    [TestMethod]
    public void ElementalAdaptation_PlaysAllFiveSteps_ThenHoldsTheLast()
    {
        var script = new ActionScript();
        void At(float ms, string action, int frame)
        {
            script.Start(ElementalAdaptation);
            script.Tick(ms);
            Assert.AreEqual((action, frame), (script.Current.Action, script.Current.Frame), $"at {ms} ms");
        }
        At(0, "alert", 2);
        At(120, "alert", 1);
        At(240, "alert", 0);
        At(539, "alert", 0);
        At(540, "swingO1", 2);
        At(899, "swingO1", 2);
        At(900, "alert", 2);
        At(5000, "alert", 2);
    }

    [TestMethod]
    public void PoisonMist_And_EnergyBolt_FollowTheirClocks()
    {
        var script = new ActionScript();
        void At(List<ActionStep> steps, float ms, string action, int frame)
        {
            script.Start(steps);
            script.Tick(ms);
            Assert.AreEqual((action, frame), (script.Current.Action, script.Current.Frame), $"at {ms} ms");
        }
        At(PoisonMist, 59, "alert", 2);
        At(PoisonMist, 60, "alert", 1);
        At(PoisonMist, 120, "alert", 0);
        At(PoisonMist, 479, "alert", 0);
        At(PoisonMist, 480, "swingO1", 2);
        At(PoisonMist, 2000, "swingO1", 2);
        At(EnergyBolt, 0, "alert", 2);
        At(EnergyBolt, 60, "swingO3", 0);
        At(EnergyBolt, 389, "swingO3", 0);
        At(EnergyBolt, 390, "swingO3", 1);
    }

    // The pose plays its steps once on the plain time, and is Done when they are used up (the Client clears it then).
    [TestMethod]
    public void ActionScript_IsDoneWhenTheStepsAreUsedUp()
    {
        var script = new ActionScript();
        Assert.IsFalse(script.Active);
        script.Start(new List<ActionStep> { new() { Action = "alert", Frame = 0, DelayMs = 120 }, new() { Action = "swingT1", Frame = 1, DelayMs = 360 } });
        Assert.IsTrue(script.Active);
        Assert.AreEqual("alert", script.Current.Action);
        script.Tick(119f);
        Assert.IsFalse(script.Done);
        Assert.AreEqual("alert", script.Current.Action);
        script.Tick(1f);
        Assert.AreEqual("swingT1", script.Current.Action);
        Assert.AreEqual(1, script.Current.Frame);
        script.Tick(359f);
        Assert.IsFalse(script.Done);
        script.Tick(1f);
        Assert.IsTrue(script.Done, "120 + 360 ms");
    }
}
