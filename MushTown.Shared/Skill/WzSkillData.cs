namespace MushTown.Shared;

// One skill read straight from the WZ skill node (the Fire/Poison line): the numbers of every level
// (the common formulas, already worked out), the rectangles, the flags, and the tooltip text at max
// level. This is a table of its own: the plain SkillData is a hand-made feel table and is not
// extended. Energy Bolt is cast (the ball flies, the rectangle and the segments judge on arrival, the art); Flame Orb and Explosion are cast (no ball:
// the rectangle judges at the body action's attack frame); Meditation is a passive (MATT, always on); Elemental Adaptation is cast (a shield of
// StatusShield layers, Fighter.TryBlockStatus; its status and elemental resistance are always on, WzSkillStats.Modifiers); Teleport is cast (TeleportRules);
// Magic Guard, Elemental Weakness, Magic Armor and MP Boost take effect; Mana Wave is cast.
// The frame meta of one art: per frame, the origin (x, y: the point of the png that sits on the anchor) and the delay in ms.
public sealed class WzArt
{
    public int[][] Origins { get; set; } = Array.Empty<int[]>();
    public int[] Delays { get; set; } = Array.Empty<int>();
    public List<string> Frames { get; set; } = new(); // the png paths, only for art that is not in a frame list of its own (Mana Wave's slow fall)
    public int LeadMs { get; set; } // the delays of the blank frames before the first picture (WZ frames with no origin); the aura loop waits them at the start of every cycle (MushTownGame.AuraFrame: the cycle is LeadMs + the frame delays, the first LeadMs draws nothing)
    public int Z { get; set; } // the WZ z of the art (below 0: behind the avatar); the aura layers use it (Mana Overload's special0 is -2)
}

