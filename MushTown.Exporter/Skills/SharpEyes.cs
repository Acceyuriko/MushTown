using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Decent Sharp Eyes: WZ writes its h line as a buff (Duration/Cooldown) and names #hpCon while the node has only hpRCon 0 (no HP cost); the skill is an always-on passive here, so the text is replaced with the passive one.
// See the skill's main file, MushTown.Shared/Skills/FirePoison/SharpEyes.cs. Its icon comes from the shared 8002 node through SavePassiveIcon (the icon _outlink): a passive has no cast effect, so nothing else is saved.
[ExportSkill(WzSkillData.SharpEyes)]
internal sealed class SharpEyes : SkillExporter
{
    public override string? EffectText => @"Critical Rate: +#x%, Critical Damage: +#y%\n#c[Passive Effect - All Stats: +#strX]#";
}
