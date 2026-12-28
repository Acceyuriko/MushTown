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

    // The Chaos Zakum map's side platforms (T-20261220213448): the 18 layer-5
    // foothold segments (left/right, three rows) and their layer-5 foothold objs.
    // User decision 2026-12-21: normally there are no side platforms; they stand
    // while the fight's flame stands or it charges (BossPlatformsEvent). They are captured
    // at Commit and taken out of the live lists at once (hidden), put back by
    // SetPlatforms(true). Other maps never capture (the lists stay the map's own).
    private List<FootholdItem>? _platformFootholds;
    private List<ObjItem>? _platformObjs;
    private bool _platformsShown; // the captured segments are in the live lists right now (from the file: true until Commit hides them)
    private List<FootholdItem>? _golluxFootholds; // all layer-5 dynamic footholds on 863010600
    private List<ObjItem>? _golluxObjs;           // matching layer-5 dynamic platform objs on 863010600
    private int _golluxPhase = 1;                 // 1: ground only, 2: +left/right (-264), 3: +top (-446)
    private List<FootholdItem>? _pnoFootholds;    // NH0..NH4 dynamic footholds on 811000500 (sn 3..7)
    private List<ObjItem>? _pnoObjs;              // NH0..NH4 dynamic objs on 811000500
    private byte _pnoPlatformMask;                // bit i (0..4): trigram i is Stopable or Active

    // Every obj of the map, the hidden side platforms too: their pictures load with the map, a game draws nothing that is not loaded.
    internal IEnumerable<ObjItem> AllObjs => _platformObjs != null ? Map.Objs.Concat(_platformObjs)
        : _golluxObjs != null ? Map.Objs.Concat(_golluxObjs).Distinct()
        : _pnoObjs != null ? Map.Objs.Concat(_pnoObjs).Distinct()
        : Map.Objs;

    // The checked map takes the place of the old one all at once: a bad map threw in MapLoader before this runs.
    internal void Commit(MapLoader.LoadedMap loaded, int mapId, GameObject world, PlayerMover mover, Func<int, LifeStand> standOf)
    {
        var map = loaded.Map;
        Id = mapId;
        Map = map;
        mover.Map = map; // the feet read the same ground
        _platformFootholds = null;
        _platformObjs = null;
        _platformsShown = false;
        _golluxFootholds = null;
        _golluxObjs = null;
        _golluxPhase = 1;
        _pnoFootholds = null;
        _pnoObjs = null;
        _pnoPlatformMask = 0;
        if (mapId == ZakumPlatforms.Map)
        {
            _platformFootholds = map.Footholds.Where(f => f.Layer == ZakumPlatforms.Layer).ToList();
            _platformObjs = map.Objs.Where(o => o.Layer == ZakumPlatforms.Layer && o.Image.Contains("foothold/")).ToList();
            _platformsShown = true; // they came from the file standing
            SetPlatforms(false); // normally there are no side platforms (user decision): hidden until the fight brings them
        }
        else if (mapId == GolluxData.HeadMap)
        {
            _golluxFootholds = map.Footholds.Where(f => !GolluxData.FootholdEnabledForPhase(f, 1)).ToList();
            _golluxObjs = map.Objs.Where(o => !GolluxData.ObjEnabledForPhase(o, 1)).ToList();
            SetGolluxPhase(1);
        }
        else if (mapId == PrincessNoData.BattleMap)
        {
            _pnoFootholds = map.Footholds.Where(f => PrincessNoData.TrigramForSn(f.Sn) != null).ToList();
            _pnoObjs = map.Objs.Where(o => o.Dynamic && PrincessNoData.TrigramForSn(o.Sn) != null).ToList();
            _pnoPlatformMask = 0x1F; // came from file standing; hide all until trigrams activate
            SetPnoPlatforms(0);
        }
        Layers = loaded.Layers;
        // The platforms were just hidden (above): a spawn ground that stood on
        // one of them is out of the live lists now, so the spawn recomputes onto
        // the live list (the floor below) exactly like a fall would land.
        SpawnGround = _platformFootholds != null && _platformFootholds.Contains(loaded.SpawnGround)
            ? SceneMath.GroundBelow(map.Footholds, map.Info.SpawnX, map.Info.SpawnY)
                ?? throw new InvalidDataException($"map {mapId}: no live foothold under spawn ({map.Info.SpawnX},{map.Info.SpawnY})")
            : loaded.SpawnGround;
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

    // The side platforms stand or go (BossPlatformsEvent, T-20261220213448): the
    // captured segments/objs leave the live lists or come back, and nothing else
    // happens here. A player standing on a platform when it goes still holds the
    // removed segment as his mover Ground, so the handler path clears that stale
    // Ground (GameMobs.SyncPlatforms): with Ground null the ordinary fall physics
    // drops him to the floor below. The spawn path on this map gets the same
    // treatment at Commit (SpawnGround recomputed on the live list). Maps without
    // captured platforms ignore the call.
    internal void SetPlatforms(bool shown)
    {
        if (_platformFootholds == null || _platformObjs == null || _platformsShown == shown) return;
        _platformsShown = shown;
        if (shown)
        {
            Map.Footholds.AddRange(_platformFootholds);
            Map.Objs.AddRange(_platformObjs);
        }
        else
        {
            var footholds = new HashSet<FootholdItem>(_platformFootholds);
            Map.Footholds.RemoveAll(footholds.Contains);
            var objs = new HashSet<ObjItem>(_platformObjs);
            Map.Objs.RemoveAll(objs.Contains);
        }
    }

    // Is this segment one of the captured platforms? (Reference equality: the
    // mover's Ground is the very object the file loaded.)
    internal bool IsPlatformSegment(FootholdItem segment) =>
        (_platformFootholds != null && _platformFootholds.Contains(segment))
        || (_golluxFootholds != null && _golluxFootholds.Contains(segment) && !GolluxData.FootholdEnabledForPhase(segment, _golluxPhase))
        || (_pnoFootholds != null && _pnoFootholds.Contains(segment)
            && PrincessNoData.TrigramForSn(segment.Sn) is { } tp
            && (_pnoPlatformMask & (1 << tp.Index)) == 0);

    // Dynamically enable/disable Princess No NH0..NH4 platforms and their art objs by 5-bit trigram mask.
    internal void SetPnoPlatforms(byte mask)
    {
        if (_pnoFootholds == null || _pnoObjs == null) return;
        _pnoPlatformMask = mask;
        foreach (var fh in _pnoFootholds)
        {
            var tp = PrincessNoData.TrigramForSn(fh.Sn);
            bool enabled = tp != null && (mask & (1 << tp.Index)) != 0;
            if (enabled && !Map.Footholds.Contains(fh)) Map.Footholds.Add(fh);
            else if (!enabled) Map.Footholds.Remove(fh);
        }
        foreach (var obj in _pnoObjs)
        {
            var tp = PrincessNoData.TrigramForSn(obj.Sn);
            bool enabled = tp != null && (mask & (1 << tp.Index)) != 0;
            if (enabled && !Map.Objs.Contains(obj)) Map.Objs.Add(obj);
            else if (!enabled) Map.Objs.Remove(obj);
        }
    }

    // Dynamically enable/disable Gollux P2/P3 platforms and their art objs.
    internal void SetGolluxPhase(int phase)
    {
        if (_golluxFootholds == null || _golluxObjs == null) return;
        _golluxPhase = phase;
        foreach (var fh in _golluxFootholds)
        {
            bool enabled = GolluxData.FootholdEnabledForPhase(fh, phase);
            if (enabled && !Map.Footholds.Contains(fh)) Map.Footholds.Add(fh);
            else if (!enabled) Map.Footholds.Remove(fh);
        }
        foreach (var obj in _golluxObjs)
        {
            bool enabled = GolluxData.ObjEnabledForPhase(obj, phase);
            if (enabled && !Map.Objs.Contains(obj)) Map.Objs.Add(obj);
            else if (!enabled) Map.Objs.Remove(obj);
        }
    }

    // Reuse an existing local MobWorld (for Gollux out00 re-entry when stacks == 0).
    internal void RestoreLocal(MobWorld world) => Local = world;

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
