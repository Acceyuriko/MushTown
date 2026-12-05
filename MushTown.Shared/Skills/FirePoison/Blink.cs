using MushTown.Shared;

namespace MushTown.Skills;

// Blink (Skill/40000.img 400001007, a V skill: the common node 10000007 every job has, the V page of the skill window (page V, slot 11)). A V skill stands at
// the level of its V Matrix node (0 to 30; WzSkillData.LevelIn). The node's own WZ common passives (padX/madX = x: attack and magic attack) are read by
// VMatrixData.NodePassives; this file is the skill body.
// Export:
//   Blink (400001007, page V) is an active skill (WZ info type 42 is not a mage buff type and WZ has no damage line and no mpCon, so the exporter would read
//   it as a passive: the spec says Kind(KindActive)). Its cast art is NOT under its own node: it is the effect of the child 400001052 (7 frames of 60 ms).
//   Blink's exporter class (MushTown.Exporter/Skills/Blink.cs) saves that art as this skill's effect and CastFrames, so both the local cast and a peer's
//   echo show it; the child keeps its numbers (time/v/w) in the json's Children. Run `export` (full run) after pulling this: the page V id has no json
//   otherwise and GameAssets.cs refuses to start.
// Rules (SkillTraits.Blink, MushTownGame.CastBlink, BlinkRules):
//   The cast pays WZ hpCon (100 flat HP: WZ says 100, not the wiki's percent) and starts the cooldown WZ cooltime (20 s). On the ground it teleports to a
//   random spot on any floor (BlinkRules.RandomLanding: on a foothold, not inside a wall, inside the map). In the air it does not teleport: it floats, up
//   to the child's WZ time (3000+400*d(x/6) ms: 3 s at level 1, 5 s at 30), slowing the fall (AirMovement.Float; the child's v=250 as the fall cap and
//   w=30 as its pull are the developer's reading, 未核实: WZ names no unit for them, and z=60 is not used). While floating the normal Left/Right air drift
//   moves the character slowly. Holding no direction key is not needed: using it in the air floats (the dvg text says so, 未核实 against the wiki line).
//   Once per airtime (AirMovement). The FloatUsed flag is shared with Mana Wave's slow fall: in one airtime one blocks the other (a known limit, not split now). The float pose is the plain air pose (WZ's child action alert2 is not a net action); it has no Mana Wave bubble.
// Shot:
//   --blink <ground|float> --at <x>[,<y>] [--flyms <ms>] poses a Fire/Poison character (--job 210) that casts Blink for real: ground shows the random
//   landing (the console prints it) and float jumps first, casts in the air and shows the floating pose --flyms ms in (default 1000). (See the ticket's list.)
[Skill(WzSkillData.Blink, StatTables.FirePoisonMage, Page = 4, Slot = 11)]
public sealed class Blink : SkillDef
{
    public override SkillTraits Traits => SkillTraits.Blink;

    // The float time at the node's level: the child's WZ time (3000+400*d(x/6) ms) in seconds (3 at level 1, 5 at 30).
    public static float FloatSeconds(WzSkillData child, int level) => (float)child.Value("time", level) / 1000f;

    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Kind(WzSkillData.KindActive)
        .Child(WzSkillData.BlinkFloat, new ExportSpec()).Require("effect");
}
