namespace MushTown.Shared;

// One number a passive skill puts in the Build: the skill and the name of the number. The skill's main class declares its keys (a static readonly PassiveKey) and gives their values (SkillDef.Passives);
// whoever reads a number (the hit pipeline, a skill's server behavior) names the same key.
public readonly record struct PassiveKey(int Skill, string Name);

// The passive numbers of a Build: (skill, name) -> value, kept sorted by skill and then name, with no zero value (a number that is not there is 0), so two Builds with the same numbers are equal
// whatever order the numbers were put in. The wire writes the list as it is (Net.WriteBuild).
public readonly struct PassiveValues : IEquatable<PassiveValues>
{
    private readonly (PassiveKey Key, int Value)[]? _items;

    private PassiveValues((PassiveKey Key, int Value)[] items) => _items = items;

    public IReadOnlyList<(PassiveKey Key, int Value)> Items => _items ?? Array.Empty<(PassiveKey, int)>();

    public int Get(PassiveKey key)
    {
        foreach (var (k, v) in Items)
            if (k == key) return v;
        return 0;
    }

    // A copy with this number set (0 takes it away).
    public PassiveValues With(PassiveKey key, int value)
    {
        var list = Items.Where(i => i.Key != key).ToList();
        if (value != 0) list.Add((key, value));
        return From(list);
    }

    public static PassiveValues From(IEnumerable<(PassiveKey Key, int Value)> items) =>
        new(items.Where(i => i.Value != 0).OrderBy(i => i.Key.Skill).ThenBy(i => i.Key.Name, StringComparer.Ordinal).ToArray());

    public bool Equals(PassiveValues other) => Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => obj is PassiveValues other && Equals(other);

    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var item in Items) h.Add(item);
        return h.ToHashCode();
    }
}

// The passive numbers of a character: every skill of the table that applies to the job (its own job, or job 0: a link skill every job has) says its numbers from its WZ node (SkillDef.Passives).
// This is the only place that gathers them: the client Build and the panel read it, nothing lists the passives one by one.
public static class SkillPassives
{
    public static PassiveValues For(int job, IReadOnlyDictionary<int, WzSkillData> skills, int levelBonus = 0, int passiveLevels = 0) => For(SkillRegistry.Default, job, skills, levelBonus, passiveLevels);

    public static PassiveValues For(SkillRegistry registry, int job, IReadOnlyDictionary<int, WzSkillData> skills, int levelBonus = 0, int passiveLevels = 0)
    {
        var items = new List<(PassiveKey Key, int Value)>();
        foreach (var (id, wz) in skills)
            if (registry.Find(id) is { } def && (def.Info.Job == 0 || def.Info.Job == job))
                items.AddRange(def.Passives(wz, wz.LevelBonusFor(levelBonus, passiveLevels)));
        return PassiveValues.From(items);
    }
}