public sealed class WzSkillData
{
    // 200 Magician.
    public const int EnergyBolt = 2001008;
    public const int Teleport = 2001009;
    public const int ManaWave = 2001011;
    public const int ManaWaveFloat = 2001012; // Mana Wave's held slow fall: a child node of 2001011 (WZ has no link, see ExportSpec.Child in ManaWave.cs)
    // 210 Wizard (Fire/Poison): the 2nd job passives.
    public const int MpEater = 2100000;
    public const int SpellMastery = 2100006;
    public const int HighWisdom = 2100007;
    public const int ElementalDrain = 2100009;
    public const int AgileMagic = 2100011;
    // 210 Wizard (Fire/Poison): the 2nd job actives.
    public const int Meditation = 2101001;
    public const int FlameOrb = 2101004;
    public const int PoisonBreath = 2101005;
    public const int Ignite = 2101010; // a passive that may start a fire wall at a fire hit; the wall's own node in WZ is IgniteWall (its art)
    public const int IgniteWall = 2100010;
    public const int WallTiles = 3; // the fire wall's looping art: Art["tile0"]..Art["tile2"]
    // 211 Mage (Fire/Poison): the 3rd job passives.
    public const int BurningMagic = 2110000;
    public const int ElementAmplification = 2110001;
    public const int MagicCritical = 2110009;
    public const int ElementalDecrease = 2110015;
    public const int TeleportBoost = 2110016;
    // 211 Mage (Fire/Poison): the 3rd job actives.
    public const int Explosion = 2111002;
    public const int PoisonMist = 2111003;
    public const int ZoneTiles = 9; // a ground zone's looping art: Art["tile0"]..Art["tile8"]
    public const int ElementalAdaptation = 2111011;
    // Creeping Toxin: a summon (a totem) that makes a pool of poison. Its art is the summon node (Art["summoned"], Art["stand"], Art["die"]) and the pool tiles
    // Art["tile<kind>_<phase>_<layer>"]: ToxinTileKinds kinds, each with the phases of ToxinPhases, each phase with ToxinLayers lists that play together.
    public const int CreepingToxin = 2111013;
    public const int CreepingToxinBlast = 2111014; // its blast: a child node of 2111013 (WZ has no link, see ExportSpec.Child in CreepingToxin.cs); its effect is Art["blast"] of the parent
    public const int ToxinTileKinds = 4;
    // How the pool of a totem spreads (the user's decision, 2026-11-21, from the video; WZ names none of these fields, so all of it is 未核实): in steps. The first pool (the middle one, under the
    // totem) comes up ToxinFirstPoolMs after the totem (the video: 1.1 s). Then, every subTime ms (WZ 900: the video shows a batch about every 0.9 s), the pool grows u px (WZ 200: the video's batch
    // is about 180 px and u is the width of the 200 px puddle) to each side, ToxinSteps times (the user: "4 pools to each side"; we read it as 4 steps to each side, past the middle pool). So a
    // pool reaches half the middle puddle plus ToxinSteps x u px to each side (ToxinPoolLayout.Reach), cut at the platform edge. The user looks at the effect and tunes it.
    public const int ToxinSteps = 4;
    public const int ToxinFirstPoolMs = 1100;
    // The totem stands this far in front of the caster (the video: about 100 px, 2.7 body widths of the 37 px body in its picture; the picture's scale to the game is unknown, 未核实).
    public const int ToxinFrontPx = 100;
    // A pool blast (the child 2111014) bursts in the air, not on the floor (the user, 2026-12-01; T-20261201181801): its effect art is centred on its WZ origin, and its WZ box (lt -190,-170 rb 190,170) is
    // centred on that origin too, so the effect and the damage box rise together by this much above the pool's floor. Measured from the video (BV1qv4y1v7tK, 3:50): the white core of the burst stands about
    // 80 px of the video above the floor, the picture shows the game at 0.56 of its size, so about 140 game px (未核实: the picture has no scale mark and the lower part of the burst is hidden by the foreground; the readings from the core, the top edge and the bottom edge were 144, 79 and 167 px, so the error is about 30 px).
    public const int ToxinBlastRisePx = 140;
    // Two times WZ writes as bare numbers: the field y of Creeping Toxin (120) is the wait before a pool that blew up grows back, and the field y of its blast (60) is the wait between a blast and
    // the blasts it sets off. WZ does not name them and gives no unit: we read them in 10 ms (1200 ms and 600 ms), which is what the video of the skill shows (~1.2 s, ~0.5-0.7 s) (未核实).
    public const int ToxinWzUnitMs = 10;
    // The width of the flat puddle (layer 0) of the four tile kinds, from the pictures: the pool is laid out in pieces of these widths (ToxinPoolLayout).
    public static readonly int[] ToxinPoolWidths = { 88, 88, 200, 264 };
    public const int ToxinLayers = 2;
    public static readonly string[] ToxinPhases = { "start", "loop", "end", "end2" };
    public static string ToxinTile(int kind, string phase, int layer) => $"tile{kind}_{phase}_{layer}";
    public const int TeleportMastery = 2111007; // a passive that strikes at the Teleport landing (a trigger: no key, no body action)
    // 212 Arch Mage (Fire/Poison): the 4th job passives. Infinity and Arcane Aim add final damage / DEF ignored and a clock;
    // Buff Mastery adds magic attack, buff time and knockback resistance; Fervent Drain adds final damage for each DoT (the
    // same entry as Elemental Drain).
    public const int Infinity = 2120004;
    public const int ArcaneAim = 2120010;
    public const int BuffMastery = 2120012;
    public const int FerventDrain = 2120014;
    // 212 Arch Mage (Fire/Poison): the 4th job actives. Mist Eruption explodes the caster's own Poison Mist zones; its body action
    // mistEruption plays its script. Flame Sweep is a fire box on the caster (7 x 8) that burns the mobs it hits (dot 240% every 1 s
    // for 5 s); its body action paralyze plays its script.
    public const int MistEruption = 2121003;
    public const int FlameSweep = 2121006;
    // Flame Haze: a fire hit of 15 segments on ONE target that stuns and slows that target and puts a DoT on it. WZ gives it no lt/rb box and no
    // mobCount: it throws a ball at the nearest mob ahead within its range and the hit judges when the ball arrives (the leader's call, 2026-11-29).
    public const int FlameHaze = 2121011;
    // Meteor Shower: a fire cast on the whole screen (12 segments x 15 mobs, cooldown 45 s) that judges at its body action's attack frame like Flame Orb. It does not use the lt/rb box
    // (WZ 800 x 600) to pick mobs: the user's call (2026-11-29, T-20261129152021) is that it hits up to mobCount mobs of the caster's map, the nearest to the caster first (the order is the
    // leader's, 未核实: WZ does not say). WZ gives it no ball and no special: its art is the cast effect (effect, and effect0 behind the character), the hit spark, and nine meteors (tile/0..8,
    // each a fall and an explosion of ~27-31 frames of 60 ms) that the client lays out in the box round the caster, on the mobs there first (the leader's design, 2026-11-29, 未核实: WZ has
    // no layout data, see MeteorLayout), whether or not a mob stands under them. The WZ x/prop/y and effectDistance of its node are the passive's (MeteorPassive) and are not read here.
    public const int MeteorShower = 2121007;
    // Ifrit (212.img 2121005, a summon): a fire spirit that follows its caster for `time` seconds (WZ 100+50*d(x/3): 600 s at max level) and attacks the mobs near it by itself: one attack is attackCount
    // (3) hits on at most mobCount (3) mobs, each hit with the skill's damage % (WZ 150), and each mob it leaves alive gets the DoT (dot 140, every dotInterval 1 s for dotTime 2 s). The attack
    // box is WZ summon/attack1/info/range (lt, rb), in front of it; the exporter keeps it as Vectors lt/rb, and summon/attack1/info attackAfter (when the hit lands, 1080 ms after the attack starts) and
    // summon/createDelay (the wait before it comes up, 420 ms) as Info["attackAfter"] and Info["createDelay"]. Its WZ mastery (55+u(x/2): 70) replaces Spell Mastery's 50 in the one MASTERY record (the highest counts, WzSkillStats).
    // WZ has no attack interval or follow speed: MobWorld takes the attack1 animation as the interval and its own follow numbers (未核实). The frames of its summon art have no delay in WZ: the 100 ms
    // default per frame is our own (the exporter, ReadWzArt), so the attack interval is the whole attack1, 18 frames = 1.8 s (未核实).
    // What its hits do not trigger (Ignite, the pools, Meteor Shower's passive): see MobWorld.IfritTriggersIgnite.
    public const int Ifrit = 2121005;
    // Meteor Shower's passive (212.img 2120013, a Final Attack skill): when another skill hits a mob, each mob hit rolls prop % (WZ 2*x, 60 at max level) and the one that wins gets one
    // meteor that falls on it and hits it once for damage % (WZ 100+4*x, 220 at max level; the user's call, 2026-11-29). WZ gives it six falls, hit/0..5 (the pictures of the active's tile
    // frames with their own origins, one picked at random: randomHit = 1) and for each the time in ms from the start of the fall to the damage (delayShowDamage, 840..1020): the exporter
    // keeps them as Art["drop0"]..Art["drop5"] (the pictures stay under 2121007/tile<i>/) and Info["delayShowDamage<i>"]. Meteor Shower's own hits, the passive's own meteor and Ignite's
    // wall do not trigger it (the leader's call: no chain; 未核实).
    public const int MeteorPassive = 2120013;
    public const int MeteorDrops = 6; // the falls of the passive: Art["drop0"]..Art["drop5"]
    public const int MeteorTiles = 9; // the meteors: Art["tile0"]..Art["tile8"]
    // The frame of a meteor's picture whose bottom middle is where it lands (the big explosion; the later frames are the dust): MeteorLayout puts that point on the target.
    public const int MeteorImpactFrame = 17;
    // Flame Haze's special: four groups of fire bursts (WZ special/0..3, 16 frames of 90 ms each) that fall on the mob it hit. Which group and
    // where on the body is random (the leader's call, 2026-11-29: 位置随机、样式随机); the timing numbers are WzSkillData's Flame Haze's own (see FlameHazeFx).
    public const int FlameHazeGroups = 4;
    // 212 Arch Mage (Fire/Poison): the hyper skills, listed on the skill window's page IV after the other 4th job skills (page index 3, slots 10 to 19). Nine hyper passives change the numbers of Poison Mist, Flame Sweep and Mist Eruption
    // (HyperPassive); Epic Adventure is a timed self buff (a party buff in WZ: the user's call, 2026-11-18, is that a party skill works on the caster only).
    public const int PoisonMistReinforce = 2120043;
    public const int PoisonMistAftermath = 2120044;
    public const int PoisonMistCripple = 2120045;
    public const int FlameSweepReinforce = 2120046;
    public const int FlameSweepCripple = 2120047;
    public const int FlameSweepExtraStrike = 2120048;
    public const int MistEruptionReinforce = 2120049;
    public const int MistEruptionGuardbreaker = 2120050;
    public const int MistEruptionCooldownCutter = 2120051;
    public const int EpicAdventure = 2121053;
    // The two hyper skills with a mechanic of their own (page IV after the ten above, slots 20 and 21). Megiddo Flame throws blue flames (WZ SecondAtom, art from Etc.wz SecondAtom.img/atom/35) that split;
    // Inferno Aura is a toggle (SkillTraits.Toggle). Their rules are in their own files.
    public const int MegiddoFlame = 2121052;
    public const int InfernoAura = 2121054;
    // The four V skills of Fire/Poison (Skill/40002.img, vSkill 1; the skill window's page V, slots 0 to 3). Each stands at the level of its V Matrix node (LevelIn). DoT Punisher chases mobs with flame orbs (its rules are in
    // its own files); Poison Nova sends a ring of clouds (NovaFlight, its child PoisonNovaBurst is one cloud's explosion); Elemental Fury is Ifrit's storm; Poison Chain poisons two mobs and the poison stacks and explodes on its own beat (its children are the poison, PoisonChainMark, and one explosion, PoisonChainBlast; the spread and the crystal are the next ticket).
    public const int DotPunisher = 400021001;
    public const int PoisonNova = 400021028;
    public const int PoisonNovaBurst = 400021029; // the child of Poison Nova: the explosion of one cloud (Mist Eruption)
    public const int ElementalFury = 400021066;
    public const int PoisonChain = 400021101;
    public const int PoisonChainMark = 400021102; // the child of Poison Chain: the poison on a mob (the numbers of its time and its beat, the mark over the head, the crystal)
    public const int PoisonChainBlast = 400021103; // the child of Poison Chain: one explosion of the poison (damage, attackCount, mobCount, the hit art)
    // The two V skills every mage has (Skill/40002.img, vSkill 1, the job magician in WZ; the skill window's page V, slots 4 and 5): Mana Overload is a toggle that gives final damage to the skills whose WZ skillList names it and costs MP for each cast
    // of such a skill; Ethereal Form is a 3 s invincibility (its rules are in their own files).
    public const int ManaOverload = 400021000;
    public const int EtherealForm = 400021060;
    // The 14 boost skills (Skill/40000.img, vSkill 2: a Matrix boost node's skills). Each adds to the 2nd to 4th job skills its WZ psdSkill names, at the level of its node (BoostSkill). Hidden: the skill window's page V lists them after the V skills when their node has a level (JobSkills.Listed).
    public const int FlameOrbBoost = 400004177;
    public const int PoisonBreathBoost = 400004178;
    public const int IgniteBoost = 400004179;
    public const int ExplosionBoost = 400004180;
    public const int PoisonMistBoost = 400004181;
    public const int TeleportMasteryBoost = 400004182;
    public const int CreepingToxinBoost = 400004183;
    public const int FlameHazeBoost = 400004184;
    public const int MistEruptionBoost = 400004185;
    public const int IfritBoost = 400004186;
    public const int FlameSweepBoost = 400004187;
    public const int MeteorShowerBoost = 400004188;
    public const int InfernoAuraBoost = 400004189;
    public const int MegiddoFlameBoost = 400004190;
    // The common-node V skills every mage has (Skill/40000.img, vSkill 1; the matrix nodes 10000002, 10000003, 10000005, 10000006, 10000012). Each stands at the level of its node and is listed on the skill
    // window's page V only while the node has a level. Decent Sharp Eyes, Decent Hyper Body, Decent Advanced Blessing and Decent Speed Infusion are always-on passives (Sharp Eyes: crit rate/damage; Hyper Body: max
    // HP/MP %; Advanced Blessing's attack/magic attack/defense/HP/MP come from the node's WZ common fields, VMatrixData.NodePassives, its body adds nothing more; Speed Infusion's body adds the attack speed stage);
    // Arcane Overdrive is a timed buff of staged final damage that drops a stage every WZ y seconds.
    public const int SharpEyes = 400001002;
    public const int HyperBody = 400001003;
    public const int AdvancedBlessing = 400000005;
    public const int SpeedInfusion = 400000006;
    public const int ArcaneOverdrive = 400001021;
    // Decent Combat Orders (400001004, common node 10000004): an always-on passive that raises the effective level of every skill whose WZ node has combatOrders by one while its V Matrix node has a level (CombatOrdersBonus). Its asrR passive is the node's (VMatrixData.NodePassives, only at node level > 0). WZ has no mpCon/hpCon: nothing is cast or paid.
    public const int DecentCombatOrders = 400001004;
    // Rope Lift (400001000, common node 10000000): an active V skill with no damage and no mpCon that fires a hook to a platform above the caster within
    // WZ x px (700) and rises to it; the skill key again while it rises cancels (RopeLift.cs). Its all-stat node passive (+x) is VMatrixData.NodePassives.
    public const int RopeLift = 400001000;
    // Blink (400001007, common node 10000007): a random teleport; in the air it floats for WZ t seconds instead. Its float art and its
    // time/v/w numbers are the child node 400001052 (WZ has no link, see ExportSpec.Child in Blink.cs). Maple World Goddess's Blessing
    // (400001042, common node 10000025): a 60 s self buff of WZ indieDamR damage % (the damage bucket).
    public const int Blink = 400001007;
    public const int BlinkFloat = 400001052;
    public const int MapleWorldGoddessBlessing = 400001042;
    // Erda Nova (400001008, common node 10000008): a box damage skill that stuns every mob it hits for WZ time 10 s (its server file
    // gives the stun; the box is the generic one). Will of Erda (400001009, common node 10000009): a 3 s self buff that blocks
    // abnormal statuses while it runs (WZ time says 1 s, the text says 3 s: the ticket takes 3 s, 未核实).
    public const int ErdaNova = 400001008;
    public const int WillOfErda = 400001009;
    // Erda Shower (400001036, common node 10000022): a box damage skill. Its Fire/Poison numbers are the common/attackInfo/212 node
    // (damage 507+16*x, attackCount 6); its action 5thErdaShower is a body script.
    public const int ErdaShower = 400001036;
    // Erda Fountain (400001064): the hidden child of Erda Shower, a fixed summon that attacks by itself. Its numbers are read at the level
    // of the Erda Shower node (it has no node of its own). WZ invisible=1: no skill window cell.
    public const int ErdaFountain = 400001064;
    // WZ has Meditation as a buff, the user made it a passive (always on, no cast): the exporter forces its Kind, the client start checks it.
    public static readonly IReadOnlySet<int> UserPassives = new HashSet<int> { Meditation };
    public const int MagicGuard = 2000002;
    public const int MagicArmor = 2000010;
    public const int MpBoost = 2000006;
    public const int ElementalWeakness = 2000007;
    // The Explorer Magician Link (Empirical Knowledge): a permanent passive that marks the mobs the player hits. Its number
    // node is the same on the Link ids (80002762..65) and the body skill 0000255; this id is the one exported and read.
    public const int EmpiricalKnowledge = 80002762;

