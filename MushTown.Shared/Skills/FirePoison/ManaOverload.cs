using MushTown.Shared;

namespace MushTown.Skills;

// ManaOverload (40002.img 400021000, a V skill: "Mana Overload", the V page of the skill window (page V, slot 4)). WZ has it as a skill of the job magician (every mage's common node), so it stands in the Fire/Poison pages here. A V skill stands at the level of its
// V Matrix node (1 to 30; WzSkillData.LevelIn). The final damage is made at the judge (JudgeNumbers); the toggle, the MP of a cast and the cooldown are the player's own, on his client (Fighter.Toggles, MushTownGame.PayToggleCast).
// Export:
//   Mana Overload (400021000, page V) was added (assets/skill/wz/400021000.json, its icons and its art under assets/skill/wz/400021000/: effect and effect0, the cast layers; repeat and repeat0, the aura). The exporter reads two more things of every skill node: WZ skillList
//   (WzSkillData.SkillList) and WZ notIncBuffDuration (NotIncBuffDuration), so run `export` (the full run: every skill json gets them; an old json has an empty skillList and Mana Overload would give no skill anything). WZ has no mpCon
//   and no info type 10 (so the exporter would read it as a passive): the spec says Kind(KindBuff). WZ has four art lists: effect (the emblem, in front) and effect0 (the light column, behind) play once when it is turned on or off;
//   special (the swirl and sparkles, 14 pictures of 90 ms, in front) and special0 (the wings, 8 pictures of 90 ms, behind, z -2) loop on the character while it is on (see Rules). The exporter keeps special and special0 as Art["repeat"] and Art["repeat0"]
//   (the user confirmed, 2026-12-04, that they are a looping aura; the blank WZ frames before the first picture give WzArt.LeadMs, which the loop now waits every cycle: T-20261205101924), so `export` (the full run) must be run again for them. The tip text leaves out the WZ line "Right-click to lock activation effect." (the game has no such lock: SkillText.WithoutNotInGame). The body action 5thOverloadMana (alert 120 ms, then swingT1 360 ms) is read as a script (ExportSpec.ActionScript()), so `export` (the full run) must be run again for it: an old json has no Script and the client stops at its start.
// Rules (SkillTraits.Toggle without mpCon or subTime: it pays nothing every second and pulses nothing):
//   A swing (AttackLock > 0) drops the key, on and off alike (the user's rule, 2026-12-04, the same as every buff: Fighter.SwingDrops, CastSkill): nothing changes, no MP, no cooldown, no pose, no effect; a macro waits for the swing instead.
//   The key turns it on and off (the same key path as Inferno Aura). Turning it on needs the cooldown to be over and starts the cooldown, WZ cooltime 60-x seconds (30 s at level 30; 未核实: WZ does not say whether the cooldown starts when it is turned on or off; turning it off
//   is always allowed, so the cooldown only keeps it from being turned on again; a press the cooldown refuses says so in the chat log: "<name> cannot be turned on while it is cooling down."). While it is on, every cast of a skill whose WZ skillList names it (the 2nd to 5th job attacks and their child nodes; not Ignite, Inferno Aura or the passives of a hit) pays WZ x (2) percent
//   of the max MP on top of the skill's own MP (rounded down), and the hits of such a skill, DoT ticks and child hits included, have WZ z (5+d(x/10) percent: 5 at levels 1-9, 8 at level 30) more final damage. WZ says "Final Damage", so it is the independent final damage
//   bucket (its own factor beside the other final damage sources: HitPipeline), not the damage bucket. A cast that finds the MP short for the extra cost turns the toggle off (the same as Inferno Aura at a payment it cannot make) and goes without the bonus (未核实: WZ does not say).
//   The toggle is told to the judge by the Build (WzSkillData.OnKey, 1 while it is on) and the level (LevelKey); the number z is made at the start of each cast (SkillDef.JudgeNumbers, BoostSkill.Expand), so the Build stays small. WZ t (0.1% of the max HP for a job with no MP) is not used: a mage has MP.
//   Body pose (the user's rule, 2026-12-04): turning it on and turning it off both play the WZ action once (480 ms), on the plain time and with no lock: the feet are never held, and it shows only standing on the ground with no Left/Right held (a direction key, a jump, a rope or ladder, still or climbing, prone and a swing cover it)
//   (Mover.PoseAction, MushTownGame.StartCastPose; it is over for good once covered). The State carries the action and the frame, so the others see it. The KMS video 99p1TAzs_4c (137 to 141 s; source notes: 本机资料，不在仓库（.dsh 不进 git）：.dsh/research/火毒技能效果参考/（SOURCE.md、skills-timeline.md）) does not show Mana Overload: its pose and its time are
//   WZ's and the user's rule, not checked against a video (未核实).
//   Cast layers (the user's rule, 2026-12-04): turning it on AND turning it off both play effect and effect0 once, at the body (the anchor of the cast effect: the WZ origins on the feet), together with the body pose; the others see them through the same SkillCast relay
//   (no new message, so the others cannot tell on from off and see the same set). Walking and jumping cover only the body pose: these two follow the character and play on.
//   Aura (the user confirmed, 2026-12-04: special and special0 are a looping aura while it is on): while it is on, special (the swirl, in front) and special0 (the wings, WZ z -2, behind the avatar) hang on the character and loop
//   (MushTownGame.DrawAuras: a loop with no start art repeats from its first picture, after waiting the WZ lead-in at the start of every cycle), so they follow him when he walks, jumps or climbs; turning it off stops them (the key; a cast short of its MP turns it off in PayListedCast, and SpawnAuraEnd draws no end art because WZ has none).
//   They are hidden while the character is dead. Only his own screen has this aura: the others are not told that the toggle is on (they see only the cast layers of a cast), which this ticket does not add (the same as Inferno Aura's aura). The WZ blank frames before the first picture are the lead-in (WzArt.LeadMs): the loop draws nothing for them at the start of every cycle, then plays the pictures.
//   The state is not saved (a new session starts with it off). A map change keeps it on, entering the cash shop turns it off, and a dead character pays and casts nothing. Others on the map see its cast effect when it is turned on and off; the buff bar shows its icon while it is on.
// Shot (from the repo root; every command is whole). The commands below are the ones this round; the pictures that did not change are the previous round's files, noted as such.
//   A common node starts at level 0 (the skill is not on the page and cannot be turned on), so the shots give a level: `--clevel <1..30>` puts every common node of the demo at it (--blevel does the boost nodes).
//   Aura while it is on (the user's acceptance, group "开着时循环帧"): --flyms ages the aura, so two ages of the loop show different frames; --move walks the character and the aura stays on his feet (the picture is one still frame, so the following itself is checked in the game, not in a picture):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-aura-1000ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 1000
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-aura-1600ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 1600
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-aura-walk.jpg --job 210 --skill 400021000 --clevel 30 --flyms 1000 --move
//   The cast layers effect and effect0 at the moment it is turned on (group "开/关时 effect/effect0 施放层"): --flyms 100 shows them mid-play:
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-on-cast-effect.jpg --job 210 --skill 400021000 --clevel 30 --flyms 100
//   Turned off (group "关掉后特效消失"): on, then the key again after 900 ms; at 900 ms the off press's cast layers are over, so only the character is left (the aura is gone):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-off-no-aura.jpg --job 210 --skill 400021000 --clevel 30 --flyms 900 --step recast:900
//   The cast layers of the off press (the same group): --step recast:<ms> presses the key again and runs that long, here 100 ms into the off press's cast layers:
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-off-cast-effect.jpg --job 210 --skill 400021000 --clevel 30 --flyms 900 --step recast:100
//   A buff's cast layers follow the caster (group: the on-cast effect while walking; --move walks, so the effect is on the moving character; the still frame cannot show the motion itself):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-effect-follow-300ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 300 --move
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-effect-follow-600ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 600 --move
//   --peer: the caster is peer 2 (his cast layers sit on him, not on the local character beside him); the local character has no aura (the shot's Reset clears its toggles):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/r5-overload-peer-cast-effect.jpg --job 210 --skill 400021000 --clevel 30 --flyms 100 --peer
//   Not re-shot this round (the visuals did not change): the body pose alone (logs/T-20261201161943/11-overload-body-pose-alert-16ms.jpg, logs/T-20261201161943/12-overload-body-pose-swing-300ms.jpg), the skill-window tip (logs/T-20261201161943/6-skill-tip-mana-overload-lv20.jpg), dropped in a swing (logs/T-20261201161943/22-overload-dropped-in-a-swing.jpg) and the key refused while cooling down (logs/T-20261201161943/9-overload-refused-while-cooling-down.jpg) are the previous round's pictures.
[Skill(WzSkillData.ManaOverload, StatTables.FirePoisonMage, Page = 4, Slot = 4)]
public sealed class ManaOverload : SkillDef
{
    public override SkillTraits Traits => SkillTraits.Toggle;

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().CastAlways().NoHit().NoGenericSpecial().Kind(WzSkillData.KindBuff).Layer("effect0", "effect0").Layer("special", "repeat").Layer("special0", "repeat0");

    // While it is on, the final damage of WZ z at the node's level, under the key of this skill (SkillBoost.ToggleFinal): HitPipeline adds it for the skills that list this one.
    public override IEnumerable<(PassiveKey Key, int Value)> JudgeNumbers(Build build, Func<int, WzSkillData> wz) =>
        build.Passive(WzSkillData.OnKey(Info.Id)) > 0 && build.Passive(WzSkillData.LevelKey(Info.Id)) is var level and > 0
            ? new[] { (SkillBoost.Node(Info.Id, SkillBoost.ToggleFinal), (int)wz(Info.Id).Value("z", level)) }
            : Array.Empty<(PassiveKey, int)>();

    // WZ x: the percent of the max MP one cast costs.
    public override int ListedCastMpPct(WzSkillData wz, int level) => (int)wz.Value("x", level);
}
