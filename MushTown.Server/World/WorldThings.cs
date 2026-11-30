using MushTown.Shared;

namespace MushTown.Server;

// The things the containers of World hold: each one is a child object with one of these components. A thing that runs out of time marks its object dead first (so that what it does then
// no longer finds it, as when it was taken out of its list first) and then calls Due, the world's handler for it.

// A ball in the air, or a cast with no ball that waits for its attack frame: it waits here for its delay (and flight), then the box judges.
internal sealed class CastWait : SimComponent
{
    public int Map;
    public float X; // the center of the box (the mob feet, or the end of the range)
    public float Y;
    public float CasterX; // the caster's feet at the cast (Elemental Drain counts nearby mobs around the caster)
    public float CasterY;
    public bool FacingRight;
    public int MsLeft;
    public Random Rng = null!;
    public Build Build;
    public WzSkillData Wz = null!;
    public AttackElement Element; // read at the cast: the landing in the tick loop must not throw
    public int MobCount;
    public int Segments;
    public int Pct;
    public int Attacker;
    public Dot? Dot; // the DoT this cast puts on each mob it leaves alive (a copy for each mob), built at the cast
    public List<LiveZone>? Picked; // Mist Eruption: the mists picked at the cast, so the judge tick uses the same set (null for every other cast)
    public int TargetUid; // a single-target skill (Flame Haze) ball: the mob picked at the cast, so the judge hits that one and not a re-search (-1 = no mob was there; 0 = not a single-target lock)
    public Action<CastWait> Due = null!; // not set on the numbers a zone keeps (LiveZone.Cast): that one is never in the tree

    public override void Step(int ms)
    {
        MsLeft -= ms;
        if (MsLeft > 0) return;
        Owner.Dead = true;
        Due(this);
    }
}

// One meteor of Meteor Shower's passive on its way down: it hits the mob Uid once, when MsLeft runs out (WZ delayShowDamage of the fall that was picked), with the numbers of the cast that
// rolled it (read at the roll: the landing in the tick loop must not read files).
internal sealed class MeteorFall : SimComponent
{
    public int Map;
    public int Uid;
    public int MsLeft;
    public Random Rng = null!;
    public Build Build;
    public int Pct;
    public int Attacker;
    public float CasterX;
    public float CasterY;
    public Action<MeteorFall> Due = null!;

    public override void Step(int ms)
    {
        MsLeft -= ms;
        if (MsLeft > 0) return;
        Owner.Dead = true;
        Due(this);
    }
}

// A ground zone and the cast that made it: the zone judges the mobs in its box with these numbers (read at the cast). Step is the zone's step (GroundZone.Step returns whether the zone judges
// this tick, so it is called from here and not as a component of its own): a zone that is over goes, and one that is up judges (Judge).
internal sealed class LiveZone : SimComponent
{
    public GroundZone Zone = null!;
    public CastWait Cast = null!; // only its attack numbers are used (no box, no wait)
    public Action<LiveZone> Judge = null!;

    public override void Step(int ms)
    {
        bool up = Zone.Step(ms);
        if (Zone.Over) Owner.Dead = true; // the clients end their copy by the time they were given
        if (up) Judge(this);
    }
}

// A dead mob's place, waiting for its respawn.
internal sealed class Grave : SimComponent
{
    public int Map;
    public int Mob;
    public float X;
    public float Y;
    public float MsLeft;
    public Action<Grave> Due = null!;

    public override void Step(int ms)
    {
        MsLeft -= ms;
        if (MsLeft > 0) return;
        Owner.Dead = true;
        Due(this);
    }
}

internal sealed class GroundDrop : SimComponent
{
    public int Uid;
    public int Map;
    public float X;
    public float Y;
    public int Kind;
    public int Id;
    public int Count;
    public long Amount;
    public string Tab = "";
    public float FromX;
    public float FromY;
    public float MsLeft;
    public Action<GroundDrop> Due = null!;

    public override void Step(int ms)
    {
        MsLeft -= ms;
        if (MsLeft > 0) return;
        Owner.Dead = true;
        Due(this);
    }
}

// A mob of the Mobs container: the object holds the Mob and this step. Mob.Step takes the map and the players, so the world's handler (Run) makes the step.
internal sealed class LiveMob : SimComponent
{
    public Mob Mob = null!;
    public Action<Mob, int> Run = null!;

    public override void Step(int ms) => Run(Mob, ms);
}

// A summon and the pool zone it made (0: none), so that a summon that ends takes its pool with it. Its pools are the pieces of the pool (ToxinPoolLayout) that blow up one by one.
// Pools and ZoneUid are for Creeping Toxin only: Ifrit does not use them. Pct and Element are Ifrit's: the numbers of the cast that its attacks use.
// The object holds the SummonUnit first (its time runs there), then this: a summon that is up acts (Act), one that is over is dead and tells the world (Ended).
internal sealed class LiveSummon : SimComponent
{
    public SummonUnit Unit = null!;
    public int ZoneUid;
    public WzSkillData Wz = null!;
    public Build Build;
    public Random Rng = null!;
    public int Pct;
    public AttackElement Element;
    public List<LivePool> Pools = new();
    public Action<LiveSummon, int> Act = null!;
    public Action<LiveSummon> Ended = null!;

    public override void Step(int ms)
    {
        if (!Unit.Over)
        {
            Act(this, ms);
            return;
        }
        Owner.Dead = true;
        Ended(this);
    }
}

// One pool: where it stands (the middle and the width of its puddle), when it is there (Born, ms of the zone's age: the spreading reaches it, or it grows back after a blast) and
// whether it is already set to blow up.
internal sealed class LivePool
{
    public float Center;
    public int Width;
    public int Born;
    public bool Queued;
}

// A pool that a blast next to it set off: it blows up after DueMs (the chain wait, WZ y of the blast).
internal sealed class PoolBlast : SimComponent
{
    public LiveSummon Summon = null!;
    public int Index;
    public int DueMs;
    public int Attacker;
    public Action<PoolBlast> Due = null!;

    public override void Step(int ms)
    {
        DueMs -= ms;
        if (DueMs > 0) return;
        Owner.Dead = true;
        Due(this);
    }
}

// The DoT pass: after the summons and the pool blasts, it walks the mobs of the Mobs container once more (so it cannot be a step of the mob itself, which runs earlier in the tick).
// A kill in the pass takes the mob out at once, so it walks a copy.
internal sealed class DotPhase : SimComponent
{
    public Phase Mobs = null!;
    public Action<Mob> Run = null!;

    public override void Step(int ms)
    {
        foreach (var m in Mobs.Live<Mob>().ToList()) Run(m);
    }
}

// A container seen as a plain sequence (for code that takes an IEnumerable): the components of its live children, read again each time it is walked.
internal sealed class LiveOf<T> : IEnumerable<T> where T : Component
{
    private readonly Phase _phase;

    public LiveOf(Phase phase) => _phase = phase;

    public IEnumerator<T> GetEnumerator() => _phase.Live<T>().GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
