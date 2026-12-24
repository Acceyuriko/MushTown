namespace MushTown.Shared;

// Names a skill's main class (one per skill, in MushTown.Shared; the skill's own header comment lives there). Job is a StatTables job id; Page is the job page 0..4 (I to V, the index
// JobSkills.Pages uses) and Slot the place in the page (the page lists its skills by Slot). Hidden: in the registry, but on no skill page (Elemental Weakness, Empirical Knowledge). Job 0 means no job (a link skill).
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class SkillAttribute : Attribute
{
    public SkillAttribute(int id, int job)
    {
        Id = id;
        Job = job;
    }

    public int Id { get; }
    public int Job { get; }
    public int Page { get; init; }
    public int Slot { get; init; }
    public bool Hidden { get; init; }
}

// What a skill is, besides its WZ numbers (what the server and the client read where they used to look an id up in a set). GroundZone: the cast puts its lt..rb box on the ground (Poison Mist): the box
// hits what is inside every period, and hits once when it starts. PoolTotem: a totem on the floor that makes a pool (Creeping Toxin). AttackSummon: a summon that flies after its owner and attacks by itself (Ifrit).
// NoHitTriggers: the hits of this skill do not set off what a hit sets off (Ignite's wall, Creeping Toxin's pool blasts, Meteor Shower's passive; the user's call, 2026-11-29: Ifrit, a summon; Elemental Fury, cast by the character, does set them off: 2026-12-03).
// WholeMap: the cast judges every mob of the map, not only the ones in its lt..rb box (Meteor Shower; the user's call, 2026-11-29). JudgedLikeActive: a passive that the client casts and the server judges like an
// active skill (Teleport Mastery, at the Teleport landing). TimedBuff: a self buff with a clock (WZ time seconds) that starts its cooldown at the cast and gives its WZ indieDamR as damage % while it runs (Epic Adventure).
// Toggle: a skill the key turns on and off (Inferno Aura): while on it pays WZ mpCon every second (Fighter.Toggles) and casts itself every WZ subTime ms like an active skill (the server judges each pulse), and it turns itself off when the MP is short.
// NoEffectYet: a skill that is in the registry and on its page (it shows, it can be put on a key) but whose effect is not made yet (no skill is now; the first was Poison Chain): a cast shows a notice and does nothing, it costs no MP and starts no cooldown.
// NeedsIfrit: the skill can only be cast while the caster has Ifrit summoned (Elemental Fury): with no Ifrit the client shows a notice and the cast costs no MP and starts no cooldown, and the server does nothing.
// Detonable: the zone of this skill is one that Mist Eruption can blow up (Poison Mist, Poison Nova's clouds; MushTown.Server/Skills/SkillBehavior.cs says how a zone answers). Clouds: the zone is a ring of clouds that fly out from the caster (Poison Nova): the client draws each cloud (GroundZoneFx.StartClouds; the server does not read this trait: the skill's own server class judges the clouds).
// Invincible: a TimedBuff that makes the caster invincible while it runs (Ethereal Form): it pays WZ hpCon HP, its time is WZ time (the buff duration % does not lengthen it when WZ says notIncBuffDuration), and the same key again ends it early;
// a touch of a mob does nothing to him (MushTownGame.ApplyHurt).
// Blink: a random teleport on the ground; in the air it floats for WZ t seconds instead (BlinkRules, MushTownGame.CastBlink).
// StatusImmune: a TimedBuff that blocks abnormal statuses while it runs (Will of Erda): Fighter.StatusImmune, asked first by Fighter.TryApplyStatus, so it spends no shield layer.
// NoCooldownSkip: a hyper skill (Epic Adventure, Megiddo Flame, Inferno Aura): the Inner Ability's Cooldown Skip never skips its cooldown (SkillCost.Cooldown). A new hyper skill (Fire/Poison page IV, slot 19 and after) with a cooldown must set it: a test checks.
// Bind: the hits of this skill bind the mobs (MobStatusKind.Bind); the client locks their hit1 frame 0 and draws the skill's mob art at their feet, and Burning Magic does not count a bind.
[Flags]
public enum SkillTraits
{
    None = 0,
    GroundZone = 1,
    PoolTotem = 2,
    AttackSummon = 4,
    NoHitTriggers = 8,
    WholeMap = 16,
    JudgedLikeActive = 32,
    TimedBuff = 64,
    Toggle = 128,
    NoEffectYet = 256,
    NeedsIfrit = 512,
    Detonable = 1024,
    Clouds = 2048,
    Invincible = 4096,
    Blink = 8192,
    StatusImmune = 16384,
    Bind = 32768,
    RopeLift = 65536, // a key cast that rises to a platform above (RopeLiftRules, MushTownGame.CastRopeLift): no damage, no body action; its key is press-only (a held key must not cancel the rise)
    SummonDamage = 262144, // the damage of this skill's hits comes from a summoned unit (Ifrit and its Fury storm, Erda Fountain, Creeping Toxin's pools): a Zakum arm does not let go of its held player for it
    NoCooldownSkip = 131072, // a hyper skill with a cooldown (Epic Adventure, Megiddo Flame, Inferno Aura): the Inner Ability's Cooldown Skip chance does not skip its cooldown (SkillCost.Cooldown; 未核实: one fan guide)
}

