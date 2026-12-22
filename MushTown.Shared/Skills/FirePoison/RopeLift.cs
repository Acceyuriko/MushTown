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
//   like a toggle, InputController.SkillCasts): the key again while the feet rise cancels (they fall). The cast has two parts (RopeLiftRules.At, the user's
//   plan A of 2026-12-06): the hook flies from the hand up to the platform in HookMs (250 ms; the feet stay, pose alert 2) and the chain grows with it; then
//   the hook stays and the feet rise straight up over RopeLiftRules.LiftMs (750 px/s; the video of the original shows about 700, +-15%; WZ speed 40 has no
//   unit, 未核实), pose rope 0. 未核实：上升最后约 90 px，钩子自带的链会垂过手；原版这一段怎么画没核实。未核实：手的位置取脚上 30 px（RopeLiftRules.HandDy），没有依据；rope 0 姿势的手可能更高。On the landing the hook and chain are gone at once (no fade) and, with no Left or Right held, the body shows the third action (alert 0 for 150 ms) as a cast pose with no lock; a held Left or Right walks off at once. The rise is not a
//   physical boost: the feet are stepped. A hit, death, a map change and the cash shop cancel it (the Teleport / Ifrit rules; the hook and chain go with it).
//   Online: the cast message carries the target height (SkillCast pct, SkillFx Arg); the peer puts the hook and chain up from it (RopeFx) and sees the feet
//   rise from the States. A cancel is not told to the peers: their hook stays until the cast time is over (the chain follows the formula, not the peer's feet).
// Export:
//   Rope Lift (400001000, page V) has no damage line and no mpCon, so the spec says Kind(KindActive) (the exporter would read it as a passive). It has a
//   cast effect (effect/0..6, WZ frames of 90 ms) and a ball node: the ball is grouped lists (not the flat ball of a thrown skill), so the plain ball is
//   skipped (ExportSpec.NoFlightBall) and the three groups are kept as Art["ball0".."ball2"] (LateListGroup): ball0 the hook (4 frames 150/90/90/300 ms, its
//   WZ origin on the hook's place; below the origin it has 90 px of its own chain), ball1 one chain link (29x20) and ball2 three links (29x64, the bottom fades).
//   未核实: whether the three groups are one hook + two chain pieces or near/mid/far sets; they are used as the former. Its action node (DKropeConnect0..2)
//   is read as one script of three steps (ExportSpec.ActionScript(): alert 2 120 ms, rope 0 90 ms, alert 0 150 ms: the hook throw, the rise, the landing); the exporter reads no AttackDelayMs for it (WZ has no attack frame
//   there). An old json has only the first step and the client stops at its start (Validate). Run `export` after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start, and an old json has no ball art.
// Shot:
//   --rope --at <x>[,<y>] [--flyms <ms>] [--peer] poses a Fire/Poison character (--job 210, --clevel 1 so the node has a level) standing at feet x on the
//   ground nearest below y, casts Rope Lift for real (the landing rules, the cooldown, the effect) and runs the world --flyms ms (default 250); it prints
//   the start and the landing height. The first 150 ms after the landing show the landing pose (--flyms 700). On map 1010000 --at 600,215 rises to the platform at y -85 (300 px up), and --at -520,215 has ground but no
//   platform above (the notice, no rise). The cast is 650 ms there: --flyms 150 is the hook in the air (the chain already out), --flyms 450 the rise
//   (the hook on the platform, the chain from it to the hand, the feet halfway), --flyms 800 the landing (nothing left). --peer lets another player
//   (id 2) cast it instead: the same times, the hook and chain from the relayed cast message (ApplyFx) and the feet from his States, seen from the
//   character 150 px to his left.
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

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().NoAttackDelay().CastAlways().Kind(WzSkillData.KindActive).NoHit().NoFlightBall().LateListGroup("ball", 3);

    public override void Validate(WzSkillData wz)
    {
        if (wz.Script.Count != 3) throw new InvalidDataException($"skill {wz.SkillId} has no three-step action script: run `export`");
    }
}
