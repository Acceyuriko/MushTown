using MushTown.Shared;

namespace MushTown.Skills;

// Rope Lift (Skill/40000.img 400001000, a V skill: the common node 10000000 every job has, the V page of the skill window (page V, slot 17)). A V skill
// stands at the level of its V Matrix node (0 to 30; WzSkillData.LevelIn); it is listed on page V only while the node has a level (JobSkills.Listed).
// An active that fires a hook to a platform above the caster and rises to it; the skill key again while it rises cancels. It has no damage line and no
// mpCon; its cooldown is WZ cooltime 3 s. The node's own all-stat passive (strX/dexX/intX/lukX = x) is read by VMatrixData.NodePassives; this file is the
// skill body and adds no stat of its own (a second read would count it twice).
// Rules (SkillTraits.RopeLift, MushTownGame.CastRopeLift, RopeLiftRules):
//   On the ground or in the air the cast finds the nearest platform above the caster at the caster's x within WZ x px (700); the feet rise straight up to
//   it and land there. No platform above within reach: a notice, no MP (there is none), no cooldown. The key is press-only (the cast loop treats RopeLift
//   like a toggle, InputController.SkillCasts): the key again while the feet rise cancels (they fall). The rise is not a physical boost: the feet are
//   stepped up over RopeLiftRules.LiftMs (a hand-tuned speed; WZ speed 40 has no unit, 未核实). The pose while rising is the climb pose ("rope"). A hit,
//   death, a map change and the cash shop cancel it (the Teleport / Ifrit rules). The server relays the cast and reads the moving State of each frame: the
//   others see the hook and the rise (net).
// Export:
//   Rope Lift (400001000, page V) has no damage line and no mpCon, so the spec says Kind(KindActive) (the exporter would read it as a passive). It has a
//   cast effect (effect/0..6, WZ frames of 90 ms) and a ball node, but the ball is grouped lists (not the flat ball of a thrown skill) and is not drawn
//   (ExportSpec.NoFlightBall): the effect is the whole picture. Its action node (DKropeConnect0..2) is the WZ connect pose (alert frame 2); the body
//   action is not played, so the exporter reads no AttackDelayMs for it (WZ has no attack frame there). Run `export` after pulling this: the page V id
//   has no json otherwise and GameAssets.cs refuses to start.
// Shot:
//   --rope --at <x>[,<y>] [--flyms <ms>] poses a Fire/Poison character (--job 210, --clevel 1 so the node has a level) standing at feet x on the ground
//   nearest below y, casts Rope Lift for real (the landing rules, the cooldown, the effect) and runs the world --flyms ms (default 250); it prints the
//   start and the landing height. On map 1010000 --at 600,215 rises to the platform at y -85 (300 px up), and --at -520,215 has ground but no
//   platform above (the notice, no rise).
//   The skill window page V and the V Matrix node tip (the 2026-12-02 rule: both show the current level). --skilltab 5 is page V (tab V), --clevel 1 a
//   node level, --hover the cell; skillscroll puts page V at its end, so Rope Lift (slot 17) is the last cell of the right column at (546,443):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201165439/rope_skill_pageV.jpg --screen skillscroll --skilltab 5 --job 210 --clevel 1 --hover 546,443
//   The V Matrix node tip: the window is at 430,24 and the Rope Lift common node (the 9th common node: row 1, column 2 of the 6-column grid) is at
//   (644,526). --screen vmatrix with --clevel 1 puts every common node at 1 (vmatrixtip stages the DoT Punisher node and refuses --clevel):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201165439/rope_matrix_tip.jpg --screen vmatrix --clevel 1 --hover 644,526
[Skill(WzSkillData.RopeLift, StatTables.FirePoisonMage, Page = 4, Slot = 17)]
public sealed class RopeLift : SkillDef
{
    public override SkillTraits Traits => SkillTraits.RopeLift;

    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().Kind(WzSkillData.KindActive).NoHit().NoFlightBall();
}
