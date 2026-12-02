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

    public void Give(int uid) => _given[uid] = _given.GetValueOrDefault(uid) + 1;

    // A ball landed on the mob: how many had landed on it before (0: the first, takes no cut).
    public int Land(int uid)
    {
        int before = _landed.GetValueOrDefault(uid);
        _landed[uid] = before + 1;
        return before;
    }
}
