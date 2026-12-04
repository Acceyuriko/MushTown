using MushTown.Shared;

namespace MushTown.Exporter.Skills;

// Decent Sharp Eyes: its art is not under its own WZ node but the old Sharp Eyes node (Skill/_Canvas/000.img/skill/0008002), and its WZ h names #hpCon while the node has only hpRCon 0 (no HP cost). See the skill's
// main file, MushTown.Shared/Skills/FirePoison/SharpEyes.cs.
[ExportSkill(WzSkillData.SharpEyes)]
internal sealed class SharpEyes : SkillExporter
{
    // The WZ h line with the broken "HP Cost: #hpCon" part dropped (the skill costs no HP: the node has no hpCon, only hpRCon 0).
    public override string? EffectText => @"Duration: #time sec, Critical Rate: +#x%, Critical Damage: +#y%\nCooldown: #cooltime sec\n#c[Passive Effect - All Stats: +#strX]#";

    // The cast effect from the shared 8002 node (the own-canvas path is skipped: the spec says CastNever).
    public override bool ExportExtra(ExportContext ctx, WzSkillData data) => Export.SaveSharedEffect(ctx, data);
}
