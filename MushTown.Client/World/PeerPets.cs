using MushTown.Shared;

namespace MushTown.Client;

// The pets of one peer on this screen (T-20261212142743), on the peer's own object: the views the peer's PetState asked for, in the order they went
// on beside him. Each view is a child of the peer's object, so the tree steps it right after the peer's feet and removing the peer (it left, went to
// another map or the link dropped) takes its pets with it. They run the same PetView rules as a pet of the local player, following the feet of the
// peer's State; where they stand on this screen can differ from the owner's own screen (the user accepted that: nothing but the list is sent).
public sealed class PeerPets : Component
{
    internal readonly List<PetView> Views = new();
    internal int Warp; // the owner's count of the teleports of his pets, as of his last list
    internal bool Seen; // a list has come: the first one only sets Warp (a pet put beside him on entering is no teleport)
}
