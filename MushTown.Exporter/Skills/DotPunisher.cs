using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// DoT Punisher: WZ gives the skill no art but its icons, so its orb is the art of ForceAtom 28 of Effect.wz (see MushTown.Shared/Skills/FirePoison/DotPunisher.cs).
[ExportSkill(WzSkillData.DotPunisher)]
internal sealed class DotPunisher : SkillExporter
{
    private const int ForceAtom = 28; // Effect CharacterEff.img/forceAtom/28 (the art) and Etc ForceAtomInfo.img/28 (the motion numbers): matched to the skill by its pictures, WZ does not name it

    // The four layers of atom 1 (its children): preEff (Art["pre"], the orb coming up), parentAtom (Art["ball"], BallFrames, the orb in flight), startEff (Art["start"], the flash where it sets off) and endEff (Art["special"], SpecialFrames,
    // the burst where it lands). The motion numbers of ForceAtomInfo 28 (firstImpactMin.. startDelayMax, 8 of them) are Info under their own names.
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        var layer = ctx.BaseRoot.Find($"Effect/CharacterEff.img/forceAtom/{ForceAtom}/atom/1"); // the four layers are its children (SecondAtom's are under a layer node)
        var motion = ctx.BaseRoot.Find($"Etc/ForceAtomInfo.img/{ForceAtom}");
        if (layer == null || motion == null)
        {
            Console.WriteLine($"skill {data.SkillId} has no force atom {ForceAtom} art or motion");
            return false;
        }
        foreach (var number in motion.Nodes) data.Info[number.Text] = Export.Text(number);
        return Export.SaveAtomLayers(ctx, layer, data, ("preEff", "pre"), ("parentAtom", "ball"), ("startEff", "start"), ("endEff", "special"));
    }
}
