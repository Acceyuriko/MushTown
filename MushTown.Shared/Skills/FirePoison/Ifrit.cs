using MushTown.Shared;

namespace MushTown.Skills;

// Ifrit (212.img 2121005).
// Export:
//   Ifrit (2121005, page IV after Meteor Shower) was added (assets/skill/wz/2121005.json, its icons and its art under assets/skill/wz/2121005/: effect, effect0, hit and
//   the summon lists summoned, stand, move, attack1, die; Vectors lt/rb are WZ summon/attack1/info/range, Info attackAfter and createDelay are the WZ times in ms). Its WZ attack2 and
//   special are Elemental Fury's storm art (T-20261201161935): Art["attack2"] and Art["attack2Special"], with Info stormAttackAfter and stormGap (WZ summon/attack2/info: the first volley and the time between two volleys, 1560 and 150 ms) and repeat (WZ summon/attack2/repeat). An old export makes the client stop at start (no wz def for the page IV id, or no summon art): run `export`.
//   Ifrit (212.img, a summon that follows its caster and attacks) keeps effect, effect0 (a back layer) and hit like the other damage skills, and its summon lists summoned, stand, move, attack1 and
//   die, and attack2 and special for Elemental Fury (its ExportSpec). Its summon and hit frames have no delay in WZ: they get 100 ms (ExportSpec.DefaultDelay; the other skills fail without one). Its lt/rb box is WZ summon/attack1/info/range
//   (Vectors), and attackAfter (the ms from the start of attack1 to its hit) and createDelay (the ms before it comes up) are kept in Info. Its WZ action alert2 has no attack frame (AttackDelayMs stays 0); it is read as a
//   script (ExportSpec.ActionScript(): alert 0, 1, 2 of 200 ms each, 600 ms), so run `export` again: an old json has no Script and the client stops at its start.
//   Hand-written exception (ExportSpec.DefaultDelay(100)): WZ gives no delay for the frames of Ifrit's hit/0 and of its summon lists, so the exporter has no data for them.
//   The 100 ms is our own value, not from WZ (the same as the 100 ms a missing step delay counts as in an action script, ReadActionScript). 未核实: what the real client uses for these frames.
// Shot:
//   Ifrit (2121005, a summon, 600 s) comes up 420 ms after the cast 60 px behind the character, on the line of his feet, and plays summoned (0.8 s) first; the mobs near it (box 300 px in front, it turns to the side that has a mob) take 3 hits each from
//   the first attack, which starts when it is free (about 1.3 s) and lands 1.08 s later: --flyms 2600 shows the first numbers and the attack1 art, 4000 the DoT (a number every second; Ifrit has no head icon). --recast <ms> with it steps the character 400 px
//   forward and runs ms more: Ifrit flies after it (a recast of the same cast keeps one Ifrit: see the unit tests). --flyms 600000 runs to the end of its time: the die art plays in the last 0.8 s (slow: 37 000 steps).
//   Ifrit shows in the buff bar like a buff (its icon with the time left: minutes from 60 s on, seconds under it; --flyms 540000 runs 9 minutes, about 59 s left). --hop <map> (with --flyms) then changes map in the local world,
//   and --recast <ms> runs ms more there: Ifrit comes along (same summon, the time goes on, no summoned art) and stands behind the character. WZ info/showFromTheOrigin = 1 draws its cast effect where it comes up (60 px behind the character), not at his feet.
//   Jump (T-20261201161935): `--step lift:<px>` puts the character that many px up (no gravity in a shot; the world does not run) and `--step land:<ms>` puts him back on his ground and runs ms: `--map 450001010 --job 210 --skill 2121005 --flyms 1500 --step hop:10000 --step fly:2500 --step lift:160 --step fly:1500` (map 10000 has no mobs to cover the two)
//   shows Ifrit up with him, its ring level with his feet; add `--step land:2000` and it is down on the ground ring again. Ifrit stands on the line of his feet (SummonUnit.Follow), never up to 70 px above it as before.
//   Death (the player's own death, T-20261201203156): `--step die:<ms>` the character dies where he stands and the world runs ms more: Ifrit is hidden (the server's gone event) and its buff bar icon is off (--skill 2121005 --flyms 2000
//   --step die:600 shows the tombstone and no Ifrit). `--step revive:<ms>` presses the revive button (the real Revive: the town of the map; Ifrit is told up again with the time it had left and flies to the character): --step die:600 --step revive:1500.
//   The buff bar keeps Ifrit's icon and its time while the character is dead (HiddenSummons): `--skill 2121054 --flyms 500 --step cast:2121053 --step cast:2121005 --step fly:1500 --step die:600` is Inferno Aura on, Epic Adventure and Ifrit up, then dead:
//   the three icons stand on the bar and none of the three is drawn on the field.
[Skill(WzSkillData.Ifrit, StatTables.FirePoisonMage, Page = 3, Slot = 8)]
public sealed class Ifrit : SkillDef
{
    // A summon that moves and attacks (SummonX, Follows); its hits set off nothing (no Ignite wall, no pool blast, no meteor: see MushTown.Server/Skills/FirePoison/Ifrit.cs).
    public override SkillTraits Traits => SkillTraits.AttackSummon | SkillTraits.NoHitTriggers | SkillTraits.SummonDamage;

    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().NoAttackDelay().DefaultDelay(100) // its hit and summon frames have no delay in WZ
        .Layer("effect0", "effect0")
        .LateList("summon/summoned", "summoned").LateList("summon/stand", "stand").LateList("summon/move", "move")
        .LateList("summon/attack1", "attack1").LateList("summon/die", "die")
        .LateList("summon/attack2", "attack2").LateList("summon/special", "attack2Special") // Elemental Fury's storm art
        .LateInfo("summon/attack2/info/stormAttackAfter", "stormAttackAfter").LateInfo("summon/attack2/info/x", "stormGap").LateInfo("summon/attack2/repeat", "repeat")
        .LateVector("summon/attack1/info/range/lt", "lt").LateVector("summon/attack1/info/range/rb", "rb")
        .LateInfo("summon/attack1/info/attackAfter", "attackAfter").LateInfo("summon/createDelay", "createDelay");
}
