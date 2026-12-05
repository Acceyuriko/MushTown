using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Blink: its cast art is the effect of its child 400001052 (WzSkillData.BlinkFloat; WZ has no link between the two, see MushTown.Shared/Skills/FirePoison/Blink.cs).
// The 7 frames are saved as Blink's own effect (skill/wz/400001007/effect/0..6.png) and put in its CastFrames, so the local cast and a peer's echo play it.
[ExportSkill(WzSkillData.Blink)]
internal sealed class Blink : SkillExporter
{
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        int child = WzSkillData.BlinkFloat;
        var canvas = ctx.Skill.Find($@"_Canvas\{child / 10000}.img\skill\{child}");
        var meta = Export.WzSkillNode(ctx.BaseRoot, child);
        if (canvas?.Nodes["effect"] == null)
        {
            Console.WriteLine($"skill {child} has no effect");
            return false;
        }
        if (!Export.SaveLayer(ctx, canvas, meta, data, "effect", "effect")) return false;
        data.CastFrames.AddRange(data.Art["effect"].Frames);
        return true;
    }
}
