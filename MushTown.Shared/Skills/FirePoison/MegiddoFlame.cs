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
//   one mob), and puts the DoT on it (700% every 1 s for 30 s). A hit splits: it makes v2 (1) more flames from the mob it hit, at most x (11) flames in all, the three first ones included. A flame searches the mobs round its
//   start (the first three the skill's lt/rb round the caster, a split the atom's box round the mob it came from), the bosses first and the one with the most HP first (WZ findBossFirst, the text: "starting with the boss
//   with the highest HP"), then the mobs the cast has hit the least, the nearest first (未核实: WZ gives no rule for the mobs that are not bosses). A flame after the first on the same mob takes u (55) percent off its final damage
//   (WZ says "Final Damage" here: the independent final damage bucket, ResolveWz FinalPctOf; 未核实: the same cut for every later flame, not a growing one). A flame goes once round a circle and hits MegiddoFlame.FlightMs after it moves (see the constants below; WZ has no number). WZ createDelay 480, enableDelay 720 and expire 5000 of the three flames and createDelay 180 and enableDelay 480 of the split atom (the atom with no pos) are read (Info) - the IDEAL time the ball of a round is back is 1.97 s, 3.70 s and 5.43 s (no server tick; the life check uses it: no flame is made whose ideal time is after the atoms expire, 5.48 s from the cast, 50 ms to spare for the 3rd round); the REAL balls are back at about 2.07, 3.83 and 5.63 s (a split flame is made in the tick where the damage before lands) and the damage at 2.1, 3.9 and 5.7 s on the ticks; the 11 cap x cannot be reached that way (9 flames on one mob); the WZ expire of the split atom itself is not read (未核实); the server file says more. WZ
//   prop 20, y 80, v 180, u2 5000 (the same as the atom's expire), w 1410 and w2 900 are not read: 未核实. The action is WZ HY212megiddoFlame (a script, WzSkillData.ActionScripts); MP 500 and the cooldown 50 s are WZ's.
// Shot:
//   --skill 2121052 --job 210 casts it at the posed mobs: --flyms 600 the cast, 1000 the three flames standing above the caster (in sight from 420 ms, they move from 720 ms), 1500 they are going round, 2100 they are back and hit
//   (the numbers), 2400 the three split flames stand on the mobs they hit (they move 480 ms after the hit), 3200 they go round, 3900 the second hits, 5800 the third hits; no flame is made after that (the atoms expire).
[Skill(WzSkillData.MegiddoFlame, StatTables.FirePoisonMage, Page = 3, Slot = 20)]
public sealed class MegiddoFlame : SkillDef
{
    // The three flame starts (WZ SecondAtom pos) and the atom's search box come from the exporter class (Etc.wz), the wait before they fly too.
    public override ExportSpec Export { get; } = new ExportSpec().Ball().Layer("effect0", "effect0").RequireInfo("enableDelay", "createDelay", "expire", "splitCreateDelay", "splitEnableDelay").RequireVector("flame0", "flame1", "flame2", "atomLt", "atomRb");

    // Measured from the video (T-20261201215022), WZ has no number for them: a flame goes once round a circle and hits 1250 ms after it set off (a flame set off at the cast hit about 1.95 s after the cast, a split
    // flame about 1.73 s after the hit that made it), and the circle is 120 px across its radius (a flame rises about 240 px, over the top of the mob, and comes down on it). 未核实: the real path is a physics
    // chase of WZ command type 8 (firstImpact 100, secondImpact 20, speedLimit 68, speedRate 2) that this does not copy; WZ w 1410 and w2 900 may be times of it and are not read.
    public const int FlightMs = 1250;
    public const float RadiusPx = 120f;

    // The flame is in sight for the time a split atom waits between coming up and flying (WZ createDelay 180, enableDelay 480: 300 ms); the flames of the cast (WZ create 480, fly 720: 240 ms) are shown 60 ms early.
    public override LoopFlight? LoopOf(WzSkillData wz) => new(int.Parse(wz.Info["splitEnableDelay"]) - int.Parse(wz.Info["splitCreateDelay"]), FlightMs, RadiusPx);
}
