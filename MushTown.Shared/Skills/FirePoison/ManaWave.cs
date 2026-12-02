using MushTown.Shared;

namespace MushTown.Skills;

// ManaWave (200.img 2001011).
// Export: a 1st job skill (200.img): its json and icons are exported by the generic path (assets/skill/wz/<id>.json and icons; the numbers come from the WZ `common` formulas).
// Export:
//   Mana Wave's slow fall art was added (assets/skill/wz/2001011.json child 2001012: Art special0..2 and specialAffected0..2
//   with their frames under assets/skill/wz/2001012/).
//   Mana Wave (no damage line, no hit node, an effect of 8 pictures) also gets its cast effect (effect/): the WZ effect list
//   starts with a blank 1x1 frame of 120 ms (no origin, no picture in the canvas); it is left out, so the effect starts at once
//   (CastFrames, Art.Origins and Art.Delays keep the same count). Its child 2001012 (the slow fall) gets the art of its special and specialAffected (its ExportSpec: the child 2001012 with ListGroupPart special and specialAffected).
// Shot:
//   --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>] poses a Fire/Poison character (--job 210) at that stand and plays Mana
//   Wave for real (the Client's own check, the MP, the effect, the air state, the mover steps at 60 a second) and shows it
//   <ms> after the move starts (default 250 for boost and air, 1000 for float, 240 for release and timeout): boost presses Up
//   and Jump together on the ground (it shoots up) and shows the WZ manaWave pose; air jumps first and presses Up and Jump together
//   in the air 100 ms later (the boost in the air); float boosts to the top (667 ms), lets the keys go and presses Jump again (no
//   Up) and holds it (the slow fall, for the --hold ms: the fly pose, frame 0, with the bubble behind the character); release holds the
//   slow fall 600 ms, lets Jump go, and shows the end effect --hold ms later; timeout holds Jump through the 5 s limit and shows the
//   end effect --hold ms after the limit (pick a stand with free air above it: map 1010000 --at 100,155). It prints the feet height
//   and speed.
[Skill(WzSkillData.ManaWave, StatTables.FirePoisonMage, Page = 0, Slot = 2)]
public sealed class ManaWave : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().NoHit()
        .Child(WzSkillData.ManaWaveFloat, new ExportSpec()
            .LateListGroup("special", WzSkillData.FloatLists)
            .LateListGroup("specialAffected", WzSkillData.FloatLists));
}
