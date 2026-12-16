using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The player's fight state and the steps before the feet move (T-20261212103421): fixed numbers, no clock and no sleep.
[TestClass]
public class CombatSessionTests
{
    private static CombatSession New() => new(new Random(1));

    private static List<ActionStep> Script(params (string Action, int DelayMs)[] steps) =>
        steps.Select((s, i) => new ActionStep { Action = s.Action, Frame = i, DelayMs = s.DelayMs }).ToList();

    [TestMethod]
    public void Tick_RunsEachClockOnce_InTheOldOrder()
    {
        var combat = New();
        combat.Fighter.AttackLock = 100;
        combat.Fighter.Cooldowns[7] = 50;
        combat.Hurt.Dodge();
        combat.HiddenSummons.Hide(1, 2121005, 1000f, 5000f);
        int hurtBefore = combat.Hurt.LeftFrames;
        var seen = new List<(float Dt, float Lock, float SummonLeft, int HurtLeft)>();
        combat.Tick(16f, dt => seen.Add((dt, combat.Fighter.AttackLock, combat.HiddenSummons.Entries.Single().LeftMs, combat.Hurt.LeftFrames)));
        Assert.AreEqual(1, seen.Count, "the toggles step runs once");
        Assert.AreEqual((16f, 84f, 984f, hurtBefore), seen[0], "after the fighter and the hidden summons clocks, before the hurt frames");
        Assert.AreEqual(84f, combat.Fighter.AttackLock);
        Assert.AreEqual(34f, combat.Fighter.Cooldowns[7]);
        Assert.AreEqual(984f, combat.HiddenSummons.Entries.Single().LeftMs, "the hidden summon ticked once");
        Assert.AreEqual(hurtBefore - 1, combat.Hurt.LeftFrames, "one hurt frame per world frame");
    }

    [TestMethod]
    public void Tick_ADeadCharacterPaysNoToggles_ButTheOtherClocksRun()
    {
        var combat = New();
        combat.Death.Die(0, 0);
        combat.Fighter.AttackLock = 100;
        combat.Hurt.Dodge();
        int hurtBefore = combat.Hurt.LeftFrames;
        int toggles = 0;
        combat.Tick(16f, _ => toggles++);
        Assert.AreEqual(0, toggles);
        Assert.AreEqual(84f, combat.Fighter.AttackLock);
        Assert.AreEqual(hurtBefore - 1, combat.Hurt.LeftFrames);
        Assert.AreEqual(16f, combat.Death.FallMs, "the fall of the tombstone ticked once");
    }

    [TestMethod]
    public void StartLock_AScriptLocksForItsSteps_AnActionForItsDelays_BothScaled()
    {
        var combat = New();
        combat.StartLock(Script(("a", 100), ("b", 150)), () => throw new AssertFailedException("the action delays are not read when a script plays"), 0.5f);
        Assert.AreEqual(125f, combat.Fighter.AttackLock);
        Assert.AreEqual(0.5f, combat.Fighter.AttackScale);
        Assert.IsTrue(combat.Script.Active);
        combat.Script.Clear();
        combat.StartLock(Array.Empty<ActionStep>(), () => 400, 2f);
        Assert.AreEqual(800f, combat.Fighter.AttackLock);
        Assert.IsFalse(combat.Script.Active, "a plain swing starts no script");
    }

    [TestMethod]
    public void AttackAction_ARunningScriptTicksOnlyWhileLocked_ByTheScale()
    {
        var combat = New();
        combat.StartLock(Script(("first", 100), ("second", 100)), () => 0, 0.5f); // lock 100, scale 0.5
        Assert.AreEqual("first", combat.AttackAction(40f)); // 80 ms of script
        Assert.AreEqual("second", combat.AttackAction(40f)); // 160 ms of script
        combat.Fighter.AttackLock = 0;
        Assert.AreEqual("second", combat.AttackAction(1000f), "the lock is over: the script stays where it was");
        Assert.AreEqual(false, combat.Script.Done);
        combat.Script.Clear();
        Assert.AreEqual(combat.Swing.Current, combat.AttackAction(16f), "no script: the rolled swing");
    }

    [TestMethod]
    public void RollSwing_EndsThePreviousScript_AndRollsFromThePool()
    {
        var combat = New();
        combat.Script.Start(Script(("x", 10)));
        string rolled = combat.RollSwing(new[] { "swingO1", "swingO2" });
        Assert.IsFalse(combat.Script.Active);
        Assert.AreEqual(rolled, combat.Swing.Current);
        CollectionAssert.Contains(new[] { "swingO1", "swingO2" }, rolled);
    }

    [TestMethod]
    public void CastBound_CastsEachSkillOnce_InTheOrderGiven_AndNothingWhenNoKeyFired()
    {
        var input = new InputController();
        input.Install(new Dictionary<string, string> { ["D1"] = "Skill:300", ["D2"] = "Skill:100", ["D3"] = "Skill:200" });
        input.Poll(new KeyboardState(Keys.D1, Keys.D2, Keys.D3), default, false, false, 0);
        var cast = new List<int>();
        CombatSession.CastBound(input.SkillCasts(_ => false), cast.Add);
        CollectionAssert.AreEqual(new[] { 100, 200, 300 }, cast, "two skills on one frame cast in ascending skill id");
        input.Poll(new KeyboardState(), default, false, false, 0);
        CombatSession.CastBound(input.SkillCasts(_ => false), cast.Add);
        Assert.AreEqual(3, cast.Count, "no key: no cast");
    }

