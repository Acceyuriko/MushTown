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
