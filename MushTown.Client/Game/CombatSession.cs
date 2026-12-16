using MushTown.Shared;

namespace MushTown.Client;

// The player's fight state and the steps the game runs before the feet move: the clocks, the swing and cast locks, the bound skill keys and the macro run.
// The game calls these at the same points of the frame as before; the tree step, the pose end, the camera and the net stay in the game.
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
        if (script.Count > 0) Script.Start(script);
        Fighter.StartAttack(script.Count > 0 ? script.Sum(s => s.DelayMs) : actionMs(), scale);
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
}
