using MushTown.Shared;

namespace MushTown.Client;

// What one --shot asks for. Program.cs parses the command line into this record and checks it; MushTownGame reads it.
// Path null means no shot. The notes of each option are in Program.cs (the header comment and the usage).
// One bit, five switches (T-20261221233534): whether Path is set also switches the texture mode, the sound, the rng seed and
// whether Update runs — the root of the live/shot/test surrogate drift. A shot proves only the posed picture (layout, chosen
// art, layer order, text). It does NOT prove the load manifest, sound, real time passing, real input or real networking;
// those five need a live hand test or the matching logic test (the empty-ShotOptions tests run live semantics but quiet,
// with substituted input).
public sealed record ShotOptions
{
    public string? Path { get; set; } // --shot <file.png | file.jpg | file.jpeg>: the extension picks the format
    public int Map { get; set; } = 10000; // --map
    public int MapMs { get; set; } // --mapms <ms>: the map Spine animations' time in a shot (0 = first frame)
    public int Spine { get; set; } // --spine <id>: preview that Boss Spine rig (0 = none)
    public string? SpinePage { get; set; } // --spinepage <key>: that phase page instead of the main page (--spine or --bossmob)
    public string? SpineAnim { get; set; } // --anim <WZ action or skeleton animation>: the preview frame (--spine), or the staged action (--bossmob)
    public int? SpineMs { get; set; } // --ms <ms>: the previewed/staged animation time (null = 0)
    public bool NoFlip { get; set; } // --noflip (with --spine and --anim): preview the setup flips, ignoring the flip timelines
    public int BossMob { get; set; } // --bossmob <id>: stage that Spine mob in the map (0 = none)
    public (int X, int Y)? BossAt { get; set; } // --bossat <x,y>: the staged mob's feet
    public int? BossHp { get; set; } // --bosshp <1..100>: the staged mob's HP percent (null = 100)
    public string? BossHide { get; set; } // --bosshide <slot[,slot...]>: hide these slots
    public int BossMark { get; set; } // --bossmark <1..10>: Poison Chain mark layers over the staged mob
    public long BossDmg { get; set; } // --bossdmg <n>: one real hit on the staged mob (a damage number; never kills)
    public (string Action, int[] Xs)? BossWarn { get; set; } // --bosswarn <action>:<x,...> (with --bossmob): that attack's ground picture at each x, on the body's ground, at --ms
    public string? BossFx { get; set; } // --bossfx <effect>[:<animation>]: play one WZ spine_effect child of the staged mob
    public int? BossFade { get; set; } // --bossfade <0..100>: the staged body's spawn-fade opacity percent (null = solid)
    public int? BossCastFx { get; set; } // --bosscastfx <skillId>: spawn that skill's cast effect at the staged boss's feet (the front-layer shot)
    public int? EyeFade { get; set; } // --eyefade <0..100>: stage the eaten Eye's ground shadow at that opacity percent (null = no shadow)
    public bool EyeThrow { get; set; } // --eyethrow (with --map whose altar exists): stage the Eye mid-throw (half-way through the 400 ms drop throw, before any fade)
    public bool BossArms { get; set; } // --bossarms (with --bossmob): stage the fight's eight arms (8800103..8800110) at the staged body's own origin, solid
    public bool BossRegen { get; set; } // --bossregen (with --bossarms): stage the arms mid-regeneration (their regen/arm_create shaping, 0.3 s into its 2 s)
    public int[] ArmSlam { get; set; } = Array.Empty<int>(); // --armslam <1..8,...> (with --bossarms): these arms (Arm N = mob 8800102+N) play their slam, at --ms
    public int[] ArmClap { get; set; } = Array.Empty<int>(); // --armclap <1..3,...> (with --bossarms): the arms of those rows (1 upper, 2 middle, 3 lower) play their clap, at --ms
    public (string Action, int Arm)? ArmGrab { get; set; } // --armgrab <hold|hold_stand|hold_fail>:<arm> (with --bossarms): that grab arm plays it at --ms, the player in its hand
    public bool BossStatues { get; set; } // --bossstatues (with --bossmob): stage the body's ten statues (8800111..8800115 twice each), solid
    public bool BossPetrified { get; set; } // --bosspetrified (with --bossmob): stage one petrified regen mob (8800130) beside the body, solid
    public bool BossFlame { get; set; } // --bossflame (with --bossmob): stage the fight's Fury's Flame first stage (8800117) on its fixedPos ground and stand the side platforms (their shown state)
    public bool BossFlame2 { get; set; } // --bossflame2 (with --bossmob): stage the flame's revive stage (8800120) instead of 8800117, no side platforms
    public bool BossWall { get; set; } // --bosswall (with --bossmob): stage the fight's Stone Wall (8800118) at the staged body's ground spot, solid
    public int BossPreload { get; set; } = -1; // --bosspreload <n> (with --travel <bossMap>): hold the black beat after n preload steps
    public int Travel { get; set; } // --travel <id>: travel to that map first (the world map travel)
    public string Action { get; set; } = "stand1"; // --action
    public int Frame { get; set; } // --frame
    public bool FacingRight { get; set; } // --facing right
    public int? Skin { get; set; } // --skin <0..42>: the shot demo's skin (null = not passed)
    public string? Screen { get; set; } // --screen
    public (int X, int Y)? Hover { get; set; } // --hover <x,y>: where the shot puts the mouse
    public bool Press { get; set; } // --press (needs --hover): the mouse button is held down on that point, so the button there draws its pressed art
    public int Talk { get; set; } // --talk <npc>: which NPC the talk shot opens
    public int Job { get; set; } // --job <id>: which class the shot poses (stat and skill shots: the demo plays it)
    public int SkillTab { get; set; } = 1; // --skilltab: which tab the skill window opens on (0 beginner, 1 Warrior, ...)
    public EnhancePage? Tab { get; set; } // --tab <star|flame|potential|trace>: which page the enhancement window opens on (null = Star Force)
    public bool FlameTiers { get; set; } // --flametiers (with --screen equipui or enhance): the staged flame lines are four lines of tiers T4, T5, T6 and T7, in an unsorted order (the page and the Black flame's screen sort them by name and color them by tier)
    public int FlameRoll { get; set; } = -1; // --flameroll <seed> (with --screen equipui or enhance): the flame lines are a real Flame.RollFlame of that seed, per piece (-1 = staged lines)
    public bool Weapon { get; set; } // --weapon (with --screen enhance): the posed piece is the worn weapon, not the first worn piece
    public bool FlamePct { get; set; } // --flamepct (with --screen equipui or enhance): the staged flame lines are the percent set (All Stats, Boss Damage, Damage, Speed, Jump, Max MP) instead of the point set
    public bool Flame { get; set; } // --flame (with --screen equipui): the worn gloves also carry the staged flame lines
    public PotentialGrade Potential { get; set; } // --potential <rare|epic|unique|legendary> (with --screen equipui): every worn piece carries that grade and the three staged potential lines (None: no potential)
    public int Twin { get; set; } = -1; // --twin <plain|strong> (0 plain, 1 strong): the enhancement shot shows one of two same-kind gloves in the bag
    public string? Fx { get; set; } // --fx <success|fail|destroy|protected|fullwait|fullsuccess|fulldestroy|potchoice|potchoiceflip|potchoicerank|potshow|potrankup|flameeternal|flameblack|flamechoice|flamekeepold|flamekeepnew> (with --screen enhance): a result show of a Star Force attempt, the show of a Flame reroll, the keep/replace screen of a Bright Cube or a Black flame, at the --flyms moment (null = none)
    public int Stars { get; set; } = -1; // --stars <0..30>: the enhancement shot's staged star count (default 17)
    public long Mesos { get; set; } = -1; // --mesos <n> (with --screen enhance): the purse of the shot's character (-1 = the saved one)
    public int BLevel { get; set; } = -1; // --blevel <0..60>: the level of every boost node of the shot's character (Matrix boost nodes; -1: they stay at their free level, 0)
    public int CLevel { get; set; } = -1; // --clevel <0..30>: the level of every common V node of the shot's character (Mana Overload, Ethereal Form...; -1: they stay at their free level, 0)
    public int VLevel { get; set; } = -1; // --vlevel <0..30>: the level of the DoT Punisher node of the shot's character (the other V nodes stay at their free level); -1: all at the free level
    public bool Wear { get; set; } // --wear: the demo wears its whole EQUIP bag
    public string? WearOnly { get; set; } // --wear-only: keep only these comma-separated slots
    public int Aiticks { get; set; } // --aiticks <n>: n 100ms AI steps at the posed feet
    public bool WorldHurts { get; set; } // --worldhurts (with --aiticks): the AI steps apply the world's Hurts (dodge roll forced to 1): a mob's attack lands on the demo
    public int Deaths { get; set; } = -1; // --deaths <0..5>: the death count of a boss battle map (-1: the room's own, 5)
    public bool Revive { get; set; } // --revive (with --screen death): the OK button is pressed after the death (the real Revive)
    public bool BossKill { get; set; } // --bosskill: the boss body of the battle map is summoned and killed, so the room is in its after-kill time
    public int BossCharge { get; set; } = -1; // --bosscharge <ms>: the real fight of the battle map with all eight arms slain (stage 2), ms after its first charge started
    public (string Move, int Ms)? BossBody { get; set; } // --bossbody <slam|safe|rocks|dive>:<ms>: a body move of the real stage 3, ms after its slam box, its first rock or its dive started
    public bool Hit { get; set; } // --hit
    public bool Drop { get; set; } // --drop: swing until the first kill, show its drops
    public long Dmg { get; set; } // --dmg <n>: one posed floating damage number
    public int? DmgSkin { get; set; } // --dmgskin <id>: that number's skin
    public bool Crit { get; set; } // --crit
    public bool Hurt { get; set; } // --hurt: the player takes one posed hit
    public bool HurtBlink { get; set; } // --hurtblink: the same arc in the purple flash step
    public bool HurtPre { get; set; } // --hurtpre: the same stage before the hit
    public bool HurtMiss { get; set; } // --hurtmiss: the touch dodges
    public int Skill { get; set; } // --skill <id>: 0 means no skill pose
    public bool Down { get; set; } // --down: press Down with the --skill key (Erda Shower places the Erda Fountain)
    public bool Weak { get; set; } // --weak: the --skill cast lands on mobs already marked by Elemental Weakness
    public bool Ignite { get; set; } // --ignite: the --skill cast has Ignite's chance 100% (the wall starts)
    public bool Sturdy { get; set; } // --sturdy: the --skill pose's mobs have 1000 times their HP and the cast has no Ignite and no Meteor Shower chance (a long pose: Poison Chain)
    public bool Meteor { get; set; } // --meteor: the --skill hits have Meteor Shower's passive chance 100% (every mob hit takes a meteor)
    public int Flyms { get; set; } // --flyms <ms>: the world runs this long after the --skill cast (effect, attack frame, ball, explosion, numbers)
    public int Standoff { get; set; } // --standoff <px>: how far from the first mob a WZ --skill caster stands (0 = the default 250)
    public int ComeIn { get; set; } // --comein <ms>: the mobs move under the orbs that wait this long after the --skill cast (with --standoff above 250)
    public int Mp { get; set; } // --mp <n>: the character's MP before a --skill cast (0: as it is)
    public bool NoFx { get; set; } // --nofx: the skill effects are not drawn (the body pose of a buff shows alone: its cast effect covers the character)
    public int OwnFx { get; set; } = 100; // --ownfx <0..100>: the opacity of my skill effects (a shot never takes the saved setting)
    public int OtherFx { get; set; } = 100; // --otherfx <0..100>: the opacity of the other players' skill effects
    public bool PeerFx { get; set; } // --peerfx: another player beside the caster casts the same --skill at the same moment
    public bool NoShake { get; set; } // --noshake: the screen shake is off
    public PlayerStatus? Status { get; set; } // --status <stun|slow|reverse|poison|blind>: the status is on the character; with --peer another player beside him has the other one
    public int MinionHit { get; set; } // --minionhit <8800113..8800116>: that summon's hit on the character; with --peer on another player beside him
    public bool MobPower { get; set; } // --mobpower (with --bossstatues): the Boogies' power-up on the statues
    public int PotionCd { get; set; } // --potioncd <1..10>: the potion cooldown of the map has that many seconds left (a map with consumeItemCoolTime)
    public string? Lock { get; set; } // --lock <swing|rope>: a --skill buff is pressed in the middle of a swing (dropped: the attack lock), or hanging on the rope or ladder at --at (cast; --move holds a direction key: the climb covers the cast pose)
    public bool Move { get; set; } // --move: the character is walking right when a --skill buff is cast (the walk covers the cast pose)
    public bool Peer { get; set; } // --peer: show another player for a skill, rope or death shot; the peer State goes through ApplyRemote
    public int Hp { get; set; } // --hp <n>: the character's HP before a --skill buff cast (0: as it is; Ethereal Form is refused with the HP not above its cost)
    public int Blocks { get; set; } // --blocks <n>: after the --skill 2111011 cast, n statuses are blocked (the shield loses n layers)
    public List<ShotStep> Steps { get; set; } = new(); // --step <kind>:<n> (repeatable), or the old --ifrit, --hop and --recast turned into steps by Program.cs: the --skill pose runs them in order
    public string? Teleport { get; set; } // --teleport <left|right|up|down>: cast Teleport that way from --at
    public (int X, int? Y)? At { get; set; } // --at <x>[,<y>]: the feet x (and height) of the --teleport and --manawave poses
    public int HoldMs { get; set; } // --hold <ms>: the Left/Right key stays held this long after the --teleport cast
    public bool TeleportPre { get; set; } // --teleportpre: the stage before the cast
    public string? TeleportFrom { get; set; } // --teleportfrom <rope|swing>: the stage the --teleport cast starts from
    public string? ManaWave { get; set; } // --manawave <boost|air|float|release|timeout>: play Mana Wave from --at
    public string? Blink { get; set; } // --blink <ground|float>: cast Blink from --at (ground: the random landing; float: jump, cast in the air, show the float)
    public bool Rope { get; set; } // --rope: cast Rope Lift from --at (needs --job 210 and a node level via --clevel), run --flyms ms
    public int Mark { get; set; } // --mark <1..3>: pose that many Empirical Knowledge stacks on the nearest mob
    public int Drain { get; set; } = -1; // --drain <0..5>: pose that many Elemental Drain layers (the buff icon and the two stat rows)
    public int Aim { get; set; } // --aim <1..5>: pose that many Arcane Aim stacks (the buff bar icon and its gold count)
    public string? EquipPage { get; set; } // --equippage <pet|android>: --screen equipui opens that page instead of Equipment
    public bool ArcWin { get; set; } // --arcwin: the Arcane window is open beside --screen equipui
    public bool TotemWin { get; set; } // --totemwin: the totem window of --screen equipui is open (it is closed by default, like the game)
    public int Totems { get; set; } = -1; // --totems <0..3>: the demo wears only this many totems (boxes 1 up); -1 = all three. On --screen equipui the change shows in the totem window only with --totemwin too
    public int ExpPct { get; set; } = -1; // --exp <0..100>: the character of --screen stat200 has this share of the EXP the level needs (the EXP bar and its tip)
    public bool PassiveLv { get; set; } // --passivelv: the demo character has a Passive Skills +Level Inner Ability line (only with --screen skill)
    public int CdSkip { get; set; } // --cdskip <1..100>: the demo character has a Cooldown Skip Inner Ability line of this percent (0: none)
    public int Cdr { get; set; } // --cdr <1..30>: the demo character wears a hat with a Cooldown -N sec potential line (0: no hat)
    public int Timers { get; set; } = -1; // --timers <0..239>: stage the countdowns (0 stages nothing; above 0 the shield is spent and its cooldown aged to that many seconds left)
}

