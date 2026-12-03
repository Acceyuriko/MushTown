using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Poison Chain: WZ effect/0 is the 360 ms wind-up, a 1x1 stub with no picture in the Skill canvas (the canvas list starts at frame 1), so the generic cast art has 10 pictures and 11 origins. The blank frame is left out and its
// time is added to the first picture (the effect shows after the wind-up, as the video does; see MushTown.Shared/Skills/FirePoison/PoisonChain.cs).
[ExportSkill(WzSkillData.PoisonChain)]
internal sealed class PoisonChain : SkillExporter
{
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        var effect = data.Art["effect"];
        if (effect.Origins.Length != data.CastFrames.Count + 1)
        {
            Console.WriteLine($"skill {data.SkillId} effect has {effect.Origins.Length} frames for {data.CastFrames.Count} pictures: the blank lead-in is not the only difference");
            return false;
        }
        effect.Delays[1] += effect.Delays[0];
        effect.Origins = effect.Origins[1..];
        effect.Delays = effect.Delays[1..];
        return true;
    }
}
