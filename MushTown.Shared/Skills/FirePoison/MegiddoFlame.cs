using MushTown.Shared;

namespace MushTown.Skills;

// MegiddoFlame (212.img 2121052, a hyper skill: "Megiddo Flame", the 4th job page of the skill window (page IV, slot 20)).
// Export:
//   Megiddo Flame (2121052, page IV) was added (assets/skill/wz/2121052.json, its icons and its art under assets/skill/wz/2121052/: effect, effect0 (the cast layers), hit (the spark on a mob) and, from the
//   Etc.wz atom the skill points to (SecondAtom/atom/<dataIndex>, 35: SecondAtom.img/atom/35), the flame in flight (Art["ball"], the atom's parentAtom, 20 frames) and where it lands (Art["special"], its endEff, 8 frames).
//   The flame has no `ball` node in the skill: WZ gives the flames as SecondAtom atoms (the exporter class MushTown.Exporter/Skills/MegiddoFlame.cs): the three that have a pos (Vectors flame0..flame2, relative to the caster, the
//   art faces left) and the wait before they fly (Info["enableDelay"], 720 ms), and the atom's search box (command type 20: Vectors atomLt / atomRb, -300,-300 .. 300,300). An old export makes the client stop at start
//   (no wz def for the page IV id, no ball art): run `export`.
// Rules (the server side is MushTown.Server/Skills/FirePoison/MegiddoFlame.cs):
//   WZ gives the flames as four atoms: three above the caster (pos, create 480 ms, fly from 720 ms) and a fourth with no pos (create 180 ms, fly from 480 ms), and the skill says bulletCount 3 and "Blue Flames: 3":
//   the three with a pos are the flames, the fourth (no pos: it starts at the caster) is not used (未核实: it may be the flame of the cast effect). Each flame flies to a target, hits it (WZ damage 380%, attackCount 4 hits,
//   one mob), and puts the DoT on it (700% every 1 s for 30 s). A hit splits: it makes v2 (1) more flames from the mob it hit, at most x (11) flames in all, the three first ones included. A flame searches the mobs round its
//   start (the first three the skill's lt/rb round the caster, a split the atom's box round the mob it came from), the bosses first and the one with the most HP first (WZ findBossFirst, the text: "starting with the boss
//   with the highest HP"), then the mobs the cast has hit the least, the nearest first (未核实: WZ gives no rule for the mobs that are not bosses). A flame after the first on the same mob takes u (55) percent off its final damage
//   (WZ says "Final Damage" here: the independent final damage bucket, ResolveWz FinalPctOf; 未核实: the same cut for every later flame, not a growing one). The flight is Projectile's speed (a proposal, WZ has none). WZ
//   prop 20, y 80, v 180, u2 5000 (the same as the atom's expire), w 1410 and w2 900 are not read: 未核实. The action is WZ HY212megiddoFlame (a script, WzSkillData.ActionScripts); MP 500 and the cooldown 50 s are WZ's.
// Shot:
//   --skill 2121052 --job 210 casts it at the posed mobs: --flyms 900 shows the three flames in the air, 1500 the first hits and the numbers (the flames fly from 720 ms), 3000 the splits and the later numbers.
[Skill(WzSkillData.MegiddoFlame, StatTables.FirePoisonMage, Page = 3, Slot = 20)]
public sealed class MegiddoFlame : SkillDef
{
    // The three flame starts (WZ SecondAtom pos) and the atom's search box come from the exporter class (Etc.wz), the wait before they fly too.
    public override ExportSpec Export { get; } = new ExportSpec().Ball().Layer("effect0", "effect0").RequireInfo("enableDelay").RequireVector("flame0", "flame1", "flame2", "atomLt", "atomRb");
}
