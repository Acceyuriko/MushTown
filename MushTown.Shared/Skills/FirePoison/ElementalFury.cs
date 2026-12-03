using MushTown.Shared;

namespace MushTown.Skills;

// ElementalFury (40002.img 400021066, a V skill: "Elemental Fury", the V page of the skill window (page V, slot 2)). A V skill stands at the level of its V Matrix node. The server side is
// MushTown.Server/Skills/FirePoison/ElementalFury.cs (the start) and Ifrit.cs (the storm: Ifrit's brain makes the volleys); the exporter class is MushTown.Exporter/Skills/ElementalFury.cs.
// Export:
//   Elemental Fury (400021066, page V) keeps the common numbers, the String text, the action 5thFuryOfIfrit (read as a script, WzSkillData.ActionScripts), its cast effect (WZ effect, 18 frames of 60 ms: Art["effect"],
//   CastFrames), the hit spark it plants on each mob (the WZ skill has none: it is Ifrit's storm spark, 2121005 summon/attack2/info/hit, 7 frames of 90 ms: Art["hit"], HitFrames) and the box Vectors lt/rb = 2121005
//   summon/attack2/info/range (-375,-540)..(425,15). The storm art of the spirit is in Ifrit's json (Art["attack2"], Art["attack2Special"], Info stormAttackAfter, stormGap, repeat: see Ifrit.cs). An old export makes the client
//   stop at start (no art): run `export`.
// Rules (T-20261201161935; every number is read for the caster's Build: the level of the V Matrix node, never the max level):
//   Cast: only while the caster has Ifrit up (SkillTraits.NeedsIfrit; WZ req/2121005 = 30 is Ifrit's max level, so "Ifrit is up" is the check). With no Ifrit the client shows "<name> can only be used when Ifrit is summoned."
//   and the cast costs no MP and starts no cooldown; the server does nothing for a cast that comes anyway. Then it costs WZ mpCon 1000 and starts the cooldown cooltime 60 s, the character plays 5thFuryOfIfrit and the cast effect.
//   The spirit (the existing Ifrit) goes into its storm: it turns the way the caster faces, holds still and plays WZ attack2 (SummonMode.Fury), and its own attack1 does not start. Its normal attack is not changed: an attack1 that had already started at the cast still lands (its animation is cut, its damage and DoT come as always).
//   Storm (the video measure is in .dsh/research/elemental-fury-visual.md): the first volley is WZ attack2 info stormAttackAfter (1560 ms) after the cast, then one every WZ attack2 info x (150 ms, called stormGap) until the storm is over: WZ y (3) seconds
//   from the cast (the 1.56 s lead-in is part of it) and every Fervent Drain layer the caster has at the cast (the layers the HUD shows: the mobs round him, FerventDrain.Pct learned) adds WZ t (0.6) seconds. Without layers that is 10 volleys, and 4 more per layer (3 layers: 22, 5 layers: 30). A volley is one attack of the pipeline from Ifrit's place: WZ damage % at the level,
//   attackCount (6) hits on each of at most mobCount (12) mobs of the box lt..rb (mirrored by the way Ifrit faces), the element of the skill (fire); its hits land one tick (100 ms) after the volley is made. When the volleys are over Ifrit plays WZ special once (SummonMode.FuryEnd, 1.36 s: 15 frames, the sum of the WZ delays) and is free after it (its attack1 runs again). Its hits set off what the hit of a character's own Fire/Poison skill sets off (the user's call, 2026-12-03: Fury is cast by the character, unlike Ifrit): Ignite's wall, Creeping Toxin's pool blasts and Meteor Shower's passive, each volley
//   (up to 72 hits) rolling as any other attack of the pipeline does (no limit). The attacker is the caster and the element fire, as the CastWait of the volley carries them. Ifrit's own attack1 still sets off nothing. The
//   storm ends early when the caster dies or changes map (Ifrit hides or follows him): the volleys that are not made yet are dropped. The numbers of the cast are a snapshot, like Ifrit's attack.
//   Reading of the numbers: the common x (600) is the same as t (0.6 s) in ms: the time one Fervent Drain layer adds (the user's reading, 2026-12-03; the text says "per 1 active Fervent Drain"); t is what the text prints. The text "Number of Attacks: 6" is
//   the 6 hits of each volley (the user's reading, 2026-12-03: each hit has the whole damage %, the volleys come at a fixed gap over the duration, like a storm skill that has left the caster's hand), not 6 hits for each mob in all. The time between two volleys is not in the
//   skill's numbers: it is Ifrit's WZ summon/attack2/info x (150 ms; the user chose it, 2026-12-03, after trying 120). The server tick is 100 ms: a tick holds at most one volley (150 > 100), so the volleys land on ticks 200, 100, 200, 100 ms apart (150 ms on average).
//   未核实: that the volleys come every 180 ms in the video (not 150: the tick is 100 ms, so they land 100 or 200 ms apart); that the 3 s (and the layers) count from the cast and not from the first volley (the video has the whole storm 6.1 s from the start of attack2 to its last art, with 5 layers: 3 + 5 x 0.6 = 6.0, but the layers could not be read, only the 5 fire marks
//   on the boss); whether the layers are counted at the cast (done, the user's call, 2026-12-03) or all through the storm; that a volley is judged at Ifrit's place and not the caster's; the 100 ms a frame without delay gets (ExportSpec.DefaultDelay, as for Ifrit's
//   other art); the spark placed at random (WZ attack2 info hit random 25: not done, the spark is at the middle of the mob); and the cooldown (the video's tooltip says 75 s, WZ says 60 s: the WZ is used). The user said (2026-12-03) that the hits of Fury set off
//   those things; Ifrit's attack1 does not.
// Shot (the demo is a level 200 Fire/Poison character, the V node at its level; every command is `--shot <png> --map 450001010 --job 210 --skill 400021066 ...`):
//   Without Ifrit (no --step cast:2121005) the shot is the real key path: the chat shows "Elemental Fury can only be used when Ifrit is summoned.", the MP bar is full and nothing is cast.
//   With Ifrit: `--step cast:2121005 --step fly:1000 --step cast:400021066 --flyms <ms>` casts Ifrit, lets the world run 1 s (it is up and standing, its first attack1 has not started), then casts Elemental Fury and runs ms more. The `--step cast:400021066` is needed: without it the main cast (Fury) comes first, before Ifrit is up, and does nothing. --flyms 300 shows the cast effect and the start of attack2; 1700 the first volley (the numbers
//   and the sparks on the mobs; 12 mobs at most, 6 numbers each); 2400 the storm with a volley every 150 ms (the numbers stacked and renewed all the time, the sparks never stop); 3600 the last art (special) is playing (the storm is over at 3000);
//   5000 Ifrit stands again. A cast after about 1300 ms of run finds Ifrit's first attack1 already started: it still lands (its animation is cut, its damage and DoT come as always), and its DoT then shows layers on the buff bar that are not the cast's.
//   `--step fly:2800` in place of `--step fly:1000` lets that first attack poison three mobs before the cast: they are 3 Fervent Drain layers (the demo has Fervent Drain), the storm lasts 1.8 s more (4.8 s from the cast):
//   --flyms 1700 the first volley, 3500 the storm, 5400 the last art 600 ms in (the storm is over at 4800), 6800 Ifrit stands (the last art ends at 6160). The tests count the volleys (FirePoisonFuryTests).
//   Fury's own hits roll the demo's Ignite chance (the user's call, 2026-12-03: Fury hits trigger): a fire wall that starts poisons mobs, which shows as Elemental Drain layers on the buff bar and DoT marks on the mobs. The plain shots above do not turn Ignite and Meteor Shower on (the rolls are the demo's own and fixed: none started in them).
//   `--ignite --meteor --step cast:2121005 --step fly:1000 --step cast:400021066 --flyms 2600` gives Ignite and Meteor Shower a 100% chance for the cast: a meteor falls (top left of the picture, with its dust). The Ignite wall and the pool blasts hide in the storm art; the three triggers are proved by the test Fury_Hits_SetOffIgnitePoolBlastsAndMeteor_IfritsAttack1StillDoesNot, not by the picture.
//   未核实: the order of the special art (it is read as the last art of the storm: a burst that fades into Ifrit standing, the last of its 15 frames), and the place of the art (all of it is drawn on its WZ origin at Ifrit's feet).
//   A client that enters the map during the storm does not see it (it gets Ifrit as standing until the next act): the known limit of every act of a summon (SummonFx).
[Skill(WzSkillData.ElementalFury, StatTables.FirePoisonMage, Page = 4, Slot = 2)]
public sealed class ElementalFury : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NeedsIfrit;

    public override ExportSpec Export { get; } = new ExportSpec().NoHit()
        .LateVector("summon/attack2/info/range/lt", "lt", WzSkillData.Ifrit).LateVector("summon/attack2/info/range/rb", "rb", WzSkillData.Ifrit);
}
