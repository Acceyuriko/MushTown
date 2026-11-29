using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Renders the exported map + playable character. Weekly acceptance view.
public partial class MushTownGame : Game
{
    // The game is always drawn at this size, then scaled up to fill the screen.
    internal const int GameWidth = 1366; // UI components center on these (Sign, Dim, BossBar, Minimap)
    internal const int GameHeight = 768;

    // The feet live in Shared now (PlayerMover); only the map-switch beat stays here.
    private const int LoadBeat = 10;      // black frames shown on map switch (~170ms)

    private const int SpawnMapId = SaveStore.StartMap; // Nameless Town

    private readonly GraphicsDeviceManager _graphics;
    private readonly string _assetsDir;
    private readonly string? _shotPath;
    private bool _shotDone; // the shot is saved: RunHidden stops
    private readonly int _shotMap;
    private readonly int _shotTravel;
    private readonly string _shotAction;
    private readonly int _shotFrame;
    private readonly bool _shotFacingRight;
    private readonly int? _shotSkin; // --skin <0..5>: the shot demo's skin (null = not passed)
    private readonly bool _host;
    private readonly string? _joinHost;
    private readonly string? _shotScreen;
    private readonly (int X, int Y)? _shotHover; // --hover <x,y>: where the shot puts the mouse
    private readonly int _shotTalk; // --talk <npc>: which NPC the talk shot opens
    private readonly int _shotJob; // --job <id>: which class the job shot poses (stat and skill shots: the demo plays it)
    private readonly bool _shotHit;
    private readonly int _shotSkill; // --skill <id>: 0 means no skill pose
    private readonly int _shotSkillTab; // --skilltab: which tab the skill window opens on (0 beginner, 1 Warrior, ...)
    private readonly bool _shotDrop; // --drop: swing until the first kill, show its drops
    private readonly bool _shotWear; // --wear: the demo wears its whole EQUIP bag
    private readonly string? _shotWearOnly; // --wear-only: keep only these comma-separated slots
    private readonly bool _shotBalloonRing; // *balloonring*: the balloon is posed with the chat ring's style
    private readonly int _shotAiticks; // --aiticks <n>: n 100ms AI steps at the posed feet
    private readonly long _shotDmg; // --dmg <n>: one posed floating damage number
    private readonly int? _shotDmgSkin; // --dmgskin <id>: that number's skin
    private readonly bool _shotHurt; // --hurt: the player takes one posed hit
    private readonly bool _shotWeak; // --weak: the --skill cast lands on mobs already marked by Elemental Weakness
    private readonly bool _shotIgnite; // --ignite: the --skill cast has Ignite's chance 100% (the wall starts)
    private readonly bool _shotMeteor; // --meteor: the --skill hits have Meteor Shower's passive chance 100% (every mob hit takes a meteor)
    private readonly int _shotStandoff; // --standoff <px>: how far from the first mob a WZ --skill caster stands (0 = the default 250)
    private readonly string? _shotTeleport; // --teleport <left|right|up|down>: cast Teleport that way from --at
    private readonly (int X, int? Y)? _shotAt; // --at <x>[,<y>]: the feet x (and height) of the --teleport pose
    private readonly int _shotHoldMs; // --hold <ms>: the Left/Right key stays held this long after the --teleport cast
    private readonly string? _shotManaWave; // --manawave <boost|air|float|release|timeout>: play Mana Wave from --at
    private readonly string? _shotTeleportFrom; // --teleportfrom <rope|swing>: the stage the --teleport cast starts from
    private readonly bool _shotTeleportPre; // --teleportpre: the stage before the cast
    private readonly bool _shotIfrit; // --ifrit: Ifrit is cast and runs 2 s before the --skill cast
    private readonly int _shotHop; // --hop <map>: after --flyms the hero changes to that map (Ifrit follows), then --recast runs on there
    private readonly int _shotRecastMs; // --recast <ms>: after --flyms the same cast again, then the world runs this long (the numbers of two casts on one mob)
    private readonly int _shotFlyms; // --flyms <ms>: the world runs this long after the --skill cast (effect, attack frame, ball, explosion, numbers)
    private readonly int _shotMark; // --mark <1..3>: pose that many Empirical Knowledge stacks on the nearest mob
    private readonly int _shotMp; // --mp <n>: the hero's MP before a --skill cast (0: as it is)
    private readonly int _shotTimers; // --timers <0..239>: stage the countdowns (the warrior buffs live; above 0 also the shield spent and its cooldown at that many seconds left)
    private readonly int _shotBlocks; // --blocks <n>: after the --skill 2111011 cast, n statuses are blocked (the shield loses n layers)
    private readonly int _shotDrain; // --drain <0..5>: pose that many Elemental Drain layers (the buff icon and the two stat rows)
    private readonly int _shotAim; // --aim <1..5>: pose that many Arcane Aim stacks (the buff bar icon and its gold count)
    private readonly bool _shotHurtBlink; // --hurtblink: the same arc in the purple flash step
    private readonly bool _shotHurtPre; // --hurtpre: the same stage before the hit
    private readonly bool _shotHurtMiss; // --hurtmiss: the touch rolls a dodge that always lands
    private readonly bool _shotCrit; // --crit: force the posed hit/damage number to use the critical art

    private SpriteBatch _spriteBatch = null!;
    private RenderTarget2D _scene = null!;
    private RenderTarget2D _blur = null!; // the screen at 1/4 size: the frosted glass source

    private MapData _map = null!;
    private int _mapId;
    private readonly Dictionary<(int skin, string action), CharaData> _charas = new();
    private readonly Dictionary<(string img, string action), CharaData> _gear = new();
    private readonly Dictionary<(string img, string action), CharaData> _hairs = new();
    private readonly Dictionary<(string img, string action), CharaData> _faces = new();
    private readonly Dictionary<(int skin, string action), List<int>> _delays = new();
    private List<int> _layers = null!;
    private readonly Dictionary<string, Texture2D> _textures = new();
    private readonly CameraComp _camera = new();
    private double _timeMs; // shared clock for scrolling backs and idle animations (0 in shot mode: still image)
    internal float TimeMs => (float)_timeMs;
    private int _loadBeat;
    private List<PortalComp> _portals = new(); // the draw list, aligned with _map.Portals: the anim state lives in the comps
    private List<NpcArt> _npcArts = new(); // live NPC views, one per spawn

    // The sim world: one root holding the player, the camera, the map
    // furniture, the mob/drop/peer views and the damage numbers.
    private readonly GameObject _world = new();
    private GameObject _mapObj = new(); // rebuilt per map load: portal + NPC children
    private readonly PlayerMover _mover = new();
    private readonly AirMovement _air = new(); // Mana Wave's boost and slow fall: once per airtime each
    private readonly FloatBubble _bubble = new(); // the slow fall's bubble on the hero (a peer has its own)
    // The audio object: the music player is its component.
    private readonly GameObject _audio = new();
    private readonly BgmPlayer _bgm;
    private FootholdItem _spawnGround = null!;
    private string _shownAction = "stand1"; // last action the frames advanced on (resets the frame on change)
    private int _frame;
    private float _frameMs; // the shown action's clock: Idle.Frame reads it
    private readonly Fighter _fighter = new(); // combat clocks, ticked at frame-top (never in the world step)
    private readonly ActionScript _script = new(); // the body pose of a skill whose WZ action is a script (WzSkillData.ActionScripts), while its cast lock runs
    private readonly SwingActions _swing; // the swing of the basic attack and the casts (a fixed seed in a --shot)
    private readonly DeathState _death = new(); // dead from HP 0 to the revive click
    private readonly HurtGuard _hurt = new(); // player hurt state: 60 frames, one timer with the invincibility
    private bool _upNow, _downNow; // this frame's Up and Down keys, stored before the cast loop (Teleport reads them; _mover.Input is written after the casts)
    private int _dirNow; // this frame's Left/Right keys: -1, 0 or 1 (same use)
    private bool _canLeap = true; // War Leap: once per airtime, refreshed on ground or ladder

    // Net peers, keyed by server id. Empty in shot mode and after a dropped link.
    private GameServer? _server;
    private NetClient? _net;
    private ChatWindow _chatWindow = null!; // the chat is always on screen
    private GuideWindow _guideWindow = null!; // the contents guide window
    private GuideCardWindow _guideCardWindow = null!; // the small guide popup
    private MinimapWindow _minimap = null!; // the minimap window
    private WorldMapWindow _worldMapWindow = null!; // the world map window
    private readonly Dictionary<int, PeerArt> _remotes = new();
    private readonly Dictionary<int, AppearanceEvent> _appearances = new(); // latest look per peer id, before or after its State
    private readonly PlateArt _heroPlate = new(); // the hero's tag rides the player object (SyncHeroPlate fills it)