    private static CharaSlot Chara(params int[] macroSkills)
    {
        var chara = new CharaSlot();
        MacroBook.Ensure(chara);
        for (int i = 0; i < macroSkills.Length; i++) chara.Macros![0][i] = macroSkills[i];
        return chara;
    }

    [TestMethod]
    public void StepMacro_AKeyStartsTheRun_AndEachSkillCastsOnce_AfterThePoseIsFree()
    {
        var combat = New();
        var chara = Chara(11, 22);
        var input = new InputController();
        input.Install(new Dictionary<string, string> { ["D5"] = "Macro:0" });
        var cast = new List<int>();
        void Frame(bool keyDown)
        {
            input.Poll(keyDown ? new KeyboardState(Keys.D5) : new KeyboardState(), default, false, false, 0);
            combat.StepMacro(false, false, chara, _ => input.MacroStarts(_ => false), id =>
            {
                cast.Add(id);
                combat.Fighter.StartAttack(32, 1f); // each cast locks the pose for two frames
            });
            combat.Fighter.Tick(16f);
        }
        Frame(true);
        CollectionAssert.AreEqual(new[] { 11 }, cast);
        Frame(false); // locked: 16 ms left
        CollectionAssert.AreEqual(new[] { 11 }, cast);
        Frame(false); // the lock ran out at the end of the last frame
        CollectionAssert.AreEqual(new[] { 11, 22 }, cast);
        for (int i = 0; i < 5; i++) Frame(false);
        CollectionAssert.AreEqual(new[] { 11, 22 }, cast, "the run is over: nothing casts again");
    }

    [TestMethod]
    public void StepMacro_PausedKeepsTheRun_StopEndsIt_AndNeitherAsksForTheKeys()
    {
        var combat = New();
        var chara = Chara(11, 22);
        combat.Macro.Start(chara.Macros![0]);
        var cast = new List<int>();
        int asked = 0;
        List<BoundAction>? Starts(CharaSlot _) { asked++; return null; }
        combat.StepMacro(true, false, chara, Starts, cast.Add);
        combat.StepMacro(true, false, chara, Starts, cast.Add);
        Assert.AreEqual(0, cast.Count, "paused: nothing casts");
        Assert.AreEqual(0, asked, "paused: the key edges are not taken");
        combat.StepMacro(false, false, chara, Starts, cast.Add);
        Assert.AreEqual(1, asked);
        CollectionAssert.AreEqual(new[] { 11, 22 }, cast, "the paused run went on from its first skill (the pose is free)");

        combat.Macro.Start(chara.Macros![0]);
        combat.StepMacro(true, true, chara, Starts, cast.Add); // a death or a modal during the show ends the run
        combat.StepMacro(false, false, chara, Starts, cast.Add);
        Assert.AreEqual(2, cast.Count, "the stopped run casts nothing more");
        combat.Macro.Start(chara.Macros![0]);
        combat.StepMacro(false, true, chara, Starts, cast.Add);
        Assert.AreEqual(2, asked, "stopped: no keys are taken, nothing casts");
        Assert.AreEqual(2, cast.Count);
    }

    [TestMethod]
    public void StepMacro_AnEmptyMacroSlotStartsNothing_AndNoCharacterTakesNoKeys()
    {
        var combat = New();
        var chara = Chara(11);
        var empty = new BoundAction(new BindTarget(BindKind.Macro, 1), Array.Empty<Keys>()); // macro 1 has no skill
        var cast = new List<int>();
        combat.StepMacro(false, false, chara, _ => new List<BoundAction> { empty }, cast.Add);
        Assert.AreEqual(0, cast.Count, "an empty macro does not start");

        int asked = 0;
        combat.StepMacro(false, false, null, _ => { asked++; return null; }, cast.Add);
        Assert.AreEqual(0, asked, "no character: the keys are not taken");
        combat.Macro.Start(chara.Macros![0]);
        combat.StepMacro(false, false, null, _ => null, cast.Add);
        CollectionAssert.AreEqual(new[] { 11 }, cast, "a run that is going still steps without a character");
    }

    [TestMethod]
    public void StartScriptLock_LocksForTheStepsScaled_AndStartsTheScript()
    {
        var combat = New();
        combat.StartScriptLock(Script(("a", 100), ("b", 50)), 2f);
        Assert.AreEqual(300f, combat.Fighter.AttackLock);
        Assert.AreEqual(2f, combat.Fighter.AttackScale);
        Assert.IsTrue(combat.Script.Active);
    }

