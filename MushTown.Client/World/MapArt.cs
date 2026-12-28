using MushTown.Shared;

namespace MushTown.Client;

// Live map furniture, rebuilt per map load under the map object (S8).
// Portal comps hold their anim state (killing the parallel lists) and
// tick it themselves; NPC comps hold their spawn (a reference, not a
// copy: Quest.cs:80) and never tick. Both still draw through the
// y-sorted list. Static backs/tiles/objs stay MapData-direct (same rule:
// zero behavior to house, so shells would be over-design).
public sealed class PortalComp : Component
{
    public PortalItem Portal = null!;
    public List<int> Delays = new();
    public int Frame;
    public float Timer;

    // The gate shimmers on its own loop, the same one the map art names.
    public override void Update(float dt)
    {
        if (Portal.Frames.Count > 0)
            (Frame, Timer) = SceneMath.AdvanceFrame(Frame, Timer, dt * 1000f, Delays);
    }
}

// A reactor placed in a map (today only the Chaos Zakum altar): its item event data and
// its frame animation, ticked the same way a portal's is.
public sealed class ReactorComp : Component
{
    public ReactorItem Reactor = null!;
    public List<int> Delays = new();
    public int Frame;
    public float Timer;
    public int State;
    public bool PlayingHit;
    public int HitState;
    public int HitFrame;
    public float HitTimer;

    public ReactorFrame? CurrentFrame
    {
        get
        {
            if (Reactor.States is { Count: > 0 } states)
            {
                if (PlayingHit && HitState >= 0 && HitState < states.Count && states[HitState].Hit.Count > 0)
                {
                    var hits = states[HitState].Hit;
                    return hits[Math.Clamp(HitFrame, 0, hits.Count - 1)];
                }
                var idle = states[Math.Clamp(State, 0, states.Count - 1)].Idle;
                if (idle.Count > 0) return idle[Math.Clamp(Frame, 0, idle.Count - 1)];
            }
            return Reactor.Frames.Count > 0 ? Reactor.Frames[Math.Clamp(Frame, 0, Reactor.Frames.Count - 1)] : null;
        }
    }

    public void SetState(int nextState)
    {
        if (Reactor.States is not { Count: > 0 } states)
        {
            State = nextState;
            return;
        }
        int clamped = Math.Clamp(nextState, 0, states.Count - 1);
        if (clamped == State) return;
        if (clamped > State && State >= 0 && State < states.Count && states[State].Hit.Count > 0)
        {
            HitState = State;
            PlayingHit = true;
            HitFrame = 0;
            HitTimer = 0f;
        }
        State = clamped;
        Frame = 0;
        Timer = 0f;
    }

    public override void Update(float dt)
    {
        if (PlayingHit && Reactor.States is { Count: > 0 } states && HitState >= 0 && HitState < states.Count)
        {
            var hits = states[HitState].Hit;
            HitTimer += dt * 1000f;
            while (HitFrame < hits.Count && HitTimer >= hits[HitFrame].Delay)
            {
                HitTimer -= hits[HitFrame].Delay;
                HitFrame++;
            }
            if (HitFrame >= hits.Count)
            {
                PlayingHit = false;
                HitFrame = 0;
                HitTimer = 0f;
            }
            return;
        }
        if (Reactor.States is { Count: > 0 } st && State >= 0 && State < st.Count && st[State].Idle.Count > 0)
        {
            var idle = st[State].Idle;
            Timer += dt * 1000f;
            while (Timer >= idle[Frame].Delay)
            {
                Timer -= idle[Frame].Delay;
                Frame = (Frame + 1) % idle.Count;
            }
            return;
        }
        if (Reactor.Frames.Count > 0)
            (Frame, Timer) = SceneMath.AdvanceFrame(Frame, Timer, dt * 1000f, Delays);
    }
}

// An NPC placed in a map: where it stands and which way it looks. Its stand
// animation is the LifeStand on the same object.
public sealed class NpcArt : Component
{
    public NpcSpawn Spawn = null!;
}
