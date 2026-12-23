using MushTown.Shared;

namespace MushTown.Client;

// One skill effect in flight: a cast effect (WZ origin on the caster's feet, or centered for an old bare frame), a
// hit spark (its WZ origin on the mob's body), a landing special (its WZ origin at the ball's end point), or a flying
// ball (a loop that sits where its Projectile is until it arrives). A one-shot plays once and ends its own life;
// a loop wraps forever and the arrival takes it away.
public sealed class SkillFx : Component
{
    private const int Delay = 100; // effects without WZ frame delays (and old exports) use one 100 ms delay
    public const int CastDy = 40; // old cast effects center on the torso (bare frames: no WZ origin)

    public const int LocalActor = -1; // Actor of the local character (a peer's is its player id)
    public const int OtherActor = -2; // some other player, where the id does not matter (a hit spark of his)

    public int Skill; // the skill of a ball; the spawn site's id
    public bool Loop;
    public bool FacingRight;
    public bool Behind; // drawn behind the avatar of Actor (WZ z -2), in that actor's draw slot; the rest draw after every actor
    public int Actor;
    public List<string> Frames = null!; // the frame list this effect plays
    public int Frame;
    public float Timer;
    public float WaitMs; // a one-shot that comes up later (a ball's ring and flash): not drawn and not played until this has run out
    public float X;
    public float Y;
    public bool Follow; // a buff's cast layer follows its actor's feet every draw (the buff moves with the character); every other effect sits where it spawned
    public int[][]? Origins; // the WZ origin of each frame (cast effect, ball, special, hit); null: the frame is centered
    public int[]? Delays;    // the WZ delay of each frame; null: the shared Delay
    // A ball sits where its projectile is (the same node holds both); the rest leave it null. The Projectile must be
    // added to the node before this SkillFx: components update in the order they were added, and this one reads X and Y.
    public Projectile? Flight;

    // A pooled effect comes back clean: the spawn site sets the skill, the
    // frames, the anchor and the facing.
    public void Reset()
    {
        Loop = false;
        Behind = false;
        Follow = false;
        Actor = LocalActor;
        Origins = null;
        Delays = null;
        Frames = null!;
        Frame = 0;
        Timer = 0;
        WaitMs = 0;
        Owner.Dead = false;
    }

    public override void Update(float dt)
    {
        if (WaitMs > 0)
        {
            WaitMs -= dt * 1000f;
            return;
        }
        if (Flight != null) // a ball follows its projectile (added before this component, so it moved already)
        {
            X = Flight.X;
            Y = Flight.Y;
            if (!Flight.Visible) // the attack frame has not arrived (a looping ball shows itself a little before): the ball is not drawn and starts at frame 0
            {
                Frame = 0;
                Timer = 0;
                return;
            }
        }
        Timer += dt * 1000f;
        int delay = Delays?[Frame] ?? Delay;
        if (Timer < delay) return;
        Timer -= delay; // keep the overflow (single step: 100ms delays, 16ms ticks)
        if (Loop)
        {
            Frame = (Frame + 1) % Frames.Count;
            return;
        }
        if (++Frame < Frames.Count) return;
        Owner.Dead = true;
    }
}
