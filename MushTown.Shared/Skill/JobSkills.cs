namespace MushTown.Shared;

// Which skills a job owns: the job pages I to V of the skill window. A character uses only
// its own job's skills (window, quick bar, macros, casting, passives). The default passives
// (Heroic, Link, Union, Traits) are not job skills and are not listed here.
public static class JobSkills
{
    // Fire/Poison: the pages come from the skill registry: each skill's own file (MushTown.Shared/Skills/FirePoison/) names its page and slot.
    private static readonly int[][] FirePoison = Enumerable.Range(0, 5).Select(page => SkillRegistry.Default.Page(StatTables.FirePoisonMage, page)).ToArray();

    private static readonly int[][] None = { Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>() };

    // The skill ids of pages I to V. A job with no skills has five empty pages.
    public static int[][] Pages(int job) => job == StatTables.FirePoisonMage ? FirePoison : None;

    // The skills of one page (0..4) that the skill window shows: a skill that WZ marks invisible (Meteor Shower's passive: the same skill as the active) is still the job's (Has, Level) but has no cell,
    // and a V skill or a boost skill whose node is at level 0 (vLevel gives the level of its node) is not shown until it has a level. Page V ends with the boost skills of the job (they are hidden in the registry, so they
    // are in no page): one for each skill of a boost node that the wz data has, in id order.
    public static IEnumerable<int> Listed(int job, int page, IReadOnlyDictionary<int, WzSkillData> wz, Func<WzSkillData, int> vLevel) =>
        (page == 4 ? Pages(job)[page].Concat(SkillRegistry.Default.All.Where(d => d is BoostSkill && d.Info.Job == job && wz.ContainsKey(d.Info.Id)).Select(d => d.Info.Id).OrderBy(id => id)) : Pages(job)[page])
        .Where(id => !(wz.TryGetValue(id, out var data) && (data.Invisible || (data.VSkill || data.Boost) && vLevel(data) == 0)));

    public static bool Has(int job, int skillId) => Pages(job).Any(page => page.Contains(skillId));
}
