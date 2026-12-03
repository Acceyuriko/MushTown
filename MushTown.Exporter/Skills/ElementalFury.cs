using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Elemental Fury: WZ gives the skill no hit spark, so the spark on each mob it hits is the one of Ifrit's storm, 2121005 summon/attack2/info/hit (see MushTown.Shared/Skills/FirePoison/ElementalFury.cs).
[ExportSkill(WzSkillData.ElementalFury)]
internal sealed class ElementalFury : SkillExporter
{
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        var hit = Export.WzSkillNode(ctx.BaseRoot, WzSkillData.Ifrit).Nodes["summon"]?.Nodes["attack2"]?.Nodes["info"]?.Nodes["hit"];
        if (hit == null || !Export.SaveLinkedList(ctx, hit, data.SkillId, "hit", data)) return false;
        data.HitFrames.AddRange(data.Art["hit"].Frames);
        return true;
    }
}
