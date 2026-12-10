using MushTown.Shared;

namespace MushTown.Skills;

// InfernoAura (212.img 2121054, a hyper skill: "Inferno Aura", the 4th job page of the skill window (page IV, slot 21)).
// Export:
//   Inferno Aura (2121054, page IV) was added (assets/skill/wz/2121054.json, its icons and its art under assets/skill/wz/2121054/). WZ has no `effect` node: the burst that goes off at every pulse is its
//   `special` (13 frames, kept as the cast effect: the spec's Effect("special")) with `special0` behind the character (effect0), the hit spark is hit/0 on each mob, and the aura that stands on the character while it is on is
//   start (the aura rises), repeat (it loops) and end (it goes out), each with its second layer start0 / repeat0 / end0 (WZ z 0 for all of them). WZ type 15 (massSpell) is a plain active here; it has no action,
//   no cooldown and no mob icon. An old export makes the client stop at start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Rules (SkillTraits.Toggle, Fighter.Toggle / TickToggles, the client's ToggleSkill and the pulse in MushTownGame):
//   A swing (AttackLock > 0) drops the key, on and off alike (the user's rule, 2026-12-04, the same as every buff: Fighter.SwingDrops); a macro waits for the swing instead.
//   A toggle skill the key turns on and off. While it is on it pays WZ mpCon (100) every second (the first second when the key is pressed; the key is refused with less MP, and the toggle turns itself off at the
//   payment it cannot make) and it casts itself every WZ subTime (3000) ms: the first pulse comes 3 s after it was turned on (未核实: WZ does not say when the first one comes). Each pulse is an ordinary active cast
//   that the server judges with the generic box (WZ lt/rb, mobCount 10, attackCount 2 hits of 400%, the DoT 500% every 1 s for 30 s): the character's MP, the toggle and the clock are the player's own (the client keeps
//   them, like the cooldowns), the server only sees the pulses. WZ has no Element Amplification on this skill ("not included"): its MP is not raised by it. WZ info2 ignoreCounter / ignoreImmune (the hits go
//   through attack ignore and reflect) has no mob rule to turn on yet. WZ x (3, the text calls it Duration) is not read: 未核实.
//   Its hits set off nothing (SkillTraits.NoHitTriggers): the official text excludes Inferno Aura from Ignite; the pool blast and Meteor Shower's passive are not named, they follow the same switch (未核实).
//   The state is not saved (a new session starts with it off, like every buff). A map change keeps it on. Death: no MP is paid, no pulse comes and no aura is drawn, and the state is kept: after the revive it goes on (the user's call, 2026-12-01; whether the MP should run during death is 未核实). Entering the cash shop turns it off.
//   Online the others see each pulse (the cast effect, the SkillFx relay of the cast message); the aura that stands on the character (start, repeat, end) is drawn only on his own screen: they would need the on and off told
//   to the others (a message the server relays), which this ticket does not add. The buff bar shows its icon while it is on (no time).
// Shot:
//   --skill 2121054 --job 210 turns the toggle on (the aura on the character's feet is as old as --flyms, its icon is on the buff bar) and casts one pulse at the posed mobs (the burst, the hit sparks and the numbers; the DoT ticks from 1 s on):
//   --flyms 300 shows the aura's start art and the burst, 1500 the first DoT numbers (the aura loops from 420 ms on).
[Skill(WzSkillData.InfernoAura, StatTables.FirePoisonMage, Page = 3, Slot = 21)]
public sealed class InfernoAura : SkillDef
{
    public override SkillTraits Traits => SkillTraits.Toggle | SkillTraits.NoHitTriggers | SkillTraits.NoCooldownSkip;

    public override ExportSpec Export { get; } = new ExportSpec().Effect("special").NoGenericSpecial().Layer("special0", "effect0")
        .Layer("start", "start").Layer("repeat", "repeat").Layer("end", "end")
        .Layer("start0", "start0").Layer("repeat0", "repeat0").Layer("end0", "end0");
}
