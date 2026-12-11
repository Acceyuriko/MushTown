using MushTown.Shared;

namespace MushTown.Skills;

// Erda Nova (Skill/40000.img 400001008, a V skill: the common node 10000008 every job has, the V page of the skill window (page V, slot 13)).
// A V skill stands at the level of its V Matrix node (0 to 30; WzSkillData.LevelIn).
// Export:
//   Erda Nova (400001008, page V) is a damage skill: the default spec keeps its cast effect (effect) and hit spark (hit/0), and the exporter
//   reads its action 5thEldaNova into Script as requested by ExportSpec.ActionScript() (the action already exists in
//   Character/00002000.img, 3 frames). WZ has no mpCon (the cast costs HP: hpCon), so the exporter would read it as a passive: the spec says
//   Kind(KindActive). Run `export` (the full run) after pulling this: the page V id has no json otherwise and GameAssets.cs refuses to start.
//   The hit node has 5 groups (0..4) and randomHit=1; the exporter keeps only hit/0 (the generic rule), so which group each
//   hit draws is 未核实.
//   The mob node (the bind marker) is 4 groups (0..3) of the same blue ground-ring art at four sizes (120/152/224/272 px wide), each a
//   loop of 14 frames + pos 1 + repeat 7; WZ gives its frames no delay, so the spec gives 90 ms (Poison Mist's mob icon has 90). The
//   exporter keeps group 0 as Art["mob"] (all our mobs' first stand frame is at most 119 px wide, so the smallest ring covers them);
//   which size the original picks, and the pos/repeat meaning, are 未核实. The client draws it at the bound mob's feet.
//   WZ info2/ignoreImmune and info2/ignoreCounter are only recorded in this note: this game's mobs have neither attack immunity
//   nor attack reflection, so they have no effect (未核实).
// Rules (MushTown.Server/Skills/FirePoison/ErdaNova.cs):
//   The cast pays WZ hpCon (100) HP, starts the cooldown WZ cooltime (220-4*x s: 216 at level 1, 160 at 15, 100 at 30) and hits the lt(-350,-450)
//   rb(350,50) box for WZ damage 150+6*x (156/240/330%), 5 segments, at most 10 mobs: those are the generic box judge (no OnCast, no id branch).
//   Every mob the hits reach is bound for WZ time 10 s (the server file's Bind returns prop 100 and 10000 ms); a later segment refreshes it.
//   A bind is MobStatusKind.Bind, its own status (not a stun): the mob cannot move or touch, but Burning Magic does NOT count it (WZ text has no
//   bind). The Bind trait tells the client to lock the mob's hit1 frame 0 and draw this skill's mob art at its feet.
//   The text "Bind Duration increases by up to 100% based on damage inflicted" has no WZ field: not implemented, the bind is fixed 10 s (未核实).
// Shot:
//   --skill 400001008 --job 210 --clevel 30 --map 450001010 --sturdy --nofx --flyms 1200 casts it: --sturdy keeps the high-HP mobs alive,
//   and each bound mob freezes on hit1 frame 0 with the blue bind ring at its feet (--nofx hides the cast effect). The stun comparison is
//   Flame Haze (--skill 2121011, same flags, but --flyms 1400): after the 300 ms hit1 flinch the mobs stand on the smooth idle with the green
//   stun icon above and no ring (--nofx hides its mist zone), so the pose itself differs from the bind's spiky hit1.
//   The ring is anchored on the body's drawn box, not the hit1 origin (that origin sits at one side of the wider flinch art), so it stays under
//   the body. For the bind end use --flyms 11000: the 10 s bind runs out and the mobs stand on idle with no ring.
//   For the death, this complete command replaces the base command's --sturdy (--sturdy clears MeteorPassive.Prop at GameShot.cs:527, so
//   --meteor would never hit): --skill 400001008 --job 210 --clevel 30 --map 450001010 --nofx --weak --crit --meteor --flyms 1600.
//   At 1600 the meteor burst still covers the body; the die1 evidence shot uses the same flags with --flyms 2600, after the burst is gone:
//   the dead mob plays its die1 frames and has no ring, while the other bound mobs still show theirs.
[Skill(WzSkillData.ErdaNova, StatTables.FirePoisonMage, Page = 4, Slot = 13)]
public sealed class ErdaNova : SkillDef
{
    public override SkillTraits Traits => SkillTraits.Bind;

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().NoMob().DefaultDelay(90).LateList("mob/0", "mob").Kind(WzSkillData.KindActive);
}
