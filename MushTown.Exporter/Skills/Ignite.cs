using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter.Skills;

// Ignite: its art is on its wall node (WzSkillData.IgniteWall, see MushTown.Shared/Skills/FirePoison/Ignite.cs).
[ExportSkill(WzSkillData.Ignite)]
internal sealed class Ignite : SkillExporter
{
    // The three flame loops tile/0..2 (Art["tile0"]..Art["tile2"]) and the spark on each mob hit (hit/0: HitFrames, Art["hit"]) of the wall node 2100010.
    // The pngs go under the skill's own folder (skill/wz/2101010/), so the client finds all of Ignite's art in one skill.
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        int id = data.SkillId, wall = WzSkillData.IgniteWall;
        var canvas = ctx.Skill.Find($@"_Canvas\{wall / 10000}.img\skill\{wall}");
        var meta = Export.WzSkillNode(ctx.BaseRoot, wall);
        if (canvas?.Nodes["tile"] == null || canvas.Nodes["hit"]?.Nodes["0"] == null)
        {
            Console.WriteLine($"skill {wall} has no tile or hit 0");
            return false;
        }
        for (int i = 0; i < WzSkillData.WallTiles; i++)
            if (!Export.SaveLayer(ctx, canvas, meta, data, $"tile/{i}", WzSkillData.GroundTile(i))) return false;
        data.Art["hit"] = Export.ReadWzArt(meta.Nodes["hit"]!.Nodes["0"]!);
        return Export.SaveSkillFrames(ctx, canvas.Nodes["hit"]!.Nodes["0"]!, $"skill/wz/{id}/hit", data.HitFrames, id);
    }
}
