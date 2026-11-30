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
// then Meteor Shower's passive (still in MobWorld.ResolveWz, it moves in R7), then Judged 10 Creeping Toxin's pool blast: the order the code has always had.
internal interface IHitListener
{
    HitStage Stage { get; }

    int Order { get; }

    void OnHit(HitContext h);
}
