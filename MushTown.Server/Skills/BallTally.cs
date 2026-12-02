using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// What the balls of one cast share (Megiddo Flame's flames, DoT Punisher's orbs): the pick of the mob a ball goes to, how many balls each mob was given and how many landed on it (the final damage cut of the later ones).
internal sealed class BallTally
{
    private readonly Dictionary<int, int> _given = new();
    private readonly Dictionary<int, int> _landed = new();

    // The mob a ball at (ox, oy) picks among the mobs of the cast's map that inBox accepts: the boss with the most HP first (WZ findBossFirst), else the mob with the fewest balls given, the nearest to (ox, oy) first
    // (未核实: WZ names no rule for the mobs that are not bosses). One mob alone takes all the balls.
    public Mob? Pick(CastContext c, Func<Mob, bool> inBox, float ox, float oy)
    {
        var mobs = c.World.Lives.Where(m => m.Map == c.Map && inBox(m)).ToList();
        var boss = mobs.Where(m => m.Boss).OrderByDescending(m => m.Hp).FirstOrDefault();
        return boss ?? mobs.OrderBy(m => _given.GetValueOrDefault(m.Uid)).ThenBy(m => (m.X - ox) * (m.X - ox) + (m.Y - oy) * (m.Y - oy)).FirstOrDefault();
    }

    // An orb of the cast comes up at (x, y) and waits (OrbPerch): from readyMs after now on, every tick, seek(id) looks for a mob and sends the orb off (true: it went); at endMs of the world clock it is gone. The orb to tell
    // everyone (the caller raises one OrbSpawnEvent for all the orbs it made).
    public OrbSpawnEvent.Spawn Perch(CastContext c, long endMs, float x, float y, int readyMs, Func<int, bool> seek)
    {
        var tree = c.World.Tree;
        int id = tree.Uids.NextOrb();
        long now = tree.Clock.NowMs;
        tree.Casts.Add(new OrbPerch { Attacker = c.Attacker, Clock = tree.Clock, ReadyAtMs = now + readyMs, GoneAtMs = endMs, Seek = () => seek(id) });
        return new OrbSpawnEvent.Spawn(id, x, y, readyMs, (int)(endMs - now));
    }

    public void Give(int uid) => _given[uid] = _given.GetValueOrDefault(uid) + 1;

    // A ball landed on the mob: how many had landed on it before (0: the first, takes no cut).
    public int Land(int uid)
    {
        int before = _landed.GetValueOrDefault(uid);
        _landed[uid] = before + 1;
        return before;
    }
}