    [TestMethod]
    public void CastPose_PlaysOnTheStepsAndEnds_AndAnEmptyScriptPosesNothing()
    {
        var combat = New();
        combat.StartCastPose(Array.Empty<ActionStep>());
        Assert.IsNull(combat.StepCastPose(16f), "no script: no pose action");
        combat.StartCastPose(Script(("first", 100), ("second", 100)));
        Assert.AreEqual("first", combat.StepCastPose(50f));
        Assert.AreEqual("second", combat.StepCastPose(60f));
        Assert.AreEqual("second", combat.StepCastPose(80f)); // 190 ms of 200
        Assert.IsNull(combat.StepCastPose(20f), "the time is used up: the pose is over");
        Assert.IsFalse(combat.CastPose.Active);
    }

    [TestMethod]
    public void EndCastPoseIfCovered_KeepsAPoseTheFeetShow_AndEndsOneTheyCover()
    {
        var combat = New();
        combat.StartCastPose(Script(("pose", 500)));
        combat.EndCastPoseIfCovered("pose");
        Assert.IsTrue(combat.CastPose.Active, "the feet show the pose");
        combat.EndCastPoseIfCovered("walk");
        Assert.IsFalse(combat.CastPose.Active, "a step covered it: standing again does not bring it back");
        combat.EndCastPoseIfCovered("stand1");
        Assert.IsFalse(combat.CastPose.Active);
    }

    private static IReadOnlyList<int> Delays(string _) => new[] { 100, 100, 100 };

    [TestMethod]
    public void StepFrame_ANewActionResetsTheFrame_AndAMovingPoseAdvancesByTheClock()
    {
        var combat = New();
        var mover = new PlayerMover { Action = "walk1" };
        combat.StepFrame(mover, 0f, 0, Delays, (_, f) => f);
        Assert.AreEqual(("walk1", 0, 0f), (combat.ShownAction, combat.Frame, combat.FrameMs));
        combat.StepFrame(mover, 150f, 0, Delays, (_, f) => f);
        Assert.AreEqual(("walk1", 1, 150f), (combat.ShownAction, combat.Frame, combat.FrameMs));
        mover.Action = "stand1";
        combat.StepFrame(mover, 0f, 0, Delays, (_, f) => f);
        Assert.AreEqual(("stand1", 0, 0f), (combat.ShownAction, combat.Frame, combat.FrameMs), "the action changed: the frame and its clock start over");
    }

    [TestMethod]
    public void StepFrame_ALockedSwingPlaysByItsScale_AndAScriptNamesItsOwnFrame()
    {
        var combat = New();
        var mover = new PlayerMover { Action = "swingO1" };
        combat.Fighter.StartAttack(1000, 0.5f); // lock 500 ms, scale 0.5
        combat.StepFrame(mover, 0f, 0, Delays, (_, f) => f);
        combat.StepFrame(mover, 100f, 0, Delays, (_, f) => f);
        Assert.AreEqual(200f, combat.FrameMs, "a locked swing runs 1/scale as fast: it plays as long as its lock");
        combat.Script.Start(new[] { new ActionStep { Action = "swingO1", Frame = 7, DelayMs = 500 } });
        combat.StepFrame(mover, 16f, 0, Delays, (_, f) => f);
        Assert.AreEqual(7, combat.Frame, "the script's frame wins while the lock runs");
        combat.Fighter.AttackLock = 0;
        combat.StepFrame(mover, 16f, 0, Delays, (_, f) => f);
        Assert.AreNotEqual(7, combat.Frame, "the lock is over: the clock frame again");
        combat.Script.Clear();
        combat.StartCastPose(new[] { new ActionStep { Action = "swingO1", Frame = 5, DelayMs = 500 } });
        combat.StepFrame(mover, 16f, 0, Delays, (_, f) => f);
        Assert.AreEqual(5, combat.Frame, "so does the pose of a cast that does not lock");
    }

    [TestMethod]
    public void StepFrame_AHurtStandBecomesAlertWithTheHurtFrame_AndAStillLadderHoldsItsFrame()
    {
        var combat = New();
        var mover = new PlayerMover { Action = "stand1" };
        combat.Hurt.Apply(new CharaSlot { Hp = 100 }, 1); // a real hit: the window opens with the hit shown
        combat.StepFrame(mover, 16f, 1, Delays, (_, f) => f);
        Assert.AreEqual("alert", mover.Action);
        Assert.AreEqual(("alert", 1, 0f), (combat.ShownAction, combat.Frame, combat.FrameMs), "the hurt frame, the clock stays at 0");

        var ladder = New();
        var climber = new PlayerMover { Action = "ladder", Climb = new LadderItem(), ClimbMoving = false };
        ladder.StepFrame(climber, 0f, 0, Delays, (_, f) => f);
        ladder.StepFrame(climber, 500f, 0, Delays, (_, f) => f);
        Assert.AreEqual(0f, ladder.FrameMs, "a still ladder holds its frame");
        climber.ClimbMoving = true;
        ladder.StepFrame(climber, 150f, 0, Delays, (_, f) => f);
        Assert.AreEqual(150f, ladder.FrameMs, "sliding: it advances");
    }
}