    // Kinds: active (cast for damage), buff (cast for a timed self effect), passive (always on once learned).
    public const int KindActive = 0;
    public const int KindBuff = 1;
    public const int KindPassive = 2;

    public int SkillId { get; set; }
    public string Name { get; set; } = "";
    public int MaxLevel { get; set; }
    public int Kind { get; set; } // KindActive / KindBuff / KindPassive
    public string ElemAttr { get; set; } = ""; // f = fire, s = poison, "" = none
    public bool Invisible { get; set; }        // not listed in the skill window
    public string Icon { get; set; } = "";
    public string Disabled { get; set; } = "";
    public List<string> Desc { get; set; } = new();   // String.wz desc
    public List<string> Effect { get; set; } = new(); // String.wz h, the numbers filled at max level
    public List<string> Actions { get; set; } = new(); // action/0.. names; the first names the body action for AttackDelayMs
    public List<ActionStep> Script { get; set; } = new(); // the body action as steps, only for a skill of ActionScripts; empty: a plain swing
    public int AttackDelayMs { get; set; } // from the action start to its attack frame, from Character.wz (ms)
    public List<string> CastFrames { get; set; } = new(); // the cast effect art (png paths), only for a damage skill
    public List<string> HitFrames { get; set; } = new();  // the hit spark art (hit/0), only for a damage skill
    public List<string> BallFrames { get; set; } = new(); // the flying ball art (ball), only for a skill that throws one (Energy Bolt)
    public List<string> SpecialFrames { get; set; } = new(); // the landing explosion art (special), only for a skill that has one (Energy Bolt)
    // The WZ origin and delay of every frame of the art that is drawn the WZ way: "effect", "hit", "ball", "special"
    // (the same order as the frame lists). The cast effect uses both its WZ delay and its WZ origin.
    public Dictionary<string, WzArt> Art { get; set; } = new();
    public Dictionary<string, string> Info { get; set; } = new(); // info/*: flags and types as written
    // Every number field of common: index 0 is level 1.
    public Dictionary<string, double[]> Common { get; set; } = new();
    // The vector fields of common (lt, rb): x, y.
    public Dictionary<string, int[]> Vectors { get; set; } = new();
    // psdWT: the passive bonus by worn weapon. Key = the weapon code (the item id / 10000 - 100: a wand is
    // 137, code 37), value = the fields of that weapon's bonus (cr = crit rate), every level like Common.
    public Dictionary<int, Dictionary<string, double[]>> WeaponBonus { get; set; } = new();
    // The nodes this skill owns (the fire wall of Ignite, the blast of Creeping Toxin...): same table, no art.
    public List<WzSkillData> Children { get; set; } = new();

