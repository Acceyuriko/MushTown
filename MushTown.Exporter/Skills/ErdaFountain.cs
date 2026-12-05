using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Erda Fountain: its hit spark is Erda Shower's hit/0 (the WZ hit frames link there; the fountain canvas has no hit), see
// MushTown.Shared/Skills/FirePoison/ErdaFountain.cs.
[ExportSkill(WzSkillData.ErdaFountain)]
internal sealed class ErdaFountain : SkillExporter
{
    // The six shower hit frames go under the fountain's own folder (skill/wz/400001064/hit), so the client finds all of its art in one skill.
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        int id = data.SkillId, shower = WzSkillData.ErdaShower;
        var canvas = ctx.Skill.Find($@"_Canvas\{shower / 10000}.img\skill\{shower}");
        var meta = Export.WzSkillNode(ctx.BaseRoot, shower);
        if (canvas?.Nodes["hit"]?.Nodes["0"] == null)
        {
            Console.WriteLine($"skill {shower} has no hit 0");
            return false;
        }
        data.Art["hit"] = Export.ReadWzArt(meta.Nodes["hit"]!.Nodes["0"]!);
        return Export.SaveSkillFrames(ctx, canvas.Nodes["hit"]!.Nodes["0"]!, $"skill/wz/{id}/hit", data.HitFrames, id);
    }
}
