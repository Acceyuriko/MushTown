using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// DoT Punisher: WZ gives the skill no art but its icons, so its orb is a stand-in, the blue flame of the Etc.wz atom Megiddo Flame uses (see MushTown.Shared/Skills/FirePoison/DotPunisher.cs).
[ExportSkill(WzSkillData.DotPunisher)]
internal sealed class DotPunisher : SkillExporter
{
    private const int OrbAtom = 35; // Etc SecondAtom.img/atom/35: the one Megiddo Flame's flames point to (its dataIndex)

    // The atom's layer parentAtom is the orb in flight (Art["ball"], BallFrames) and endEff is the burst where it lands (Art["special"], SpecialFrames).
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        var layer = ctx.BaseRoot.Find($"Etc/SecondAtom.img/atom/{OrbAtom}")?.Nodes["layer"];
        if (layer == null)
        {
            Console.WriteLine($"skill {data.SkillId} has no atom {OrbAtom} art");
            return false;
        }
        foreach (var (path, key, into) in new[] { ("parentAtom", "ball", data.BallFrames), ("endEff", "special", data.SpecialFrames) })
        {
            if (!Export.SaveLinkedList(ctx, layer.Nodes[path]!, data.SkillId, key, data)) return false;
            into.AddRange(data.Art[key].Frames);
        }
        return true;
    }
}
