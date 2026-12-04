using MushTown.Shared;

namespace MushTown.Skills;

// EtherealForm (40002.img 400021060, a V skill: "Ethereal Form", the V page of the skill window (page V, slot 5)). WZ has it as a skill of the job magician (every mage's common node), so it stands in the Fire/Poison pages here. A V skill stands at the
// level of its V Matrix node (1 to 30; WzSkillData.LevelIn).
// Export:
//   Ethereal Form (400021060, page V) was added (assets/skill/wz/400021060.json, its icons and its art under assets/skill/wz/400021060/: effect and effect1, the cast layers). The exporter reads WZ notIncBuffDuration (NotIncBuffDuration): run `export`
//   (the full run). WZ has no mpCon (it costs HP: hpCon), so the exporter would read it as a passive: the spec says Kind(KindBuff). The body action 5thEtherealForm (alert, three frames of 90 ms) is not played: the cast has no pose and no lock.
// Rules (SkillTraits.TimedBuff | Invincible, Fighter.TryCastTimedBuff and Fighter.Invincible):
//   A cast pays WZ hpCon (1000) HP, not MP (the cast is refused when the HP is not above it: it cannot kill the caster, and the chat log says "<name> needs more than 1000 HP."; 未核实), and starts the cooldown, WZ cooltime 75-d(x/2) seconds (60 s at level 30), at once. For WZ time (3) seconds the caster is invincible: no mob
//   touch hurts him (no damage, no dodge roll, no hit pose, no knockback; MushTownGame.ApplyHurt reads Fighter.Invincible before anything else, the same place as the invincible second after a hit). WZ says notIncBuffDuration, so the buff duration % of Buff
//   Mastery does not lengthen the 3 s. The same key again while it runs ends it early ("Use the skill again to return"): free, and the cooldown (started at the first cast) goes on. The buff bar shows the icon with the time left. Nothing else changes: he can walk
//   and cast while he is in it (未核实: the WZ text only says invincible). On his own screen the character is drawn pale blue while it runs (the look of "another dimension" is ours; the others see him as usual: the state is only on his client, like every buff).
//   The cast effect plays on casting and again on returning (WZ has only one effect; 未核实 whether the return has its own), and others see it (the SkillFx relay).
// Shot (from the repo root; every command is whole):
//   A common node starts at level 0 (the skill is not on the page and cannot be cast), so the shots give a level: `--clevel <1..30>` puts every common node of the demo at it.
//   Cast at level 30 (the cast effect, the buff bar icon with 0:03 left, the HP down by 1000; --flyms <ms> ages the effect):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/1-ethereal-cast-effect-and-buff-icon.jpg --job 210 --skill 400021060 --clevel 30 --flyms 500
//   The character pale blue after the effect is over (the buff bar shows 0:01):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/2-ethereal-pale-blue-after-effect.jpg --job 210 --skill 400021060 --clevel 30 --flyms 2000
//   A mob touch without it (the control: the number and the hit pose), then with it (--hurt casts it, runs --flyms ms, and then lets the mob touch him: no number, no hit pose, no knockback; map 2000000 has the Mushmom):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/3-touch-without-ethereal-hurts.jpg --job 210 --hurt --map 2000000
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/4-touch-in-ethereal-does-nothing.jpg --job 210 --skill 400021060 --clevel 30 --hurt --map 2000000 --flyms 2000
//   Its tip in the skill window (level 20 text):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/7-skill-tip-ethereal-form-lv20.jpg --screen skillscroll --skilltab 5 --job 210 --clevel 20 --hover 550,305
//   The cast refused with the HP not above the cost (--hp sets the HP; the chat log says so):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/8-ethereal-refused-hp-too-low.jpg --job 210 --skill 400021060 --clevel 30 --hp 1000
[Skill(WzSkillData.EtherealForm, StatTables.FirePoisonMage, Page = 4, Slot = 5)]
public sealed class EtherealForm : SkillDef
{
    public override SkillTraits Traits => SkillTraits.TimedBuff | SkillTraits.Invincible;

    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().NoHit().Kind(WzSkillData.KindBuff).Layer("effect1", "effect1");
}
