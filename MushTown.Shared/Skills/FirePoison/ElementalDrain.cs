using MushTown.Shared;

namespace MushTown.Skills;

// ElementalDrain (210.img 2100009).
// Export:
//   the Fire/Poison 2nd-job passives were added (assets/skill/wz/2100000, 2100006, 2100007, 2100009, 2100011 .json and their
//   icons; Agile Magic's attack speed is Common boosterActionSpeed). The skill window's page II shows them; an old export
//   makes the client stop at start (no exported wz def for the page II ids).
//   the WZ number icons of Elemental Drain and Elemental Adaptation are no longer exported (the client draws the layer count in
//   gold digits itself): the folders assets/skill/wz/2100009/num and assets/skill/wz/2111011/num are not used any more, delete them
//   by hand (the export does not remove old files); the json no longer has NumberFrames/NumberOrigins.
// Shot:
//   --drain <0..5> (with --job) stages that many Elemental Drain layers, so the buff-bar icon (with its count) and the stat
//   panel's damage-range and final-damage rows show that many layers.
[Skill(WzSkillData.ElementalDrain, StatTables.FirePoisonMage, Page = 1, Slot = 3)]
public sealed class ElementalDrain : SkillDef { }