    public double Value(string field, int level) => Common[field][level - 1];

    // WZ vSkill = 1: a V Matrix skill that has levels (the exporter reads only the value 1; WZ writes 2 on the boost skills, 400004177 and the like: a boost node adds to a skill, B5, and has no level of its own here). Its level is the level of its node (0 to MaxLevel; the Build carries it, see LevelKey); every other skill stands at its max level.
    public bool VSkill { get; set; }

    // WZ vSkill = 2: a boost skill (a boost node's skill: it has a level, the level of its node, but only adds to other skills: BoostSkill). Its level is VMatrixData.BoostLevel, and the Build carries it under LevelKey (VMatrixData.BoostLevels).
    public bool Boost { get; set; }

    // WZ combatOrders = 1: a skill Decent Combat Orders can push past its max level (the 4th-job actives and passives; Fervent Drain has none). LevelIn adds the Build's CombatOrders bonus to it.
    public bool CombatOrders { get; set; }

    // WZ psdSkill: the skills a boost skill adds to (a boost skill's list; every other skill's is empty). It also names the 6th job skills, which this game does not have.
    public List<int> PsdSkills { get; set; } = new();

    // The rows of the desc that WZ colours (the #c span: "Lv. 20 - Max Targets: +1"): the skill tooltip draws them in orange below the description. A boost skill has them; the other skills have none.
    public List<string> Milestones { get; set; } = new();

