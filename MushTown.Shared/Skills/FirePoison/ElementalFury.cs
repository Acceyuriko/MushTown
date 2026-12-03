using MushTown.Shared;

namespace MushTown.Skills;

// ElementalFury (40002.img 400021066, a V skill: "Elemental Fury", the V page of the skill window (page V, slot 2)). A V skill stands at the level of its V Matrix node. The server side is
// MushTown.Server/Skills/FirePoison/ElementalFury.cs (the start) and Ifrit.cs (the storm: Ifrit's brain makes the volleys); the exporter class is MushTown.Exporter/Skills/ElementalFury.cs.
// Export:
//   Elemental Fury (400021066, page V) keeps the common numbers, the String text, the action 5thFuryOfIfrit (read as a script, WzSkillData.ActionScripts), its cast effect (WZ effect, 18 frames of 60 ms: Art["effect"],
//   CastFrames), the hit spark it plants on each mob (the WZ skill has none: it is Ifrit's storm spark, 2121005 summon/attack2/info/hit, 7 frames of 90 ms: Art["hit"], HitFrames) and the box Vectors lt/rb = 2121005
//   summon/attack2/info/range (-375,-540)..(425,15). The storm art of the spirit is in Ifrit's json (Art["attack2"], Art["attack2Special"], Info stormAttackAfter, repeat: see Ifrit.cs). An old export makes the client
//   stop at start (no art): run `export`.
// Rules (T-20261201161935; every number is read for the caster's Build: the level of the V Matrix node, never the max level):
//   Cast: only while the caster has Ifrit up (SkillTraits.NeedsIfrit; WZ req/2121005 = 30 is Ifrit's max level, so "Ifrit is up" is the check). With no Ifrit the client shows "<name> can only be used when Ifrit is summoned."
//   and the cast costs no MP and starts no cooldown; the server does nothing for a cast that comes anyway. Then it costs WZ mpCon 1000 and starts the cooldown cooltime 60 s, the character plays 5thFuryOfIfrit and the cast effect.
//   The spirit (the existing Ifrit) goes into its storm: it turns the way the caster faces, holds still and plays WZ attack2 (SummonMode.Fury), and its own attack1 does not start. Its normal attack is not changed: an attack1 that had already started at the cast still lands (its animation is cut, its damage and DoT come as always).
//   Storm: the first volley is WZ attack2 info stormAttackAfter (1560 ms) after the cast; a volley comes every WZ x (600) ms for WZ y (3) seconds from that first volley, and every Fervent Drain layer the caster has at the
//   cast (the layers the HUD shows: the mobs round him, FerventDrain.Pct learned) adds WZ t (0.6) seconds. That is 5 volleys, and one more per layer. A volley is one attack of the pipeline from Ifrit's place: WZ damage % at the level,
//   attackCount (6) hits on each of at most mobCount (12) mobs of the box lt..rb (mirrored by the way Ifrit faces), the element of the skill (fire); its hits land one tick (100 ms) after the volley is made. When the volleys are over Ifrit plays WZ special once (SummonMode.FuryEnd, 1.36 s: 15 frames, the sum of the WZ delays) and is free after it (its attack1 runs again). Its hits set off what the hit of a character's own Fire/Poison skill sets off (the user's call, 2026-12-03: Fury is cast by the character, unlike Ifrit): Ignite's wall, Creeping Toxin's pool blasts and Meteor Shower's passive, each volley
//   (up to 72 hits) rolling as any other attack of the pipeline does (no limit). The attacker is the caster and the element fire, as the CastWait of the volley carries them. Ifrit's own attack1 still sets off nothing. The
//   storm ends early when the caster dies or changes map (Ifrit hides or follows him): the volleys that are not made yet are dropped. The numbers of the cast are a snapshot, like Ifrit's attack.
//   未核实 (WZ does not say): what the common x (600) is; it is read as the time between two volleys because t (0.6 s per layer) is one of them, and the text says "Number of Attacks: 6" for each volley. The same for info x (150) and
//   y (3000) of attack2, which are not read (y is the 3 s of the common y); that the 3 s count from the first volley and not from the cast; that a volley is judged at Ifrit's place and not the caster's; and the 100 ms
//   a frame without delay gets (ExportSpec.DefaultDelay, as for Ifrit's other art). The user said (2026-12-03) that the hits of Fury set off those things; Ifrit's attack1 does not.
// Shot (the demo is a level 200 Fire/Poison character, the V node at its level; every command is `--shot <png> --map 450001010 --job 210 --skill 400021066 ...`):
//   Without Ifrit (no --step cast:2121005) the shot is the real key path: the chat shows "Elemental Fury can only be used when Ifrit is summoned.", the MP bar is full and nothing is cast.
//   With Ifrit: `--step cast:2121005 --step fly:1000 --step cast:400021066 --flyms <ms>` casts Ifrit, lets the world run 1 s (it is up and standing, its first attack1 has not started), then casts Elemental Fury and runs ms more. The `--step cast:400021066` is needed: without it the main cast (Fury) comes first, before Ifrit is up, and does nothing. --flyms 300 shows the cast effect and the start of attack2; 1700 the first volley (the numbers
//   and the sparks on the mobs; 12 mobs at most, 6 numbers each); 3000 the storm loop; 5400 the last art (special) is still playing; 7000 Ifrit stands again. A cast after about 1300 ms of run finds Ifrit's first attack1 already started: it still lands (its animation is cut, its damage and DoT come as always), and its DoT then shows layers on the buff bar that are not the cast's.
//   `--step fly:2800` in place of `--step fly:1000` lets that first attack poison three mobs before the cast: they are 3 Fervent Drain layers
//   (the demo has Fervent Drain), the storm lasts 1.8 s more: --flyms 5400 still shows the storm loop, 7600 shows it over (about 120 ms of the last art are left). The tests count the volleys (FirePoisonFuryTests).
//   The shots have Fury's own hits set off the demo's Ignite chance (the user's call, 2026-12-03: Fury hits trigger): the fire walls it starts poison mobs (none yet at --flyms 1700, so 0 layers there; some by 3000), which shows as Elemental Drain layers on the buff bar and as DoT marks on the mobs (no --ignite needed).
//   未核实: the order of the special art (it is read as the last art of the storm: a burst that fades into Ifrit standing, the last of its 15 frames), and the place of the art (all of it is drawn on its WZ origin at Ifrit's feet).
//   A client that enters the map during the storm does not see it (it gets Ifrit as standing until the next act): the known limit of every act of a summon (SummonFx).
[Skill(WzSkillData.ElementalFury, StatTables.FirePoisonMage, Page = 4, Slot = 2)]
public sealed class ElementalFury : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NeedsIfrit;

    public override ExportSpec Export { get; } = new ExportSpec().NoHit()
        .LateVector("summon/attack2/info/range/lt", "lt", WzSkillData.Ifrit).LateVector("summon/attack2/info/range/rb", "rb", WzSkillData.Ifrit);
}
