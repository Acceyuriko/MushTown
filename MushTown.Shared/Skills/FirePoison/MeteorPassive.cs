using MushTown.Shared;

namespace MushTown.Skills;

// MeteorPassive (212.img 2120013).
// Export:
//   Meteor Shower's passive (2120013, page IV after the active) was added (assets/skill/wz/2120013.json and its icons; Art drop0..drop5 are the six falls of its meteor,
//   and every frame points to a png of the active's tile art, so it has no pngs of its own; Info delayShowDamage0..5 is the ms from the start of a fall to its hit).
//   An old export makes the client stop at start (no wz def for the page IV id, or no meteor falls: Menu.cs refuses it): run `export`.
//   Meteor Shower's passive (212.img 2120013, page IV after the active) has no cast art: its hit/0..5 are the six falls of the meteor that lands on a mob it rolled. Each frame is an _outlink to a picture
//   of the active's tile frames (already saved under 2121007/tile<i>/), so the exporter keeps no pngs of its own: Art["drop0"]..Art["drop5"] list those pngs with the frames' own origins and delays, and
//   Info["delayShowDamage0".."5"] keeps the ms from the start of the fall to the damage. Its text is the active's passive line with the numbers of this node (its own String h is a copy of an active's).
//   Re-run `export` after pulling this: an old export has no 2120013 json and Menu.cs refuses the page IV id.
// Shot:
//   --meteor (with --skill, another skill than Meteor Shower, and --job 210) gives the demo Meteor Shower's passive chance 100% for the cast: every mob the skill hits takes one meteor (WZ hit/0..5, a random
//   fall) that lands on its feet; --flyms <ms> runs the world: the fall starts at the cast and the passive's one hit comes 840..1020 ms later (--flyms 1100 shows the landing and its number).
[Skill(WzSkillData.MeteorPassive, StatTables.FirePoisonMage, Page = 3, Slot = 9)]
public sealed class MeteorPassive : SkillDef { }
