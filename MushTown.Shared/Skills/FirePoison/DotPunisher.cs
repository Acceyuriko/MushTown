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
//   The orbs all come up in the same frame, 360 ms after the cast (the end of the alert step), at random places of the box lt2..rb2 above the caster (未核实: the developer's reading of lt2/rb2). The box only says where they
//   come up: they come up with no mob in it too, and the count (x, y, z above) does not look at mobs round them. Each plays preEff where it is for startDelay (720 ms): ready at 1080 ms after the cast.
//   Search (T-20261202235512): from its ready time on, each orb looks, every world tick, at the mobs round ITS OWN place: the mobs whose body centre is within WZ range (650) of the orb (WZ common range is the one number read; the
//   vectors lt3/rb3 are not read: 未核实 whether they are a search box instead of a radius, or the caster's; the developer reads range as a radius round the orb). With a mob in range it goes (the pick above: boss first, else the
//   fewest given, nearest first): startEff plays at the place it goes from and parentAtom is the ball in flight. With none it stands where it is, looks again at the next tick, goes when a mob comes into range, and is gone at the
//   end of its life (no burst). A mob that is far from an orb never gets that orb, so with few mobs some orbs of a cast go and some wait.
//   The flight (MushTown.Shared/Sim/AtomFlight.cs, a pure function of the motion numbers, the two places and a seed): the orb starts at a speed of first impact px a tick (40..45) towards a random angle (0..360), every tick the
//   pull of second impact (3..5 px a tick) speeds it up towards the target and the sideways part of its speed fades, so the path is a different curve for each orb, slow first and fast at the end, and ends on the target. The cast sends ONE
//   OrbSpawnEvent for the orbs that come up (id, place, ready time, life); an orb that goes is told with an OrbEvent of one orb (start, target, seed, delay 0, target uid, the id it came up with): the client takes the parked orb with
//   that id and flies it the AtomFlight path of the seed (the network has no curve). The server lands the damage AtomFlight.LandMs after the launch (one world tick later, the tick that steps it).
//   A client that has no parked orb of that id (an orb that went on from a dead mob's place) makes a new one at the start place.
//   Level 0 (the node was never raised) cannot be cast (SkillCost.Pay refuses it; the skill is not on the page either, JobSkills.Listed).
//   Known limit: after the caster leaves the map (or disconnects) the standing orbs already drawn on the other clients stay until their life ends (20 s). It is only a picture left over: the server has cancelled them and no damage comes.
// Shot:
//   --skill 400021001 --job 210 --map 450001010 casts it at the posed mobs at the node's free level (1): --flyms 300 the orbs have not come up, 500 they are coming up (preEff, the first frames), 1000 preEff is at its end,
//   1100 they have gone (startEff at the places; the world ticks every 100 ms, so an orb goes at the first tick after 1080 ms), 1250 the orbs are on their curves, 1500 they are landing (endEff), 2200 the numbers and the DoT.
//   Orbs that wait with no mob in range, then a mob that comes in: --map 2000000 has one mob (a Mushmom, 17 500 HP, at x 1300). --standoff 1300 --facing right puts the caster 1300 px to the left of it, out of range of every orb (they
//   come up to 500 px round the caster, the range is 650): --flyms 1500 the orbs stand in the air and nothing flies (the Mushmom is off the screen on the right). --comein <ms> (a --shot option, MushTown.Client/Core/Program.cs)
//   moves every mob, ms after the cast, under the middle of the orbs: --comein 1500 --flyms 1700 the orbs in range have gone (startEff) and the first has hit, 2000 and 2600 more hits and numbers (the Mushmom dies to three hits). The
//   orbs a long way out stay where they are.
// 未核实 (the art, the timing):
//   - The frame times: all 90 ms in WZ (preEff 8 frames = 720 ms, endEff 6 frames = 540 ms); startEff has 7 frames; parentAtom loops by its own delays. endEff2 was not looked at.
//   - The size of the burst (about 180 px) and the position of preEff on the orb (its WZ origin on the orb's place) were read off the pictures, not measured on the video frame by frame.
//   - The tick length: the WZ speeds are px a tick and WZ has no tick time. AtomFlight.TickMs = 30 ms is a guess (40 px a tick is then about 1300 px a second; the video's first orbs cover 400 to 500 px in 0.15 to 0.2 s).
//   - The shape of the speed-up: WZ says only "first impact" and "second impact". Here second impact is a pull towards the target added to the speed every tick, and the sideways part of the speed keeps AtomFlight.SideKeep (0.7)
//     of itself each tick (a plain pull would circle the target and never hit it). Another shape (a speed that rises with the distance, or a curve like a bezier) may look closer to the video: the video cannot tell.
//   - Which of the two sets of motion numbers (ForceAtomInfo 28 or CharacterEff info) is the real one is not known (ForceAtomInfo is used).
//   - The second batch of the video (6 to 8 orbs that fly 0.3 to 0.7 s later than the rest and drift towards the boss): the search rule above (an orb goes only when a mob is in its own range, so an orb with no mob in range
//     at its ready time goes later) is the developer's best reading of it, with medium to low confidence; nothing in WZ or in the video proves it. See logs/T-20261202235512/README.md.
//   - The look of an orb that waits (parked): WZ has no art for it. The orb is drawn as parentAtom (the ball in flight) standing still, with no startEff until it goes.
//   - An orb whose mob died on the way looks for another mob in range of where the dead one stood and goes at once (no preEff, startEff plays at that place); with none it stands there (as a parked orb) until a mob comes
//     or its life ends: the video does not show it.
[Skill(WzSkillData.DotPunisher, StatTables.FirePoisonMage, Page = 4, Slot = 0)]
public sealed class DotPunisher : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Ball().Require("pre", "ball", "start", "special").RequireInfo("firstImpactMin", "firstImpactMax", "secondImpactMin", "secondImpactMax", "angleMin", "angleMax", "startDelayMin");
}
