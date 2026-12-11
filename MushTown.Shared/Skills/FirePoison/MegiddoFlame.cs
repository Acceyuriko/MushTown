using MushTown.Shared;

namespace MushTown.Skills;

// MegiddoFlame (212.img 2121052, a hyper skill: "Megiddo Flame", the 4th job page of the skill window (page IV, slot 20)).
// Export:
//   Megiddo Flame (2121052, page IV) was added (assets/skill/wz/2121052.json, its icons and its art under assets/skill/wz/2121052/: effect, effect0 (the cast layers), hit (the spark on a mob) and, from the
//   Etc.wz atom the skill points to (SecondAtom/atom/<dataIndex>, 35: SecondAtom.img/atom/35), the flame in flight (Art["ball"], the atom's parentAtom, 20 frames) and where it lands (Art["special"], its endEff, 8 frames).
//   The flame has no `ball` node in the skill: WZ gives the flames as SecondAtom atoms (the exporter class MushTown.Exporter/Skills/MegiddoFlame.cs): the three that have a pos (Vectors flame0..flame2, relative to the caster, the
//   art faces left) and the waits of the atoms (Info enableDelay 720, createDelay 480, expire 5000 of the three flames; splitCreateDelay 180 and splitEnableDelay 480 of the atom with no pos, the split flame), and the atom's search box (command type 20: Vectors atomLt / atomRb, -300,-300 .. 300,300). An old export makes the client stop at start
//   (no wz def for the page IV id, no ball art, no createDelay / expire / split delay in the info: T-20261201215022 added them): run `export`.
// Rules (the server side is MushTown.Server/Skills/FirePoison/MegiddoFlame.cs):
//   WZ gives the flames as four atoms: three above the caster (pos, create 480 ms, fly from 720 ms) and a fourth with no pos (create 180 ms, fly from 480 ms), and the skill says bulletCount 3 and "Blue Flames: 3":
//   the three with a pos are the flames, the fourth (no pos) is the flame a hit splits off (its delays are the split's: it comes up at the mob). Each flame flies to a target, hits it (WZ damage 380%, attackCount 4 hits,
//   one mob), and puts the DoT on it (700% every 1 s for 30 s). A hit splits: it makes v2 (1) more flames from the mob it hit, at most x (11) flames in all, the three first ones included.
//   Search (T-20261202235512): a flame comes up at its place (the three at their WZ places above the caster, a split on the mob it came from) whether or not a mob is near, and waits there; from its ready time on (enableDelay
//   720 ms, a split's 480 ms) it looks every world tick for mobs in the atom's search box round ITS OWN place (WZ command type 20: Vectors atomLt / atomRb, -300..300 on both axes). With a mob in the box it goes: the bosses
//   first and the one with the most HP first (WZ findBossFirst, the text: "starting with the boss with the highest HP"), then the mobs the cast has hit the least, the nearest first (未核实: WZ gives no rule for the mobs that are not
//   bosses). With none it stands where it is (the same drawing as in flight, still), looks again at the next tick, and is gone when the atoms of the cast expire (WZ createDelay 480 + expire 5000 = 5.48 s from the cast). A flame
//   after the first on the same mob takes u (55) percent off its final damage (WZ says "Final Damage" here: the independent final damage bucket, ResolveWz FinalPctOf; 未核实: the same cut for every later flame, not a growing one).
//   A flame flies a Bezier curve that follows its target and hits as long after it goes as the curve is long at MegiddoFlame.SpeedPxPerSec (the constants below; WZ has no number): about 0.5 s, the same as a DoT Punisher orb.
//   A flame that would hit after the atoms expire does not go (it keeps waiting). The cap x (11) is reached on one mob now (the flames are faster): 3 + 3 + 3 + 2 flames; the video's 3rd round came and the 4th never, which this
//   does not match any more (未核实: the video's flames were slower, 1250 ms, T-20261201215022; the user asked for the faster flight, T-20261202235512). The WZ expire of the split atom itself is not read (未核实).
//   WZ prop 20, y 80, v 180, u2 5000 (the same as the atom's expire), w 1410 and w2 900 are not read: 未核实. The skill's own lt/rb are not read either; the search box is atomLt/atomRb (未核实: whether that is the flame's own search range). The action is WZ HY212megiddoFlame (a script, ExportSpec.ActionScript()); MP 500 and the cooldown 50 s are WZ's.
//   Known limit: after the caster leaves the map (or disconnects) the standing flames already drawn on the other clients stay until their life ends (about 5 s). It is only a picture left over: the server has cancelled them and no damage comes.
// Shot:
//   --skill 2121052 --job 210 casts it at the posed mobs: --flyms 600 the cast, 1000 the three flames standing above the caster (in sight from 420 ms, they may go from 720 ms, the first tick after it), 1300 they are on their
//   curves, 1600 the first has hit and the numbers are up (a flame flies about 0.5 s: 1300 px a second along the curve), 2400 the split flames stand on the mobs they hit and, a little later, go on their curves; no flame is made
//   after the atoms expire (5.48 s from the cast).
//   Flames that wait with no mob in range, then a mob that comes in: --map 2000000 (one Mushmom, 17 500 HP, at x 1300) --standoff 1300 --facing right: --flyms 1500 the three flames stand in the air behind the caster and
//   nothing flies; --comein 1500 (a --shot option, MushTown.Client/Core/Program.cs: the mobs move under the middle of the flames) --flyms 1700 a flame is on its curve (at the left edge of the screen), 1900 the first hit, 2100 the
//   second hit (the Mushmom has 17 500 HP and dies).
[Skill(WzSkillData.MegiddoFlame, StatTables.FirePoisonMage, Page = 3, Slot = 20)]
public sealed class MegiddoFlame : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NoCooldownSkip;

    // The three flame starts (WZ SecondAtom pos) and the atom's search box come from the exporter class (Etc.wz), the wait before they fly too.
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().Ball().Layer("effect0", "effect0").RequireInfo("enableDelay", "createDelay", "expire", "splitCreateDelay", "splitEnableDelay").RequireVector("flame0", "flame1", "flame2", "atomLt", "atomRb");

    // The speed is DoT Punisher's: 1300 px a second along the curve, which makes a flame set off from the same starts as a DoT Punisher orb fly about as long (about 0.5 s on average; a test compares them), and it was 1250 ms
    // for every flame before (T-20261202235512, the user: "Megiddo's ball is slow, make it as fast as DoT Punisher's"). WZ has no number for it (the numbers of ForceAtomInfo 28 are DoT Punisher's, 40 to 45 px a tick of 30 ms
    // is 1300 to 1500 px a second).
    // The path is a cubic Bezier (BezierFlight, T-20261202212424): the start and the end of the flame each get a control arm that points up, turned by a random angle (up to 70 degrees either side) and 0.6 to 1.4 times
    // ArmPx long, from the flame's seed; the end is the place the target stands at now, so the flame follows a mob that walks and arrives on it. ArmPx 300 makes a flame rise about 200 to 250 px over a level target, like the
    // old circle (the video's flame rises about 240 px, over the top of the mob, and comes down on it). 未核实: the angle range, the arm lengths, the speed and the use of a Bezier are guesses (the video gives no numbers); the
    // real path is a physics chase of WZ command type 8 (firstImpact 100, secondImpact 20, speedLimit 68, speedRate 2) that this does not copy; WZ w 1410 and w2 900 may be times of it and are not read. The client finds the
    // target by the uid in the OrbEvent and keeps the offset of the aimed body centre from its feet that the event gave; a mob that is gone (dead) leaves the end where it was, and the flame arrives there (the server lands
    // no damage on a dead mob, see the server file).
    public const float SpeedPxPerSec = 1300f;
    public const float ArmPx = 300f;

    public override CurveFlight? CurveOf(WzSkillData wz) => new(int.Parse(wz.Info["splitEnableDelay"]) - int.Parse(wz.Info["splitCreateDelay"]), SpeedPxPerSec, ArmPx);
}
