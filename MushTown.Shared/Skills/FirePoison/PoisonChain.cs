using MushTown.Shared;

namespace MushTown.Skills;

// PoisonChain (40002.img 400021101, a V skill: "Poison Chain", the V page of the skill window (page V, slot 3), T-20261201161936, the first half; the spread and the crystal are the next ticket). A V skill stands at the level of its V Matrix node.
// The server side is MushTown.Server/Skills/FirePoison/PoisonChain.cs (its rules, with every number and what is 未核实); the research is .dsh/research/poison-chain-visual.md.
// Export (the user must run `export` again: the art and the children's art are new; an old export makes the client stop at start):
//   assets/skill/wz/400021101.json and its art under assets/skill/wz/400021101/: the common numbers, the String text, the action 5thPoisonChain (read as a script, WzSkillData.ActionScripts: alert 2, 1, 0, then swingP1; the attack
//   frame is at 360 ms), effect (the cast art on the caster, 10 pictures; WZ effect/0 is a 360 ms blank wind-up with no picture, MushTown.Exporter/Skills/PoisonChain.cs adds its time to the first picture), effect0 (the back layer, 16 frames,
//   plays with effect) and hit (the spark on each mob the cast hits, 8 frames; WZ randomHitOrigin 25 is not used). The WZ node effectFlash (a white or black screen flash for the caster only) is not exported.
//   Child 400021102 (the poison on a mob; Children): its numbers (time 20, y 1800 = the ms between two explosions, x 3 and range 330 = the spread, u 9, subTime, v, z, q...), mob0..mob9 (the mark over a mob's head: the art
//   says x1 to x10; the layers use mob0..mob4) and effect (8 frames: the crystal or the spread, not used yet, kept for the next ticket). Child 400021103 (one explosion): mobCount 1, attackCount 5, damage 150+6*x (q),
//   u 30+x (s), and hit0 (8 frames: the first explosion of a mob, a small blue ring), hit1 (9 frames, bigger and brighter, a white star: every later explosion and the additional one; the video), Info delayShowDamage0 90 and delayShowDamage1 60 (the video
//   shows the number 90 or 60 ms after the burst starts; not used here: the numbers come with the event).
// SecondAtom (what the WZ node is, and how the project does it):
//   WZ writes `SecondAtom { dataIndex 38, expire 5000 }` in child 400021102. It is not data of this skill's own: dataIndex is the number of a TEMPLATE of a flying or standing object in Etc.wz, SecondAtom.img/atom/38, and expire is how
//   long one made from it lives (ms). A template has layers (parentAtom: the object while it is there, 8 frames; startEff: it appears, 9; endEff and endEff2: it ends, 8 each) and fields (type 20, forward 0, overlay 2; Megiddo Flame's
//   atom 35 also has a command list with a search box). The skill's own node chooses the atom; the pictures and the box are in the template. The WZ text of this skill says what it is: with no enemy near, "a poison crystal for 5 sec" that
//   spreads to 1 enemy near it and goes, or goes by itself when the 5 s are over, so atom 38 is the CRYSTAL (s2 5 in the common numbers is the same 5 s). This ticket does not make it: the crystal is the spread (A4b).
//   How the project does an atom: the exporter class of the skill reads the template (MushTown.Exporter/Skills/MegiddoFlame.cs, with Export.SaveAtomLayers: the layers become Art["ball"], Art["special"] ... and the box Vectors atomLt, atomRb),
//   the server decides where it is and when it ends, the client draws the layers at the places the server told. Megiddo Flame is the one skill that uses it today. A4b adds the same kind of class for atom 38 (parentAtom for the crystal,
//   startEff when it comes up, endEff or endEff2 when it ends). ForceAtom (Effect.wz CharacterEff.img/forceAtom, DoT Punisher's orbs) is another system with its own table; do not mix them.
// Rules (the server file has them in full):
//   Cast: MP 1000, cooldown 25 s (generic). The generic box (WZ lt(-500,-300) rb(10,200) round the CASTER, mirrored by facing) judges at the attack frame: the 2 nearest mobs (mobCount 2) take 4 hits (attackCount) of damage
//   250+10*x %. Each of them that lives is poisoned for y (20) s. Every poisoned mob explodes on its own beat (child 400021102 y, 1800 ms; the first one 1800 ms after the cast began, that is 1300 ms after the poison landed; the video): the child's attackCount (5) hits of q (150+6*x) % plus s (30+x) % for each layer after the first.
//   A mob has 1 layer when poisoned and one more after each explosion, up to z (5): the mark over its head says x1 to x5. A mob explodes at most w (9) times, the cast at most u (17) times in all; then every mob that lives takes one
//   additional explosion and all the poison is gone at once. The one door a mob gets poisoned by is ChainPoison.Poison(mob): the cast and, in A4b, the spread (a search round a poisoned mob, not round the caster) both use it.
//   Poison Chain is a plain active skill: no trait (SkillTraits.None); the poison is no DoT of the mob's status list, so it is no layer of Elemental Drain (WZ: "Doesn't activate Elemental Drain").
// Shot (every command is `--shot <png|jpg> --map 450001010 --job 210 --skill 400021101 --sturdy --flyms <ms>`; the V node stands at level 1 in the demo; --sturdy gives the mobs 1000 times their HP and the cast no Ignite or Meteor chance, so the
//   poisoned mobs live to the end and nothing else burns; the times are the ones of logs/T-20261201161936/README.md): --flyms 600 the cast art and the 2 hit sparks with 4 numbers on each mob, --flyms 1300 the mark x1 over each poisoned mob,
//   --flyms 2000 the first explosion (1800 ms after the cast began, then 200 ms of its art: hit0) on both mobs, --flyms 5200 the mark x3 (explosions at 1800, 3600: 3 layers until 5400; the numbers of the second one are gone by 5200), --flyms 8800 the mark x5 (the fifth layer from 7200 ms),
//   --flyms 16400 the additional explosion (hit1, the bright burst) after the 17th explosion (9 x 1800 = 16200 ms) with the poison gone.
// 未核实 (the developer's readings; WZ gives no text for them; the video, .dsh/research/poison-chain-visual.md, settles the beat, the marks and the art):
//   - the layers: 1 at the landing and one more after each explosion, up to 5, and the explosion's damage = q + s * (layers - 1) (the video shows the mark x1, x2, x3, x4, x5 at the explosion beat and the numbers growing until the fifth;
//     "layers - 1" against "layers" is a one-step reading of the WZ text "increases s% points each in proportion to the accumulated poison").
//   - when the first explosion comes: WZ gives only y 1800 (the ms between two explosions). The video (.dsh/research/poison-chain-visual.md): the cast ring starts at 583.77 s, the numbers of the landing show at about 584.24 s, the first burst starts at
//     about 585.52 s (frames 585.50 to 585.55) and the second at about 587.33 s: 1.8 s apart, and the first is 1.75 to 1.8 s after the cast began (about 1.3 s after the landing). So the beat is counted from the cast, the first explosion at 1800 ms of it
//     (1300 ms after the landing at 500 ms), not 1800 ms after the landing. The same video shows the mark x1 at about 584.95 s, 0.7 s after the landing; here it shows at the landing. The 17th explosion (the cast total) starts the additional
//     explosion; WZ does not say who takes it (here every mob that lives, each once, with hit1). The spread of A4b may start a mob's beat from its own landing: the video of the spread was not looked at.
//   - a mob that reaches its own 9 explosions keeps its poison (and its mark) to the end of the 20 s; the video shows the mark staying. The text "if the available explosions are used up, all poison is removed" is read as the cast total (17).
//   - the explosion's hits are tagged with the child id (no spark of the parent's): they roll Meteor Shower's passive like any WZ hit and take part in the other hit listeners (Ignite needs fire: no). The cast rolls them too.
//   - a mob that dies loses its poison with no spread (A4b); the poison of a mob that is hit by another caster's Poison Chain is its own state (two casts are two ChainPoison objects with their own budgets).
//   - the mark is kept for each mob, not for each caster (MobArt.ChainLayers; the event has no caster): when two casters poison the same mob the marks overwrite each other, and the layers 0 of one cast's end takes the other's mark away (the server
//     keeps the two casts apart, with their own layers and budgets). The video has one caster.
//   - the WZ text (Desc) says the explosion also hurts the enemies near the poisoned one; child 400021103 has mobCount 1 and the video shows the number only on the mob that explodes, so the explosion hits that one mob. What it does to the near
//     ones is for A4b to look up.
//   - not read in this ticket (A4b uses them): the parent's v (5), and the other fields of child 400021102: w 5, z 480, q 90, v 43, v2 350, w2 3, subTime 540, bulletCount 1, s 1 (beside x 3 and range 330, the spread, and SecondAtom).
//   - the video shows the two mobs of one cast exploding about 0.2 s apart; here they explode in the same tick (not done).
//   - the mark art plays mob<layers - 1>; the art has up to x10 (what shows x6 to x10 is not in WZ for this skill: likely the hyper or the boost nodes of A5/B5); a client that enters the map while a poison is on shows no mark until the next explosion of that mob (at most 1800 ms later; a mob that has made its 9 explosions has no more event, so a client that enters between its ninth explosion and the end of its
//     poison, up to 4.3 s, sees no mark in the whole poison), and the first burst it sees is always hit0 (it has no earlier layer count), even when that is the fifth explosion.
[Skill(WzSkillData.PoisonChain, StatTables.FirePoisonMage, Page = 4, Slot = 3)]
public sealed class PoisonChain : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().Layer("effect0", "effect0")
        .Child(WzSkillData.PoisonChainMark, new ExportSpec().LateListGroup("mob", 10).Layer("effect", "effect"))
        .Child(WzSkillData.PoisonChainBlast, new ExportSpec().LateList("hit/0", "hit0").LateList("hit/1", "hit1").LateInfo("hit/0/delayShowDamage", "delayShowDamage0").LateInfo("hit/1/delayShowDamage", "delayShowDamage1"));
}
