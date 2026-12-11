using MushTown.Shared;

namespace MushTown.Skills;

// Meditation (210.img 2101001).
// Export:
//   the Fire/Poison 2nd-job actives were added (assets/skill/wz/2101001.json Meditation and 2101004.json Flame Orb, their icons
//   and their art under assets/skill/wz/<id>/: effect, hit for Flame Orb, effect and affected for Meditation; the json has
//   AffectedFrames and Art["affected"]). An old export makes the client stop at start.
//   Meditation became a passive (assets/skill/wz/2101001.json: Kind passive, Effect "Magic ATT: +30", no effect or affected
//   art; the old json is a buff and the client stops at start). The buff bar frame art (ui/buff_frame_*.png) is no longer drawn.
//   The 2nd job actives (210.img): Flame Orb is a damage skill with no ball and no special: its effect (14 pictures, origins
//   walking from 172 to 583 along x) is the orb and its blast, and hit/0 is the spark on each mob. Meditation is a buff in WZ (info type 10),
//   but the user made it a passive: it is exported as a passive (no effect and no affected art), and its Effect line is "Magic ATT: +<indieMad>".
// Shot:
//   Meditation (2101001) is a passive: its magic attack is always on (--screen stat200 with --job 210 shows it in the stat window).
[Skill(WzSkillData.Meditation, StatTables.FirePoisonMage, Page = 1, Slot = 5)]
public sealed class Meditation : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().Kind(WzSkillData.KindPassive);
}
