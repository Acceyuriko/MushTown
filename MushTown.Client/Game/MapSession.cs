using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// The map the player stands on, and the local world that runs it when no server does.
// The game calls it at the same points as before: the checked map is committed here, the views of the map stay in the game.
internal sealed class MapSession : Component
{
    // Only Commit, StartLocal and StopLocal write them in the game. StandUp is the tests' one entry: they stand a bare map up without the loader.
    internal MapData Map { get; private set; } = null!;
    internal int Id { get; private set; }
    internal List<int> Layers { get; private set; } = null!;
    internal FootholdItem SpawnGround { get; private set; } = null!;
    internal Dictionary<string, SpineData> Spines { get; private set; } = new();
    internal List<PortalComp> Portals { get; private set; } = new(); // the draw list, aligned with Map.Portals: the anim state lives in the comps
    internal List<ReactorComp> Reactors { get; private set; } = new(); // aligned with Map.Reactors, same rule
    internal List<NpcArt> NpcArts { get; private set; } = new(); // live NPC views, one per spawn
    internal GameObject Furniture { get; private set; } = new(); // rebuilt per map: portal + NPC children
    internal MobWorld? Local { get; private set; } // shots and dropped links drive it; net play applies server events

    // The checked map takes the place of the old one all at once: a bad map threw in MapLoader before this runs.
    internal void Commit(MapLoader.LoadedMap loaded, int mapId, GameObject world, PlayerMover mover, Func<int, LifeStand> standOf)
    {
        var map = loaded.Map;
        Id = mapId;
        Map = map;
        mover.Map = map; // the feet read the same ground
        Layers = loaded.Layers;
        SpawnGround = loaded.SpawnGround;
        Spines = loaded.Spines;
        world.RemoveChild(Furniture); // old furniture leaves with the old map (first load: never added, false)
        Furniture = new GameObject();
        Portals = new List<PortalComp>();
        Reactors = new List<ReactorComp>();
        NpcArts = new List<NpcArt>();
        for (int i = 0; i < map.Portals.Count; i++)
        {
            var o = new GameObject();
            Portals.Add(o.Add(new PortalComp { Portal = map.Portals[i], Delays = loaded.PortalDelays[i] }));
            Furniture.AddChild(o);
        }
        for (int i = 0; i < map.Reactors.Count; i++)
        {
            var o = new GameObject();
            Reactors.Add(o.Add(new ReactorComp { Reactor = map.Reactors[i], Delays = loaded.ReactorDelays[i] }));
            Furniture.AddChild(o);
        }
        foreach (var s in map.Npcs)
        {
            var o = new GameObject();
            NpcArts.Add(o.Add(new NpcArt { Spawn = s }));
            o.Add(standOf(s.NpcId)); // the stand animation, same as the world map tip
            Furniture.AddChild(o);
        }
        world.AddChild(Furniture);
    }

    // Test only: a map without the loader (its map file and art are not read). What a test does not pass stays as it was.
    internal void StandUp(int mapId, MapData? map = null, FootholdItem? spawnGround = null)
    {
        Id = mapId;
        if (map != null) Map = map;
        if (spawnGround != null) SpawnGround = spawnGround;
    }

    // The ground a portal of this map puts the player on.
    // The exporter already proved the portal and its ground exist, so a miss here means hand-edited assets.
    internal (PortalItem Portal, FootholdItem Ground) Landing(int mapId, string portal)
    {
        var land = Map.Portals.FirstOrDefault(p => p.Pn == portal)
            ?? throw new InvalidDataException($"map {mapId} has no portal '{portal}'");
        var ground = SceneMath.ArrivalGround(Map.Footholds, land.X, land.Y)
            ?? throw new InvalidDataException($"map {mapId} portal '{portal}' has no ground below");
        return (land, ground);
    }

    internal void StartLocal(string assetsDir, WorldRates rates, double finalRatio = 1) => Local = new MobWorld(assetsDir, rates) { FinalRatio = finalRatio };

    internal void StopLocal() => Local = null;

    // The local world re-lists the current map: what the old map left in the air or on the ground does not cross.
    // The drop of the views (mobs, drops, numbers, fx) runs before this, in the game.
    internal void EnterLocalMap()
    {
        Local!.CancelBalls(0); // the balls in the air did not cross the map change (DropFx took their art)
        Local.CancelDoTs(0); // and the DoTs the player left on the old map do not tick
        Local.CancelZones(0); // and its zones are gone (DropFx took their look)
        Local.TakeZones(); // the gone events have nobody to tell
        Local.CancelSummons(0, keepFollowers: true); // and so are its summons, except the ones that follow the player: the next tick carries those to the new map
        Local.TakeSummons();
        Local.TakeSummonActs();
        Local.TakePoolBlasts();
        Local.TakeZoneBlasts();
        Local.TakeMeteorDrops(); // the meteors of the old map are not shown
        Local.EnterMap(Id);
    }
}