// One step of the --skill pose, in the order they run: cast:<id> casts that skill (the --skill id is the main cast with its --flyms run; another id is a plain cast, like Ifrit before a sweep),
// fly:<ms> runs the world that long, recast:<ms> casts again and runs that long (what it does depends on the --skill, see GameShot.cs), hop:<map> changes map (Ifrit comes along),
// die:<ms> the character dies (his Ifrit hides) and the world runs that long, revive:<ms> the character presses the revive button (the real Revive: the town of the map) and the world runs that long, lift:<px> puts the character that many px up in the air (a jump: no world run, a fly step follows) and land:<ms> puts him back on his ground and runs the world that long, slay:<ms> kills every mob of the map at once (no drops, no respawn) and runs the world that long.
// Without a cast of the --skill in the list the main cast runs first.
public enum ShotStepKind { Cast, Fly, Recast, Hop, Die, Revive, Lift, Land, Slay }

public readonly record struct ShotStep(ShotStepKind Kind, int Arg)
{
    // "cast:2121005", "fly:2000": the kind, a colon and a positive number
    public static bool TryParse(string text, out ShotStep step)
    {
        step = default;
        string[] part = text.Split(':');
        ShotStepKind? kind = part[0] switch { "cast" => ShotStepKind.Cast, "fly" => ShotStepKind.Fly, "recast" => ShotStepKind.Recast, "hop" => ShotStepKind.Hop, "die" => ShotStepKind.Die, "revive" => ShotStepKind.Revive, "lift" => ShotStepKind.Lift, "land" => ShotStepKind.Land, "slay" => ShotStepKind.Slay, _ => null };
        if (part.Length != 2 || kind == null || !int.TryParse(part[1], out int arg) || arg <= 0) return false;
        step = new ShotStep(kind.Value, arg);
        return true;
    }
}
