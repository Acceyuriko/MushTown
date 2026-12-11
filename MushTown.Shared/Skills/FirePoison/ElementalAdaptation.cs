using MushTown.Shared;

namespace MushTown.Skills;

// ElementalAdaptation (211.img 2111011).
// Export:
//   Energy Bolt (2001008), Poison Mist (2111003) and Elemental Adaptation (2111011) got a body action script (ExportSpec.ActionScript(): the
//   json has Script, like Poison Breath's). An old json has none and GameAssets.cs refuses it: run `export`.
//   the WZ number icons of Elemental Drain and Elemental Adaptation are no longer exported (the client draws the layer count in
//   gold digits itself): the folders assets/skill/wz/2100009/num and assets/skill/wz/2111011/num are not used any more, delete them
//   by hand (the export does not remove old files); the json no longer has NumberFrames/NumberOrigins.
//   the Fire/Poison 3rd-job actives were added (assets/skill/wz/2111002.json Explosion with its effect and hit art, and
//   2111011.json Elemental Adaptation, a buff: Kind buff, the cast art effect plus Art["effect0"] with its png paths under
//   assets/skill/wz/2111011/effect0/, its special is exported as Art["block"], png under
//   assets/skill/wz/2111011/block/: the block art, played once per blocked status (special0 is not used); an old json has none and GameAssets.cs refuses it: run `export`).
//   The skill window's page III lists them. An old export makes the client stop at start (no exported wz def for the page III ids;
//   the passive json of Elemental Adaptation, with no art, is refused by GameAssets.cs: run `export`).
//   The 3rd job actives (211.img): Explosion is a damage skill with no ball and no special (the effect is the blast at the caster, hit/0 the spark on each
//   mob). Elemental Adaptation is a buff (info type 10, mpCon, no damage): it has two cast layers, effect and effect0 (both are saved; effect0 goes to
//   Art["effect0"] with its png paths), no affected loop and no hit (its text is the WZ text: it says the same as the design). The layer count of the buff bar is drawn by the client (the WZ number icons are not exported).
//   Its special (the barrier flash, played once per blocked status) goes to Art["block"] the same way (png under 2111011/block/); its special0
//   (a faint back column with a floor ring, z -2) is not used. Re-run `export` after pulling this: an old export has no block art.
//   Hand-written exception (ExportSpec.NoGenericSpecial + Layer("special", "block")): in WZ the special node of Elemental Adaptation is not the art on a mob that was hit (what the special
//   node is for the other skills), it is the barrier flash. WZ has no field that says which one a special is, so the spec says it for this skill. 未核实: that the special is only the
//   barrier flash (special0, the faint column, is left out as before: the choice of one layer per block is ours).
// Shot:
//   Elemental Adaptation (2111011) is cast for real with --skill 2111011 --job 210 (MP, cooldown, the shield and both cast layers; --flyms <ms> shows
//   the layers mid-play and the buff bar shows its icon with 10 layers); --blocks <1..11> then blocks that many statuses (Fighter.TryBlockStatus: the
//   icon counts down, and is gone at 0; the block plays the barrier flash, pays 2% of the max MP, and the cooldown starts with the last layer).
//   With --timers above 0 the shield is cast and spent for real (10 blocks) and its cooldown is aged until that many seconds are left. Its resistances are always on, cast or not
//   (--screen stat2 with --job 210: the status resistance row shows the share of the status duration it cuts).
//   --cdskip 100 with --timers (--screen keyskills): the Cooldown Skip word skips that cooldown, so the icon is not grey (T-20261210111042; the last layer starts the cooldown through SkillCost.Cooldown).
[Skill(WzSkillData.ElementalAdaptation, StatTables.FirePoisonMage, Page = 2, Slot = 7)]
public sealed class ElementalAdaptation : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().CastAlways().NoHit().NoGenericSpecial().Kind(WzSkillData.KindBuff)
        .Layer("effect0", "effect0")
        .Layer("special", "block"); // the block art: WZ special is not the generic special art
}
