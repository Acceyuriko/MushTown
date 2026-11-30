using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Meditation: our own lines, not the WZ text (which has the MP cost, the party and the duration: none of them is true for a passive).
[ExportSkill(WzSkillData.Meditation)]
internal sealed class Meditation : SkillExporter
{
    public override void AdjustText(WzSkillData data)
    {
        data.Effect = new() { $"Magic ATT: +{(int)data.Value("indieMad", data.MaxLevel)}" };
        data.Desc = new() { "Permanently enhances your Magic ATT." };
    }
}
