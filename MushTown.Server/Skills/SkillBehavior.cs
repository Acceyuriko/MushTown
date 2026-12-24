using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Names the server behavior of the skill with this id: a class in MushTown.Server/Skills/<job>/<skill>.cs, beside the skill's main class in MushTown.Shared (a skill that needs no rule of its own has none:
// the box of its WZ numbers judges it). ServerSkills finds the classes by reflection; every id must have a [Skill] class (SkillFoundationTests).
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
internal sealed class ServerSkillAttribute : Attribute
{
    public ServerSkillAttribute(int id) => Id = id;

    public int Id { get; }
}

// The rules one skill adds to the world. One instance serves every world: it holds no state (a summon's or a pool's state lives in the components it adds to the summon's object).
internal abstract class SkillBehavior
{
    // A cast of this skill reaches the world here before anything else. True: the skill took the cast (it started what the cast makes) and the box of its WZ numbers does not judge.
    // False (the default): the generic cast goes on.
    public virtual bool OnCast(CastContext c) => false;

    // The skills whose WZ node this skill needs loaded at a cast, given the caster's Build and the skill that is cast. The tick loop must not read files: a hit or a landing that comes later
    // uses these nodes, so the cast loads them (an empty list: nothing).
    public virtual IEnumerable<int> Needs(Build build, int castSkill) => Array.Empty<int>();

    // The skill whose cast this skill changes (0: none), and how: the DoT percent that skill's cast puts on a mob (MobWorld.MakeDot asks every skill that names it, in no set order: only one may change a number).
    public virtual int Modifies => 0;

    public virtual int DotPct(Build build, int pct) => pct;

    // The stun the hits of this skill put on a mob: the chance in percent and the time in ms ((0, 0): no stun).
    public virtual (int Prop, int Ms) Stun(WzSkillData wz) => (0, 0);

    // The bind the hits of this skill put on a mob: the chance in percent and the time in ms ((0, 0): no bind).
    public virtual (int Prop, int Ms) Bind(WzSkillData wz) => (0, 0);

    // The box of this skill judges its own way (the generic box is not used): returns its hits, or null to let the generic box judge. c has the numbers of the cast and, for a skill that
    // picked something in OnCast, the pick (c.Picked). It runs on the judge tick, which must not read files.
    public virtual List<MobWorld.Hit>? OnJudge(CastContext c) => null;

    // How a zone of this skill answers Mist Eruption (SkillTraits.Detonable: Poison Mist, Poison Nova's clouds). Mist Eruption picks the caster's own started zones in its box, asks each one's skill
    // CanDetonate (default: yes), tells the clients the places of the blasts at the cast, each with its number in the zone (Bursts: called once for each picked zone, at the cast; default: the one burst 0 at the middle of the zone's box), and on the judge tick asks
    // Detonate for the hits (default null: Mist Eruption's own rule, every mob in the zone's box takes the cast's damage). The zone goes after it.
    public virtual bool CanDetonate(LiveZone z) => true;

    public virtual List<(int Index, float X, float Y)>? Bursts(LiveZone z) => null;

    // The skill whose art the blast event of a Bursts place plays (default: Mist Eruption's own, the one it was given; the clouds play their own burst, c3).
    public virtual int BlastSkill(int eruption) => eruption;

    public virtual List<MobWorld.Hit>? Detonate(LiveZone z, CastContext c) => null;

    // After the generic judge of this skill (its hits are in h.Hits, the mobs it was about in h.Targets): the skill adds what it makes of the hit.
    public virtual void AfterJudge(HitContext h) { }
}

// One cast, as the world read it from the caster (every number is read at the cast: what runs later in the tick loop must not read files).
internal sealed class CastContext
{
    public MobWorld World = null!;
    public int Map;
    public float X; // the caster's feet
    public float Y;
    public bool FacingRight;
    public Random Rng = null!;
    public Build Build;
    public WzSkillData Wz = null!;
    public AttackElement Element;
    public int Pct;
    public int Attacker;
    public Dot? Dot; // the DoT of the cast (null: the skill has none)
    public List<LiveZone>? Picked; // set by OnCast of a skill that picks the zones it works on at the cast (Mist Eruption): the judge tick gets the same set back
}

// When a hit listener runs. Resolved: the end of every WZ hit of the pipeline (a cast, a zone's first hit, a Mist Eruption blast, a meteor). Judged: the end of a cast that judged a box
// (WzHits): the box exists with no mob in it, and the listener may add hits. The Judged listeners run after the Resolved ones of the same cast.
internal enum HitStage { Resolved, Judged }

// What a listener sees of the hit that set it off. Source skill: Wz and NoHitTriggers (true when its Traits say its hits set nothing off: the listener must not act, unless its own rule says otherwise).
internal sealed class HitContext
{
    public MobWorld World = null!;
    public WzSkillData Wz = null!;
    public bool NoHitTriggers;
    public bool OnItsOwn; // Resolved only: not a hit of the player's own cast (HitPipeline.Attack.OnItsOwn), so what it sets off is not either
    public AttackElement Element;
    public Build Build;
    public Random Rng = null!;
    public int Attacker;
    public int Map;
    public float CasterX;
    public float CasterY;
    public List<Mob> Targets = null!; // the mobs the hit was about (they may be dead by now: check Hp)
    public float OriginX; // Judged only: the origin of the box and the way the caster faces
    public float OriginY;
    public bool FacingRight;
    public List<MobWorld.Hit> Hits = null!; // Judged only: a listener adds its hits here
}

// A rule that runs after a hit of any skill (a passive that a hit sets off). The order is fixed: by stage, then by Order (no two of one stage have the same Order). Today: Resolved 10 Ignite,
// then Resolved 20 Meteor Shower's passive, then Judged 10 Creeping Toxin's pool blast: the order the code has always had.
internal interface IHitListener
{
    HitStage Stage { get; }

    int Order { get; }

    void OnHit(HitContext h);
}
