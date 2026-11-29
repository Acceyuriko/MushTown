namespace MushTown.Shared;

// A component whose step is whole milliseconds (the server tick is 100 ms; Mob, GroundZone and SummonUnit step this way). Update turns the tree's seconds back into
// milliseconds (ms / 1000f * 1000f rounds back to ms; the unit test proves it for every whole ms up to an hour), so a subclass only writes Step.
public abstract class SimComponent : Component
{
    public sealed override void Update(float dt) => Step((int)MathF.Round(dt * 1000f));

    public abstract void Step(int ms); // public: the server's Step methods are public and the tests call them directly
}