    // Mobs, keyed by server uid. Shot mode and dropped links drive a local
    // MobWorld; net play applies server events.
    private MobWorld? _localWorld;
    private readonly Dictionary<int, MobArt> _mobs = new();
    private readonly Dictionary<int, int> _markStacks = new(); // mob uid -> my Empirical Knowledge stacks (net play; local reads the world)
    private int _drainLayers; // my Elemental Drain layers near me (net play: the server sends them; local reads the world)
    private readonly Dictionary<int, List<int>> _mobDots = new(); // mob uid -> the skills whose DoT is on it, in the order they came (net play; local reads the world)
    private readonly Dictionary<int, IdleArt?> _dotArt = new(); // skill -> its own mob loop for the head icon (null: the skill has none), built once
    private IdleArt?[]? _markArt; // the mob/0, mob/1, mob/2 loops (1/2/3 stacks), built once from the exported skill
    private readonly Dictionary<int, MobData> _mobData = new();
    private readonly List<FloatingNumber> _numbers = new();
    private readonly List<SkillFx> _fx = new(); // skill effects in flight: casts, hit sparks, landing specials, buff loops
    private readonly Stack<FloatingNumber> _numberPool = new(); // freelists: spawn pops, removal pushes, live order untouched
    private readonly Stack<SkillFx> _fxPool = new();
    private readonly List<SkillFx> _balls = new(); // balls in the air (Energy Bolt): each node holds a Projectile and a SkillFx
    private readonly Stack<SkillFx> _ballPool = new();
    private readonly List<GroundZoneFx> _zones = new(); // ground zones on this map (Poison Mist): the looks the server's zones have here
    private readonly Stack<GroundZoneFx> _zonePool = new();
    private readonly List<SummonFx> _summonFx = new(); // summons on this map (Creeping Toxin's totem): the looks the server's summons have here
    private readonly Stack<SummonFx> _summonPool = new();
    private readonly List<FlameHazeFx> _haze = new(); // Flame Haze's special: the fire bursts on each mob a ball hit here
    private readonly Stack<FlameHazeFx> _hazePool = new();
    private readonly Dictionary<int, DmgData> _dmg = new(); // damage skins by key, loaded once each

    private readonly Dictionary<int, DropArt> _drops = new();
    private readonly HashSet<int> _pickupSent = new(); // drops already asked for while Z is held

    private readonly string _layoutPath;
    private readonly string _menuLayoutPath;
    private readonly string _charLayoutPath;
    private readonly string _jobLayoutPath;
    private readonly string _setupLayoutPath;
#if DEBUG
    private FileSystemWatcher? _layoutWatcher;
    private volatile bool _layoutDirty; // set by the watcher thread, consumed on the game thread
    private int _layoutRetry;           // ms to wait before a failed reload is tried again
    private volatile int _layoutTries;  // failed tries of the current save (the watcher thread resets it)
#endif

    public MushTownGame(string? shotPath, int shotMap, int shotTravel, string shotAction, int shotFrame, bool shotFacingRight, bool host, string? joinHost, string? shotScreen = null, int shotTalk = 0, bool shotHit = false, int shotSkill = 0, int shotSkillTab = 1, bool shotDrop = false, int shotAiticks = 0, bool shotWear = false, int shotJob = 0, (int X, int Y)? shotHover = null, int? shotSkin = null, long shotDmg = 0, string? shotWearOnly = null, bool shotHurt = false, bool shotHurtBlink = false, bool shotHurtPre = false, int? shotDmgSkin = null, bool shotHurtMiss = false, bool shotWeak = false, bool shotIgnite = false, int shotFlyms = 0, int shotStandoff = 0, bool shotCrit = false, int shotRecastMs = 0, string? shotTeleport = null, (int X, int? Y)? shotAt = null, bool shotTeleportPre = false, int shotHoldMs = 0, string? shotManaWave = null, string? shotTeleportFrom = null, int shotMark = 0, int shotDrain = -1, int shotBlocks = 0, int shotTimers = -1, int shotMp = 0, int shotAim = 0, bool shotMeteor = false, int shotHop = 0, bool shotIfrit = false)
    {
        _shotHover = shotHover;
        _shotPath = shotPath;
        _swing = new SwingActions(shotPath != null ? new Random(1) : new Random());
        _shotMap = shotMap;
        _shotTravel = shotTravel;
        _shotAction = shotAction;
        _shotFrame = shotFrame;
        _shotFacingRight = shotFacingRight;
        _shotSkin = shotSkin;
        _host = host;
        _joinHost = joinHost;
        _shotScreen = shotScreen;
        _shotTalk = shotTalk;
        _shotJob = shotJob;
        _shotHit = shotHit;
        _shotSkill = shotSkill;
        _shotSkillTab = shotSkillTab;
        _shotDrop = shotDrop;
        _shotAiticks = shotAiticks;
        _shotWear = shotWear;
        _shotWearOnly = shotWearOnly;
        _shotDmg = shotDmg;
        _shotDmgSkin = shotDmgSkin;
        _shotHurt = shotHurt;
        _shotHurtBlink = shotHurtBlink;
        _shotHurtPre = shotHurtPre;
        _shotHurtMiss = shotHurtMiss;
        _shotWeak = shotWeak;
        _shotIgnite = shotIgnite;
        _shotMeteor = shotMeteor;
        _shotFlyms = shotFlyms;
        _shotMark = shotMark;
        _shotDrain = shotDrain;
        _shotAim = shotAim;
        _shotBlocks = shotBlocks;
        _shotTimers = shotTimers;
        _shotMp = shotMp;
        _shotRecastMs = shotRecastMs;
        _shotHop = shotHop;
        _shotIfrit = shotIfrit;
        _shotTeleport = shotTeleport;
        _shotAt = shotAt;
        _shotTeleportPre = shotTeleportPre;
        _shotHoldMs = shotHoldMs;
        _shotManaWave = shotManaWave;
        _shotTeleportFrom = shotTeleportFrom;
        _shotCrit = shotCrit;
        _shotStandoff = shotStandoff;
        _shotBalloonRing = shotPath != null && Path.GetFileNameWithoutExtension(shotPath).Contains("balloonring");
        _deathHost.Add(new Rect(new Rectangle(0, 0, GameWidth, GameHeight))); // the popup root covers the screen; BuildDeathScene only refills its children
        _panelHosts = new[] { _invHost, _statHost, _skillHost, _questHost, _settingsHost, _shopHost }; // the panel-id order the Z row and the hit lookups use
        _assetsDir = FindAssetsDir();
        _statDesc = LoadJson<StatDescData>(Path.Combine(_assetsDir, "ui", "stat_desc.json"));
        _bgm = new BgmPlayer(Path.Combine(_assetsDir, "sound"), _shotPath != null);
        _audio.Add(_bgm);
        _npcSayLayer.Add(_npcSay); // the NPC bubbles: owned here, refilled per map
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "layouts");
        _layoutPath = Path.Combine(dir, "hud-layout.json");
        _menuLayoutPath = Path.Combine(dir, "menu-layout.json");
        _charLayoutPath = Path.Combine(dir, "charselect-layout.json");
        _jobLayoutPath = Path.Combine(dir, "jobselect-layout.json");
        _setupLayoutPath = Path.Combine(dir, "setup-layout.json");
        // The chat is the first window: the other windows open on top of it.
        // The chat sends the line to the server. Without a server (single
        // player) the line stays in the chat.
        _chatWindow = new ChatWindow(this, text =>
        {
            if (_net != null && _net.Connected)
            {
                // the chat target decides where the line goes: the world or
                // the party
                if (_chatWindow.PartyTarget) _net.SendPartyChat(text);
                else _net.SendChat(text);
                return;
            }
            _chatWindow.AddLine(_save?.Slots[_slot]?.Name ?? "Me", text);
        });
        _minimap = new MinimapWindow(this); // the new windows keep themselves in the list
        _worldMapWindow = new WorldMapWindow(this);
        new KeyConfigWindow(this);
        _partyWindow = new PartyWindow(this);
        _partySearchWindow = new PartySearchWindow(this);
        _partyHpWindow = new PartyHpWindow(this);
        _guideWindow = new GuideWindow(this);
        _guideCardWindow = new GuideCardWindow(this);
        _macroWindow = new MacroWindow(this);
        new EquipWindow(this);
        _cashShopWindow = new CashShopWindow(this);
        _menuWindow = new MenuWindow(this);
        _partyAskWindow = new PartyAskWindow(this); // the invite popup raises itself when it opens
        // One raise row for everything that can come to the front: pinned
        // windows at the bottom, then the panels, then the other windows.
        foreach (var w in UiWindow.List) if (Pinned(w)) _raiseRow.Add(w.Host);
        _raiseRow.AddRange(_panelHosts);
        foreach (var w in UiWindow.List) if (!Pinned(w)) _raiseRow.Add(w.Host);
        RenumberRow();
        if (_shotPath == null) _rollLog ??= new RollLog(NetLogPath()); // the first reload below must be able to log a bad file
        TryReloadLayout();
#if DEBUG
        // One watcher for the folder: every layout file reloads on save.
        _layoutWatcher = new FileSystemWatcher(dir, "*.json");
        _layoutWatcher.Changed += (_, _) => { _layoutDirty = true; _layoutTries = 0; }; // a new save gets a fresh retry budget
        _layoutWatcher.Renamed += (_, _) => { _layoutDirty = true; _layoutTries = 0; }; // some editors save by rename
        _layoutWatcher.Created += (_, _) => { _layoutDirty = true; _layoutTries = 0; }; // ...or delete-then-create
        _layoutWatcher.EnableRaisingEvents = true;
#endif
        _graphics = new GraphicsDeviceManager(this);
        IsMouseVisible = true;

