using MushTown.Shared;

namespace MushTown.Skills;

// PoisonMist (211.img 2111003).
// Export:
//   Energy Bolt (2001008), Poison Mist (2111003) and Elemental Adaptation (2111011) got a body action script (ExportSpec.ActionScript(): the
//   json has Script, like Poison Breath's). An old json has none and GameAssets.cs refuses it: run `export`.
//   Poison Mist was added (assets/skill/wz/2111003.json, its icons and its art under assets/skill/wz/2111003/: effect, hit, effect1 (the second
//   cast layer) and tile0..tile8 (the looping puffs of the ground zone), all in Art with origins and delays). The skill window's page III lists it;
//   an old export makes the client stop at start (no wz def for the page III id, or no effect1 / tile art: GameAssets.cs refuses it): run `export`.
//   Poison Mist got its head icon (Art["mob"], 12 pictures under assets/skill/wz/2111003/mob/): the icon over a mob that has its DoT. An old json has no mob art and GameAssets.cs refuses it: run `export`.
//   Poison Mist (211.img) is a ground zone (SkillTraits.GroundZone): besides effect (the cast) and hit it keeps effect1 (a second cast layer, played with
//   the first) and tile/0..8 (nine looping puffs of 8 pictures; the client lays them out, see GroundZoneFx) as Art["effect1"], Art["tile0"]..Art["tile8"] (png under 2111003/effect1/ and 2111003/tile<i>/).
// Hyper passives (page IV; HyperPassive.cs, SkillBoost): Reinforce (2120043, damR +20: damage %, the cast hit and every tick), Aftermath (2120044, dotTime +6 s) and Cripple (2120045, dot +20 percent points). They are numbers
//   of the Build's passive block that HitPipeline (damR) and MobWorld.MakeDot (dot, dotTime) add for the skill they work on: this skill has no branch for them. Flame Haze's mist is the same skill, so it takes them too.
// Detonable (SkillTraits.Detonable): Mist Eruption may blow this zone up (Poison Nova's clouds are Detonable too). Mist Eruption's rule names no skill id: it takes every Detonable zone of the caster, and a skill that
//   blows up its own way overrides SkillBehavior.CanDetonate, Bursts and Detonate (MushTown.Server/Skills/FirePoison/PoisonNova.cs). This skill overrides none: one blast at the middle of the box, every mob in it hit.
// Shot:
//   Poison Mist (2111003) is a ground zone: it judges and shows from the action's attack frame (480 ms + one tick), so it needs --flyms 700 or more to show the mist; the
//   mist is random tiles over an ellipse round the character (see GroundZoneFx; the judged box is 500 x 400) and stays 15 s (--flyms 16000 or more shows it gone). The cast hits the mobs in the box once; the mist only poisons
//   (the poison icon over the head, then one tick a second); a mob that walks in later is poisoned and takes no direct hit.
//   --recast <ms> with it steps the character 400 px forward and casts a second zone there (two clouds apart).
[Skill(WzSkillData.PoisonMist, StatTables.FirePoisonMage, Page = 2, Slot = 6)]
public sealed class PoisonMist : SkillDef
{
    public override SkillTraits Traits => SkillTraits.GroundZone | SkillTraits.Detonable;

    public override ExportSpec Export { get; } = Build();

    private static ExportSpec Build()
    {
        var spec = new ExportSpec().ActionScript().Layer("effect1", "effect1");
        for (int i = 0; i < WzSkillData.ZoneTiles; i++) spec.Layer($"tile/{i}", WzSkillData.GroundTile(i));
        return spec.Require("mob");
    }
}
