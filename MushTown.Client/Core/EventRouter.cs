using MushTown.Shared;

namespace MushTown.Client;

// Hands each world event to the handler of its type (one handler for each type, put in once at the start) in the order the events are given. The server's events come from the NetClient, a local world's
// and a shot's from MobWorld.TakeEvents: both go through the same handlers. An event of a type with no handler is a bug, so it throws.
internal sealed class EventRouter
{
    private readonly Dictionary<Type, Action<IWorldEvent>> _handlers = new();

    public void On<T>(Action<T> handler) where T : IWorldEvent => _handlers.Add(typeof(T), e => handler((T)e));

    public void Route(IEnumerable<IWorldEvent> events)
    {
        foreach (var e in events) _handlers[e.GetType()](e);
    }
}
