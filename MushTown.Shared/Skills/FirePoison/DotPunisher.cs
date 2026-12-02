using MushTown.Shared;

namespace MushTown.Skills;

// DotPunisher (40002.img 400021001, a V skill: "DoT Punisher", the V page of the skill window (page V, slot 0)). A V skill stands at the level of its V Matrix node (1 to 30; WzSkillData.LevelIn, Value(field, Build)).
// Export:
//   DoT Punisher (400021001, page V) was added (assets/skill/wz/400021001.json, its icons and its art under assets/skill/wz/400021001/: ball and special). WZ gives the skill NO art but its icons: the effect/0 and hit/0 of the
//   node are one blank pixel with no origin, and there is no atom, ball or summon node. So the orb art is a stand-in (未核实): the blue flame of the Etc.wz atom Megiddo Flame uses (SecondAtom.img/atom/35: parentAtom is the
//   orb in flight, Art["ball"], and endEff is the burst where it lands, Art["special"]); the exporter class MushTown.Exporter/Skills/DotPunisher.cs saves it. The skill has no cast effect and no hit spark (the spec says CastNever).
//   Its action 5thDotPunisher is read as a script (WzSkillData.ActionScripts): alert 360 ms, then swingT1 150 ms. The vectors lt2/rb2 and lt3/rb3 and the field range of WZ common are kept in the json (Vectors, Common).
//   An old export makes the client stop at start (no wz def for the page V ids, GameAssets.cs refuses it): run `export` (also for the three skills of the page V that follow).
// Rules (the server side is MushTown.Server/Skills/FirePoison/DotPunisher.cs):
//   A cast makes WZ x (15) flame orbs and one more for every WZ y (1) of the caster's DoT stacks on the mobs of the box lt..rb (up to WZ z, 25). Each orb picks a target, the boss with the most HP first, and hits it
//   for WZ damage % (400+15*x at level x) attackCount (5) times and puts the DoT on it (WZ dot 200+3*x % every 1 s for 8 s); from the second orb on one mob an orb does w (45) percent less final damage. The orbs live WZ
//   time (20) seconds. The cooldown is WZ cooltime (25 s), the MP WZ mpCon (500). The WZ element is none (no elemAttr), so its hits are no fire hits: Ignite's wall does not start from them (未核实: the text says flame).
//   The orbs start at random places of the box lt2..rb2 above the caster (未核实: the developer's reading of lt2/rb2) and go off OrbGapMs apart (our own number, WZ has none). WZ range (650), lt3/rb3 and processtype are not read: 未核实.
//   Level 0 (the node was never raised) cannot be cast (SkillCost.Pay refuses it; the skill is not on the page either, JobSkills.Listed).
// Shot:
//   --skill 400021001 --job 210 casts it at the posed mobs at the node's free level (1): --flyms 400 the orbs have not left, 800 the first orbs are in the air, 1500 they are landing, 2200 the numbers and the DoT.
[Skill(WzSkillData.DotPunisher, StatTables.FirePoisonMage, Page = 4, Slot = 0)]
public sealed class DotPunisher : SkillDef
{
    // Our own number (WZ has none): the orbs go off this far apart, so the 15 to 25 of them do not fly as one.
    public const int OrbGapMs = 50;

    public override ExportSpec Export { get; } = new ExportSpec().CastNever().Ball().Require("ball", "special");
}