    // String.wz h as written (the #names not filled): kept for a V skill only, SkillText.EffectAt fills it at the level of the node.
    public string EffectTemplate { get; set; } = "";

    // WZ skillList: the skills this skill is linked to. In every skill that Mana Overload gives final damage to it names Mana Overload (the 2nd to 5th job attacks and their child nodes; Ignite, Inferno Aura and the passives of a hit have none).
    public List<int> SkillList { get; set; } = new();

    // WZ notIncBuffDuration: the buff duration % of the character does not lengthen this skill's time (Ethereal Form's 3 s).
    public bool NotIncBuffDuration { get; set; }

    // Where the Build carries the node level of a V skill (VMatrixData.SkillLevels puts it there; a level of 0 is not carried).
    public static PassiveKey LevelKey(int skill) => new(skill, "Level");

    // Where the Build carries that a toggle skill is on (1: on; a toggle that is off is not carried). The server reads it for a cast: Mana Overload's final damage only comes while it is on (SkillDef.JudgeNumbers).
    public static PassiveKey OnKey(int skill) => new(skill, "On");

    // Where the Build carries the skill-level bonus from Decent Combat Orders while its V Matrix node has a level (1 = +1 level). Only a CombatOrders skill adds it (LevelIn).
    public static PassiveKey CombatOrdersBonusKey => new(DecentCombatOrders, "LevelBonus");

