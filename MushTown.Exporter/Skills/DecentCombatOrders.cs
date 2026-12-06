using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Decent Combat Orders: WZ writes its h line with a #hpCon HP cost (the node has only hpRCon 0: there is no cost) and a #time duration; the skill is an always-on
// passive here, so the text is replaced with the passive one (its +1 all skills, its asrR passive; no HP cost, no duration, no cooldown).
// See the skill's main file, MushTown.Shared/Skills/FirePoison/DecentCombatOrders.cs.
[ExportSkill(WzSkillData.DecentCombatOrders)]
internal sealed class DecentCombatOrders : SkillExporter
{
    public override string? EffectText => @"All Skills: +1\n#c[Passive Effect - Abnormal Status Resistance: +#asrR]#";
}
