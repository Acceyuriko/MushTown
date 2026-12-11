using MushTown.Shared;

namespace MushTown.Skills;

// EtherealForm (40002.img 400021060, a V skill: "Ethereal Form", the V page of the skill window (page V, slot 5)). WZ has it as a skill of the job magician (every mage's common node), so it stands in the Fire/Poison pages here. A V skill stands at the
// level of its V Matrix node (1 to 30; WzSkillData.LevelIn).
// Export:
//   Ethereal Form (400021060, page V) was added (assets/skill/wz/400021060.json, its icons and its art under assets/skill/wz/400021060/: effect and effect1, the cast layers). The exporter reads WZ notIncBuffDuration (NotIncBuffDuration): run `export`
//   (the full run). WZ has no mpCon (it costs HP: hpCon), so the exporter would read it as a passive: the spec says Kind(KindBuff). The body action 5thEtherealForm (alert, three frames of 90 ms) is read as a script (ExportSpec.ActionScript()): an old json has none and the client stops at its start, so run `export` again.
// Rules (SkillTraits.TimedBuff | Invincible, Fighter.TryCastTimedBuff and Fighter.Invincible):
//   A key press is one cast (WzSkillData.TurnedOverByPress, InputController.SkillCasts): a skill key fires on every frame it is held, so a press of a few frames would cast on the first frame and return on the second ("the same key again"), and the
//   buff would end at once (a cast effect and no buff icon: found on a real run, T-20261201161943). The return needs a new press, after the key went up.
//   When it can be cast (the user's rule for every buff skill, 2026-12-04, no exception for this one): standing, walking, hanging on a rope or ladder (still or climbing) and in the air; not in the middle of an attack action (a swing: the attack lock), where the press is dropped (no cast, no HP, no cooldown). The walk is not stopped by the cast. The body action of the cast shows only standing on the ground with no Left or Right held; a move (Left or Right held), a jump and a hang on a rope cover it (Mover.PoseAction), and a swing shows the swing; the effect and the see-through are never covered. The limits: dead (the keys are blocked), HP not above hpCon (refused, with the notice), the cooldown, and the return (the same key again, after the key went up).
//   A cast pays WZ hpCon (1000) HP, not MP (the cast is refused when the HP is not above it: it cannot kill the caster, and the chat log says "<name> needs more than 1000 HP."; 未核实), and starts the cooldown, WZ cooltime 75-d(x/2) seconds (60 s at level 30), at once. For WZ time (3) seconds the caster is invincible: no mob
//   touch hurts him (no damage, no dodge roll, no hit pose, no knockback; MushTownGame.ApplyHurt reads Fighter.Invincible before anything else, the same place as the invincible second after a hit). WZ says notIncBuffDuration, so the buff duration % of Buff
//   Mastery does not lengthen the 3 s. The same key again while it runs ends it early ("Use the skill again to return"): free, and the cooldown (started at the first cast) goes on. The buff bar shows the icon with the time left. Nothing else changes: he can walk
//   and cast while he is in it (the video caption says he can move after using it).
//   Look (the KMS video 99p1TAzs_4c, 137 to 141 s; source notes: 本机资料，不在仓库（.dsh 不进 git）：.dsh/research/火毒技能效果参考/（SOURCE.md、skills-timeline.md）; the user's rule 2026-12-04): the whole character (hair, face, gear and weapon together) is see-through, about 40% opaque (Client FadeAlpha: about, by eye), the name tag stays opaque; it
//   starts at once, does not change for the 3 s, and goes back at the moment the buff ends (3 s up, or the key again); there is no end effect. The avatar is drawn alone onto a clear target and the target is laid on the scene at 40% (DrawAvatarFaded),
//   so the sprites of the avatar do not show through each other. The others see it too: the see-through flag rides the State every frame (Net.StateFaded, set from Fighter.Invincible), so it follows the buff like any state:
//   it is not cleared by a death, a map change or the cash shop (as a timed buff like Epic Adventure is not; Fighter.Reset at a session or a net change ends it).
//   Body pose (the user's rule): a cast plays the WZ action once (270 ms) on the plain time with no lock; it shows only standing on the ground with no Left/Right held; a direction key, a jump, a rope or ladder (still or climbing), prone and a swing cover it (Mover.PoseAction), and the State carries it to the others. The video shows no
//   clear pose, so the action comes from WZ (5thEtherealForm).
//   The cast effect plays on casting and again on returning (WZ has only one effect, and the video shows none at the end of the 3 s; 未核实 whether the return by key has its own or plays the pose again), and others see it (the SkillFx relay).
//   未核实: how another player's screen shows it (the video has no second player: the shot only feeds the RemoteEvent a State decodes to), what the key return looks like, and the exact opacity.
// Shot (from the repo root; every command is whole):
//   Hanging on a rope (--lock presses the real key path, CastSkill; --nofx leaves the big cast effect out so the character shows; the cast works: the HP is down 1000, the buff bar icon is up, the character is see-through, and the body is the hang, not the cast pose; the rope shot is map 1010000, the rope at x 432):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/20-ethereal-cast-on-a-rope.jpg --job 210 --skill 400021060 --clevel 30 --map 1010000 --lock rope --at 432,100 --flyms 150 --nofx
//   Pressed in the middle of a swing: dropped, no effect, no HP paid, no buff bar icon (Ethereal Form and Epic Adventure the same):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/19-ethereal-dropped-in-a-swing.jpg --job 210 --skill 400021060 --clevel 30 --lock swing --flyms 150
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/21-other-buff-dropped-in-a-swing.jpg --job 210 --skill 2121053 --lock swing --flyms 150
//   A common node starts at level 0 (the skill is not on the page and cannot be cast), so the shots give a level: `--clevel <1..30>` puts every common node of the demo at it.
//   Cast at level 30 (the cast effect, the buff bar icon with 0:03 left, the HP down by 1000; --flyms <ms> ages the effect):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/1-ethereal-cast-effect-and-buff-icon.jpg --job 210 --skill 400021060 --clevel 30 --flyms 500
//   The character see-through after the effect is over (the buff bar shows 0:01):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/2-ethereal-translucent-after-effect.jpg --job 210 --skill 400021060 --clevel 30 --flyms 2000
//   The same seen from the screen of another player (--peer: id 2 casts, the shot is the character beside him; his State is fed through ApplyRemote, and his action and the see-through flag ride it):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/14-peer-sees-ethereal-translucent.jpg --job 210 --skill 400021060 --clevel 30 --flyms 2000 --peer
//   The body pose alone (--nofx leaves the effects out: the cast effect covers the character; the pose is alert frames 0, 1, 2 of 90 ms: 130 ms is frame 1), own screen and a peer's screen, and the walk covering the pose (--move: walking right when the key is pressed):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/10-ethereal-body-pose-130ms.jpg --job 210 --skill 400021060 --clevel 30 --flyms 130 --nofx
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/15-peer-sees-ethereal-body-pose.jpg --job 210 --skill 400021060 --clevel 30 --flyms 130 --nofx --peer
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/13-walking-cast-shows-the-walk-not-the-pose.jpg --job 210 --skill 400021060 --clevel 30 --flyms 100 --nofx --move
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

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().CastAlways().NoHit().Kind(WzSkillData.KindBuff).Layer("effect1", "effect1");
}