    // The one-element bonus array, shared: CurrentBuild asks every frame and must not allocate.
    private static readonly (PassiveKey Key, int Value)[] CombatOrdersBonusOne = { (CombatOrdersBonusKey, 1) };

    // The Build's skill-level bonus from Decent Combat Orders (1 = +1 level) while its V Matrix node level is above 0; empty when the node is at level 0 (a node not invested in gives nothing). Only a CombatOrders skill adds it (LevelIn).
    public static (PassiveKey Key, int Value)[] CombatOrdersBonus(int combatOrdersNodeLevel) =>
        combatOrdersNodeLevel > 0 ? CombatOrdersBonusOne : Array.Empty<(PassiveKey, int)>();

    // Where the Build carries the Inner Ability's Passive Skills +Level (InnerAbility.Total of AbilityKind.PassiveLevel: 0 or 1; it belongs to no skill, so skill 0). Only a CombatOrders skill that is a passive adds it (LevelIn, LevelBonusFor).
    public static readonly PassiveKey PassiveLevelKey = new(0, "PassiveLevel");

    // The levels this skill is raised by: Decent Combat Orders' `orders` (0 or 1), and the Inner Ability's `passiveLevels` (0 or 1) only for a passive. Every read of the bonus goes through here, so the two add (max +2; 未核实:
    // the official range of Passive Skills +Level and whether it adds to Decent Combat Orders; the flag is the 4th job skills' CombatOrders: the passives are Infinity, Arcane Aim, Buff Mastery and Meteor Shower's passive). Numbers a passive reads at its max level (the stack chances of Arcane Aim, Infinity's s...) stay there: the same as Decent Combat Orders.
    public int LevelBonusFor(int orders, int passiveLevels) => orders + (Kind == KindPassive ? passiveLevels : 0);

