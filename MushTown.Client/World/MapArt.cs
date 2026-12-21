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
    public float FadeAlpha = 1f; // the altar fade-out multiplier (1 = lit, 0 = spent)
    public float FadeLeftMs; // ms left in the fade-out (0 = not fading)
    public const float AltarFadeMs = 2000f; // the offering fade (user decision 2026-12-21; the server waits the same 2 s)

    // True when a fade actually started. An already-spent altar (dark, not fading)
    // stays dark: a further offering while the body stands must not relight it.
    public bool StartFadeOut()
    {
        if (FadeAlpha <= 0f && FadeLeftMs <= 0f) return false;
        FadeLeftMs = AltarFadeMs;
        return true;
    }
    public void ResetFade() { FadeLeftMs = 0f; FadeAlpha = 1f; }

    public override void Update(float dt)
    {
        if (Reactor.Frames.Count > 0)
            (Frame, Timer) = SceneMath.AdvanceFrame(Frame, Timer, dt * 1000f, Delays);
        if (FadeLeftMs > 0f)
        {
            FadeLeftMs = Math.Max(0f, FadeLeftMs - dt * 1000f);
            FadeAlpha = FadeLeftMs / AltarFadeMs;
        }
    }
}

// An NPC placed in a map: where it stands and which way it looks. Its stand
// animation is the LifeStand on the same object.
public sealed class NpcArt : Component
{
    public NpcSpawn Spawn = null!;
}
