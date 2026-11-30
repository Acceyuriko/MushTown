using MushTown.Shared;

namespace MushTown.Server;

// The server's world as an object tree (the same Object-Component core as the client): a root with the world's services as components, and one container (a Phase) for each kind of thing
// that waits or runs in the tick. The containers are children of the root in tick order. Not thread safe: the caller holds the world lock (GameServer._mobLock).
// R2 holds the five containers below. The mobs, the summons, the pool blasts and the DoT pass are still lists in MobWorld, so MobWorld.Tick runs each container (Run) at its place between
// them; when they join the tree the tick is one update of Root.
internal sealed class World
{
    public readonly GameObject Root = new();
    public readonly WorldClock Clock;
    public readonly Uids Uids;
    public readonly ServerAssets Assets;
    public readonly MapRegistry Maps;

    // The containers, in tick order. Each walk is the one the list had before (the order is kept on purpose, the golden tick test holds it):
    // Casts, Meteors, Zones go forward and also step what a step added (the list grew under the loop); Graves and Drops go from the last one.
    public readonly Phase Casts;
    public readonly Phase Meteors;
    public readonly Phase Zones;
    public readonly Phase Graves;
    public readonly Phase Drops;

    public World(string assetsDir)
    {
        Clock = Root.Add(new WorldClock());
        Uids = Root.Add(new Uids());
        Assets = Root.Add(new ServerAssets(assetsDir));
        Maps = Root.Add(new MapRegistry(assetsDir));
        Casts = Container(reverse: false, visitAppended: true);
        Meteors = Container(reverse: false, visitAppended: true);
        Zones = Container(reverse: false, visitAppended: true);
        Graves = Container(reverse: true, visitAppended: false);
        Drops = Container(reverse: true, visitAppended: false);
    }

    private Phase Container(bool reverse, bool visitAppended)
    {
        var box = new GameObject();
        var phase = box.Add(new Phase { Reverse = reverse, VisitAppended = visitAppended });
        Root.AddChild(box);
        return phase;
    }

    // One container's step for a tick of ms milliseconds.
    public void Run(Phase phase, int ms) => TreeUpdate.UpdateObject(phase.Owner, ms / 1000f);
}

// The world time in ms: it runs with Tick.
internal sealed class WorldClock : Component
{
    public long NowMs;
}

// The ids the world hands out, one counter for each kind (they start at 1, 0 means none).
internal sealed class Uids : Component
{
    private int _mob = 1;
    private int _zone = 1;
    private int _summon = 1;
    private int _drop = 1;

    public int NextMob() => _mob++;

    public int NextZone() => _zone++;

    public int NextSummon() => _summon++;

    public int NextDrop() => _drop++;
}
