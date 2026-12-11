using MushTown.Shared;

namespace MushTown.Skills;

// TeleportMastery (211.img 2111007).
// Export:
//   Ignite (2101010, skill window page II) and Teleport Mastery (2111007, page III) were added (assets/skill/wz/2101010.json and 2111007.json, their icons and
//   their art: Ignite has tile0..tile2 (the three flame loops of its fire wall, WZ node 2100010) and hit under assets/skill/wz/2101010/; Teleport Mastery has
//   effect, effect0, hit and mob under assets/skill/wz/2111007/). An old export makes the client stop at start (no wz def for the page II / III ids, or no wall
//   or stun art: GameAssets.cs refuses it): run `export`.
//   Teleport Mastery (211.img, a passive that strikes at the Teleport landing) keeps effect, effect0 (a back layer, played like Elemental Adaptation's), hit and its mob node
//   (Art["mob"]: it has a dot; the loop that shows over a mob that is stunned or has its DoT); it has no action of its own to pose (its WZ action alert2 has no attack frame, so AttackDelayMs stays 0).
[Skill(WzSkillData.TeleportMastery, StatTables.FirePoisonMage, Page = 2, Slot = 8)]
public sealed class TeleportMastery : SkillDef
{
    public override SkillTraits Traits => SkillTraits.JudgedLikeActive;

    public override ExportSpec Export { get; } = new ExportSpec().NoAttackDelay().Layer("effect0", "effect0").Require("mob");
}
