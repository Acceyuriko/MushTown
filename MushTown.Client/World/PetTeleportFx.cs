using MushTown.Shared;

namespace MushTown.Client;

// The teleport burst of a pet (T-20261214104050): the five frames of Effect/PetEff.img/Basic/Teleport, 80/80/90/100/110 ms = 460 ms, at
// the pet's feet when a teleport puts it at a new place (the 700 px recall, onto or off the rope's back, a new map, a respawn). 未核实: the
// WZ has no field that says these frames are the pet's teleport, no z ordering, and no foot anchor beyond the origin; that reading of the
// art is ours (the origin (25,42)..(36,53) sits at the pet's feet). Drawn by GamePets.DrawPet right after the pet's frame, on the pet's
// own layer (Pet, or PetOnBack on a climbing player); on the ground the character layer still covers it.
public sealed class PetTeleportFx : Component
{
    public const float TotalMs = 460f; // the WZ delays: 80 + 80 + 90 + 100 + 110
    public float AgeMs = -1f; // ms since it was put down; -1 = not playing
    public bool Playing => AgeMs >= 0f;

    public void Start() => AgeMs = 0f;
    public void Stop() => AgeMs = -1f; // a placement that is not a teleport drops a burst still playing

    public override void Update(float dt)
    {
        if (AgeMs < 0f) return;
        AgeMs += dt * 1000f;
        if (AgeMs >= TotalMs) AgeMs = -1f;
    }
}