    // The level this skill stands at for the caster of this Build: the node level of a V skill (0: not learned), the max level of any other skill.
    // This and Value(field, Build) are the one way a V skill reads its numbers for a caster (never MaxLevel); the generic cast path (MobWorld.WzStrike, MakeDot) reads them for every skill, and the other skills read their own effective level (LevelAt: a 4th-job passive also takes the Decent Combat Orders bonus).
    // Trap: a child of a V skill (400021029, 400021102, 400021103) is not in the Build and its VSkill is False, so child.Value(field, build) silently reads it at its max level. A child must read child.Value(field, parent.LevelIn(build)).
    // A CombatOrders skill (a 4th-job skill; WZ never sets combatOrders on a V or boost skill) also takes the Build's Decent Combat Orders bonus: its effective level may pass its max level (30 -> 31).
    public int LevelIn(in Build build)
    {
        int level = VSkill ? build.Passive(LevelKey(SkillId)) : MaxLevel;
        return CombatOrders ? level + LevelBonusFor(build.Passive(CombatOrdersBonusKey), build.Passive(PassiveLevelKey)) : level;
    }

    // The effective level of this skill when its Decent Combat Orders bonus is `levelBonus` (0 or 1) and the Inner Ability's `passiveLevels` (0 or 1: LevelBonusFor): a CombatOrders skill reads that many levels higher, every other skill stays at its max level. The stat and passive read points that have no Build (WzSkillStats.Modifiers, SkillDef.Passives) use this. A caller that already has the value LevelBonusFor added up (SkillDef.Passives) passes it as `levelBonus` and 0 as `passiveLevels`.
    public int LevelAt(int levelBonus, int passiveLevels = 0) => CombatOrders ? MaxLevel + LevelBonusFor(levelBonus, passiveLevels) : MaxLevel;

    // The number of a field at the caster's level. A V skill at level 0 has no numbers: a cast of it is a foreign client's (the client does not cast it, SkillCost.Pay), it fails loud.
    public double Value(string field, in Build build) =>
        LevelIn(build) is var level and > 0 ? Value(field, level) : throw new InvalidDataException($"skill {SkillId} is at level 0: it has no numbers");

    // The skills whose WZ action is played as a script (steps of other actions, see ActionScript): the exporter reads their steps into Script. The other skills still play a plain swing.
    public static readonly IReadOnlySet<int> ActionScripts = new HashSet<int> { EnergyBolt, FlameOrb, PoisonBreath, Explosion, PoisonMist, ElementalAdaptation, FlameSweep, MistEruption, MeteorShower, MegiddoFlame, DotPunisher, PoisonNova, ElementalFury, PoisonChain, ManaOverload, EtherealForm, ErdaNova, ErdaShower, RopeLift };

    // What kind of skill this is: the Traits of its main class (SkillDef.Traits). A ground zone (Poison Mist): the cast puts the lt..rb box on the ground for `time` seconds and the box hits everything inside
    // once each period, instead of judging a single swing; such a skill has no mobCount and no attackCount in its file. A pool totem (Creeping Toxin) puts a totem (SummonUnit) on the ground that makes a pool zone that
    // lives as long as it does. An attack summon (Ifrit) is the summon that moves and attacks.
    [System.Text.Json.Serialization.JsonIgnore] // not a field of the exported json (it was IsGroundZone, IsSummon and IsIfrit there: an old json still holds them, the loader ignores them)
    public SkillTraits Traits => SkillRegistry.Default.Find(SkillId)?.Traits ?? SkillTraits.None;

    // A key press turns this skill over (a toggle: on and off; Ethereal Form: the same key brings the character back): a held key must not repeat it, or the second frame of one press would turn it back. Read from the traits, no id.
    [System.Text.Json.Serialization.JsonIgnore] // not a field of the exported json
    public bool TurnedOverByPress => (Traits & (SkillTraits.Toggle | SkillTraits.Invincible)) != 0;

    // The curve of this skill's ball (SkillDef.CurveOf), or null for a straight ball.
    [System.Text.Json.Serialization.JsonIgnore] // not a field of the exported json
    public CurveFlight? Curve => SkillRegistry.Default.Find(SkillId)?.CurveOf(this);

    // The motion numbers of the force atom the skill's orbs fly by (the eight Info keys the exporter copies from Etc ForceAtomInfo.img/<n>: firstImpactMin.. startDelayMax; DoT Punisher). The two start delays are one number.
    [System.Text.Json.Serialization.JsonIgnore] // not a field of the exported json
    public AtomMotion Motion => new(MotionInfo("firstImpactMin"), MotionInfo("firstImpactMax"), MotionInfo("secondImpactMin"), MotionInfo("secondImpactMax"), MotionInfo("angleMin"), MotionInfo("angleMax"), MotionInfo("startDelayMin"));

    private int MotionInfo(string key) => int.Parse(Info[key], System.Globalization.CultureInfo.InvariantCulture);

    // A summon with a WZ move list follows its owner: it goes with the owner to another map. (未核实: that a WZ move list means "follows its owner" is the developer's inference; no document says it.) One without it (the totem) stays where it is and is taken away when its owner leaves the map.
    public bool Follows => Art.ContainsKey("move");

