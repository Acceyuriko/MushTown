using System.Reflection;
using MushTown.Shared;

namespace MushTown.Skills;

// The table of the server behaviors: every class marked [ServerSkill] in this assembly, found once by reflection (adding a rule is adding one file). Default is what the world reads; From builds
// a table from given types (tests). The behaviors that are hit listeners are kept apart, in their fixed order.
internal sealed class ServerSkills
{
    public static ServerSkills Default { get; } = From(typeof(ServerSkills).Assembly.GetTypes());

    private readonly Dictionary<int, SkillBehavior> _byId;
    private readonly Dictionary<HitStage, IHitListener[]> _listeners;

    private ServerSkills(Dictionary<int, SkillBehavior> byId, Dictionary<HitStage, IHitListener[]> listeners)
    {
        _byId = byId;
        _listeners = listeners;
    }

    // Two classes with one id, or two listeners of one stage with one Order, fail here with both types in the message.
    public static ServerSkills From(IEnumerable<Type> types)
    {
        var byId = new Dictionary<int, SkillBehavior>();
        foreach (var type in types)
        {
            var info = type.GetCustomAttribute<ServerSkillAttribute>();
            if (info == null) continue;
            if (byId.TryGetValue(info.Id, out var other))
                throw new InvalidDataException($"server skill {info.Id} is declared twice: {other.GetType().Name} and {type.Name}");
            byId[info.Id] = (SkillBehavior)Activator.CreateInstance(type)!;
        }
        var listeners = new Dictionary<HitStage, IHitListener[]>();
        foreach (HitStage stage in Enum.GetValues<HitStage>())
        {
            var inStage = byId.Values.OfType<IHitListener>().Where(l => l.Stage == stage).OrderBy(l => l.Order).ToArray();
            for (int i = 1; i < inStage.Length; i++)
                if (inStage[i].Order == inStage[i - 1].Order)
                    throw new InvalidDataException($"hit listeners {inStage[i - 1].GetType().Name} and {inStage[i].GetType().Name} have the same order {inStage[i].Order} in stage {stage}");
            listeners[stage] = inStage;
        }
        return new ServerSkills(byId, listeners);
    }

    public IEnumerable<int> Ids => _byId.Keys;

    public SkillBehavior? Find(int id) => _byId.GetValueOrDefault(id);

    public IReadOnlyList<IHitListener> Listeners(HitStage stage) => _listeners[stage];

    // The WZ nodes every skill needs loaded for a cast of castSkill by this Build (SkillBehavior.Needs).
    public IEnumerable<int> Needs(Build build, int castSkill) => _byId.Values.SelectMany(b => b.Needs(build, castSkill));

    // The skills that change the cast of skill id (SkillBehavior.Modifies).
    public IEnumerable<SkillBehavior> Modifiers(int id) => _byId.Values.Where(b => b.Modifies == id);
}
