using System.Reflection;

namespace MushTown.Shared;

// The table of the skills: every class marked [Skill] in this assembly, found once by reflection (adding a skill is adding one file, no list to edit). Empty until the skills move
// in (R4). Default is what the game reads; From builds a table from given types (tests).
public sealed class SkillRegistry
{
    public static SkillRegistry Default { get; } = From(typeof(SkillDef).Assembly.GetTypes());

    private readonly Dictionary<int, SkillDef> _byId;

    private SkillRegistry(Dictionary<int, SkillDef> byId) => _byId = byId;

    // Two classes with one id fail here with both types in the message.
    public static SkillRegistry From(IEnumerable<Type> types)
    {
        var byId = new Dictionary<int, SkillDef>();
        foreach (var type in types)
        {
            var info = type.GetCustomAttribute<SkillAttribute>();
            if (info == null) continue;
            if (byId.TryGetValue(info.Id, out var other))
                throw new InvalidDataException($"skill {info.Id} is declared twice: {other.GetType().Name} and {type.Name}");
            var def = (SkillDef)Activator.CreateInstance(type)!;
            def.Info = info;
            byId[info.Id] = def;
        }
        return new SkillRegistry(byId);
    }

    public IEnumerable<SkillDef> All => _byId.Values;

    public SkillDef? Find(int id) => _byId.GetValueOrDefault(id);

    // The skill ids of one job page in Slot order; the hidden ones are not in a page.
    public int[] Page(int job, int page) =>
        _byId.Values.Where(d => d.Info.Job == job && d.Info.Page == page && !d.Info.Hidden).OrderBy(d => d.Info.Slot).Select(d => d.Info.Id).ToArray();
}
