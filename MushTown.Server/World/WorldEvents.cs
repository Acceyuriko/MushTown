using MushTown.Shared;

namespace MushTown.Server;

// The events the world raises for the clients (a zone started, a summon moved, a cooldown reset...), kept until someone takes them. A skill or a container raises an event (Raise); the GameServer takes the
// events of the types it sends, in the order it sends them (Take), and the unit tests and a local world take one type (Take<T>). One list for each type: the order across types is the order of the taker, the
// order inside a type is the order the events were raised. Not thread safe: the caller holds the world lock.
internal sealed class WorldEvents : Component
{
    private readonly Dictionary<Type, List<IWorldEvent>> _lists = new();

    public void Raise(IWorldEvent e)
    {
        var type = e.GetType();
        if (!_lists.TryGetValue(type, out var list)) _lists[type] = list = new List<IWorldEvent>();
        list.Add(e);
    }

    // The events of one type raised since the last call, oldest first.
    public List<IWorldEvent> Take(Type type)
    {
        if (!_lists.TryGetValue(type, out var list)) return new List<IWorldEvent>();
        var taken = new List<IWorldEvent>(list);
        list.Clear();
        return taken;
    }

    public List<T> Take<T>() where T : IWorldEvent => Take(typeof(T)).ConvertAll(e => (T)e);

    // Drops the events of one type that nobody reads (a local world, a shot).
    public void Discard<T>() where T : IWorldEvent => Take(typeof(T));
}