        // borderless fullscreen at desktop resolution; the game image itself
        // keeps its own size and gets scaled up to fill the screen
        var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        _graphics.HardwareModeSwitch = false;
        _graphics.IsFullScreen = true;
        _graphics.PreferredBackBufferWidth = mode.Width;
        _graphics.PreferredBackBufferHeight = mode.Height;

        // The tree step order: the player moves first, then the map furniture
        // (portals), the mobs and the pooled numbers and skill effects, all of
        // them children of the world root. Only "the player first" matters (a
        // buff loop reads its position); the rest never depend on each other,
        // so the pooled ones tick in spawn order. Camera and audio ride the
        // tree but do not tick.
        var player = new GameObject();
        player.Add(_air); // before the mover: its fall cap is set before the feet fall
        player.Add(_mover);
        player.Add(_bubble);
        player.Add(_heroPlate);
        _world.AddChild(player);
        var cam = new GameObject();
        cam.Add(_camera);
        _world.AddChild(cam);
        _world.AddChild(_audio); // the music player component
        Exiting += (_, _) => { SaveChara(); _net?.Dispose(); _server?.Dispose(); };
    }

    // A game event for the player: it goes to the log file and to the chat
    // window (the Etc. tab).
    internal void LogEvent(string line)
    {
        GameLog(line);
        _chatWindow.AddSystem(line);
    }

    // Headless --shot (the default): Game.Run() shows the SDL window when its loop starts, and SDL activates a window it
    // shows: that is the black window and the stolen focus. RunOneFrame never shows it. The window stays hidden from
    // creation to exit; the shot is drawn into a render target and saved from there. --show uses Run() instead.
    internal void RunHidden()
    {
        while (!_shotDone) RunOneFrame();
    }

    protected override void Initialize()
    {
        Window.ClientSizeChanged += OnClientSizeChanged;

        LoadQuestData(); // NPC/quest json before maps (views validate placements)
        LoadManifest(); // the ship list loads before any scan proves against it
        LoadItemDefs(); // scanned roster before the doll art loop (and before customs validate rewards)
        LoadCashShop(); // the cash shop catalog proves its ids/prices before any window opens
        ValidateCustomQuests();
        ValidateDropTables(); // after item defs (drop ids prove against them)
        LoadShops(); // keeper stocks prove against the same defs
        LoadSkillDefs();
        _mapId = _shotPath != null ? _shotMap : SpawnMapId;
        LoadMapData(_mapId);
        var artGears = _items.Values.Where(d => d.HasArt && d.Slot != null)
            .Select(d => d.ItemId).OrderBy(id => id).ToList();
        LoadDollAssets(artGears);

        // player starts on the ground under the spawn point
        Spawn();
        // camera starts snapped on target (no opening swoop); Update eases it after moves
        SnapCamera();

        if (_host || _joinHost != null)
            StartNet(_host, _joinHost);

        if (_shotPath != null)
        {
            if (!_charas.ContainsKey((_shotSkin ?? 0, _shotAction)))
                throw new InvalidDataException($"unknown action: {_shotAction}");
            // Job screens pose the spine clip, not the char: --frame is the clip frame there.
            // The setup page always draws the stand1 doll, whatever --action says.
            string shotChar = _shotScreen == "setup" ? "stand1" : _shotAction;
            if (_shotScreen is not ("job" or "job2") && _shotFrame >= _charas[(_shotSkin ?? 0, shotChar)].Frames.Count)
                throw new InvalidDataException($"action {shotChar} has no frame {_shotFrame}");
            _mover.Action = _shotAction;
            _frame = _shotFrame;
            _mover.FacingRight = _shotFacingRight;
            // a shot never types, so a shot named *balloon* shows a sample line
            if (Path.GetFileNameWithoutExtension(_shotPath)!.Contains("balloon"))
                ShowBalloon("Hi! I am going to Southperry now, see you soon!");
            // *npcbubble* stands next to the nearest NPC and makes it say a line (a shot never runs Update)
            if (Path.GetFileNameWithoutExtension(_shotPath)!.Contains("npcbubble") && _npcArts.Count > 0)
            {
                var near = _npcArts.OrderBy(a => Math.Abs(a.Spawn.X - _mover.X)).FirstOrDefault(a => _npcSay.Has(a.Spawn.NpcId));
                if (near != null)
                {
                    _mover.X = near.Spawn.X + 20;
                    _mover.Y = near.Spawn.Cy;
                    SnapCamera(); // the bubble is placed by the camera: move it with the player
                    // a shot renders without Update: make this NPC say its line now
                    _npcSay.Say(near.Spawn.NpcId, 0); // the first line: the same picture every run
                    // a name ending in _f<n> (npcbubble_f3) sets the clock to the start of stand frame n
                    if (System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(_shotPath)!, @"_f(\d+)") is { Success: true } at)
                        _timeMs = LifeIdle(0, near.Spawn.NpcId).Delays.Take(int.Parse(at.Groups[1].Value)).Sum();
                }
            }

            // a shot named *guideboss* or *guidespecial* opens that guide tab
            string shotName = Path.GetFileNameWithoutExtension(_shotPath)!;
            if (shotName.Contains("ladder_top") || shotName.Contains("ladder_center"))
            {
                var ladder = _map.Ladders.FirstOrDefault(l => l.Ladder) ?? _map.Ladders.FirstOrDefault();
                if (ladder != null)
                {
                    _mover.X = ladder.X;
                    _mover.Y = shotName.Contains("ladder_top")
                        ? ladder.Y1
                        : (ladder.Y1 + ladder.Y2) / 2;
                    _mover.Climb = ladder;
                    _mover.Ground = null;
                    _mover.ClimbMoving = false;
                    _mover.Action = "ladder";
                    _mover.FacingRight = true;
                    if (shotName.Contains("ladder_top") && PlayerMover.LadderTopPlatform(_map, ladder) is { } top)
                    {
                        _mover.Climb = null;
                        _mover.Ground = top;
                        _mover.Y = SceneMath.FootholdY(top, ladder.X);
                        _mover.Action = "stand1";
                    }
                    _frame = 0;
                    SnapCamera();
                }
            }
            if (shotName.Contains("guideboss")) _guideWindow.SetTab(1);
            if (shotName.Contains("guidespecial")) _guideWindow.SetTab(2);
            // the world map travel: the shot lands on the map it travelled to
            if (_shotTravel != 0)
            {
                TravelTo(_shotTravel);
                _loadBeat = 0; // shots skip Update: the black beat would never end
            }
        }

        InitializeMenu(_shotScreen);
        LoadAudio(); // sounds last: needs the save dir (settings)
        PlayScreenBgm(); // the login theme over the menus, the map track in the game
        base.Initialize();
    }

    // Screen size changed (resolution switch, moving to another monitor):
    // follow the new size so the upscaling stays correct.
    private void OnClientSizeChanged(object? sender, EventArgs e)
    {
        var mode = GraphicsDevice.Adapter.CurrentDisplayMode;
        if (_graphics.PreferredBackBufferWidth == mode.Width &&
            _graphics.PreferredBackBufferHeight == mode.Height) return;

        _graphics.PreferredBackBufferWidth = mode.Width;
        _graphics.PreferredBackBufferHeight = mode.Height;
        _graphics.ApplyChanges();
    }

    // One map's json plus draw order plus spawn ground. Runs at startup and on
    // every map switch; textures load separately (see LoadMapTextures).
    private void LoadMapData(int mapId)
    {
        var map = LoadJson<MapData>(Path.Combine(_assetsDir, "maps", $"{mapId}.json"));
        // inside a map layer objects come before tiles, then by z, then by file order
        // (OrderBy is stable, so the file index stays the tiebreak) (FrmMapRender.cs:1353-1412)
        map.Objs = map.Objs.OrderBy(o => o.Layer).ThenBy(o => o.Z).ToList();
        map.Tiles = map.Tiles.OrderBy(t => t.Layer).ThenBy(t => t.Z).ToList();
        var layers = map.Tiles.Select(t => t.Layer).Concat(map.Objs.Select(o => o.Layer)).Distinct().OrderBy(l => l).ToList();
        var spawnGround = SceneMath.GroundBelow(map.Footholds, map.Info.SpawnX, map.Info.SpawnY)
            ?? throw new InvalidDataException($"map {mapId}: no foothold under spawn ({map.Info.SpawnX},{map.Info.SpawnY})");
        var portalDelays = map.Portals.Select(p => p.Frames.Select(f => f.Delay).ToList()).ToList();
        for (int i = 0; i < portalDelays.Count; i++)
            if (portalDelays[i].Any(x => x <= 0))
                throw new InvalidDataException($"map {mapId} portal {i} has a bad delay");
        // stale maps predate bgm/minimap: an empty image would load the assets
        // folder as a png, a zero width or height would divide by zero in ToDot,
        // and a map written before the minimap export has no ArtW/ArtH, so the
        // well would not match the picture. Not a map this build can draw.
        if (map.Info.Bgm == "" || map.MiniMap.Image == "" || map.MiniMap.Width <= 0 || map.MiniMap.Height <= 0
            || map.MiniMap.ArtW <= 0 || map.MiniMap.ArtH <= 0)
            throw new InvalidDataException($"map {mapId} is stale: re-run export");
        // all checks passed: commit everything at once, so a bad map leaves
        // the old map untouched and the menu can retry cleanly
        _mapId = mapId;
        _map = map;
        _mover.Map = map; // the feet read the same ground
        // the minimap window is sized by this map and shows its mark: rebuild it
        _minimap.Dirty = true;
        _layers = layers;
        _spawnGround = spawnGround;
        _world.RemoveChild(_mapObj); // old furniture leaves with the old map (first load: never added, false)
        _mapObj = new GameObject();
        _portals = new List<PortalComp>();
        _npcArts = new List<NpcArt>();
        for (int i = 0; i < map.Portals.Count; i++)
        {
            var o = new GameObject();
            _portals.Add(o.Add(new PortalComp { Portal = map.Portals[i], Delays = portalDelays[i] }));
            _mapObj.AddChild(o);
        }
        foreach (var s in map.Npcs)
        {
            var o = new GameObject();
            _npcArts.Add(o.Add(new NpcArt { Spawn = s }));
            o.Add(new LifeStand { Game = this, Kind = 0, Id = s.NpcId }); // the stand animation, same as the world map tip
            _mapObj.AddChild(o);
        }
        _world.AddChild(_mapObj);
        EndTalkAndCheckNpcs(); // NPCs are static per map (talk ends with the map)
        // one object per NPC: its quest mark, and its own bubble when it has lines
        var npcs = new List<(int, NpcQuestMark, NpcBalloon?)>();
        foreach (var a in _npcArts)
        {
            var s = a.Spawn;
            var mark = new NpcQuestMark { Icon = () => NpcQuestIcon(s.NpcId), Head = () => NpcHead(a), Lay = _balloonLay, Data = QuestMark };
            NpcBalloon? balloon = null;
            if (_npcs[s.NpcId].Says.Count > 0)
                balloon = new NpcBalloon
                {
                    Lines = _npcs[s.NpcId].Says,
                    Mark = mark,
                    Text = raw => QText(raw),
                    Lay = _balloonLay,
                    Style = () => _balloonStyles[0],
                    Head = () => NpcHead(a),
                    Busy = () => _talkNpc != 0 || _showShop,
                };
            npcs.Add((s.NpcId, mark, balloon));
        }
        _npcSay.Build(npcs);
    }

    // Stand on this map's spawn ground.
    private void Spawn()
    {
        _mover.X = _map.Info.SpawnX;
        _mover.Ground = _spawnGround;
        _mover.Y = SceneMath.FootholdY(_mover.Ground, _map.Info.SpawnX);
        ResetMotion();
    }

    // Stop all motion: still speeds, no ladder, no drop-through, no swing.
    private void ResetMotion()
    {
        _mover.Reset();
        _fighter.AttackLock = 0;
    }

    // The baked text, once the fonts are up: a window that sizes itself by a
    // string reads it. Readable once LoadContent has run; every window build
    // happens after that.
    internal UiText Ui => _ui!;

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        // PreserveContents: the blur copy leaves the scene for a moment, and a
        // plain render target is wiped every time it is bound again
        _scene = new RenderTarget2D(GraphicsDevice, GameWidth, GameHeight, false,
            SurfaceFormat.Color, DepthFormat.Depth16, 0, RenderTargetUsage.PreserveContents);
        _blur = new RenderTarget2D(GraphicsDevice, GameWidth / BlurBackdrop.Scale, GameHeight / BlurBackdrop.Scale);

        LoadMapTextures();
        foreach (var chara in _charas.Values)
            foreach (var frame in chara.Frames)
                foreach (var part in frame.Parts) LoadTexture(part.Image);
        foreach (var gear in _gear.Values.Concat(_hairs.Values).Concat(_faces.Values))
            foreach (var frame in gear.Frames)
                foreach (var part in frame.Parts) LoadTexture(part.Image);
        LoadMenuContent();
        LoadDeathArt();
        _gfx.Blur = _blur; // the frosted glass source for the MENU window
        bool gameShot = _shotScreen is null or "inv" or "use" or "cashuserename" or "invscroll" or "stat" or "stat2" or "stat200" or "death" or "equipui" or "equipsetpart" or "decorations" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask" or "dec" or "dropqty" or "dropqtymax" or "hud" or "fashionworn" or "skill" or "skillscroll" or "quest" or "questask" or "questforfeit" or "questpick" or "talk" or "settings" or "shop" or "shopscroll" or "shopnotice" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter" or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "keys" or "keyskills" or "quickedit" or "quickeditswap" or "quickeditnocap" or "menu" or "guide" or "guidecard" or "macro" or "macrohold" or "macrobind" or "macromove" or "party" or "partysearch" or "partyask" or "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice";
        if (_shotWear && !gameShot)
            throw new InvalidDataException("--wear needs a game shot (menu screens have no demo to dress)");
        if (_shotPath != null && gameShot) // game shots show mobs; menu shots don't
        {
            SetupShotMobs();
            SyncHeroPlate(); // staging is done (wear/buff/quest all staged the demo); shots skip Update
        }
    }

    private void LoadMapTextures()
    {
        // textures stay cached across maps (the map list is small, bounded); nothing unloads
        foreach (var item in _map.Backs) LoadTexture(item.Image);
        foreach (var item in _map.Tiles) LoadTexture(item.Image);
        foreach (var item in _map.Objs) LoadTexture(item.Image);
        foreach (var item in _map.Portals) foreach (var f in item.Frames) LoadTexture(f.Image);
        LoadTexture(_map.MiniMap.Image);
    }

    protected override void Update(GameTime gameTime)
    {
        if (_shotPath == null && _firstFrameDrawn && !_bgmStarted)
        {
            _bgmStarted = true;
            PlayScreenBgm(); // the track of the screen we are on now: it starts the frame after the window shows
        }
        if (_shotPath != null)
        {
            base.Update(gameTime);
            return; // shots never update: no clicks, no saves, player prefs untouched
        }
        SyncCursor(); // a window resize rebuilds the OS cursor at the new scene zoom
        _ui.Trim(); // the text cache gives the old textures back before the draw
#if DEBUG
        if (_layoutDirty && (_layoutRetry -= (int)gameTime.ElapsedGameTime.TotalMilliseconds) <= 0)
        {
            if (TryReloadLayout()) { _layoutDirty = false; _layoutRetry = 0; _layoutTries = 0; }
            else if (++_layoutTries >= 5) { _layoutDirty = false; _layoutRetry = 0; _layoutTries = 0; } // the file stays bad: the log has the line, no loop
            else _layoutRetry = 300; // the editor still holds the file: try again, the reader only needs a free moment
        }
#endif
        if (_screen != Screen.Game)
        {
            UpdateMenu((float)gameTime.ElapsedGameTime.TotalMilliseconds);
            SyncCursorState((float)gameTime.ElapsedGameTime.TotalMilliseconds);
            base.Update(gameTime);
            return;
        }

        RefreshStats(); // one snapshot per frame: panels, movement and damage all read it
        var kb = Keyboard.GetState();
        // One layer per press: the edge is taken here, before the chat sees the
        // keys. The chat keeps its own Esc (it leaves the input), so the layer
        // below runs only while the chat does not have the input.
        bool esc = FreshKey(kb, Keys.Escape, ref _escWasDown);
        // Esc closes one layer. The chat keeps its own Esc (it leaves the input),
        // so the layer runs here, before the poll: a frame that closes a window
        // must not eat the click or the key the player pressed with it.
        if (esc && _shopQtyId == 0 && !DropQtyOpen && !_chatWindow.Focused && !_worldMapWindow.SearchFocused)
        {
            if (HandFull) { _hand.Return(); ClearHeld(); PlaySfx("click"); base.Update(gameTime); return; } // hands first: a held bag cell, worn piece, skin or picked-up target goes back and this Esc is eaten, no window closes
            if (_worldMapWindow.EscLayer()) { _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // the world map closes its dialog and search board first
            if (_showQuest && _questConfirm != QuestConfirmKind.None) { CloseQuestConfirm(); _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // the quest question first
            if (_talkNpc != 0) { _talkNpc = 0; _talkQuest = 0; _talkPage = 0; _uiScene.ClearHover(); base.Update(gameTime); return; } // modal first: Esc closes talk before panels
            if (_showShop && _shopNotice != "") { _shopNotice = ""; _shopQtyField.Unfocus(); _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // the notice closes before its shop
            if (_cashShopWindow.EscLayer()) { _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // CHECK OUT and its notice close before the shop
            if (_cashShopWindow.SearchFocused) { _cashShopWindow.UnfocusSearch(); _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // search next: the next Esc closes the shop
            if (_cashUseId != 0) { EscCashUse(); _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // the CASH Utility popup closes before its inventory
            if (WindowFor(HotkeyAction.Equip) is EquipWindow equipWindow && equipWindow.EscNotice()) { _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // the Damage Skins notice closes before its window
            if (KeyWindow is { QuickKeyWaiting: true } quickWindow) { quickWindow.ClearQuickSelect(); _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // a picked cell: Esc only drops the pick, the window and the draft stay
            if (EscCloseFront()) { _uiScene.ClearHover(); PlaySfx("click"); base.Update(gameTime); return; } // one layer per press: the top of the raise row
            base.Update(gameTime); return; // nothing open: Esc rests (exit lives in the menu)
        }
        var ms = Mouse.GetState(); // the click edge and the game coordinates of this frame
        bool click = ClickEdge(ms);
        var (mx, my) = MouseGamePos(ms);
        bool held = ms.LeftButton == ButtonState.Pressed;
        InstallPendingKeys(); // a key window Save/Apply waits for this frame's poll
        _chatWindow.UpdateFrame(); // the wheel and a fold a click asked for last frame: that click already reached the open window
        if (_worldMapWindow.SearchFocused && click && !_worldMapWindow.SearchPanelAt(new Point(mx, my)))
            _worldMapWindow.UnfocusSearch(); // the field must not keep the keyboard while the player clicks elsewhere
        if (_cashShopWindow.SearchFocused && click && !_cashShopWindow.SearchPanelAt(new Point(mx, my)))
            _cashShopWindow.UnfocusSearch();
        bool shopPopupOpen = _shopQtyId != 0;
        bool dropPopupOpen = DropQtyOpen;
        bool quickKeyWaiting = KeyWindow is { QuickKeyWaiting: true }; // a strip cell waits for its new key: the key is not an action, not a step
        _input.Capture = quickKeyWaiting || _chatWindow.Focused || _worldMapWindow.SearchFocused || _cashShopWindow.SearchFocused || shopPopupOpen || dropPopupOpen || _cashUseId != 0; // typing must not fire the actions the same keys bind
        _input.Poll(kb, new Point(mx, my), click, held, ms.ScrollWheelValue);
        if (quickKeyWaiting)
        {
            foreach (var key in kb.GetPressedKeys())
            {
                if (!_input.Fresh(key) || !InputController.TryParseKeys(key.ToString(), out _)) continue; // Esc, Enter, Tab and the arrows take no cell
                KeyWindow!.SetQuickKey(key.ToString());
                break; // several keys in one frame: the first usable one wins
            }
            kb = new KeyboardState(); // the arrows must not walk the character, Enter must not open the chat
        }
        if (shopPopupOpen)
        {
            UpdateShopPopupKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            UpdateShopPopupWheel();
        }
        if (dropPopupOpen)
        {
            UpdateDropPopupKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            UpdateDropPopupWheel();
        }
        // Enter starts a chat line: the input row only shows while one is typed.
        // The check sits before the chat block, so the Enter that sends a line
        // cannot open the next one.
        if (!_chatWindow.Focused && !_worldMapWindow.SearchFocused && !_menuWindow.Show && !_uiScene.ModalOpen && _talkNpc == 0 && !shopPopupOpen && !quickKeyWaiting && _input.Fresh(Keys.Enter))
            _chatWindow.FocusInput(kb);
        if (_chatWindow.Focused)
        {
            _chatWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            kb = new KeyboardState(); // the arrows and Up/Down must not move the character while typing
        }
        if (_worldMapWindow.SearchFocused)
        {
            _worldMapWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            kb = new KeyboardState();
        }
        if (_cashShopWindow.SearchFocused)
        {
            _cashShopWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            kb = new KeyboardState();
        }
        if (_cashShopWindow.Show) _cashShopWindow.UpdateWheel(ms.ScrollWheelValue);
        // Talk opened by Space needs presence: walking out of reach closes it.
        // A mouse-opened dialog has no distance rule and stays.
        if (_talkNpc != 0 && !_talkByMouse && !_npcArts.Any(a => a.Spawn.NpcId == _talkNpc && InTalkReach(a)))
        {
            _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0;
            _talkHost.Enabled = false; // the one early layer write: this frame's hover and click run later and would still see the modal
        }
        // Space is the Next key of the dialogue; holding it turns pages every
        // 30 frames (~500ms). The Space that opens a talk cannot also flip
        // its first page: talkSpace is read before TalkNearest runs.
        bool talkSpace = _input.Fire(Keys.Space, 30);
        if (_talkNpc != 0 && talkSpace && TalkButtons().Contains("Next"))
        {
            _talkPage++;
            _uiScene.ClearHover();
        }

        if (RightEdge(ms) && HandFull) { _hand.Return(); ClearHeld(); PlaySfx("click"); } // the other way to put the piece back
        UpdateHud(kb, click, held, mx, my, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
        // The MENU window and a confirmation box are modal for the character:
        // while either is open the character ignores the keys. The key window
        // is not: editing keys still leaves the saved preset live, so the
        // character keeps acting (MapleStory does the same), and Save swaps
        // the table at the next Update. The draft never reaches the live table
        // before Save.
        bool blocked = _menuWindow.Show || _uiScene.ModalOpen || _shopQtyId != 0 || _death.Dead; // the dead stand still: no keys, no swings
        // A talk dialog is modal for the mouse but not for the feet: Space-opened
        // talk must close when the player walks out of reach. Only the other
        // modals take the movement keys.
        bool movementBlocked = _menuWindow.Show || _shopQtyId != 0 || (_uiScene.ModalOpen && _talkNpc == 0) || _death.Dead;
        // Talk runs after the HUD: a same-frame panel key and Talk both fire
        // (the HUD's guards see _talkNpc still 0; a modal window blocks Talk).
        if (_talkNpc == 0 && !blocked && !Holding && !_uiScene.ModalOpen && _input.Fresh(HotkeyAction.Talk)) TalkNearest(); // a piece in hand would float over the dialog; a confirmation box owns the screen
        if (movementBlocked) kb = new KeyboardState();
        SyncCursorState((float)gameTime.ElapsedGameTime.TotalMilliseconds);
        if (_loadBeat > 0) _loadBeat--;
        _npcSayLayer.Enabled = _loadBeat == 0; // the black beat covers the world: the bubbles hide with it

        _timeMs = gameTime.TotalGameTime.TotalMilliseconds;
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        float dtMs = (float)gameTime.ElapsedGameTime.TotalMilliseconds;
        if (_cashShopWindow.Show)
        {
            UpdateCashShop(dt, (int)dtMs, gameTime);
            return;
        }
        _fighter.Tick(dtMs);
        _hurt.Tick();
        _death.Tick(dtMs);
        foreach (int id in _fighter.ExpiredBuffs) EndBuff(id); // same spot, same order (ticks run first now, ends after)
        if (_fighter.RegenDue && !_death.Dead) PayoutRegen(); // the dead do not heal
        if (_fighter.InfinityDue && !_death.Dead) PayoutInfinity(); // Infinity's 5 s recovery
        SyncArcaneBuild(); // Arcane Aim stacks changed: refresh the snapshot and the Build
        ClampPoolsToMax(); // learn/expire shrinks the pool, a new hero's full pool lands here: clamp, never heal
        SendPartyHpIfChanged();

        // Held keys repeat; the portal and the ladder leap/drop-through are
        // one-shot presses.
        bool alt = !blocked && _input.Down(HotkeyAction.Jump);
        bool freshAlt = alt && _input.Fresh(HotkeyAction.Jump);
        bool up = kb.IsKeyDown(Keys.Up);
        bool freshUp = up && _input.Fresh(Keys.Up); // a portal is entered once, not every frame
        bool down = kb.IsKeyDown(Keys.Down);
        _upNow = up;
        _downNow = down;
        // The pickup is a bindable action like the attack; a modal window
        // takes the keys, so Z does not pick a drop up there. Releasing Z
        // lets the next press retry a drop the server missed.
        if (!_input.Down(HotkeyAction.Pickup)) _pickupSent.Clear();
        bool pickupFire = !blocked && _input.Fire(HotkeyAction.Pickup);

        // Face the held direction before skills strike: same-frame turn+act
        // uses the new facing (the in-step update then agrees).
        int dirNow = (kb.IsKeyDown(Keys.Right) ? 1 : 0) - (kb.IsKeyDown(Keys.Left) ? 1 : 0);
        _dirNow = dirNow;
        if (_fighter.AttackLock <= 0 && dirNow != 0 && _mover.Climb == null) _mover.FacingRight = dirNow > 0;

        // Ctrl swings the weapon (not on a ladder): the swing locks movement
        // for one playthrough; net play sends it, the local world judges it right here.
        // No swing without a judge (the disconnect frame has neither yet).
        if (!blocked && _input.Fire(HotkeyAction.Attack) && _mover.Climb == null && _fighter.AttackLock <= 0 && HasJudge() && HasWeapon())
        {
            string attackAction = RollSwing();
            _fighter.StartAttack(Delays(attackAction, Hero?.Skin ?? 0).Sum(), AttackScale());
            PlaySfx(SwingKey());
            if (_net != null && _net.Connected) _net.SendAttack();
            else if (_localWorld != null)
            {
                foreach (var h in _localWorld.Strike(_mapId, _mover.X, _mover.Y, _mover.FacingRight, Random.Shared, CurrentBuild()))
                    ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
                DrainDrops(_localWorld);
            }
        }

        // Z grabs the nearest drop in reach: net play asks the server (a miss
        // answers nothing), the local world judges it right here. The client
        // pre-filters the judge box, so a nearer-but-out drop never blocks one.
        if (pickupFire && HasJudge())
        {
            _pickupSent.RemoveWhere(uid => !_drops.ContainsKey(uid));
            var chara = _save?.Slots[_slot];
            int best = 0;
            float bestD2 = float.MaxValue;
            foreach (var kv in _drops)
            {
                if (kv.Value.State != DropState.Resting) continue;
                if (_pickupSent.Contains(kv.Key)) continue; // one request per drop
                float dx = kv.Value.X - _mover.X, dy = kv.Value.Y - _mover.Y;
                if (Math.Abs(dx) > MobWorld.PickDx || Math.Abs(dy) > MobWorld.PickDy) continue;
                if (chara != null && !CanTakeDrop(kv.Value, chara)) continue; // full bag: leave it on the ground
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2) { bestD2 = d2; best = kv.Key; }
            }
            if (best != 0)
            {
                _pickupSent.Add(best);
                if (_net != null && _net.Connected) _net.SendPickup(best);
                else if (_localWorld != null)
                {
                    var d = _localWorld.Pickup(best, _mapId, _mover.X, _mover.Y);
                    if (d != null) ApplyDropTake(d.Uid, -1, true, d.Kind, d.Id, d.Count, d.Amount);
                }
            }
        }

        // A skill casts through the binding table: no hardcoded keys. The
        // skills have no default bindings, so this loop is idle until a key
        // is bound to one. Two skills on the same frame cast in ascending id
        // order, not in the table's insertion order.
        if (!blocked)
        {
            List<BoundAction>? casts = null;
            foreach (var action in _input.Actions)
                if (action.Target.Kind == BindKind.Skill && action.Fire) (casts ??= new()).Add(action);
            if (casts != null)
            {
                casts.Sort((a, b) => a.Target.Id.CompareTo(b.Target.Id));
                foreach (var action in casts) CastSkill(action.Target.Id, _input.Fresh(action.Target));
            }
        }
        UpdateMacro(blocked);

        // The feet step in Shared: snapshot in, outputs drained after. Skills
        // above already poked the state (leaps, dashes); travel and respawn
        // land after the step, same frame.
        UpdateManaWave(freshAlt, up);
        if (_fighter.AttackLock > 0 && _script.Active) _script.Tick(dtMs / _fighter.AttackScale); // the script runs as long as the lock, like a swing
        _mover.AttackAction = _script.Active ? _script.Current.Action : _swing.Current;
        _mover.Input = new PlayerInput
        {
            Dir = dirNow,
            Up = up,
            Down = down,
            JumpHeld = alt,
            JumpPressed = freshAlt,
            UpPressed = freshUp,
            Locked = _fighter.AttackLock > 0,
            Walk = OwnWalk(),
            Jump = OwnJump(),
        };
        TreeUpdate.UpdateObject(_world, dt);
        _bubble.Active = _air.Floating;
        _uiScene.Update(dt); // the NPC bubbles keep their own clock
        // Before the draw: a corpse and a finished effect both sit on
        // Frame == Frames.Count, and the draw reads that frame. A number does
        // not crash, it just keeps drawing and ageing. All three belong here.
        SpawnImpacts(); // a ball that arrived explodes (before the sweep takes it away)
        MobArt.CollectDead(_mobs, _world, _markStacks, _mobDots);
        DropArt.CollectDead(_drops, _world);
        PoolSweep.CollectDead(_numbers, _world, _numberPool);
        PoolSweep.CollectDead(_fx, _world, _fxPool);
        PoolSweep.CollectDead(_balls, _world, _ballPool);
        PoolSweep.CollectDead(_zones, _world, _zonePool);
        PoolSweep.CollectDead(_summonFx, _world, _summonPool);
        PoolSweep.CollectDead(_haze, _world, _hazePool);
        if (_mover.JumpSfx) PlaySfx("jump");
        if (_mover.Travel != null)
        {
            SwitchMap(_mover.Travel.Tm, _mover.Travel.Tn);
        }

        if (_mover.FellOut)
        {
            Console.WriteLine($"fell out of the world at ({_mover.X:F0},{_mover.Y:F0}), respawned at spawn");
            Spawn();
            SnapCamera(); // teleport: snap, don't swoosh across the map
        }
        if (_mover.Ground != null || _mover.Climb != null) _canLeap = true; // grounded or held: the next airtime gets its leap back

        // The hurt state swaps the default stand for alert; any other
        // action (walk, climb, prone, a swing) keeps its own pose.
        bool hurtPose = _hurt.HitShown && _mover.Action == "stand1"; // in the air the jump pose stays
        if (hurtPose)
        {
            _mover.Action = "alert";
            _shownAction = _mover.Action;
            _frame = HurtFrame();
            _frameMs = 0;
        }
        else if (_mover.Action != _shownAction)
        {
            _shownAction = _mover.Action;
            _frame = 0;
            _frameMs = 0;
        }
        // A moving pose advances; a still ladder holds its frame.
        if (!hurtPose && (_mover.Climb == null || _mover.ClimbMoving))
        {
            _frameMs += _fighter.AttackLock > 0 ? dtMs / _fighter.AttackScale : dtMs; // a locked swing plays as long as its lock
            _frame = Idle.Frame(_shownAction, Delays(_shownAction, Hero?.Skin ?? 0), _frameMs);
        }
        _frame = PoseFrame(_shownAction, _frame);
        if (_fighter.AttackLock > 0 && _script.Active) _frame = _script.Current.Frame; // a script names its frame itself

        var (targetX, targetY) = CameraTarget();
        _camera.Follow(dt, targetX, targetY);

        // peers: send our state every frame (24 bytes x 60Hz is nothing on LAN,
        // so no timers), apply theirs as-is (no interpolation yet)
        if (_net != null)
        {
            if (_net.Connected)
                _net.SendState(_mapId, _mover.X, _mover.Y, Net.ActionCode(_mover.Action), (byte)_frame, _mover.FacingRight);
            DrainAppearances(); // before states: a new PeerArt takes its look from the table
            while (_net.TryTake(out var e))
                if (e.Gone)
                    RemovePeer(e.Id); // the name stays: ids never repeat, and a map-switch Gone is not a goodbye
                else if (e.Map != _mapId)
                    RemovePeer(e.Id); // peer on another map: not shown here
                else if (e.Frame < _charas[(0, Net.ActionName(e.Action))].Frames.Count)
                    ApplyRemote(e); // bad frame: not ours, drop it
            DrainSocialNet();
            while (_net.TryTakeMob(out var m))
            {
                if (m.Map != _mapId) continue; // another map's fight: not shown here
                if (m.Spawn) ApplySpawn(m.Uid, m.Mob, m.X, m.Y, m.MaxHp, m.HpLeft);
                else ApplyHit(m.Uid, m.Damage, m.HpLeft, m.Attacker == _net.PlayerId, m.Exp, m.Skill, m.Crit, m.Settle, m.MpGain, m.Dot);
            }
            while (_net.TryTakeMove(out var mv))
            {
                if (mv.Map != _mapId) continue; // another map's walk: not shown here
                ApplyMove(mv.Uid, mv.X, mv.Y, mv.FacingRight);
            }
            while (_net.TryTakeMark(out var mk)) // my own Empirical Knowledge stacks on a mob (only ever sent to me)
            {
                if (mk.Stacks > 0) _markStacks[mk.Uid] = mk.Stacks;
                else _markStacks.Remove(mk.Uid);
            }
            while (_net.TryTakeDot(out var dot)) // a skill's DoT came on a mob or left it (sent to everyone)
            {
                if (!_mobs.ContainsKey(dot.Uid)) continue; // another map's mob, or one that is gone
                if (!_mobDots.TryGetValue(dot.Uid, out var skills)) _mobDots[dot.Uid] = skills = new List<int>();
                if (dot.On && !skills.Contains(dot.Skill)) skills.Add(dot.Skill);
                else if (!dot.On) skills.Remove(dot.Skill);
            }
            while (_net.TryTakeDrain(out var dr)) // my Elemental Drain layers near me (only ever sent to me)
                _drainLayers = dr.Stacks;
            while (_net.TryTakeHurt(out var h))
            {
                if (h.Map != _mapId) continue; // another map's touch: not ours (we moved since)
                if (!ApplyHurt(h.Damage, h.Uid, h.Mob)) continue;
                while (_net.TryTakeHurt(out _)) { } // died: drop touches judged at the corpse
                break;
            }
            while (_net.TryTakeDrop(out var d))
            {
                if (d.Map != _mapId) continue; // another map's loot: not shown here
                if (d.Spawn) ApplyDropSpawn(d.Uid, d.X, d.Y, d.FromX, d.FromY, d.Tab, d.Kind, d.Id, d.Count, d.Amount, d.Fresh);
                else ApplyDropTake(d.Uid, d.Taker, d.Taker == _net.PlayerId, d.Kind, d.Id, d.Count, d.Amount);
            }
            while (_net.TryTakeFx(out var f))
            {
                if (f.Map != _mapId) continue; // another map's cast: not shown here
                if (f.Block) SpawnBlockFx(_wzSkills[f.Skill], f.X, f.Y, f.FacingRight);
                else SpawnCastFx(f.Skill, f.X, f.Y, f.FacingRight, f.Attacker);
            }
            while (_net.TryTakeBall(out var b))
            {
                if (b.Map != _mapId) continue; // another map's ball: not shown here
                SpawnBall(b.Skill, b.FromX, b.FromY, b.ToX, b.ToY, b.DelayMs);
            }
            while (_net.TryTakeZone(out var z))
            {
                if (z.Map != _mapId) continue; // another map's zone: not shown here
                ApplyZone(z);
            }
            while (_net.TryTakeSummon(out var s))
            {
                if (s.Map != _mapId) continue; // another map's summon: not shown here
                ApplySummon(s);
            }
            while (_net.TryTakeSummonAct(out var sa)) ApplySummonAct(sa);
            while (_net.TryTakePoolBlast(out var b)) ApplyPoolBlast(b);
            while (_net.TryTakeZoneBlast(out var zb)) ApplyZoneBlast(zb);
            while (_net.TryTakeMeteorDrop(out var md)) ApplyMeteorDrop(md);
            while (_net.TryTakeCooldownReset(out var cr)) _fighter.Cooldowns[cr.Skill] = 0; // my own cooldown, ended by my Mist Eruption (only ever sent to me)
            if (!_net.Connected && _remotes.Count > 0)
                ClearPeers(); // link lost: peers vanish, the local world takes over
            if (!_net.Connected && (PartyMembers.Length > 0 || PartyAsk != null || PartyPlayers.Length > 0))
                ClearParty(); // link lost: the party is gone with it
            if (!_net.Connected && _localWorld == null)
                StartLocalWorld(); // link lost: a fresh local world keeps the mobs working (kills come back: the drop resets the session)
        }

        SpawnFloatEnds(); // after the peer states: a float that ended this frame plays its end where the actor stands

        // Local AI (dropped links tick it live; shots pose it frozen and
        // never reach Update): the world steps every frame and we apply its
        // events like net ones.
        TickLocalWorld((int)dtMs, withPlayer: true);
        SyncHeroPlate();

        base.Update(gameTime);
    }

    // character around 70% down the screen, clamped to map bounds
    private (int x, int y) CameraTarget() => (
        SceneMath.ClampCamera((int)Math.Floor(_mover.X) - GameWidth / 2, _map.Info.VrLeft, _map.Info.VrRight, GameWidth),
        SceneMath.ClampCamera((int)Math.Floor(_mover.Y) - (int)(GameHeight * 0.7), _map.Info.VrTop, _map.Info.VrBottom, GameHeight));

    // Land on the ground under the target portal (same map or another one).
    // The exporter already proved the portal and its ground exist, so a miss
    // here means hand-edited assets.
    private void SwitchMap(int tm, string tn)
    {
        PlaySfx("portal");
        if (tm != _mapId) EnterMap(tm);
        var land = _map.Portals.FirstOrDefault(p => p.Pn == tn)
            ?? throw new InvalidDataException($"map {tm} has no portal '{tn}'");
        _mover.X = land.X;
        _mover.Ground = SceneMath.ArrivalGround(_map.Footholds, land.X, land.Y)
            ?? throw new InvalidDataException($"map {tm} portal '{tn}' has no ground below");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, land.X);
        _mover.OnTravel();
        _fighter.AttackLock = 0;
        SnapCamera();
        ReseedPortalState(); // the arrival spot, not the old one
    }

    // The world map: travel to another map and land on its spawn point.
    internal void TravelTo(int mapId)
    {
        PlaySfx("portal");
        EnterMap(mapId);
        Spawn(); // the new map's spawn ground (the map data proved it exists)
        _mover.OnTravel(); // no instant re-travel through the portal next to it
        ReseedPortalState();
        SnapCamera();
    }

    // The arrival spot may be a portal: the mover must not step into it again.
    private void ReseedPortalState() =>
        _mover.WasInPortal = SceneMath.FindPortal(_map.Portals, _mover.X, _mover.Y) != null;

    // The map change: the data, the art, the mobs and the peers.
    private void EnterMap(int mapId)
    {
        LoadMapData(mapId);
        LoadMapTextures();
        PlayScreenBgm(); // the new map has its own track
        ClearPeers(); // peers stay on the old map; their live states refill this one
        if (_localWorld != null) RefreshLocalMobs(); // the local world re-lists the new map
        else { ClearMobs(); ClearDrops(); DropNumbers(); DropFx(); RespawnBuffLoops(); } // net: the server re-pushes them
        _worldMapWindow.OnMapChanged(); // the pin follows the player on an open world map
        _loadBeat = LoadBeat; // real map change: black beat (same-map jumps stay instant)
        _npcSayLayer.Enabled = false; // the beat starts now: hide the bubbles before this frame draws
    }

    private void SnapCamera()
    {
        var (x, y) = CameraTarget();
        _camera.Snap(x, y);
    }

    protected override void Draw(GameTime gameTime)
    {
        // draw the game at its own size, then blow the image up to the window
        GraphicsDevice.SetRenderTarget(_scene);
        if (_loadBeat > 0)
            GraphicsDevice.Clear(Color.Black);
        else if (_screen == Screen.Game)
        {
            if (_cashShopWindow.Show) GraphicsDevice.Clear(Color.Black); // the shop is its own scene
            else DrawScene();
        }
        else
            DrawMenu();
        if (_screen == Screen.Game)
        {
            SyncLayers(); // whatever this frame changed (click, Esc, net, map, death) lands in the tree before the draw
            if (_menuWindow.Show) UpdateBlur(); // the frosted glass source, before the windows draw
            _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
            if (_shotPath == null)
            {
                var ms = Mouse.GetState();
                var (gx, gy) = MouseGamePos(ms);
                DrawHud(gx, gy, ms.LeftButton == ButtonState.Pressed);
            }
            else
            {
                var (mx, my) = ShotMouse();
                if (mx >= 0) { _buffCells?.Sync(); _uiScene.Layout(); _uiScene.Hover(mx, my); } // shots never run Update: the tips read the hover here (the buff cells are set now)
                DrawHud(mx, my, false); // no hand: clean art
                if (mx >= 0) DrawShotCursor(mx, my); // the OS cursor is outside the shot: draw its art here
            }
            _spriteBatch.End();
        }
        GraphicsDevice.SetRenderTarget(null);

        if (_shotPath == null)
        {
            BlitScene();
            base.Draw(gameTime);
            _firstFrameDrawn = true;
            return;
        }

        // screenshot mode: blit into a target of window size, so the saved image is
        // exactly what the screen shows (back buffer read-back is broken in fullscreen)
        using var target = new RenderTarget2D(GraphicsDevice,
            GraphicsDevice.PresentationParameters.BackBufferWidth,
            GraphicsDevice.PresentationParameters.BackBufferHeight);
        GraphicsDevice.SetRenderTarget(target);
        BlitScene();
        GraphicsDevice.SetRenderTarget(null);
        SaveShot(target, _shotPath);
        _shotDone = true;
        Exit();
    }

    // The mouse of a shot: --hover picks the point (the tips read it), else
    // *hptip* hovers the HP bar (the text tip), *itemtip* the ring in the demo
    // bag (the item tooltip), *npctip* the first row of the NPC list, and every
    // other shot has none.
    // Shots never run Update, so the hover has to be refreshed at the draw.
    private (int X, int Y) ShotMouse()
    {
        if (_shotHover is { } at) return (at.X, at.Y); // asked for: the tips read this point
        string name = Path.GetFileNameWithoutExtension(_shotPath!)!;
        if (name.Contains("hptip")) return (600, 720);
        if (name.Contains("itemtip")) return (1283, 376);
        if (name.Contains("npctip")) return (_minimap.Pos.X + _minimap.Rect().Width + 40, _minimap.Pos.Y + 39); // 41px into the panel (its left edge is 1px inside the window), the first row
        if (name.Contains("dropqty")) return (707, 330); // 数量框截图：显示默认指针
        return (-10, -10);
    }

    // A copy of the screen at 1/4 size: the MENU window draws it back up
    // over its own rect, and the upscale is the blur.
    private void UpdateBlur()
    {
        GraphicsDevice.SetRenderTarget(_blur);
        _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
        _spriteBatch.Draw(_scene, new Rectangle(0, 0, _blur.Width, _blur.Height), Color.White);
        _spriteBatch.End();
        GraphicsDevice.SetRenderTarget(_scene);
    }

    // Scales the 1366x768 game image up to fill the window, keeping the aspect ratio.
    private void BlitScene()
    {
        int screenW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int screenH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var (bx, by, w, h) = SceneMath.BlitRect(screenW, screenH, GameWidth, GameHeight);

        // the bars left over when the screen is not 1366x768-shaped
        GraphicsDevice.Clear(Color.Black);

        // Linear on purpose: the art is hand-drawn and the window scale is not
        // whole (2.8x on a 4K screen), so nearest leaves stair-step edges.
        // Linear smooths the art and costs nothing. Baked UI text gets softer.
        _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
        _spriteBatch.Draw(_scene, new Rectangle(bx, by, w, h), Color.White);
        _spriteBatch.End();
    }

    internal static T LoadJson<T>(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"missing exported json: {Path.GetFullPath(path)} (run: dotnet run --project MushTown.Exporter -- export)", path);

        return JsonSerializer.Deserialize<T>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"cannot parse json: {path}");
    }

    // True when the files were read: a save that lands while the editor still
    // holds the file fails here (IOException) and the caller tries again in a
    // moment. A file with a typo never reaches this: Guard and
    // PanelLayout.ReloadAll catch it per file and it comes back in the list.
    private bool TryReloadLayout()
    {
        try
        {
            foreach (string error in ReloadLayout()) GameLog($"layout: {error}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GameLog($"layout: {ex.Message}");
            return false; // the editor still holds the file, or it is half written: try again in 300 ms
        }

    }

    // File wins: reload positions and snap dragged panels back to them.
    private List<string> ReloadLayout()
    {
        var errors = new List<string>();
        Guard(errors, _layoutPath, () => Layout.Load(_layoutPath));
        Guard(errors, _menuLayoutPath, () => MenuLayout.Load(_menuLayoutPath));
        Guard(errors, _charLayoutPath, () => CharLayout.Load(_charLayoutPath));
        Guard(errors, _jobLayoutPath, () => JobLayout.Load(_jobLayoutPath));
        Guard(errors, _setupLayoutPath, () => SetupLayout.Load(_setupLayoutPath));
        errors.AddRange(PanelLayout.ReloadAll()); // the panel files (layouts/panel-*.json)
        if (_ui != null) _ui.RefreshFonts(); // null only on the ctor reload, before content loads
        _invPos = new Point(0, 0); _invPlaced = false; _invBuilt = false; // the inventory takes its spot from its own file again
        _statPos = new Point(0, 0); _statPlaced = false; _statBuilt = false; // the stat window takes its spot from its own file again
        _questPos = new Point(0, 0); _questDragged = false; _questBuilt = false; _questKey = ""; // the quest window takes its spot from its own file again
        _skillPos = new Point(0, 0); _skillDragged = false; _skillBuilt = false; // the skill window takes its spot from its own file again
        _settingsPos = SettingsLayoutPos(); _settingsBuilt = false;
        _shopPos = new Point(0, 0); _shopPlaced = false; _shopBuilt = false; // the shop window takes its spot from its own file again
        _talkBuiltNpc = 0; _talkBuiltQuest = 0; _talkBuiltPage = -1; // an open talk rebuilds on this reload too
        _talkBuiltButtons = ""; _talkBuiltEntries = "";
        _qhPos = QuestHelperLayoutPos(); _qhBuiltKey = ""; // the quest helper takes its spot from its own file again
        _dragInv = null; _dragStat = null; _dragSkill = null; _dragQuest = null; _dragSettings = null; _dragShop = null; _qhDrag = null; // a reload mid-drag drops the grab
        foreach (var w in UiWindow.List) { w.Pos = w.LayoutPos(); w.Dirty = true; w.Drag = null; } // the new windows go back to the file spot
        if (_contentLoaded) BuildScreenScene(); // ctor reload skips: no textures yet
        return errors;
    }

    // One file with a typo must not stop the rest of the reload: the error goes
    // back to the caller (one line in the log) and the other files still load.
    private static void Guard(List<string> errors, string path, Action load)
    {
        try { load(); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { errors.Add($"{path}: {ex.Message}"); }
    }

    // The layouts folder (next to assets/). Every panel reads its own file
    // from here: layouts/panel-<name>.json.
    public static string LayoutsDir => Path.Combine(Path.GetDirectoryName(FindAssetsDir())!, "layouts");

    // The assets folder (the exported art and the json files).
    internal static string AssetsDir => FindAssetsDir();

    // The game data the new windows read.
    internal MapData GameMap => _map;
    internal float PlayerX => _mover.X;
    internal float PlayerY => _mover.Y;
    internal CharaSlot? Hero => _save?.Slots[_slot];
    internal long Meso => _save?.Slots[_slot]?.Mesos ?? 0;
    internal IReadOnlyDictionary<int, ItemData> Items => _items;
    internal CashShopCatalog CashShop => _cashShop;

    private static string FindAssetsDir()
    {
        // run from bin/Debug/net8.0 -> walk up to the repo root (where MushTown.sln is)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "assets");
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException(
            $"no assets folder above {AppContext.BaseDirectory} (run: dotnet run --project MushTown.Exporter -- export)");
    }

    private static void SaveShot(Texture2D image, string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var fs = File.Create(path);
        image.SaveAsPng(fs, image.Width, image.Height);
    }
}
