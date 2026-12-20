namespace MushTown.Client;

// What an actor is, in the order the scene draws it on one line (the user's call: mobs at the back, then the pets, then the characters,
// then drops in front of the characters, then the pet on a climbing player's back, the NPC and the summons). A drop is in front of the
// character (T-20261221002830: an item dropped from the bag and a monster's drop cover him, not the other way round). The NPC keeps the
// place it had: in front of the characters, mobs, pets and drops, behind the summons. A pet on the ground is behind the character on
// purpose (the ones nearer the player cover the ones behind). A pet on the back of a climbing player is in front of him instead
// (T-20261214104048): its hang art is the pet's back, and it has to cover his body to sit on it.
public enum ActorLayer { Mob, Pet, Avatar, Drop, PetOnBack, Npc, Summon }

public static class ActorOrder
{
    // The line an actor stands on: the floor of its feet y (the same for every kind, so a negative y rounds down, not toward zero).
    public static int Line(float y) => (int)Math.Floor(y);

    // Back to front: the line lower on the screen (bigger y) draws later, in front; on one line the layer decides; the same layer and line keep the order they came in.
    public static IEnumerable<T> BackToFront<T>(IEnumerable<(int y, ActorLayer layer, T item)> actors) =>
        actors.OrderBy(a => a.y).ThenBy(a => a.layer).Select(a => a.item);
}
