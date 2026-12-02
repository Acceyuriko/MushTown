using MushTown.Shared;

namespace MushTown.Skills;

// Teleport (200.img 2001009).
// Export: a 1st job skill (200.img): its json and icons are exported by the generic path (assets/skill/wz/<id>.json and icons; the numbers come from the WZ `common` formulas).
// Export:
//   Teleport (no damage line) also gets its cast effect: WZ keeps four colors of it in effect/0..3 (0 blue, 1 orange,
//   2 violet, 3 yellow; which job wears which is unknown), the Fire/Poison one uses 0. It has no hit node and no
//   action node in this WZ, so it has no HitFrames and an empty Actions.
// Shot:
//   --teleport <left|right|up|down> --at <x>[,<y>] poses a Fire/Poison character (--job 210) standing at feet x <x> on the ground
//   at feet height <y> (default: the map's spawn height; the ground nearest below <y> is used), the direction key held,
//   casts Teleport that way for real (the landing rules, the MP, the effect) and shows the
//   landing (Teleport Mastery strikes there too: its hits, its stun and the head icon of the mobs in its box); --teleportpre is the same stage before the cast. --hold <ms> then keeps the key held that long (the character
//   walks on in that direction, as with a real key held), to show a wall stopping the walk; --flyms <ms> runs the world that long after the cast (the stun of Teleport Mastery stays 4 s). Walls, the map edge and the empty sky are posed with the
//   map and the x: map 1010000, --at -200,215 right goes over the 60 px cliff onto the plateau (a cast is stopped only by a wall
//   more than 75 px high), and the same stand with --teleportpre --hold 2000 walks into the cliff and stops at x -130; map 40000,
//   --at -200 left stops at the map edge (x -260); --at -77 up has no ground above, so the cast is refused (the character stays and keeps its MP).
//   --teleportfrom <rope|swing> (with --teleport) is the stage the cast starts from: rope hangs the character on the ladder or rope
//   nearest to --at (it must be on a rope: x within 10 px of it, height inside it); swing starts a weapon swing (the attack lock
//   is on) just before the cast. Teleport casts from both, and the landing is the usual one (the character is off the rope).
//   map 1010000: --teleport left --teleportfrom rope --at 432,100 lands on the floating platform at x 242.
[Skill(WzSkillData.Teleport, StatTables.FirePoisonMage, Page = 0, Slot = 1)]
public sealed class Teleport : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().Effect("effect/0").NoHit();
}
