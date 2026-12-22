using MushTown.Shared;

namespace MushTown.Skills;

// FlameHaze (212.img 2121011).
// Export:
//   Flame Haze (2121011, skill window page IV) was added (assets/skill/wz/2121011.json, its icons and its art under
//   assets/skill/wz/2121011/: effect, hit, ball (the flying fireball) and special0..special3 (the four fire-burst groups on the mob); its mob
//   icon is empty and not drawn). The ball flies to the target and the hit judges on arrival. An old export makes the client stop at start
//   (no wz def for the page IV id, or no ball / special art): run `export`.
//   Its action flameHaze is read as a script (ExportSpec.ActionScript(): swingO2 0 for 90, 90, 90 and 270 ms, then stabO2 1 for 120 ms; 660 ms, attack frame at 540 ms): an old json has no Script and the client stops at its start, so run `export`.
//   Flame Haze (212.img, page IV) is a single-target fire skill (no lt/rb box, no mobCount): a ball is thrown at the nearest mob ahead within its range and
//   the 15-segment hit judges when it arrives. Its cast effect (20 pictures), its hit/0 (the spark on the one mob), its ball (16 frames) and the four
//   fire-burst groups of its special (special/0..3, 16 frames of 90 ms each, kept as Art["special0"]..Art["special3"] with their png paths) are saved; its mob
//   icon is empty (1x1, origin 0,0) and not drawn. Re-run `export` after pulling this: an old export has no ball / special art and GameAssets.cs refuses it.
//   Hand-written exception (ExportSpec.NoMob): the WZ mob node of Flame Haze has a picture, but it is 1x1 with origin 0,0, so there is no DoT head icon in the data to keep (the other
//   DoT skills have a real loop). Flame Haze's DoT is not shown with a head icon at all. 未核实: whether the real client draws something else over the mob for this skill (the data has none).
// Shot:
//   Flame Haze (2121011, a single-target fire hit) throws a ball: the ball leaves at the action's attack frame (540 ms), flies to the one nearest mob ahead and
//   explodes there, so --flyms 1200 shows the 15 segment numbers on that mob (it also stuns and slows it and burns it 1 s later); --screen skill --skilltab 4 shows its page IV cell.
//   It also forms one Poison Mist (a zone of Poison Mist's own numbers) at the cast, where the ball is thrown to (the character's feet when no mob is ahead), standing from 540 ms (the first server tick after it, 600 ms at the latest), before the body action ends (660 ms; a faster attack speed shortens the action and the mist starts sooner, see MushTown.Server/Skills/FirePoison/FlameHaze.cs): --flyms 1700 shows the mist standing up.
//   --frame 0..4 shows the five steps of the body action.
//   Flame Haze (2121011, with --flyms) shows the ball, then on the mob its special (FlameHazeFx): the first fire burst 1.2 s after the hit, then two every
//   1.38 s up to 10 s, each a random one of the four WZ styles at a random spot on the body; --flyms 2600..4500 shows several bursts at once.
[Skill(WzSkillData.FlameHaze, StatTables.FirePoisonMage, Page = 3, Slot = 6)]
public sealed class FlameHaze : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().NoMob().SpecialGroup(WzSkillData.FlameHazeGroups);
}
