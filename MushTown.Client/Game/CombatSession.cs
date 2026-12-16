using MushTown.Shared;

namespace MushTown.Client;

// The player's fight state and the steps the game runs before the feet move: the clocks, the swing and cast locks, the bound skill keys and the macro run.
// The game calls these at the same points of the frame as before; the tree step, the camera and the net stay in the game.
// The component also holds the body action and its frame, and the cast pose.
internal sealed class CombatSession : Component
{
    internal readonly Fighter Fighter = new(); // combat clocks, ticked at the top of the world step
    internal readonly HiddenSummons HiddenSummons = new(); // the summons the server hid because the character is dead: only their buff icon is left
    internal readonly HurtGuard Hurt = new(); // player hurt state: 60 frames, one timer with the invincibility
    internal readonly DeathState Death = new(); // dead from HP 0 to the revive click
    internal readonly ActionScript Script = new(); // the body pose of a skill whose WZ action is a script, while its cast lock runs
    internal readonly ActionScript CastPose = new(); // the body pose of a cast that does not lock (a buff of a script): it plays once on the plain time
    internal readonly MacroRun Macro = new();
    internal readonly SwingActions Swing; // the swing of the basic attack and the casts (a fixed seed in a --shot)

    // The body action and the frame the body shows: the action the frames advanced on (the frame resets when it changes), the frame and the action's clock.
    internal string ShownAction = "stand1";
    internal int Frame;
    internal float FrameMs;

    internal CombatSession(Random swingRng) => Swing = new SwingActions(swingRng);

    // The clocks of one world frame, in the order the game ran them: the fighter, the hidden summons, the toggles (a dead character pays and
    // pulses nothing: they keep their state and go on when he is back), the hurt frames, then the death fall.
    internal void Tick(float dtMs, Action<float> toggles)
    {
        Fighter.Tick(dtMs);
        HiddenSummons.Tick(dtMs);
        if (!Death.Dead) toggles(dtMs);
        Hurt.Tick();
        Death.Tick(dtMs);
    }

    // The swing action of a basic attack or a cast: the script of the last one is over, a script of this one starts right after.
    internal string RollSwing(IReadOnlyList<string> pool)
    {
        Script.Clear();
        return Swing.Roll(pool);
    }

    // A swing or a cast that locks the pose: a script plays its steps and locks for their time, any other one locks for the delays of its action.
    internal void StartLock(IReadOnlyList<ActionStep> script, Func<int> actionMs, float scale)
    {
        if (script.Count > 0) StartScriptLock(script, scale);
        else Fighter.StartAttack(actionMs(), scale);
    }

    // A cast whose pose is always a script (Elemental Adaptation): the lock is the time of its steps.
    internal void StartScriptLock(IReadOnlyList<ActionStep> script, float scale)
    {
        Script.Start(script);
        Fighter.StartAttack(script.Sum(s => s.DelayMs), scale);
    }

    // Before the feet step: a script runs as long as the lock, like a swing. The answer is the action the mover shows while it is locked.
    internal string AttackAction(float dtMs)
    {
        if (Fighter.AttackLock > 0 && Script.Active) Script.Tick(dtMs / Fighter.AttackScale);
        return Script.Active ? Script.Current.Action : Swing.Current;
    }

    // The skill keys of this frame, already in ascending skill id: each casts once.
    internal static void CastBound(List<BoundAction>? casts, Action<int> cast)
    {
        if (casts == null) return;
        foreach (var action in casts) cast(action.Target.Id);
    }

    // One frame of the macro run. paused: an ordinary enhancement show holds the run where it is. stop: the run ends (a modal, the death, or a blocked frame).
    // starts is asked only when the run may go on (taking it eats the key edges). Then the run casts what is next while the pose is free.
    internal void StepMacro(bool paused, bool stop, CharaSlot? chara, Func<CharaSlot, List<BoundAction>?> starts, Action<int> cast)
    {
        if (stop) Macro.Stop();
        if (paused || stop) return;
        if (chara != null && starts(chara) is { } fired)
            foreach (var action in fired)
                if (!MacroBook.IsEmpty(chara, action.Target.Id))
                    Macro.Start(chara.Macros![action.Target.Id]);
        Macro.Step(() => Fighter.AttackLock > 0, cast);
    }

    // The WZ body action of a buff that does not lock (WZ 5thOverloadMana, 5thEtherealForm: from the skill's Script): it plays once, on the plain time (no attack speed),
    // in the place of the stand only (standing on the ground with no Left/Right held): a direction key, a jump, a rope or ladder (still or climbing), prone and a swing cover it, and the feet are never held (no AttackLock). The State carries the action and the frame, so the others see it.
    internal void StartCastPose(IReadOnlyList<ActionStep> script)
    {
        if (script.Count > 0) CastPose.Start(script);
    }

    // Before the mover steps: the pose runs on. The answer is the action the mover shows in the place of the stand (null: none).
    internal string? StepCastPose(float dtMs)
    {
        if (CastPose.Active)
        {
            CastPose.Tick(dtMs);
            if (CastPose.Done) CastPose.Clear();
        }
        return CastPose.Active ? CastPose.Current.Action : null;
    }

    // After the mover stepped: it showed something else than the pose (a step, a jump, a swing...): the pose is over for good, standing again does not bring it back.
    internal void EndCastPoseIfCovered(string moverAction)
    {
        if (CastPose.Active && moverAction != CastPose.Current.Action) CastPose.Clear();
    }

    // After the feet and the map change: the action and the frame of this frame. The hurt state swaps the default stand for alert (any other action keeps its own pose),
    // a moving pose advances (a still ladder holds its frame), and a script or a cast pose names its frame itself.
    internal void StepFrame(PlayerMover mover, float dtMs, int hurtFrame, Func<string, IReadOnlyList<int>> delays, Func<string, int, int> poseFrame)
    {
        bool hurtPose = Hurt.HitShown && mover.Action == "stand1"; // in the air the jump pose stays
        if (hurtPose)
        {
            mover.Action = "alert";
            ShownAction = mover.Action;
            Frame = hurtFrame;
            FrameMs = 0;
        }
        else if (mover.Action != ShownAction)
        {
            ShownAction = mover.Action;
            Frame = 0;
            FrameMs = 0;
        }
        if (!hurtPose && (mover.Climb == null || mover.ClimbMoving))
        {
            FrameMs += Fighter.AttackLock > 0 ? dtMs / Fighter.AttackScale : dtMs; // a locked swing plays as long as its lock
            Frame = Idle.Frame(ShownAction, delays(ShownAction), FrameMs);
        }
        Frame = poseFrame(ShownAction, Frame);
        if (Fighter.AttackLock > 0 && Script.Active) Frame = Script.Current.Frame; // a script names its frame itself
        else if (CastPose.Active) Frame = CastPose.Current.Frame; // so does the pose of a cast that does not lock
    }
}
