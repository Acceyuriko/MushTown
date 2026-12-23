using MushTown.Shared;

namespace MushTown.Client;

// The hook and the chain of one Rope Lift cast (WZ 400001000 ball): the clock of the cast, from the hook's flight to the landing. Where the hook and the feet are at
// that time is RopeLiftRules.At; the draw reads it. The local cast and a peer's echo both make one (the peer's from the SkillFx relay: the place and the target height).
// It dies when the cast is over; a cancel kills it at once.
public sealed class RopeFx : Component
{
    public float X;
    public float StartY;
    public float TargetY;
    public float AgeMs;
    public float TotalMs;
    public int Actor; // whose cast it is (SkillFx.Actor)

    // A pooled one comes back clean: the spawn site sets the place and the target.
    public void Start(float x, float startY, float targetY)
    {
        X = x;
        StartY = startY;
        TargetY = targetY;
        AgeMs = 0;
        TotalMs = RopeLiftRules.TotalMs(startY, targetY);
        Owner.Dead = false;
    }

    public override void Update(float dt)
    {
        AgeMs += dt * 1000f;
        if (AgeMs >= TotalMs) Owner.Dead = true;
    }
}
