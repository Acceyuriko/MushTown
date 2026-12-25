using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Server;

// The server's world as an object tree (the same Object-Component core as the client): a root with the world's services as components, and one container for each kind of thing
// that waits or runs in the tick. The containers are children of the root in tick order, so one update of the root (Step) is one tick. Not thread safe: the caller holds the world lock
// (GameServer._mobLock).
internal sealed class World
{
    public readonly GameObject Root = new();
    public readonly WorldClock Clock;
    public readonly Uids Uids;
    public readonly ServerAssets Assets;
    public readonly MapRegistry Maps;
    public readonly WorldEvents Events;

    // The containers, in tick order. Each walk is the one the list had before (the order is kept on purpose):
    // Casts, Meteors, Zones go forward and also step what a step added (the list grew under the loop); Summons, Graves and Drops go from the last one; Mobs and Blasts go forward over
    // what was there at the start. Dots is not a container: its component walks the Mobs once more, after the summons and the pool blasts.
    public readonly Phase Casts;
    public readonly Phase Meteors;
    public readonly Phase Mobs;
    public readonly Phase Zones;
    public readonly Phase Summons;
    public readonly Phase Blasts;
    public readonly DotPhase Dots;
    public readonly Phase Graves;
    public readonly Phase Drops;
    public readonly Players Players; // not a container of the tick: the players have no step

    // main: the world a boss room is made beside (null: this is that world). The ids, the loaded data and the players are the main one's: they are one for the whole server.
    public World(string assetsDir, World? main = null)
    {
        Clock = Root.Add(new WorldClock());
        Uids = main?.Uids ?? Root.Add(new Uids());
        Assets = main?.Assets ?? Root.Add(new ServerAssets(assetsDir));
        Maps = Root.Add(new MapRegistry(assetsDir));
        Events = Root.Add(new WorldEvents());
        Root.Add(new ToxinBlastLog());
        Casts = Container(reverse: false, visitAppended: true);
        Meteors = Container(reverse: false, visitAppended: true);
        Mobs = Container(reverse: false, visitAppended: false);
        Zones = Container(reverse: false, visitAppended: true);
        Summons = Container(reverse: true, visitAppended: false);
        Blasts = Container(reverse: false, visitAppended: false);
        var dots = new GameObject();
        Dots = dots.Add(new DotPhase { Mobs = Mobs });
        Root.AddChild(dots);
        Graves = Container(reverse: true, visitAppended: false);
        Drops = Container(reverse: true, visitAppended: false);
        if (main != null) Players = main.Players;
        else
        {
            var players = new GameObject();
            Players = players.Add(new Players());
            Root.AddChild(players);
        }
    }

    private Phase Container(bool reverse, bool visitAppended)
    {
        var box = new GameObject();
        var phase = box.Add(new Phase { Reverse = reverse, VisitAppended = visitAppended });
        Root.AddChild(box);
        return phase;
    }

    // One tick of ms milliseconds: the clock first, then every container in order.
    public void Step(int ms) => TreeUpdate.UpdateObject(Root, ms / 1000f);
}

// The world time in ms: it runs with Tick (the first component of the root, so it moves before the containers step).
internal sealed class WorldClock : SimComponent
{
    public long NowMs;

    public override void Step(int ms) => NowMs += ms;
}

// The ids the world hands out, one counter for each kind (they start at 1, 0 means none).
internal sealed class Uids : Component
{
    private int _mob = 1;
    private int _zone = 1;
    private int _summon = 1;
    private int _drop = 1;
    private int _orb = 1;
    private int _crystal = 1;

    public int NextMob() => _mob++;

    public int NextZone() => _zone++;

    public int NextSummon() => _summon++;

    public int NextDrop() => _drop++;

    public int NextOrb() => _orb++;

    public int NextCrystal() => _crystal++;
}