// The base of every skill's main class. The registry makes one instance of each [Skill] class (a parameterless constructor) and sets Info from its attribute.
public abstract class SkillDef
{
    public SkillAttribute Info { get; internal set; } = null!;

    public virtual SkillTraits Traits => SkillTraits.None;

    // The hidden skills whose frames this skill's own cast needs too (Erda Shower's cast with Down summons Erda Fountain): the client
    // loads these along with this skill, so the derived skill's first use has its frames. A skill with no derived skill says none.
    public virtual IReadOnlyList<int> ArtDependencies => Array.Empty<int>();

    // A skill whose ball flies a Bezier curve that follows its target instead of a straight line says how (Megiddo Flame); the default is a straight ball.
    public virtual CurveFlight? CurveOf(WzSkillData wz) => null;

    // What the export keeps of this skill's WZ node (see ExportSpec). The default is a plain damage skill; a skill that differs overrides it. The exporter and SkillValidator read it.
    public virtual ExportSpec Export => ExportSpec.Default;

    // The numbers this skill gives the judge for a cast, made from the levels and switches in the caster's Build (BoostSkill.Expand calls it on every skill at the start of a cast and puts the numbers in the Build; they are not sent):
    // a boost skill gives its node numbers, a toggle skill that is on gives the final damage it gives (Mana Overload: SkillBoost.ToggleFinal). A skill that gives none says none.
    public virtual IEnumerable<(PassiveKey Key, int Value)> JudgeNumbers(Build build, Func<int, WzSkillData> wz) => Array.Empty<(PassiveKey, int)>();

    // The percent of the max MP that each cast of a skill whose WZ skillList names this toggle skill costs while the toggle is on (Mana Overload: WZ x at its level). A skill that costs none says 0.
    public virtual int ListedCastMpPct(WzSkillData wz, int level) => 0;

    // The numbers this passive puts in the Build, read from its WZ node at max level (SkillPassives.For gathers them from every skill the character has; the Build carries them to the server).
    // A skill that is no passive, or has no number for the hit judge, says none. A skill declares its keys as static readonly PassiveKey fields of its main class.
    public virtual IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => Array.Empty<(PassiveKey, int)>();

    // The same numbers at the skill's effective level: `levelBonus` is the number of levels the skill is raised by (0..2: Decent Combat Orders' +1 and, for a passive, the Inner Ability's Passive Skills +Level, already added by LevelBonusFor). The base reads the max-level numbers; a passive whose WZ node has combatOrders overrides this and reads its node at WzSkillData.LevelAt(levelBonus) (Meteor Shower's passive, Mist Eruption's). SkillPassives.For passes the character's bonus.
    public virtual IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz, int levelBonus) => Passives(wz);

    // The stat records this skill's body adds to the stat panel and the Build while the skill is learned (a passive V skill's own effect: Decent Speed Infusion's attack speed, Decent Sharp Eyes' crit, Decent Hyper
    // Body's HP/MP %), read from its WZ node at the level it stands at (the node's level for a V skill). This is the skill body, NOT the node's WZ common passives (VMatrixData.NodePassives): those belong to the node
    // and would be counted twice here. A skill that adds no stat says none.
    public virtual IEnumerable<StatModifier> AlwaysOnStats(WzSkillData wz, int level) => Array.Empty<StatModifier>();

    // The whole time in ms of this skill's timed buff at the level and the buff duration percent the caller passes (Fighter.TryCastTimedBuff).
    // The default is WZ time seconds; a skill whose WZ time is not the real time (Will of Erda: WZ says 1 s, the text says 3 s) overrides it.
    public virtual float TimedBuffMs(WzSkillData wz, int level, int durationPct) =>
        (float)wz.Value("time", level) * 1000f * (100 + durationPct) / 100f;

    // The stat records this skill's timed buff gives while it runs (Arcane Overdrive's staged final damage; Maple World Goddess's Blessing's pure-stat share),
    // read at the node's level and the clock's elapsed ms (0 right after the cast). The character is passed for a buff whose numbers stand on the character's
    // own stats; a buff that needs no character ignores it. A skill that gives no stat says none; Epic Adventure's damage % is read the old way (WzSkillStats.TimedBuffs).
    public virtual IEnumerable<StatModifier> TimedStats(WzSkillData wz, int level, float elapsedMs, CharaSlot? chara = null) => Array.Empty<StatModifier>();

    // The checks of this skill's exported json that the spec cannot say (SkillValidator.Check runs it after the checks of the spec). Throws InvalidDataException.
    public virtual void Validate(WzSkillData wz) { }
}
