using MushTown.Shared;

namespace MushTown.Skills;

// ManaOverload (40002.img 400021000, a V skill: "Mana Overload", the V page of the skill window (page V, slot 4)). WZ has it as a skill of the job magician (every mage's common node), so it stands in the Fire/Poison pages here. A V skill stands at the level of its
// V Matrix node (1 to 30; WzSkillData.LevelIn). The final damage is made at the judge (JudgeNumbers); the toggle, the MP of a cast and the cooldown are the player's own, on his client (Fighter.Toggles, MushTownGame.PayToggleCast).
// Export:
//   Mana Overload (400021000, page V) was added (assets/skill/wz/400021000.json, its icons and its art under assets/skill/wz/400021000/: effect and effect0, the cast layers). The exporter reads two more things of every skill node: WZ skillList
//   (WzSkillData.SkillList) and WZ notIncBuffDuration (NotIncBuffDuration), so run `export` (the full run: every skill json gets them; an old json has an empty skillList and Mana Overload would give no skill anything). WZ has no mpCon
//   and no info type 10 (so the exporter would read it as a passive): the spec says Kind(KindBuff). WZ has four art lists: effect (the emblem, in front) and effect0 (the light column, behind) play when it is turned on; special (the swirl and sparkles, 14 pictures of 90 ms, in front) and special0 (the wings, 8 pictures of 90 ms, behind,
//   z -2) come up after them (see Rules). The exporter keeps special and special0 as Art["afterFx"] and Art["afterFx0"], with the blank WZ frames before the first picture as WzArt.LeadMs (special 1000 ms, special0 1000 + 540 ms), so `export` (the full run) must be run again for them. The tip text leaves out the WZ line "Right-click to lock activation effect." (the game has no such lock: SkillText.WithoutNotInGame). The body action 5thOverloadMana (alert 120 ms, then swingT1 360 ms) is read as a script (WzSkillData.ActionScripts: Script), so `export` (the full run) must be run again for it: an old json has no Script and the client stops at its start.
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
//   Art (the user's rule, 2026-12-04: the art is drawn, on and off): turning it on AND turning it off both play the whole set, once, at the body (the anchor of the cast effect: the WZ origins on the feet), together with the body pose, and the others
//   see it by the same SkillCast relay (no new message, so the others cannot tell on from off and see the same set). The set is effect and effect0 at once, then the swirl (afterFx, in front) 1000 ms after the start and the wings (afterFx0, behind the
//   avatar) 1540 ms after it (their WZ lead-in frames: WzArt.LeadMs, SkillFx.WaitMs); the swirl and the wings both end 2260 ms after the start. Walking and jumping cover only the body pose: the effects stay where they were cast and play on.
//   Decision (未核实, WZ does not say which art is for on and which for off): special (front) and special0 (behind, z -2) are one pair, like effect and effect0: both last 2260 ms in all and they differ only by their lead-in, so they are not an on/off pair.
//   WZ has no art meant for turning off, so the same set plays at both (an end art, as Inferno Aura has, would be Art["end"]). Whether the game plays the set at turn-off, and whether the pair is a looping aura while it is on (the blank 1000 ms could be
//   the pause of a loop, and the tip says "Right-click to lock activation effect"), is not in the video (it shows the tip only, 1:51 to 1:54): 未核实.
//   The state is not saved (a new session starts with it off). A map change keeps it on, entering the cash shop turns it off, and a dead character pays and casts nothing. Others on the map see its cast effect when it is turned on and off; the buff bar shows its icon while it is on.
// Shot (from the repo root; every command is whole):
//   Pressed in the middle of a swing: dropped, not turned on (no effect, no buff bar icon):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/22-overload-dropped-in-a-swing.jpg --job 210 --skill 400021000 --clevel 30 --lock swing --flyms 150
//   A common node starts at level 0 (the skill is not on the page and cannot be turned on), so the shots give a level: `--clevel <1..30>` puts every common node of the demo at it (--blevel does the boost nodes).
//   Turned on at level 30 (z 8; the cast effect and the buff bar icon; --flyms <ms> ages the effect):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/5-overload-on-effect-and-buff-icon.jpg --job 210 --skill 400021000 --clevel 30 --flyms 500
//   Its tip in the skill window (the V page, level 20 text; the hover is the cell of the skill):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/6-skill-tip-mana-overload-lv20.jpg --screen skillscroll --skilltab 5 --job 210 --clevel 20 --hover 400,305
//   The body pose alone (--nofx leaves the effects out; the pose is alert 120 ms, then swingT1 360 ms): 16 ms is the alert frame, 300 ms the swing:
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/11-overload-body-pose-alert-16ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 16 --nofx
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/12-overload-body-pose-swing-300ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 300 --nofx
//   The art after the cast effect (the effects are drawn; --flyms ages them). The swirl is up from 1000 ms: 1300 ms is its 4th picture, the wings (from 1540 ms) are not up yet; at 2000 ms the swirl is sparkles and the wings are up:
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/16-overload-on-swirl-1300ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 1300
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/17-overload-on-wings-2000ms.jpg --job 210 --skill 400021000 --clevel 30 --flyms 2000
//   Turned off (on, 3000 ms later its art is over, then the key again and 1800 ms of the new set: the emblem is over, the swirl is sparkles and the wings are up; --step recast:<ms> presses the key again and runs that long):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/18-overload-off-art.jpg --job 210 --skill 400021000 --clevel 30 --flyms 3000 --step recast:1800
//   The key refused (on, off, then on again at once: the cooldown refuses it and the chat log says so; --step recast:<ms> presses the key again and runs that long):
//     dotnet run --no-build --project MushTown.Client -- --shot logs/T-20261201161943/9-overload-refused-while-cooling-down.jpg --job 210 --skill 400021000 --clevel 30 --flyms 100 --step recast:100 --step recast:100
[Skill(WzSkillData.ManaOverload, StatTables.FirePoisonMage, Page = 4, Slot = 4)]
public sealed class ManaOverload : SkillDef
{
    public override SkillTraits Traits => SkillTraits.Toggle;

    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().NoHit().NoGenericSpecial().Kind(WzSkillData.KindBuff).Layer("effect0", "effect0").Layer("special", "afterFx").Layer("special0", "afterFx0");

    // While it is on, the final damage of WZ z at the node's level, under the key of this skill (SkillBoost.ToggleFinal): HitPipeline adds it for the skills that list this one.
    public override IEnumerable<(PassiveKey Key, int Value)> JudgeNumbers(Build build, Func<int, WzSkillData> wz) =>
        build.Passive(WzSkillData.OnKey(Info.Id)) > 0 && build.Passive(WzSkillData.LevelKey(Info.Id)) is var level and > 0
            ? new[] { (SkillBoost.Node(Info.Id, SkillBoost.ToggleFinal), (int)wz(Info.Id).Value("z", level)) }
            : Array.Empty<(PassiveKey, int)>();

    // WZ x: the percent of the max MP one cast costs.
    public override int ListedCastMpPct(WzSkillData wz, int level) => (int)wz.Value("x", level);
}