    // WZ info/showFromTheOrigin = 1: the cast art (effect, effect0, effect1) is drawn where the summon comes up, not at the caster's feet (未核实: no document defines the field. The developer scanned the local Skill WZ: the skills that have it are the summons
    // Ifrit, Elquines, Silver Hawk and Golden Eagle and the Beholder's buffs, whose art comes from the summon; the totem and the other summons have none. In the repo's assets only Ifrit has it).
    public bool ShowsAtSummon => Info.TryGetValue("showFromTheOrigin", out var v) && v == "1";

    // The x where the summon of a cast by a caster at casterX comes up: the totem in front of the caster, a summon that follows behind him.
    public float SummonX(float casterX, bool facingRight) => Follows ? SummonUnit.StartX(casterX, facingRight) : ToxinPoolLayout.TotemX(casterX, facingRight);

    // A skill with no box (no lt/rb in WZ) is single-target: it hits the nearest mob ahead within its range (Flame Haze). WZ gives such a skill
    // no mobCount and no box.
    public bool IsSingleTarget => !Vectors.ContainsKey("lt");

    // How far ahead a skill looks, in px: the WZ range at max level (or the box half-width when a file has no range). A ball reads it as the end of its
    // flight; the single-target Flame Haze reads it as both the search reach and the end of the no-target flight; a skill with no ball and a box judges on
    // the caster without a reach.
    public float Reach() => Common.TryGetValue("range", out var range) ? (float)range[MaxLevel - 1] : Math.Max(-Vectors["lt"][0], Vectors["rb"][0]);

    // The slow fall (child 2001012) keeps two arts, special and specialAffected, of three frame lists each (Art["special0"]..
    // Art["specialAffected2"]); the three lists of one art play together.
    public const int FloatLists = 3;

    public IEnumerable<WzArt> FloatArt(string name) => Enumerable.Range(0, FloatLists).Select(i => Art[name + i]);

    // No code reads it any more (SkillValidator checks the lists by the spec of Mana Wave), but it is a json field of every exported skill: kept so the export stays file by file the same.
    public bool HasFloatArt => new[] { "special", "specialAffected" }.All(name => Enumerable.Range(0, FloatLists).All(i =>
        Art.TryGetValue(name + i, out var a) && a.Frames.Count > 0 && a.Frames.Count == a.Origins.Length && a.Frames.Count == a.Delays.Length));

    // Journey client's attack-frame rule: a frame whose raw delay is positive is the attack frame, and its
    // time is the sum of the absolute delays of the frames before it. A missing or zero delay counts as
    // 100 ms; the first positive frame wins. The caller reads the raw delays from Character.wz/<action>.
    // Energy Bolt's -60, -330, +270 gives 60 + 330 = 390 ms.
    public static int AttackDelayFrom(IReadOnlyList<int?> frameDelays)
    {
        int total = 0;
        foreach (int? raw in frameDelays)
        {
            if (raw is > 0) return total;
            total += Math.Abs(raw is null or 0 ? 100 : raw.Value);
        }
        throw new InvalidDataException("action has no attack frame (no positive delay)");
    }

    // The element of the attack: "" is none (it hits like a physical attack), f fire, s poison. Any other
    // letter has no case yet (the next jobs add theirs): it fails loud.
    public AttackElement Element() => ElemAttr switch
    {
        "" => AttackElement.Physical,
        "f" => AttackElement.Fire,
        "s" => AttackElement.Poison,
        _ => throw new InvalidDataException($"skill {SkillId} has the element {ElemAttr}, not handled yet"),
    };

    // The vertical part of the WZ box: [lt.y, rb.y] relative to the box origin overlaps the mob body
    // [feetY - bodyH, feetY]. Edges count as inside.
    public bool BodyOverlapsY(float feetDy, int bodyH)
    {
        var lt = Vectors["lt"];
        var rb = Vectors["rb"];
        return feetDy >= lt[1] && feetDy - bodyH <= rb[1];
    }

    // The WZ box lt..rb against a mob body: x is the feet point, y is [feetY - bodyH, feetY].
    // The box is written for a caster that faces left (the raw art faces left), so a caster that faces
    // right mirrors x. Edges count as inside.
    public bool InBodyRect(float dx, float feetDy, int bodyH, bool facingRight)
    {
        if (facingRight) dx = -dx;
        var lt = Vectors["lt"];
        var rb = Vectors["rb"];
        return dx >= lt[0] && dx <= rb[0] && BodyOverlapsY(feetDy, bodyH);
    }
}
