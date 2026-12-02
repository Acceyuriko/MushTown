using MushTown.Shared;

namespace MushTown.Skills;

// DotPunisher (40002.img 400021001, a V skill: "DoT Punisher", the V page of the skill window (page V, slot 0)). A V skill stands at the level of its V Matrix node (1 to 30; WzSkillData.LevelIn, Value(field, Build)).
// Export:
//   DoT Punisher (400021001, page V) was added (assets/skill/wz/400021001.json, its icons and its art under assets/skill/wz/400021001/: pre, ball, start and special). WZ gives the skill NO art but its icons: the effect/0
//   and hit/0 of the node are one blank pixel with no origin, and there is no atom, ball or summon node. The orb art is the ForceAtom 28 of Effect.wz, Effect/CharacterEff.img/forceAtom/28/atom/1, four layers: preEff
//   (Art["pre"]: the orb coming up, a ring, 8 frames of 90 ms), parentAtom (Art["ball"], BallFrames: the orb in flight, orange rings, 88x88, looping), startEff (Art["start"]: the flash where it sets off, a tall ring, a flame
//   streak that lies flat and white sparks, 7 frames) and endEff (Art["special"], SpecialFrames: the burst where it lands, 6 frames of 90 ms, about 180 px across). The wait before the orbs fly is Etc/ForceAtomInfo.img/28
//   startDelayMin (= startDelayMax, 720 ms), and the other seven motion numbers beside it. The exporter class MushTown.Exporter/Skills/DotPunisher.cs saves them (the layer function is Export.SaveAtomLayers, the one Megiddo Flame uses for its
//   SecondAtom layers). The correspondence skill -> forceAtom 28 was found by comparing the art with the video, WZ does not write it (对应关系靠美术比对推出，WZ 没有明写): the pictures, the 720 ms of preEff and of startDelay
//   and the 540 ms of endEff match the video, nothing in the skill node names ForceAtom 28. endEff2 (the same size, not frame-checked) and the CharacterEff info (35..50, 5..7) are not used; the flight reads ForceAtomInfo 28
//   (first impact 40..45, second 3..5, angle 0..360, WzSkillData.Motion). The skill has no cast effect and no hit spark (the spec says CastNever).
//   Its action 5thDotPunisher is read as a script (WzSkillData.ActionScripts): alert 360 ms, then swingT1 150 ms. The vectors lt2/rb2 and lt3/rb3 and the field range of WZ common are kept in the json (Vectors, Common).
//   An old export makes the client stop at start (no wz def for the page V ids, GameAssets.cs refuses it): run `export` (also for the three skills of the page V that follow).
// Rules (the server side is MushTown.Server/Skills/FirePoison/DotPunisher.cs):
//   A cast makes WZ x (15) flame orbs and one more for every WZ y (1) of the caster's DoT stacks on the mobs of the box lt..rb (up to WZ z, 25). Each orb picks a target, the boss with the most HP first, and hits it
//   for WZ damage % (400+15*x at level x) attackCount (5) times and puts the DoT on it (WZ dot 200+3*x % every 1 s for 8 s); from the second orb on one mob an orb does w (45) percent less final damage. The orbs live WZ
//   time (20) seconds. The cooldown is WZ cooltime (25 s), the MP WZ mpCon (500). The WZ element is none (no elemAttr), so its hits are no fire hits: Ignite's wall does not start from them (未核实: the text says flame).
//   The orbs all come up in the same frame, 360 ms after the cast (the end of the alert step), at random places of the box lt2..rb2 above the caster (未核实: the developer's reading of lt2/rb2); each plays preEff where it is
//   for startDelay (720 ms) and then goes, all together: startEff plays once at the place it goes from (not flipped, the streak stays flat), parentAtom is the ball in flight, endEff plays once where it lands.
//   The flight (MushTown.Shared/Sim/AtomFlight.cs, a pure function of the motion numbers, the two places and a seed): the orb starts at a speed of first impact px a tick (40..45) towards a random angle (0..360), every tick the
//   pull of second impact (3..5 px a tick) speeds it up towards the target and the sideways part of its speed fades, so the path is a different curve for each orb, slow first and fast at the end, and ends on the target. The cast sends ONE
//   OrbEvent for all its orbs (start, target, seed, delay); the server lands the damage at the delay + AtomFlight.LandMs of the orb, the client draws the path of the seed (the network has no curve).
//   WZ range (650), lt3/rb3 and processtype are not read: 未核实.
//   Level 0 (the node was never raised) cannot be cast (SkillCost.Pay refuses it; the skill is not on the page either, JobSkills.Listed).
// Shot:
//   --skill 400021001 --job 210 --map 450001010 casts it at the posed mobs at the node's free level (1): --flyms 300 the orbs have not come up, 500 they are coming up (preEff, the first frames), 1000 preEff is at its end,
//   1100 they have gone (startEff at the places), 1250 the orbs are on their curves, 1500 they are landing (endEff), 2200 the numbers and the DoT. The orbs go off 1080 ms after the cast (360 + startDelay).
// 未核实 (the art, the timing):
//   - The frame times: all 90 ms in WZ (preEff 8 frames = 720 ms, endEff 6 frames = 540 ms); startEff has 7 frames; parentAtom loops by its own delays. endEff2 was not looked at.
//   - The size of the burst (about 180 px) and the position of preEff on the orb (its WZ origin on the orb's place) were read off the pictures, not measured on the video frame by frame.
//   - The tick length: the WZ speeds are px a tick and WZ has no tick time. AtomFlight.TickMs = 30 ms is a guess (40 px a tick is then about 1300 px a second; the video's first orbs cover 400 to 500 px in 0.15 to 0.2 s).
//   - The shape of the speed-up: WZ says only "first impact" and "second impact". Here second impact is a pull towards the target added to the speed every tick, and the sideways part of the speed keeps AtomFlight.SideKeep (0.7)
//     of itself each tick (a plain pull would circle the target and never hit it). Another shape (a speed that rises with the distance, or a curve like a bezier) may look closer to the video: the video cannot tell.
//   - Which of the two sets of motion numbers (ForceAtomInfo 28 or CharacterEff info) is the real one is not known (ForceAtomInfo is used), nor the second batch that flies later in the video (not made: all orbs go together).
//   - An orb whose mob died on the way is sent on at once from where the mob stood (no preEff, startEff plays at that place): the video does not show it.
[Skill(WzSkillData.DotPunisher, StatTables.FirePoisonMage, Page = 4, Slot = 0)]
public sealed class DotPunisher : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Ball().Require("pre", "ball", "start", "special").RequireInfo("firstImpactMin", "firstImpactMax", "secondImpactMin", "secondImpactMax", "angleMin", "angleMax", "startDelayMin");
}
