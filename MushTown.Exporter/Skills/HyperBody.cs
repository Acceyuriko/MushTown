using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Decent Hyper Body: WZ writes its h line as a buff (Duration/Cooldown) and names #hpCon while the node has only hpRCon 0 (no HP cost); the skill is an always-on passive here, so the text is replaced with the passive one.
// See the skill's main file, MushTown.Shared/Skills/FirePoison/HyperBody.cs. Its icon comes from the shared 8003 node through SavePassiveIcon (the icon _outlink): a passive has no cast effect, so nothing else is saved.
[ExportSkill(WzSkillData.HyperBody)]
internal sealed class HyperBody : SkillExporter
{
    public override string? EffectText => @"Max HP: +#x%, Max MP: +#y%\n#c[Passive Effect - All Stats: +#strX]#";
}
