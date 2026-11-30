using System.Reflection;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The roots and the output of one export run, handed to a skill's own exporter.
internal sealed record ExportContext(WzRoot BaseRoot, WzRoot Skill, string OutDir, HashSet<string> Saved);

// Marks the exporter class of the skill with this id (MushTown.Exporter/Skills/<Skill>.cs, named like the skill's main file). A skill needs one only for what its ExportSpec cannot say:
// a text of its own, or art that is not under its own WZ node. The skill must have a [Skill] class (SkillValidatorTests.ExportSkillClasses_EachHasASkillClass checks that).
[AttributeUsage(AttributeTargets.Class)]
internal sealed class ExportSkillAttribute : Attribute
{
    public ExportSkillAttribute(int id) => Id = id;

    public int Id { get; }
}

internal abstract class SkillExporter
{
    // The text of String h to use instead of the WZ one (null: the WZ one).
    public virtual string? EffectText => null;

    // Changes the filled Desc and Effect.
    public virtual void AdjustText(WzSkillData data) { }

    // Saves what the spec cannot, after the spec's art. False: the export stops (the reason is printed).
    public virtual bool ExportExtra(ExportContext ctx, WzSkillData data) => true;
}

// The exporter classes of this assembly by skill id, found once by reflection.
public static class SkillExporters
{
    private static readonly Dictionary<int, SkillExporter> ById = typeof(SkillExporters).Assembly.GetTypes()
        .Where(t => t.GetCustomAttribute<ExportSkillAttribute>() != null)
        .ToDictionary(t => t.GetCustomAttribute<ExportSkillAttribute>()!.Id, t => (SkillExporter)Activator.CreateInstance(t)!);

    public static IEnumerable<int> Ids => ById.Keys;

    internal static SkillExporter? Find(int id) => ById.GetValueOrDefault(id);
}
