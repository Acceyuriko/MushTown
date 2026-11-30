using System.Reflection;

namespace MushTown.Skills;

// The table of the client views: every class marked [ClientSkill] in this assembly, found once by reflection (adding a view is adding one file). Default is what the game reads; From builds a table
// from given types (tests).
internal sealed class ClientSkills
{
    public static ClientSkills Default { get; } = From(typeof(ClientSkills).Assembly.GetTypes());

    private readonly Dictionary<int, SkillView> _byId;

    private ClientSkills(Dictionary<int, SkillView> byId) => _byId = byId;

    // Two classes with one id fail here with both types in the message.
    public static ClientSkills From(IEnumerable<Type> types)
    {
        var byId = new Dictionary<int, SkillView>();
        foreach (var type in types)
        {
            var info = type.GetCustomAttribute<ClientSkillAttribute>();
            if (info == null) continue;
            if (byId.TryGetValue(info.Id, out var other))
                throw new InvalidDataException($"client skill {info.Id} is declared twice: {other.GetType().Name} and {type.Name}");
            byId[info.Id] = (SkillView)Activator.CreateInstance(type)!;
        }
        return new ClientSkills(byId);
    }

    public IEnumerable<int> Ids => _byId.Keys;

    // The view of a skill: its own, or the plain one.
    public SkillView For(int id) => _byId.GetValueOrDefault(id, SkillView.Plain);
}
