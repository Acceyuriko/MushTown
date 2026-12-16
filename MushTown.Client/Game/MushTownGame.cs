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
    private readonly string _dataDir;
    private readonly CharaSession _session = new();
    private Func<KeyboardState> _readKeyboard = Keyboard.GetState;
    private Func<MouseState> _readMouse = Mouse.GetState;
    private readonly ShotOptions _shot; // what the --shot asks for (Path null: no shot)
    private bool _shotDone; // the shot is saved: RunHidden stops
    private readonly bool _host;
    private readonly string? _joinHost;
    private readonly bool _shotBalloonRing; // *balloonring*: the balloon is posed with the chat ring's style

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
    private readonly TextureResources _resources;
    private TextureCache _textures => _resources.Textures;
    private readonly CameraComp _camera = new();
    private double _timeMs; // shared clock for scrolling backs and idle animations (0 in shot mode: still image)
    internal float TimeMs => (float)_timeMs;
    private int _loadBeat;
    private List<PortalComp> _portals = new(); // the draw list, aligned with _map.Portals: the anim state lives in the comps
    private List<NpcArt> _npcArts = new(); // live NPC views, one per spawn

    // The sim world: one root holding the player, the camera, the map
    // furniture, the mob/drop/peer views and the damage numbers.
    private readonly GameObject _flow = new(); // explicitly driven flow components
    private readonly LoadingScreen _loading = new();
    private readonly GameObject _world = new();
    private GameObject _mapObj = new(); // rebuilt per map load: portal + NPC children
    private readonly PlayerMover _mover = new();
    private readonly AirMovement _air = new(); // Mana Wave's boost and slow fall: once per airtime each
    private readonly FloatBubble _bubble = new(); // the slow fall's bubble on the character (a peer has its own)
    // The audio object: the music player is its component.
    private readonly GameObject _audio = new();
    private readonly BgmPlayer _bgm;
    private FootholdItem _spawnGround = null!;
    private string _shownAction = "stand1"; // last action the frames advanced on (resets the frame on change)
    private int _frame;
    private float _frameMs; // the shown action's clock: Idle.Frame reads it
    private readonly Fighter _fighter = new(); // combat clocks, ticked at frame-top (never in the world step)
    private readonly ActionScript _script = new(); // the body pose of a skill whose WZ action is a script, while its cast lock runs
    private readonly ActionScript _castPose = new(); // the body pose of a cast that does not lock (a buff of a script: Mana Overload, Ethereal Form): it plays once on the plain time and walking or a jump covers it (Mover.PoseAction)
    private RenderTarget2D _fade = null!; // the avatar alone, drawn see-through onto the scene (DrawAvatarFaded)
    private readonly Random _rng; // the client's dice outside the world step (a hurt roll, Arcane Aim, the haze bursts, the meteor places): shared in the game, a fixed seed in a --shot, so the shot is the same every run
    private readonly SwingActions _swing; // the swing of the basic attack and the casts (a fixed seed in a --shot)
    private readonly DeathState _death = new(); // dead from HP 0 to the revive click
    private readonly HurtGuard _hurt = new(); // player hurt state: 60 frames, one timer with the invincibility
    private bool _upNow, _downNow; // this frame's Up and Down keys, stored before the cast loop (Teleport reads them; _mover.Input is written after the casts)
    private int _dirNow; // this frame's Left/Right keys: -1, 0 or 1 (same use)

    // Net peers, keyed by server id. Empty in shot mode and after a dropped link.
    private readonly NetworkSession _network = new();
    private ChatWindow _chatWindow = null!; // the chat is always on screen
    private GuideWindow _guideWindow = null!; // the contents guide window
    private GuideCardWindow _guideCardWindow = null!; // the small guide popup
    private MinimapWindow _minimap = null!; // the minimap window
    private WorldMapWindow _worldMapWindow = null!; // the world map window
    private readonly Dictionary<int, PeerArt> _remotes = new();
    private readonly Dictionary<int, AppearanceEvent> _appearances = new(); // latest look per peer id, before or after its State
    private readonly PlateArt _charaPlate = new(); // the character's tag rides the player object (SyncCharaPlate fills it)

    // Mobs, keyed by server uid. Shot mode and dropped links drive a local
    // MobWorld; net play applies server events.
    private MobWorld? _localWorld;
    private readonly Dictionary<int, MobArt> _mobs = new();
    private readonly Dictionary<int, int> _markStacks = new(); // mob uid -> my Empirical Knowledge stacks (net play; local reads the world)
    private int _drainLayers; // my Elemental Drain layers near me (net play: the server sends them; local reads the world)
    private readonly Dictionary<int, List<int>> _mobDots = new(); // mob uid -> the skills whose DoT is on it, in the order they came (net play; local reads the world)
    private readonly Dictionary<int, IdleArt?> _dotArt = new(); // skill -> its own mob loop for the head icon (null: the skill has none), built once
    private IdleArt?[]? _chainMarkArt; // the loops of Poison Chain's mark (child 400021102 mob0..mob9: x1 to x10), built once
    private IdleArt?[]? _markArt; // the mob/0, mob/1, mob/2 loops (1/2/3 stacks), built once from the exported skill
    private readonly Dictionary<int, MobData> _mobData = new();
    private readonly List<FloatingNumber> _numbers = new();
    private readonly List<SkillFx> _fx = new(); // skill effects in flight: casts, hit sparks, landing specials
    private readonly Stack<FloatingNumber> _numberPool = new(); // freelists: spawn pops, removal pushes, live order untouched
    private readonly Stack<SkillFx> _fxPool = new();
    private readonly Dictionary<int, SkillFx> _crystals = new(); // Poison Chain's crystals that stand, by the server's number: the looping art of each
    private readonly List<SkillFx> _balls = new(); // balls in the air (Energy Bolt): each node holds a Projectile and a SkillFx
    private readonly Stack<SkillFx> _ballPool = new();
    private readonly Dictionary<int, SkillFx> _perched = new(); // the orbs that stand and wait for a mob (OrbSpawnEvent), by the id the server gave them; an OrbEvent with the id sets one going
    private readonly List<GroundZoneFx> _zones = new(); // ground zones on this map (Poison Mist): the looks the server's zones have here
    private readonly Stack<GroundZoneFx> _zonePool = new();
    private readonly List<SummonFx> _summonFx = new(); // summons on this map (Creeping Toxin's totem): the looks the server's summons have here
    private readonly Stack<SummonFx> _summonPool = new();
    private readonly List<FlameHazeFx> _haze = new(); // Flame Haze's special: the fire bursts on each mob a ball hit here
    private readonly Stack<FlameHazeFx> _hazePool = new();
    private readonly List<RopeFx> _ropes = new(); // the hook and chain of each Rope Lift cast on this map (ours and the peers')
    private readonly Stack<RopeFx> _ropePool = new();
    private readonly Dictionary<int, DmgData> _dmg = new(); // damage skins by key, loaded once each

    private readonly Dictionary<int, DropArt> _drops = new();
    private readonly HashSet<int> _pickupSent = new(); // drops already asked for while Z is held

    private readonly LayoutReloader _layouts;

    // --sure-enhance: every Star Force attempt of the enhancement window succeeds (acceptance switch of this machine; not saved, not sent).
    internal bool SureEnhance { get; }

    // --enhance-start-stars N: a 0-star piece put into the enhancement window gets N stars (0 = off; acceptance switch of this machine, not saved as a setting, not sent).
    internal int EnhanceStartStars { get; }

    public MushTownGame(ShotOptions shot, bool host, string? joinHost, bool perf = false, bool sureEnhance = false, int enhanceStartStars = 0)
        : this(shot, host, joinHost, perf, sureEnhance, enhanceStartStars, null) { }

    internal MushTownGame(ShotOptions shot, bool host, string? joinHost, bool perf, bool sureEnhance, int enhanceStartStars, string? dataDir)
    {
        _shot = shot;
        SureEnhance = sureEnhance;
        EnhanceStartStars = enhanceStartStars;
        _perf = perf; // --perf: the live performance overlay (GamePerf.cs); a --shot never shows it
        _rng = shot.Path != null ? new Random(1) : Random.Shared;
        _swing = new SwingActions(shot.Path != null ? new Random(1) : new Random());
        _host = host;
        _joinHost = joinHost;
        _shotBalloonRing = shot.Path != null && Path.GetFileNameWithoutExtension(shot.Path).Contains("balloonring");
        _deathHost.Add(new Rect(new Rectangle(0, 0, GameWidth, GameHeight))); // the popup root covers the screen; BuildDeathScene only refills its children
        _panelHosts = new[] { _invHost, _statHost, _skillHost, _questHost, _settingsHost, _shopHost }; // the panel-id order the Z row and the hit lookups use
        _tips = new Tips(this, () => _hand.Empty && !Holding && !WornHeld, _items, _invLay, _statLay, _tipScroll); // the input step asks the tip layer what the hovered tip measures, so it exists before the HUD does
        _assetsDir = FindAssetsDir();
        _dataDir = dataDir ?? Path.Combine(Path.GetDirectoryName(_assetsDir)!, "data");
        _resources = new TextureResources(_assetsDir, shot.Path != null, () => GraphicsDevice);
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        OpenPerfLog(); // --perf: start the run's perf log (no-op without --perf or in a --shot)
        _statDesc = LoadJson<StatDescData>(Path.Combine(_assetsDir, "ui", "stat_desc.json"));
        _bgm = new BgmPlayer(Path.Combine(_assetsDir, "sound"), _shot.Path != null);
        _audio.Add(_bgm);
        _npcSayLayer.Add(_npcSay); // the NPC bubbles: owned here, refilled per map
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "layouts");
        _layouts = new LayoutReloader(dir, GameLog, ApplyLayout);
        // The chat is the first window: the other windows open on top of it.
        // The chat sends the line to the server. Without a server (single
        // player) the line stays in the chat.
        _chatWindow = new ChatWindow(this, text =>
        {
            if (_network.Client != null && _network.Client.Connected)
            {
                // the chat target decides where the line goes: the world or
                // the party
                if (_chatWindow.PartyTarget) _network.SendPartyChat(text);
                else _network.SendChat(text);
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
        new ArcWindow(this); // the equipment window's SYMBOL button opens it
        new HyperStatWindow(this); // the character info window's Hyper Stats button opens it
        new AbilityWindow(this); // the character info window's Ability button opens it
        new AbilityResetWindow(this); // the Inner Ability page's Reset button opens it
        new EnhanceWindow(this);
        _cashShopWindow = new CashShopWindow(this);
        new VMatrixWindow(this);
        _vstoneWindow = new VStoneWindow(this); // a double-clicked V point item opens it
        _vpointWindow = new VPointTransformWindow(this); // the V Matrix window's Convert button opens it
        _menuWindow = new MenuWindow(this);
        _partyAskWindow = new PartyAskWindow(this); // the invite popup raises itself when it opens
        // One raise row for everything that can come to the front: pinned
        // windows at the bottom, then the panels, then the other windows.
        foreach (var w in UiWindow.List) if (Pinned(w)) _raiseRow.Add(w.Host);
        _raiseRow.AddRange(_panelHosts);
        foreach (var w in UiWindow.List) if (!Pinned(w)) _raiseRow.Add(w.Host);
        RenumberRow();
        if (_shot.Path == null) _rollLog ??= new RollLog(NetLogPath()); // the first reload below must be able to log a bad file
        _layouts.TryReload();
        _layouts.Watch(); // Debug builds only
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
        // them children of the world root, ticked in this order (the pooled ones
        // in spawn order). Camera and audio ride the tree but do not tick.
        _flow.Add(_loading);
        _flow.Add(_resources);
        _flow.Add(_network);
        _flow.Add(_session);
        var player = new GameObject();
        player.Add(_air); // before the mover: its fall cap is set before the feet fall
        player.Add(_mover);
        player.Add(_bubble);
        player.Add(_charaPlate);
        _world.AddChild(player);
        var cam = new GameObject();
        cam.Add(_camera);
        _world.AddChild(cam);
        _world.AddChild(_audio); // the music player component
        RegisterWorldEvents();
        Exiting += (_, _) => ExitSession();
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
        LoadLoadingSets(); // the loading screen's WorldSelect backgrounds (names only)
        LoadItemDefs(); // scanned roster before the doll art loop (and before customs validate rewards)
        LoadCashShop(); // the cash shop catalog proves its ids/prices before any window opens
        LoadVMatrix(); // the Matrix window reads the node table
        ValidateCustomQuests();
        ValidateDropTables(); // after item defs (drop ids prove against them)
        LoadShops(); // keeper stocks prove against the same defs
        LoadSkillDefs();
        _mapId = _shot.Path != null ? _shot.Map : SpawnMapId;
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

        if (_shot.Path != null)
        {
            if (!_charas.ContainsKey((_shot.Skin ?? 0, _shot.Action)))
                throw new InvalidDataException($"unknown action: {_shot.Action}");
            // Job screens pose the spine clip, not the char: --frame is the clip frame there.
            // The setup page always draws the stand1 doll, whatever --action says.
            string shotChar = _shot.Screen == "setup" ? "stand1" : _shot.Action;
            if (_shot.Screen is not ("job" or "job2") && _shot.Frame >= _charas[(_shot.Skin ?? 0, shotChar)].Frames.Count)
                throw new InvalidDataException($"action {shotChar} has no frame {_shot.Frame}");
            _mover.Action = _shot.Action;
            _frame = _shot.Frame;
            _mover.FacingRight = _shot.FacingRight;
            // a shot never types, so a shot named *balloon* shows a sample line
            if (Path.GetFileNameWithoutExtension(_shot.Path)!.Contains("balloon"))
                ShowBalloon("Hi! I am going to Southperry now, see you soon!");
            // *npcbubble* stands next to the nearest NPC and makes it say a line (a shot never runs Update)
            if (Path.GetFileNameWithoutExtension(_shot.Path)!.Contains("npcbubble") && _npcArts.Count > 0)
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
                    if (System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(_shot.Path)!, @"_f(\d+)") is { Success: true } at)
                        _timeMs = LifeIdle(0, near.Spawn.NpcId).Delays.Take(int.Parse(at.Groups[1].Value)).Sum();
                }
            }

            // a shot named *guideboss* or *guidespecial* opens that guide tab
            string shotName = Path.GetFileNameWithoutExtension(_shot.Path)!;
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
            if (_shot.Travel != 0)
            {
                TravelTo(_shot.Travel);
                _loadBeat = 0; // shots skip Update: the black beat would never end
            }
        }

        InitializeMenu(_shot.Screen);
        LoadAudio();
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

    // One map: the checked json (MapLoader) and what the game builds from it. Runs at startup and on
    // every map switch; textures load separately (see LoadMapTextures).
    private void LoadMapData(int mapId)
    {
        var (map, layers, spawnGround, portalDelays) = MapLoader.Load(_assetsDir, mapId); // a bad map throws here: nothing below has run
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
        RecoverPets(); // the pets stand beside him on the new ground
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
        _fade = new RenderTarget2D(GraphicsDevice, FadeW, FadeH);

        if (_shot.Path == null)
            _resources.Start();

        if (_shot.Path == null && _screen == Screen.Game) // a CLI session (--host/--join) goes straight to the world
            LoadWorldAssets();

        LoadMenuContent();
        LoadDeathArt();
        _gfx.Blur = _blur; // the frosted glass source for the MENU window
        bool gameShot = _shot.Screen is null or "inv" or "invtrace" or "use" or "cashuserename" or "invscroll" or "stat" or "stat2" or "stat200" or "death" or "equipui" or "equipsetpart" or "equipcompare" or "enhance" or "enhancebagfull" or "tracetransfer" or "tracetransferempty" or "tracetransferdone" or "tracetransferreject" or "decorations" or "arc" or "arcask" or "arcfx" or "hyper" or "hyperlv" or "hyperpop" or "hyperpopdrag" or "hyperup" or "hyperreset" or "hyperhover" or "hyperhovermax" or "inner" or "innerlegendary" or "innerreset" or "innerresetlock" or "innerresetpoor" or "innerwords" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask" or "dec" or "dropqty" or "dropqtymax" or "hud" or "fashionworn" or "skill" or "skillscroll" or "quest" or "questask" or "questforfeit" or "questpick" or "talk" or "settings" or "settingsrates" or "shop" or "shopscroll" or "shopnotice" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter" or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "keys" or "keyskills" or "quickedit" or "quickeditswap" or "quickeditnocap" or "menu" or "guide" or "guidecard" or "macro" or "macrohold" or "macrobind" or "macromove" or "party" or "partysearch" or "partyask" or "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice" or "vmatrix" or "vmatrixup" or "vmatrixfx" or "vmatrixresult" or "vmatrixreset" or "vmatrixshort" or "vstoneinv" or "vstone" or "vstonemax" or "vstoneresult" or "vstoneunlock" or "vstonefx" or "vstoneunlocked" or "vstoneunlockedpts" or "vmatrixlocked" or "vmatrixopened" or "vmatrixtip" or "vmatrixtip0" or "vtransform" or "vtransformshort";
        if (_shot.Wear && !gameShot)
            throw new InvalidDataException("--wear needs a game shot (menu screens have no demo to dress)");
        if (_shot.Path != null && gameShot) // game shots show mobs; menu shots don't
        {
            SetupShotMobs();
            SyncCharaPlate(); // staging is done (wear/buff/quest all staged the demo); shots skip Update
        }
    }

    // A CLI launch (--host/--join) enters the world with no menu and no loading screen: the player's own worn look (every
    // action), this map's NPCs and the map load now (the first frame must show them whole); every other skill frame is
    // queued for the background loader. The menu path loads the same set through the loading screen (EntryTextures).
    private void LoadWorldAssets()
    {
        LoadFramesNow(EntryTextures()); // the map, the NPCs and the player's own look: decoded and uploaded now
        SubmitGameSkillTextures(); // the skill frames not loaded above: the background loader fills them in
    }

    // Every png the first world frame draws: the player's own worn look (all actions), this map's NPCs, this map's back/tile/obj/
    // portal/minimap, and the hotkey skills (with Erda Fountain). A --shot loads lazily, so this only enumerates. The loading
    // screen submits these to the background loader; a CLI launch loads them now (LoadWorldAssets).
    private List<string> EntryTextures()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        void Add(string image) { if (seen.Add(image)) list.Add(image); }
        var chara = _save?.Slots[_slot];
        EachLookImage(chara?.Skin ?? 0, chara?.WornIds(), chara?.CashWorn,
            chara?.Hair ?? ItemData.DefaultHair, chara?.Face ?? ItemData.DefaultFace, Net.Actions, Add);
        foreach (var s in _map.Npcs)
            foreach (string image in LifeIdle(0, s.NpcId).Images) Add(image);
        if (chara?.PetSlots != null) // the pets stand beside him from the first frame
            foreach (var pet in chara.PetSlots)
                if (pet != null)
                    foreach (var frames in PetArtOf(pet.ItemId).Actions.Values)
                        foreach (var frame in frames) Add(frame.Image);
        foreach (var item in _map.Backs) Add(item.Image);
        foreach (var item in _map.Tiles) Add(item.Image);
        foreach (var item in _map.Objs) Add(item.Image);
        foreach (var item in _map.Portals) foreach (var f in item.Frames) Add(f.Image);
        Add(_map.MiniMap.Image);
        foreach (string image in HotkeySkillFrames()) Add(image);
        return list;
    }

    // This map's NPC idle art: their first frame must show whole, and the world map / quest dialog load other NPCs when they draw them.
    private void LoadMapNpcTextures()
    {
        foreach (var s in _map.Npcs)
            foreach (string image in LifeIdle(0, s.NpcId).Images) LoadTexture(image);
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

    protected override void Update(GameTime gameTime) => UpdateFrame(gameTime, Keyboard.GetState, Mouse.GetState);

    internal void UpdateFrame(GameTime gameTime, Func<KeyboardState> readKeyboard, Func<MouseState> readMouse)
    {
        _readKeyboard = readKeyboard;
        _readMouse = readMouse;
        PerfUpdateStart(); // frame clock: the upload budget below and the overlay both need it
        PerfPump(); // upload the finished decodes: fill the rest of the frame in game, no cap on the loading screen
        if (_shot.Path == null && _firstFrameDrawn && !_bgmStarted)
        {
            _bgmStarted = true;
            PlayScreenBgm(); // the track of the screen we are on now: it starts the frame after the window shows
        }
        if (_shot.Path != null)
        {
            base.Update(gameTime);
            return; // shots never update: no clicks, no saves, player prefs untouched
        }
        SyncCursor(); // a window resize rebuilds the OS cursor at the new scene zoom
        _ui.Trim(); // the text cache gives the old textures back before the draw
        _layouts.Tick((int)gameTime.ElapsedGameTime.TotalMilliseconds);
        if (_screen != Screen.Game)
        {
            UpdateMenu((float)gameTime.ElapsedGameTime.TotalMilliseconds);
            SyncCursorState((float)gameTime.ElapsedGameTime.TotalMilliseconds);
            base.Update(gameTime);
            return;
        }

        RefreshStats(); // one snapshot per frame: panels, movement and damage all read it
        var frame = new FrameInput();
        if (!UpdateInput(gameTime, _readKeyboard(), _readMouse(), ref frame)) { base.Update(gameTime); return; } // an Esc closed a layer: nothing else runs this frame
        UpdateHudFrame(gameTime, ref frame);

        _timeMs = gameTime.TotalGameTime.TotalMilliseconds;
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        float dtMs = (float)gameTime.ElapsedGameTime.TotalMilliseconds;
        if (_cashShopWindow.Show)
        {
            UpdateCashShop(dt, (int)dtMs, gameTime);
            return;
        }
        UpdateWorld(dt, dtMs, frame.Kb, frame.Blocked);
        base.Update(gameTime);
    }

    // The world step of a game frame: the fighter, the keys of the character, the feet, the pose, the camera, the net and the local world.
    private void UpdateWorld(float dt, float dtMs, KeyboardState kb, bool blocked)
    {
        _fighter.Tick(dtMs);
        _hiddenSummons.Tick(dtMs);
        if (!_death.Dead) UpdateToggles(dtMs); // a dead character pays and pulses nothing: the toggles keep their state and go on when he is back
        _hurt.Tick();
        _death.Tick(dtMs);
        if (_fighter.InfinityDue && !_death.Dead) PayoutInfinity(); // Infinity's 5 s recovery
        if (_fighter.FamiliarDue && !_death.Dead) PayoutFamiliar(); // the Familiar bonus recovery
        PetPotionTick(); // the pets' registered potions (a dead character drinks nothing)
        PetPickupTick(); // before the tree step: a drop still falling this frame waits for the next scan
        SyncArcaneBuild(); // Arcane Aim stacks changed: refresh the snapshot and the Build
        SyncPetBuild(); // a pet or its equipment went on or off: the Build carries their numbers
        ClampPoolsToMax(); // learn/expire shrinks the pool, a new character's full pool lands here: clamp, never heal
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
            _fighter.StartAttack(Delays(attackAction, Chara?.Skin ?? 0).Sum(), AttackScale());
            PlaySfx(SwingKey());
            if (_network.Client != null && _network.Client.Connected) _network.SendAttack();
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
                if (_network.Client != null && _network.Client.Connected) _network.SendPickup(best);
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
            if (_input.SkillCasts(id => _wzSkills.TryGetValue(id, out var wz) && (wz.TurnedOverByPress || wz.Traits.HasFlag(SkillTraits.RopeLift))) is { } casts)
                foreach (var action in casts) CastSkill(action.Target.Id);
        }
        UpdateMacro(blocked);

        // The feet step in Shared: snapshot in, outputs drained after. Skills
        // above already poked the state (leaps, dashes); travel and respawn
        // land after the step, same frame.
        UpdateManaWave(freshAlt, up);
        if (_fighter.AttackLock > 0 && _script.Active) _script.Tick(dtMs / _fighter.AttackScale); // the script runs as long as the lock, like a swing
        _mover.AttackAction = _script.Active ? _script.Current.Action : _swing.Current;
        StepCastPose(dtMs);
        _mover.Input = new PlayerInput
        {
            Dir = dirNow,
            Up = up,
            Down = down,
            JumpHeld = alt,
            JumpPressed = freshAlt,
            UpPressed = freshUp,
            Locked = _fighter.AttackLock > 0 || _ropeLift, // a Rope Lift rise holds the keys: no walk, no jump, no ladder grab while it runs
            Walk = OwnWalk(),
            Jump = OwnJump(),
        };
        SyncPets(); // one view per equipped pet: the tree steps them right after the feet
        TreeUpdate.UpdateObject(_world, dt);
        UpdateRopeLift(dt); // after the mover step: the rise's place is the one drawn
        EndCastPoseIfCovered();
        _bubble.Active = _air.Floating && _air.ShowBubble; // only Mana Wave's slow fall has the bubble (Blink floats without it)
        _uiScene.Update(dt); // the NPC bubbles keep their own clock
        EnhancementWindow?.FinishFullStage();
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
        PoolSweep.CollectDead(_ropes, _world, _ropePool);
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
            _frame = Idle.Frame(_shownAction, Delays(_shownAction, Chara?.Skin ?? 0), _frameMs);
        }
        _frame = PoseFrame(_shownAction, _frame);
        if (_fighter.AttackLock > 0 && _script.Active) _frame = _script.Current.Frame; // a script names its frame itself
        else if (_castPose.Active) _frame = _castPose.Current.Frame; // so does the pose of a cast that does not lock

        var (targetX, targetY) = CameraTarget();
        _camera.Follow(dt, targetX, targetY);

        PumpNet();

        SpawnFloatEnds(); // after the peer states: a float that ended this frame plays its end where the actor stands

        // Local AI (dropped links tick it live; shots pose it frozen and
        // never reach Update): the world steps every frame and we apply its
        // events like net ones.
        TickLocalWorld((int)dtMs, withPlayer: true);
        SyncCharaPlate();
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
        RecoverPets(); // a new map: the pets stand beside him here, whatever ground they stood on before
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
        CancelRopeLift(); // the rise belongs to the old map
        LoadMapData(mapId);
        LoadMapTextures();
        LoadMapNpcTextures(); // the new map's NPCs load now (under the map-change beat)
        PlayScreenBgm(); // the new map has its own track
        ClearPeers(); // peers stay on the old map; their live states refill this one
        if (_localWorld != null) RefreshLocalMobs(); // the local world re-lists the new map
        else { ClearMobs(); ClearDrops(); DropNumbers(); DropFx(); } // net: the server re-pushes them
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
        PerfFrameTop(); // the live overlay's frame/Update clock (no-op without --perf)
        // draw the game at its own size, then blow the image up to the window
        GraphicsDevice.SetRenderTarget(_scene);
        if (_loadBeat > 0)
            GraphicsDevice.Clear(Color.Black);
        else if (_screen == Screen.Game)
        {
            if (_cashShopWindow.Show) GraphicsDevice.Clear(Color.Black); // the shop is its own scene
            else DrawScene();
        }
        else if (_screen == Screen.Loading)
            DrawLoading();
        else
            DrawMenu();
        if (_screen == Screen.Game)
        {
            if (_shot.Path == null && !EnhancementInputLocked) { var (hx, hy) = MouseGamePos(Mouse.GetState()); SyncLayers(new Point(hx, hy)); } // whatever this frame changed (click, Esc, net, map, death) lands in the tree before the draw
            else SyncLayers();
            if (_menuWindow.Show) UpdateBlur(); // the frosted glass source, before the windows draw
            _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
            if (_shot.Path == null)
            {
                if (EnhancementInputLocked) DrawHud(_input.Mouse.X, _input.Mouse.Y, false);
                else
                {
                    var ms = Mouse.GetState();
                    var (gx, gy) = MouseGamePos(ms);
                    DrawHud(gx, gy, ms.LeftButton == ButtonState.Pressed);
                }
            }
            else
            {
                var (mx, my) = ShotMouse();
                if (mx >= 0) { _buffCells?.Sync(); _uiScene.Layout(); _uiScene.Hover(mx, my); } // shots never run Update: the tips read the hover here (the buff cells are set now)
                DrawHud(mx, my, _shot.Press); // no hand: clean art; --press holds the button down on the --hover point
                if (mx >= 0) DrawShotCursor(mx, my); // the OS cursor is outside the shot: draw its art here
            }
            _spriteBatch.End();
        }
        GraphicsDevice.SetRenderTarget(null);

        if (_shot.Path == null)
        {
            BlitScene(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
            base.Draw(gameTime);
            PerfDrawDone(); // end of this frame's busy time for the next upload budget (after the blit, before the present)
            _firstFrameDrawn = true;
            return;
        }

        // screenshot mode: the picture is the game image itself, GameWidth x GameHeight whatever the screen is (one file pixel is one game pixel,
        // the window and the blow-up play no part; a back buffer read-back is broken in fullscreen anyway)
        using var target = new RenderTarget2D(GraphicsDevice, GameWidth, GameHeight);
        GraphicsDevice.SetRenderTarget(target);
        BlitScene(GameWidth, GameHeight);
        GraphicsDevice.SetRenderTarget(null);
        SaveShot(target, _shot.Path);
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
        if (_shot.Hover is { } at) return (at.X, at.Y); // asked for: the tips read this point
        string name = Path.GetFileNameWithoutExtension(_shot.Path!)!;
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

    // Scales the 1366x768 game image up to fill a target of screenW x screenH (the window; a shot passes 1366x768, which is the image as it is), keeping the aspect ratio.
    private void BlitScene(int screenW, int screenH)
    {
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

    // File wins: the layout files are read again (LayoutReloader); snap the panels back to them.
    private void ApplyLayout()
    {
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
    internal CharaSlot? Chara => _save?.Slots[_slot];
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
        if (Path.GetExtension(path).ToLowerInvariant() == ".png") image.SaveAsPng(fs, image.Width, image.Height);
        else image.SaveAsJpeg(fs, image.Width, image.Height); // .jpg and .jpeg (Program.cs refuses any other extension); MonoGame's jpeg quality is fixed (90)
    }
}
