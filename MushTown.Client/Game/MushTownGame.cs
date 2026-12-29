using System.Diagnostics;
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
    private Func<KeyboardState> _readKeyboard = Keyboard.GetState; // every read of the keyboard and the mouse goes through these two; only Update reads the devices, and hands them in (a test puts empty ones here)
    private Func<MouseState> _readMouse = Mouse.GetState;
    private readonly ShotOptions _shot; // what the --shot asks for (Path null: no shot)
    private readonly bool _host;
    private readonly string? _joinHost;
    private readonly bool _shotBalloonRing; // *balloonring*: the balloon is posed with the chat ring's style

    private SpriteBatch _spriteBatch = null!;
    private readonly ScenePresenter _presenter = new();
    private readonly SkillEffects _effects; // the effect nodes, their pools and their draws (Rope Lift's cancel and the event handlers stay here)

    private readonly MapSession _mapSession = new();
    private MapSpineSet? _mapSpines; // current map only; disposed on every map switch
    private BossSpineRig? _bossSpine; // --spine preview rig; disposed with the game
    private BossSpineAnimator? _bossSpineAnimator;
    private long _mapLoadAt;
    private bool _mapFirstFrameLogged;
    private bool _mapFrameDrawn; // true once Draw() actually renders a non-preload, non-black frame of the current map
    private double _mapSpineStartMs;
    private readonly Dictionary<(int skin, string action), CharaData> _charas = new();
    private readonly Dictionary<(string img, string action), CharaData> _gear = new();
    private readonly HashSet<(string img, string action)> _gearMissing = new();
    internal int GearDiskLoads { get; private set; }
    private readonly Dictionary<(string img, string action), CharaData> _hairs = new();
    private readonly Dictionary<(string img, string action), CharaData> _faces = new();
    private readonly HashSet<string> _hairDirs = new();
    private readonly HashSet<string> _faceDirs = new();
    internal int HairDiskLoads { get; private set; }
    internal int FaceDiskLoads { get; private set; }
    private readonly Dictionary<(int skin, string action), List<int>> _delays = new();
    private readonly Dictionary<(string img, string action), List<int>> _hairDelays = new(); // hairs with more air frames than the body
    private readonly TextureResources _resources;
    private TextureCache _textures => _resources.Textures;
    private readonly CameraComp _camera = new();
    private double _timeMs; // shared clock for scrolling backs and idle animations (0 in shot mode: still image)
    internal float TimeMs => (float)_timeMs;
    private int _loadBeat;

    // The sim world: one root holding the player, the camera, the map
    // furniture, the mob/drop/peer views and the damage numbers.
    private readonly GameObject _flow = new(); // explicitly driven flow components
    private readonly LoadingScreen _loading = new();
    private readonly GameObject _world = new();
    private readonly PlayerMover _mover = new();
    private readonly AirMovement _air = new(); // Mana Wave's boost and slow fall: once per airtime each
    private readonly FloatBubble _bubble = new(); // the slow fall's bubble on the character (a peer has its own)
    // The audio object: the music player is its component.
    private readonly GameObject _audio = new();
    private readonly BgmPlayer _bgm;
    private readonly CombatSession _combat;
    private readonly HudSession _hud = new();
    private readonly Random _rng; // the client's dice outside the world step (a hurt roll, Arcane Aim, the haze bursts, the meteor places): shared in the game, a fixed seed in a --shot, so the shot is the same every run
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
    private readonly Dictionary<int, MobArt> _mobs = new();
    private readonly Dictionary<int, int> _markStacks = new(); // mob uid -> my Empirical Knowledge stacks (net play; local reads the world)
    private int _drainLayers; // my Elemental Drain layers near me (net play: the server sends them; local reads the world)
    private readonly Dictionary<int, List<int>> _mobDots = new(); // mob uid -> the skills whose DoT is on it, in the order they came (net play; local reads the world)
    private readonly Dictionary<int, IdleArt?> _dotArt = new(); // skill -> its own mob loop for the head icon (null: the skill has none), built once
    private IdleArt?[]? _chainMarkArt; // the loops of Poison Chain's mark (child 400021102 mob0..mob9: x1 to x10), built once
    private IdleArt?[]? _markArt; // the mob/0, mob/1, mob/2 loops (1/2/3 stacks), built once from the exported skill
    private readonly Dictionary<int, MobData> _mobData = new();
    private readonly Dictionary<int, DmgData> _dmg = new(); // damage skins by key, loaded once each

    private readonly Dictionary<int, DropArt> _drops = new();
    private readonly HashSet<int> _pickupSent = new(); // drops already asked for while Z is held

    private readonly LayoutReloader _layouts;
    private readonly List<UiWindow> _windows;
    private bool _resourcesDisposed;

    // --sure-enhance: every Star Force attempt of the enhancement window succeeds (acceptance switch of this machine; not saved, not sent).
    internal bool SureEnhance { get; }

    // --enhance-start-stars N: a 0-star piece put into the enhancement window gets N stars (0 = off; acceptance switch of this machine, not saved as a setting, not sent).
    internal int EnhanceStartStars { get; }

    // --final-ratio: every hit's final damage is multiplied by it (1 = off; a launch argument, not saved). The host's value rules in net play.
    private readonly double _finalRatio;

    // quiet: no sound at all (BGM silent, SFX guards return), independent of the shot bit.
    // The live-frame tests (empty ShotOptions) run the real semantics but must not make noise;
    // a shot is already silent through Path. Default false: live and shot runs are unchanged.
    private readonly bool _quiet;

    public MushTownGame(ShotOptions shot, bool host, string? joinHost, bool perf = false, bool sureEnhance = false, int enhanceStartStars = 0, double finalRatio = 1, bool quiet = false)
        : this(shot, host, joinHost, perf, sureEnhance, enhanceStartStars, null, finalRatio, quiet) { }

    internal MushTownGame(ShotOptions shot, bool host, string? joinHost, bool perf, bool sureEnhance, int enhanceStartStars, string? dataDir, double finalRatio = 1, bool quiet = false)
    {
        _shot = shot;
        _hand.Drink = (chara, item, maxHp, maxMp) => DrinkPotion(chara, item, maxHp, maxMp); // a potion double-clicked in the bag waits for the cooldown too
        SureEnhance = sureEnhance;
        EnhanceStartStars = enhanceStartStars;
        _finalRatio = finalRatio;
        _quiet = quiet;
        _perf = perf; // --perf: the live performance overlay (GamePerf.cs); a --shot never shows it
        _rng = shot.Path != null ? new Random(1) : Random.Shared;
        _combat = new CombatSession(shot.Path != null ? new Random(1) : new Random());
        _host = host;
        _joinHost = joinHost;
        _shotBalloonRing = shot.Path != null && Path.GetFileNameWithoutExtension(shot.Path).Contains("balloonring");
        _deathHost.Add(new Rect(new Rectangle(0, 0, GameWidth, GameHeight))); // the popup root covers the screen; BuildDeathScene only refills its children
        _panelHosts = new[] { _invHost, _statHost, _skillHost, _questHost, _settingsHost, _shopHost }; // the panel-id order the Z row and the hit lookups use
        _tips = new Tips(this, () => _hand.Empty && !Holding, _items, _invLay, _statLay, _tipScroll); // the input step asks the tip layer what the hovered tip measures, so it exists before the HUD does
        _assetsDir = FindAssetsDir();
        _dataDir = dataDir ?? Path.Combine(Path.GetDirectoryName(_assetsDir)!, "data");
        _resources = new TextureResources(_assetsDir, shot.Path != null, () => GraphicsDevice);
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        OpenPerfLog(); // --perf: start the run's perf log (no-op without --perf or in a --shot)
        _statDesc = LoadJson<StatDescData>(Path.Combine(_assetsDir, "ui", "stat_desc.json"));
        _bgm = new BgmPlayer(Path.Combine(_assetsDir, "sound"), _quiet || _shot.Path != null);
        _audio.Add(_bgm);
        _npcSayLayer.Add(_npcSay); // the NPC bubbles: owned here, refilled per map
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "layouts");
        _layouts = new LayoutReloader(dir, GameLog, ApplyLayout);
        // The chat is the first window: the other windows open on top of it.
        // The chat sends the line to the server. Without a server (single
        // player) the line stays in the chat.
        int winStart = UiWindow.List.Count;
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
        _bossWindow = new BossWindow(this);
        _bossEnterWindow = new BossEnterWindow(this); // Adobis in the boss lobby opens it
        _guideWindow = new GuideWindow(this);
        _guideCardWindow = new GuideCardWindow(this);
        _macroWindow = new MacroWindow(this);
        new EquipWindow(this);
        new MedalWindow(this);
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
        _windows = UiWindow.List.GetRange(winStart, UiWindow.List.Count - winStart);
        // One raise row for everything that can come to the front: pinned
        // windows at the bottom, then the panels, then the other windows.
        foreach (var w in _windows) if (Pinned(w)) _hud.Row.Add(w.Host);
        _hud.Row.AddRange(_panelHosts);
        foreach (var w in _windows) if (!Pinned(w)) _hud.Row.Add(w.Host);
        RenumberRow();
        if (_shot.Path == null) _rollLog ??= new RollLog(NetLogPath()); // the first reload below must be able to log a bad file
        _layouts.TryReload();
        if (!_quiet && _shot.Path == null) _layouts.Watch(); // Debug builds only; tests and shots skip the OS watcher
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
        _flow.Add(_bossPreload);
        _flow.Add(_resources);
        _flow.Add(_network);
        _flow.Add(_session);
        _flow.Add(_mapSession);
        _flow.Add(_combat);
        _effects = new SkillEffects(_world, _wzSkills, _mobs, _textures, _rng) { Opacity = FxOpacity };
        _flow.Add(_hud);
        _flow.Add(_presenter);
        _flow.Add(_effects);
        var player = new GameObject();
        player.Add(_air); // before the mover: its fall cap is set before the feet fall
        player.Add(_mover);
        player.Add(_bubble);
        player.Add(_moveFx);
        player.Add(_charaPlate);
        _world.AddChild(player);
        var cam = new GameObject();
        cam.Add(_camera);
        cam.Add(_shake); // ticked before the mobs (they are added later), so a shake starts at its full height in the frame it is triggered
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
        while (!_presenter.ShotDone) RunOneFrame();
    }

    protected override void Initialize()
    {
        Window.ClientSizeChanged += OnClientSizeChanged;

        LoadQuestData(); // NPC/quest json before maps (views validate placements)
        LoadManifest(); // the ship list loads before any scan proves against it
        LoadLoadingSets(); // the loading screen's WorldSelect backgrounds (names only)
        LoadItemDefs(); // scanned roster before the doll art loop (and before customs validate rewards)
        LoadCashShop(); // the cash shop catalog proves its ids/prices before any window opens
        LoadBossParty(); // the Boss UI lists the boss table
        LoadVMatrix(); // the Matrix window reads the node table
        ValidateCustomQuests();
        ValidateDropTables(); // after item defs (drop ids prove against them)
        LoadShops(); // keeper stocks prove against the same defs
        LoadSkillDefs();
        LoadMapData(_shot.Path != null ? _shot.Map : SpawnMapId);
        LoadDollAssets(new List<int>()); // gear, hair and face action JSONs load on demand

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
            _mover.Action = _shot.Action;
            _combat.Frame = _shot.Frame;
            _mover.FacingRight = _shot.FacingRight;
            // a shot never types, so a shot named *balloon* shows a sample line
            if (Path.GetFileNameWithoutExtension(_shot.Path)!.Contains("balloon"))
                ShowBalloon("Hi! I am going to Southperry now, see you soon!");
            // *npcbubble* stands next to the nearest NPC and makes it say a line (a shot never runs Update)
            if (Path.GetFileNameWithoutExtension(_shot.Path)!.Contains("npcbubble") && _mapSession.NpcArts.Count > 0)
            {
                var near = _mapSession.NpcArts.OrderBy(a => Math.Abs(a.Spawn.X - _mover.X)).FirstOrDefault(a => _npcSay.Has(a.Spawn.NpcId));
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
                var ladder = _mapSession.Map.Ladders.FirstOrDefault(l => l.Ladder) ?? _mapSession.Map.Ladders.FirstOrDefault();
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
                    if (shotName.Contains("ladder_top") && PlayerMover.LadderTopPlatform(_mapSession.Map, ladder) is { } top)
                    {
                        _mover.Climb = null;
                        _mover.Ground = top;
                        _mover.Y = SceneMath.FootholdY(top, ladder.X);
                        _mover.Action = "stand1";
                    }
                    _combat.Frame = 0;
                    SnapCamera();
                }
            }
            if (shotName.Contains("guideboss")) _guideWindow.SetTab(1);
            if (shotName.Contains("guidespecial")) _guideWindow.SetTab(2);
            // the world map travel: the shot lands on the map it travelled to
            if (_shot.Travel != 0)
            {
                TravelTo(_shot.Travel);
                if (_shot.BossPreload >= 0)
                {
                    if (!_bossPreload.Active)
                    {
                        _loadBeat = 0;
                        throw new InvalidDataException($"--bosspreload needs a Boss battle map with a preload manifest (map {_shot.Travel} has none)");
                    }
                    _bossPreload.Advance(_shot.BossPreload);
                }
                else _loadBeat = 0; // shots skip Update: the black beat would never end
            }
        }

        if (_shot.Spine != 0)
        {
            _bossSpine = BossSpineRig.Load(GraphicsDevice,
                Path.Combine(_assetsDir, "spineboss", _shot.Spine.ToString(), "rig.json"));
            if (!_bossSpine.HasLook(_shot.SpinePage ?? ""))
                throw new InvalidDataException($"spine rig {_shot.Spine} has no page '{_shot.SpinePage}'");
            _bossSpineAnimator = new BossSpineAnimator(_bossSpine.Data) { IgnoreFlipTimelines = _shot.NoFlip };
            if (_shot.SpineAnim != null)
            {
                _bossSpineAnimator.Play(_shot.SpineAnim, false);
                _bossSpineAnimator.Seek((_shot.SpineMs ?? 0) / 1000f);
                Console.WriteLine($"spineboss {_shot.Spine}: {_shot.SpineAnim} -> {_bossSpineAnimator.AnimationName} at " +
                                  $"{_shot.SpineMs ?? 0} ms (duration {_bossSpineAnimator.Duration * 1000:F0} ms)");
            }
        }

        InitializeMenu(_shot.Screen);
        if (_shot.Path != null)
        {
            // Job screens pose the spine clip, not the char: --frame is the clip frame there.
            // The setup page always draws the stand1 doll, whatever --action says.
            string shotChar = _shot.Screen == "setup" ? "stand1" : _shot.Action;
            if (shotChar == "jump" && _save?.Slots[_slot] is { Hair: > 0 } shotChara)
                GetHairArt(shotChara.Hair, shotChar);
            // With --skill, --frame is the step of the skill's action script (Flame Haze has five), not a frame of --action.
            if (_shot.Screen is not ("job" or "job2") && _shot.Skill == 0 && _shot.Frame >= FrameCount(shotChar))
                throw new InvalidDataException($"action {shotChar} has no frame {_shot.Frame}");
        }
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
        _mapLoadAt = Stopwatch.GetTimestamp();
        int oldMap = _mapSession.Id;
        var loaded = MapLoader.Load(_assetsDir, mapId); // a bad map throws here: nothing below has run
        // all checks passed: commit everything at once, so a bad map leaves
        // the old map untouched and the menu can retry cleanly
        _mapSession.Commit(loaded, mapId, _world, _mover, id => new LifeStand { Game = this, Kind = 0, Id = id });
        if (_mapSpines != null)
            Console.WriteLine($"mapspine switch {oldMap} -> {mapId}: before {_mapSpines.PageCount} pages, " +
                              $"{_mapSpines.PageBytes / 1048576.0:F1} MB");
        _mapSpines?.Dispose();
        _mapSpines = null;
        _mapFirstFrameLogged = false;
        _mapFrameDrawn = false;
        // the minimap window is sized by this map and shows its mark: rebuild it
        _minimap.Dirty = true;
        EndTalkAndCheckNpcs(); // NPCs are static per map (talk ends with the map)
        // one object per NPC: its quest mark, and its own bubble when it has lines
        var npcs = new List<(int, NpcQuestMark, NpcBalloon?)>();
        foreach (var a in _mapSession.NpcArts)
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
    private void Spawn() => StandAt(_mapSession.Map.Info.SpawnX, _mapSession.SpawnGround);

    // Stand on this ground at x, still.
    private void StandAt(int x, FootholdItem ground)
    {
        _mover.X = x;
        _mover.Ground = ground;
        _mover.Y = SceneMath.FootholdY(ground, x);
        ResetMotion();
        RecoverPets(); // the pets stand beside him on the new ground
    }

    // Stop all motion: still speeds, no ladder, no drop-through, no swing.
    private void ResetMotion()
    {
        StandUpFromChair();
        _mover.Reset();
        _combat.Fighter.AttackLock = 0;
    }

    // The baked text, once the fonts are up: a window that sizes itself by a
    // string reads it. Readable once LoadContent has run; every window build
    // happens after that.
    internal UiText Ui => _ui!;

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _presenter.CreateTargets(GraphicsDevice, FadeW, FadeH);

        if (_shot.Path == null)
            _resources.Start();

        if (_shot.Path == null && _screen == Screen.Game) // a CLI session (--host/--join) goes straight to the world
            LoadWorldAssets();

        LoadMenuContent();
        LoadDeathArt();
        _gfx.Blur = _presenter.Blur; // the frosted glass source for the MENU window
        bool gameShot = _shot.Screen is null or "inv" or "invtrace" or "use" or "cashuserename" or "invscroll" or "stat" or "stat2" or "stat200" or "death" or "equipui" or "equipsetpart" or "equipcompare" or "enhance" or "enhancebagfull" or "tracetransfer" or "tracetransferempty" or "tracetransferdone" or "tracetransferreject" or "decorations" or "arc" or "arcask" or "arcfx" or "hyper" or "hyperlv" or "hyperpop" or "hyperpopdrag" or "hyperup" or "hyperreset" or "hyperhover" or "hyperhovermax" or "inner" or "innerlegendary" or "innerreset" or "innerresetlock" or "innerresetpoor" or "innerwords" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask" or "dec" or "etc" or "dropqty" or "dropqtymax" or "hud" or "fashionworn" or "skill" or "skillscroll" or "quest" or "questask" or "questforfeit" or "questpick" or "talk" or "settings" or "settingsrates" or "settingseffects" or "shop" or "shopscroll" or "shopnotice" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter" or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "keys" or "keyskills" or "quickedit" or "quickeditswap" or "quickeditnocap" or "menu" or "guide" or "guidecard" or "macro" or "macrohold" or "macrobind" or "macromove" or "party" or "partysearch" or "partyask" or "boss" or "bosslevel" or "bossin" or "bossout" or "bossenter" or "bossentermember" or "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice" or "vmatrix" or "vmatrixup" or "vmatrixfx" or "vmatrixresult" or "vmatrixreset" or "vmatrixshort" or "vstoneinv" or "vstone" or "vstonemax" or "vstoneresult" or "vstoneunlock" or "vstonefx" or "vstoneunlocked" or "vstoneunlockedpts" or "vmatrixlocked" or "vmatrixopened" or "vmatrixtip" or "vmatrixtip0" or "vtransform" or "vtransformshort";
        if (_shot.Wear && !gameShot)
            throw new InvalidDataException("--wear needs a game shot (menu screens have no demo to dress)");
        if (_shot.Path != null && gameShot) // game shots show mobs; menu shots don't
        {
            SetupShotMobs();
            StageMoveEffectShot(_shot.Path);
            StageGolluxShot(_shot.Path);
            SyncCharaPlate(); // staging is done (wear/buff/quest all staged the demo); shots skip Update
        }
    }

    // A CLI launch (--host/--join) enters the world with no menu and no loading screen: the player's own worn look (every
    // action), this map's NPCs and the map load now (the first frame must show them whole); every other skill frame is
    // queued for the background loader. The menu path loads the same set through the loading screen (EntryTextures) and
    // queues the hotkey skill frames beside it.
    private void LoadWorldAssets()
    {
        LoadFramesNow(EntryTextures()); // the map, the NPCs and the player's own look: decoded and uploaded now
        LoadMapSpines();
        SubmitGameSkillTextures(); // the skill frames not loaded above: the background loader fills them in
    }

    // Every png the first world frame draws: the player's own worn look (all actions), this map's NPCs, this map's back/tile/obj/
    // portal/minimap, and the pets. A --shot loads lazily, so this only enumerates. The loading screen submits these to the
    // background loader; a CLI launch loads them now (LoadWorldAssets). The hotkey skill frames are not here: they load in the
    // background (HotkeySkillFrames) without holding the progress bar, and a first cast brings its own frames up
    // (EnsureSkillFramesLoaded).
    private List<string> EntryTextures()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        void Add(string image) { if (seen.Add(image)) list.Add(image); }
        var chara = _save?.Slots[_slot];
        EachLookImage(chara?.Skin ?? 0, chara?.WornIds(), chara?.CashWorn,
            chara?.Hair ?? ItemData.DefaultHair, chara?.Face ?? ItemData.DefaultFace, Net.Actions, Add);
        foreach (var s in _mapSession.Map.Npcs)
            foreach (string image in LifeIdle(0, s.NpcId).Images) Add(image);
        if (chara?.PetSlots != null) // the pets stand beside him from the first frame
            foreach (var pet in chara.PetSlots)
                if (pet != null)
                    foreach (var frames in PetArtOf(pet.ItemId).Actions.Values)
                        foreach (var frame in frames) Add(frame.Image);
        foreach (var item in _mapSession.Map.Backs) if (item.Image != "") Add(item.Image);
        foreach (var item in _mapSession.Map.Tiles) if (item.Image != "") Add(item.Image);
        foreach (var item in _mapSession.AllObjs) if (item.Image != "") Add(item.Image);
        foreach (var item in _mapSession.Map.Portals) foreach (var f in item.Frames) Add(f.Image);
        foreach (var item in _mapSession.Map.Reactors)
        {
            foreach (var f in item.Frames) Add(f.Image);
            if (item.States != null)
                foreach (var st in item.States)
                {
                    foreach (var f in st.Idle) Add(f.Image);
                    foreach (var f in st.Hit) Add(f.Image);
                }
        }
        if (_mapSession.Map.MiniMap.Image != "") Add(_mapSession.Map.MiniMap.Image); // a map without a WZ miniMap has none
        return list;
    }

    // This map's NPC idle art: their first frame must show whole, and the world map / quest dialog load other NPCs when they draw them.
    private void LoadMapNpcTextures()
    {
        foreach (var s in _mapSession.Map.Npcs)
            foreach (string image in LifeIdle(0, s.NpcId).Images) LoadTexture(image);
    }

    private void LoadMapTextures()
    {
        // textures stay cached across maps (the map list is small, bounded); nothing unloads
        foreach (var item in _mapSession.Map.Backs) if (item.Image != "") LoadTexture(item.Image);
        foreach (var item in _mapSession.Map.Tiles) if (item.Image != "") LoadTexture(item.Image);
        foreach (var item in _mapSession.AllObjs) if (item.Image != "") LoadTexture(item.Image);
        foreach (var item in _mapSession.Map.Portals) foreach (var f in item.Frames) LoadTexture(f.Image);
        foreach (var item in _mapSession.Map.Reactors)
        {
            foreach (var f in item.Frames) LoadTexture(f.Image);
            if (item.States != null)
                foreach (var st in item.States)
                {
                    foreach (var f in st.Idle) LoadTexture(f.Image);
                    foreach (var f in st.Hit) LoadTexture(f.Image);
                }
        }
        if (_mapSession.Map.MiniMap.Image != "") LoadTexture(_mapSession.Map.MiniMap.Image);
        // --shot loads lazily on its first draw; live maps load inside the map-change beat.
        if (_shot.Path == null) LoadMapSpines();
    }

    // Parse-free map Spine load: MapLoader already read the clips; this only
    // uploads the current map's shared page textures.
    private void LoadMapSpines()
    {
        if (_mapSpines != null || _mapSession.Spines.Count == 0) return;
        var randomStart = _mapSession.Map.Backs.Where(b => b.RandomStart).Select(b => b.Spine)
            .Concat(_mapSession.Map.Objs.Where(o => o.RandomStart).Select(o => o.Spine)).OfType<string>();
        _mapSpines = new MapSpineSet(GraphicsDevice, _assetsDir, _mapSession.Spines, randomStart);
        _mapSpineStartMs = _shot.Path != null ? 0 : _timeMs;
        foreach (var (rel, ms) in _mapSpines.RandomStarts.OrderBy(p => p.Key))
            Console.WriteLine($"mapspine random start {rel}: {ms:F0} ms");
        Console.WriteLine($"mapspine {_mapSession.Id}: {_mapSpines.RigCount} rigs, {_mapSpines.PageCount} pages, " +
                          $"{_mapSpines.PageBytes / 1048576.0:F1} MB, pages {_mapSpines.LoadMs:F1} ms, " +
                          $"map load to pages ready {(Stopwatch.GetElapsedTime(_mapLoadAt)).TotalMilliseconds:F1} ms");
    }

    // The frame's input source is the _readKeyboard/_readMouse fields (real devices by
    // default; a test's empty delegates stay in charge across RunOneFrame). UpdateFrame
    // must not overwrite the fields from its parameters: that used to replace a test's
    // substitute with the real getters on the very first frame (T-20261221233534 A3).
    protected override void Update(GameTime gameTime)
    {
        UpdateFrame(gameTime, _readKeyboard, _readMouse);
        if (_shot.Path == null) SyncTextInput();
    }

    internal KeyboardState ReadKeyboard() => _readKeyboard();

    internal void UseInput(Func<KeyboardState> readKeyboard, Func<MouseState> readMouse)
    {
        _readKeyboard = readKeyboard;
        _readMouse = readMouse;
    }

    internal void UpdateFrame(GameTime gameTime, Func<KeyboardState> readKeyboard, Func<MouseState> readMouse)
    {
        PerfUpdateStart(); // frame clock: the upload budget below and the overlay both need it
        PerfPump(); // upload the finished decodes: fill the rest of the frame in game, no cap on the loading screen
        if (_shot.Path == null && _firstFrameDrawn && ((_bgmAfterFrame && _gameFrameDrawn) || !_bgmStarted))
        {
            _bgmStarted = true;
            _bgmAfterFrame = false;
            _gameFrameDrawn = false;
            PlayScreenBgm(); // the track of the screen we are on now: it starts the frame after the window shows (or after a game frame, when a screen change asked for it late)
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

        if (_bossPreload.Active)
        {
            // Advance at most one preload step per Draw cycle so MonoGame's fixed-timestep catch-up
            // never finishes the entire bar invisibly at 0% between two draws.
            if (!_preloadSteppedThisDraw)
            {
                _bossPreload.Step();
                _preloadSteppedThisDraw = true;
                if (!_bossPreload.Active) ResetElapsedTime();
            }
            _loadBeat = _bossPreload.Active ? Math.Max(_loadBeat, 1) : 0;
            _npcSayLayer.Enabled = _loadBeat == 0;
            base.Update(gameTime);
            return;
        }
        RefreshStats(); // one snapshot per frame: panels, movement and damage all read it
        var frame = new FrameInput();
        if (_perf) PerfInputPoll();
        if (!UpdateInput(gameTime, readKeyboard(), readMouse(), ref frame)) { base.Update(gameTime); return; } // an Esc closed a layer: nothing else runs this frame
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
        _combat.Tick(dtMs, UpdateToggles); // the fighter, the hidden summons, the toggles (a dead character pays and pulses nothing), the hurt frames, the death fall
        if (_combat.Fighter.InfinityDue && !_combat.Death.Dead) PayoutInfinity(); // Infinity's 5 s recovery
        if (_combat.Fighter.FamiliarDue && !_combat.Death.Dead) PayoutFamiliar(); // the Familiar bonus recovery
        for (int i = 0; i < _combat.Fighter.PoisonDue; i++) PoisonHurts();
        StepHazardsAndDebuffs(dtMs, !blocked);
        StepPrincessNoTrigrams(dtMs, !blocked);
        StepUserEffects(dtMs);
        PetPotionTick(); // the pets' registered potions (a dead character drinks nothing)
        PetPickupTick(); // before the tree step: a drop still falling this frame waits for the next scan
        SyncArcaneBuild(); // Arcane Aim stacks changed: refresh the snapshot and the Build
        SyncPetBuild(); // a pet or its equipment went on or off: the Build carries their numbers
        ClampPoolsToMax(); // learn/expire shrinks the pool, a new character's full pool lands here: clamp, never heal
        SendPartyHpIfChanged();

        // Held keys repeat; the portal and the ladder leap/drop-through are
        // one-shot presses.
        bool stunned = CannotAct; // no walk, turn, jump, ladder, portal, attack or skill
        bool alt = !blocked && !stunned && _hud.Input.Down(HotkeyAction.Jump);
        bool freshAlt = alt && _hud.Input.Fresh(HotkeyAction.Jump);
        var (up, freshUp, down, dirNow) = ReadMoveKeys(stunned, _combat.Fighter.Reversed,
            kb.IsKeyDown(Keys.Left), kb.IsKeyDown(Keys.Right),
            kb.IsKeyDown(Keys.Up), kb.IsKeyDown(Keys.Down),
            _hud.Input.Fresh(Keys.Up), _hud.Input.Fresh(Keys.Down));
        _upNow = up;
        _downNow = down;
        // The pickup is a bindable action like the attack; a modal window
        // takes the keys, so Z does not pick a drop up there. Releasing Z
        // lets the next press retry a drop the server missed.
        if (!_hud.Input.Down(HotkeyAction.Pickup)) _pickupSent.Clear();
        bool pickupFire = !blocked && !stunned && _hud.Input.Fire(HotkeyAction.Pickup); // nothing is picked up while stunned, grabbed, or pulled

        // Face the held direction before skills strike: same-frame turn+act
        // uses the new facing (the in-step update then agrees).
        _dirNow = dirNow;
        if (_combat.Fighter.AttackLock <= 0 && dirNow != 0 && _mover.Climb == null) _mover.FacingRight = dirNow > 0;

        // Ctrl swings the weapon (not on a ladder): the swing locks movement
        // for one playthrough; net play sends it, the local world judges it right here.
        // No swing without a judge (the disconnect frame has neither yet).
        if (!blocked && !stunned && !_combat.Fighter.Pigged && _hud.Input.Fire(HotkeyAction.Attack) && _mover.Climb == null && _combat.Fighter.AttackLock <= 0 && HasJudge() && HasWeapon())
        {
            StandUpFromChair();
            string attackAction = RollSwing();
            _combat.Fighter.StartAttack(Delays(attackAction, Chara?.Skin ?? 0).Sum(), AttackScale());
            PlaySfx(SwingKey());
            if (_network.Client != null && _network.Client.Connected) _network.SendAttack();
            else if (_mapSession.Local != null)
            {
                foreach (var h in _mapSession.Local.Strike(_mapSession.Id, _mover.X, _mover.Y, _mover.FacingRight, Random.Shared, CurrentBuild()))
                    ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
                DrainDrops(_mapSession.Local);
            }
        }

        // Z grabs the nearest drop in reach: net play asks the server (a miss
        // answers nothing), the local world judges it right here. The client
        // pre-filters the judge box, so a nearer-but-out drop never blocks one.
        if (pickupFire && HasJudge())
        {
            int best = ZPickupTarget();
            if (best != 0)
            {
                _pickupSent.Add(best);
                if (_network.Client != null && _network.Client.Connected) _network.SendPickup(best);
                else if (_mapSession.Local != null)
                {
                    var d = _mapSession.Local.Pickup(best, _mapSession.Id, _mover.X, _mover.Y);
                    if (d != null) ApplyDropTake(d.Uid, -1, true, d.Kind, d.Id, d.Count, d.Amount);
                }
            }
        }

        // A skill casts through the binding table: no hardcoded keys. The
        // skills have no default bindings, so this loop is idle until a key
        // is bound to one. Two skills on the same frame cast in ascending id
        // order, not in the table's insertion order.
        if (!blocked)
            CombatSession.CastBound(_hud.Input.SkillCasts(id => _wzSkills.TryGetValue(id, out var wz) && (wz.TurnedOverByPress || wz.Traits.HasFlag(SkillTraits.RopeLift))), CastSkill);
        UpdateMacro(blocked || stunned); // a stun ends a running macro, like a modal

        // The feet step in Shared: snapshot in, outputs drained after. Skills
        // above already poked the state (leaps, dashes); travel and respawn
        // land after the step, same frame.
        UpdateManaWave(freshAlt, up);
        _mover.AttackAction = _combat.AttackAction(dtMs); // a script runs as long as the lock, like a swing
        _mover.PoseAction = _combat.StepCastPose(dtMs); // a buff pose plays in the place of the stand
        StepChair(dtMs, dirNow, down, freshAlt, freshUp); // after StepCastPose so sitting pose isn't overwritten
        bool consumedUp = !blocked && !stunned && freshUp && TryUsePapulatusTimeGate();
        _mover.Input = new PlayerInput
        {
            Dir = dirNow,
            Up = up,
            Down = down,
            JumpHeld = alt,
            JumpPressed = freshAlt,
            UpPressed = freshUp && !consumedUp,
            Locked = _combat.Fighter.AttackLock > 0 || _ropeLift, // a Rope Lift rise holds the keys: no walk, no jump, no ladder grab while it runs
            Walk = OwnWalk(),
            Jump = OwnJump(),
        };
        if (_combat.Death.Dead) { ClearPull(); _golluxBombLeftMs = 0f; }
        else if (_golluxBombLeftMs > 0f) _golluxBombLeftMs = Math.Max(0f, _golluxBombLeftMs - dtMs);
        StepPull(dtMs);
        SyncPets(); // one view per equipped pet: the tree steps them right after the feet
        SyncMoveEffects();
        TreeUpdate.UpdateObject(_world, dt);
        StepAfterTree(dt);
        SweepAndLand();
        UpdatePapulatusCraneHold(dtMs);
        HoldInHand(); // after the feet and the arms have stepped, before the State goes out
        // the pose frame and the camera are final here: the State below carries them (and the new map, if a portal fired)
        _combat.StepFrame(_mover, dtMs, HurtFrame(), action => Delays(action, Chara?.Skin ?? 0, Chara?.Hair ?? ItemData.DefaultHair), PoseFrame);

        var (targetX, targetY) = CameraTarget();
        _camera.Follow(dt, targetX, targetY);

        PumpNet();

        SpawnFloatEnds(); // after the peer states: a float that ended this frame plays its end where the actor stands

        // Local AI (dropped links tick it live; shots pose it frozen and
        // never reach Update): the world steps every frame and we apply its
        // events like net ones.
        TickLocalWorld(dtMs, withPlayer: true);
        SendBossReadyIfDue();
        if (_bossLeaveDue) LeaveBossBattle(); // after the net's and the local world's events: a map change must not happen in the middle of them
        SyncCharaPlate();
    }

    // After the tree step, in this order: the Rope Lift rise (it sets the action of the feet), the cast pose that action covers, the slow fall's bubble, then the UI tree.
    private void StepAfterTree(float dt)
    {
        UpdateRopeLift(dt); // after the mover step: the rise's place is the one drawn
        _combat.EndCastPoseIfCovered(_mover.Action);
        _bubble.Active = _air.Floating && _air.ShowBubble; // only Mana Wave's slow fall has the bubble (Blink floats without it)
        _uiScene.Update(dt); // the NPC bubbles keep their own clock
    }

    // Before the pose frame, the camera and the net State: the enhancement show's end, the arrivals, the sweep of what ended, then the portal or the fall.
    private void SweepAndLand()
    {
        EnhancementWindow?.FinishFullStage();
        // Before the draw: a corpse and a finished effect both sit on
        // Frame == Frames.Count, and the draw reads that frame. A number does
        // not crash, it just keeps drawing and ageing. All three belong here.
        _effects.SpawnImpacts(); // a ball that arrived explodes (before the sweep takes it away)
        MobArt.CollectDead(_mobs, _world, _markStacks, _mobDots);
        DropArt.CollectDead(_drops, _world);
        CollectDeadShadows();
        CollectDeadAreaWarnings();
        ResolveLandedEyes(); // a landed Eye throw starts its altar flow (judge/shadow) before the draw
        PoolSweep.CollectDead(_numbers, _world, _numberPool);
        _effects.CollectDead();
        if (_mover.JumpSfx) PlaySfx("jump");
        if (_mover.Travel is { } travel)
        {
            _mover.Travel = null; // consume the press: this frame switches once
            ActivatePortal(travel);
        }

        if (_mover.FellOut)
        {
            Console.WriteLine($"fell out of the world at ({_mover.X:F0},{_mover.Y:F0}), respawned at spawn");
            Spawn();
            SnapCamera(); // teleport: snap, don't swoosh across the map
            ReseedPortalState(); // the spawn spot, not the old one
        }
    }

    internal static (bool Up, bool FreshUp, bool Down, int Dir) ReadMoveKeys(bool stunned, bool reversed, bool leftDown, bool rightDown, bool upDown, bool downDown, bool upFresh, bool downFresh)
    {
        if (stunned) return (false, false, false, 0);
        bool up = reversed ? downDown : upDown;
        bool freshUp = up && (reversed ? downFresh : upFresh);
        bool down = reversed ? upDown : downDown;
        int dir = (rightDown ? 1 : 0) - (leftDown ? 1 : 0);
        if (reversed) dir = -dir;
        return (up, freshUp, down, dir);
    }

    // character around 70% down the screen, clamped to map bounds.
    // Pierre (105200610, VR height 379 < 768) and Von Bon Realm (105200520, VR height 370 < 768) align their
    // art floor bottoms (702 and 491) flush with the HUD top (698) without touching shared SceneMath.ClampCamera.
    private (int x, int y) CameraTarget()
    {
        int x = SceneMath.ClampCamera((int)Math.Floor(_mover.X) - GameWidth / 2, _mapSession.Map.Info.VrLeft, _mapSession.Map.Info.VrRight, GameWidth);
        int y = _mapSession.Id switch
        {
            CraData.LobbyMap => -369,       // foot/0.png bottom 342 -> 711 flush under status bar top 710
            CraData.PierreMap => -18,       // 702 (tablecloth bottom) - 720 (status bar top)
            CraData.VonBonRealmMap => -253, // align tile bottom flush above status bar (eliminates ~20px sky sliver)
            _ => SceneMath.ClampCamera((int)Math.Floor(_mover.Y) - (int)(GameHeight * 0.7), _mapSession.Map.Info.VrTop, _mapSession.Map.Info.VrBottom, GameHeight),
        };
        return (x, y);
    }

    // Land on the ground under the target portal (same map or another one).
    // The exporter already proved the portal and its ground exist, so a miss
    // here means hand-edited assets.
    private void SwitchMap(int tm, string tn)
    {
        PlaySfx("portal");
        if (tm != _mapSession.Id) EnterMap(tm);
        var (land, ground) = _mapSession.Landing(tm, tn);
        _mover.X = land.X;
        _mover.Ground = ground;
        _mover.Y = SceneMath.FootholdY(_mover.Ground, land.X);
        _mover.OnTravel();
        ClearPull(); // same-map cx* teleport cancels any active Gollux inhale pull (keeps P2 reverse bomb)
        _combat.Fighter.AttackLock = 0;
        SnapCamera();
        ReseedPortalState(); // the arrival spot, not the old one
        RecoverPets(); // a new map: the pets stand beside him here, whatever ground they stood on before
    }

    // The world map: travel to another map and land on its spawn point.
    internal void TravelTo(int mapId)
    {
        if (_heldBy != 0) return; // in an arm's hand he cannot leave by himself (the world map, the Boss UI); LeaveBossBattle lets go first
        StandUpFromChair();
        PlaySfx("portal");
        EnterMap(mapId);
        Spawn(); // the new map's spawn ground (the map data proved it exists)
        _mover.OnTravel(); // no instant re-travel through the portal next to it
        ReseedPortalState();
        SnapCamera();
    }

    // The arrival spot may be a portal: the mover must not step into it again.
    private void ReseedPortalState()
    {
        _mover.WasInPortal = SceneMath.FindPortal(_mapSession.Map.Portals, _mover.X, _mover.Y, _mover.PortalAllowed, _mover.ScriptPortal) != null;
        _mover.SeedContactPortal(SceneMath.FindContactPortal(_mapSession.Map.Portals, _mover.X, _mover.Y, _mover.PortalAllowed));
    }

    private bool _localGolluxRewardTicket;

    // Shared portal execution for Up-key entry and mouse-click boss-room exits.
    internal void ActivatePortal(PortalItem travel)
    {
        if (travel.Return)
        {
            if (Chara is { BossReturnMap: > 0 }) LeaveBoss();
            else _mover.OnTravel(); // no saved trip: stay here and drop the portal press
        }
        else if (_mapSession.Id == GolluxData.LobbyMap && travel.Pn == "in01")
        {
            _mover.OnTravel();
            ReseedPortalState();
            ShowWindow(HotkeyAction.BossEnter); // official lobby script portal in01 (testGotoBigBoss) opens Boss Entry
        }
        else if (IsPapulatusEntrance(_mapSession.Id, travel))
        {
            _mover.OnTravel();
            ReseedPortalState();
            _bossEnterWindow.OpenForFamily(PapulatusData.Family);
        }
        else if (CraData.PortalFamily(_mapSession.Id, travel.Pn) is > 0 and var craFamily)
        {
            _mover.OnTravel();
            ReseedPortalState();
            _bossEnterWindow.OpenForFamily(craFamily);
        }
        else if (CygnusData.PortalFamily(_mapSession.Id, travel.Pn) is > 0 and var cygnusFamily)
        {
            _mover.OnTravel();
            ReseedPortalState();
            _bossEnterWindow.OpenForFamily(cygnusFamily);
        }
        else if (_mapSession.Id == CraData.VonBonMap && travel.Pn.StartsWith("Pt", StringComparison.Ordinal))
        {
            _mover.OnTravel();
            ReseedPortalState();
            TravelTo(CraData.VonBonRealmMap);
        }
        else if (_mapSession.Id == GolluxData.HeadMap && travel.Tm == GolluxData.HeartMap)
        {
            LeaveGolluxViaOut00();
        }
        else if (_mapSession.Id == GolluxData.HeartMap && travel.Tm == GolluxData.LobbyMap)
        {
            _mapSession.Local?.ClearGolluxRoom();
            _bossRoom = null;
            SwitchMap(travel.Tm, travel.Tn);
            SaveChara();
        }
        else SwitchMap(travel.Tm, travel.Tn);
    }

    private static bool IsPapulatusEntrance(int mapId, PortalItem portal) =>
        mapId == PapulatusData.LobbyMap && portal.Pt == 7 && portal.Pn == "in00";

    // Shared portal predicate setup for both EnterMap and direct-to-lobby login (FinishEnterGame).
    internal void SyncPortalPredicates(int mapId)
    {
        _mover.PortalAllowed = p => mapId == GolluxData.HeadMap
            ? GolluxData.PortalEnabledForPhase(p.Pn, _bossStage)
            : mapId == CraData.VonBonMap && p.Pn.StartsWith("Pt", StringComparison.Ordinal)
                ? CraData.IsVonBonPortalOpen(p.Pn, _bossFlags)
                : mapId != CygnusData.BanishMap || CygnusData.IsBanishPortalOpen(p.Pn, _bossFlags);
        _mover.ScriptPortal = p => (mapId == GolluxData.LobbyMap && p.Pn == "in01")
            || IsPapulatusEntrance(mapId, p)
            || CraData.PortalFamily(mapId, p.Pn) != 0
            || CygnusData.PortalFamily(mapId, p.Pn) != 0
            || (mapId == CraData.VonBonMap && p.Pn.StartsWith("Pt", StringComparison.Ordinal));
    }

    // The map change: the data, the art, the mobs and the peers.
    private void EnterMap(int mapId)
    {
        if (mapId == GolluxRewardMap && _mapSession.Local != null && _shot.Path == null)
        {
            if (!_localGolluxRewardTicket)
                mapId = GolluxData.LobbyMap;
            else
                _localGolluxRewardTicket = false;
        }
        _combat.Fighter.PotionLeftMs = 0; // leaving the map lifts its potion cooldown at once
        _bossStacks = 0;
        _bossPhaseLeftMs = 0;
        _bossReadySentMap = 0;
        _mapFrameDrawn = false;
        SyncPortalPredicates(mapId);
        RememberBossTrip(mapId); // before the data swaps: it reads the map the player came from
        if (_mapSession.Id == CraData.PierreMap && mapId != CraData.PierreMap) _combat.Fighter.ClearPierreHat();
        if (_mapSession.Id == PapulatusData.BattleMap && mapId != PapulatusData.BattleMap)
            ClearPapulatusRoom();
        if (CygnusData.IsBattleOrBanishMap(_mapSession.Id) && !CygnusData.IsBattleOrBanishMap(mapId))
        {
            _combat.Fighter.SetStatus(PlayerStatus.Reverse, 0);
            _combat.Fighter.SetStatus(PlayerStatus.Zombify, 0);
            _combat.Fighter.SetStatus(PlayerStatus.Pig, 0);
            _combat.Fighter.SetStatus(PlayerStatus.Tornado, 0);
            _golluxBombLeftMs = 0f;
        }
        if (WindowFor(HotkeyAction.Bosses) is { } w) w.Dirty = true; // the Boss UI's inside state follows the map
        _bossEnterWindow.Hide(); // the Boss Entry window belongs to the boss lobby
        CancelRopeLift(); // the rise belongs to the old map
        StandUpFromChair(); // switching map always clears chair state (covers non-TravelTo portals/BossLeave/BossCall)
        ClearMoveFx();
        LoadMapData(mapId);
        LoadMapTextures();
        LoadMapNpcTextures(); // the new map's NPCs load now (under the map-change beat)
        PlayScreenBgm(); // the new map has its own track
        ClearPeers(); // peers stay on the old map; their live states refill this one
        // Cancel any previous preload and queue the new battle map's Spine assets
        // before RefreshLocalMobs so the local world does not sync-load them first.
        _bossPreload.Cancel();
        _preloadSteppedThisDraw = false;
        ClearPull();
        ClearClientHazards();
        ClearUserEffects();
        ClearPrincessNoTrigramState();
        _golluxBombLeftMs = 0f;
        if (BossPreloadCatalog.ForMap(mapId) is { } manifest && !HasBossPreloaded(manifest))
            BeginBossPreload(manifest);
        if (_mapSession.Local != null) RefreshLocalMobs(); // the local world re-lists the new map
        else { ClearMobs(); ClearDrops(); DropNumbers(); DropFx(); } // net: the server re-pushes them
        _worldMapWindow.OnMapChanged(); // the pin follows the player on an open world map
        _loadBeat = LoadBeat; // real map change: black beat (same-map jumps stay instant)
        _npcSayLayer.Enabled = false; // the beat starts now: hide the bubbles before this frame draws
        ResetElapsedTime();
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
        GraphicsDevice.SetRenderTarget(_presenter.Scene);
        DrawBase();
        if (_screen == Screen.Game && _bossSpine == null && !_bossPreload.Active) DrawGameLayers();
        GraphicsDevice.SetRenderTarget(null);
        if (_screen == Screen.Game && _bossSpine == null && !_bossPreload.Active && !_mapFirstFrameLogged)
        {
            _mapFirstFrameLogged = true;
            Console.WriteLine($"map first frame {_mapSession.Id}: {Stopwatch.GetElapsedTime(_mapLoadAt).TotalMilliseconds:F1} ms since LoadMapData");
        }

        if (_screen == Screen.Game && _bossSpine == null && !_bossPreload.Active && _loadBeat == 0)
            _mapFrameDrawn = true;
        if (_shot.Path == null)
        {
            if (_screen == Screen.Game) _gameFrameDrawn = true; // the deferred track may play now: one world frame is drawn
            _presenter.Blit(GraphicsDevice, _spriteBatch, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
            base.Draw(gameTime);
            PerfDrawDone(); // end of this frame's busy time for the next upload budget (after the blit, before the present)
            _firstFrameDrawn = true;
            return;
        }

        _presenter.Shoot(GraphicsDevice, _spriteBatch, _shot.Path);
        Exit();
    }

    // The picture under the windows: the black beat (it only reads the counter, the map change sets it), the shop's own black, the world, the loading screen or the menu.
    private void DrawBase()
    {
        if (_bossSpine != null)
        {
            GraphicsDevice.Clear(new Color(60, 64, 72));
            _bossSpine.Draw(GraphicsDevice, _bossSpineAnimator!, _shot.SpinePage ?? "",
                GameWidth / 2, GameHeight - 68, false);
        }
        else if (_loadBeat > 0)
        {
            if (_bossPreload.Active) DrawBossLoading();
            else GraphicsDevice.Clear(Color.Black);
        }
        else if (_screen == Screen.Game)
        {
            if (_cashShopWindow.Show) GraphicsDevice.Clear(Color.Black); // the shop is its own scene
            else DrawScene();
        }
        else if (_screen == Screen.Loading)
            DrawLoading();
        else
            DrawMenu();
    }

    // The tree's layers and the HUD over the world: a live frame reads the window mouse, a shot the posed one (shots never run Update).
    private void DrawGameLayers()
    {
        if (_shot.Path == null && !EnhancementInputLocked) { var (hx, hy) = MouseGamePos(_readMouse()); SyncLayers(new Point(hx, hy)); } // whatever this frame changed (click, Esc, net, map, death) lands in the tree before the draw
        else SyncLayers();
        if (_menuWindow.Show) _presenter.CaptureBlur(GraphicsDevice, _spriteBatch); // the frosted glass source, before the windows draw
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        if (_shot.Path == null)
        {
            if (EnhancementInputLocked) DrawHud(_hud.Input.Mouse.X, _hud.Input.Mouse.Y, false);
            else
            {
                var ms = _readMouse();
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
        ClearPanelDrags(); // a reload mid-drag drops the grab
        foreach (var w in UiWindow.List) { w.Pos = w.LayoutPos(); w.Dirty = true; w.Drag = null; } // the new windows go back to the file spot
        ApplySavedPanelStatesAndPositions(); // saved positions and states take priority over layout defaults without overwriting settings.json
        if (_contentLoaded) BuildScreenScene(); // ctor reload skips: no textures yet
    }

    // The layouts folder (next to assets/). Every panel reads its own file
    // from here: layouts/panel-<name>.json.
    public static string LayoutsDir => Path.Combine(Path.GetDirectoryName(FindAssetsDir())!, "layouts");

    // The assets folder (the exported art and the json files).
    internal static string AssetsDir => FindAssetsDir();

    // The game data the new windows read.
    internal MapData GameMap => _mapSession.Map;
    internal float PlayerX => _mover.X;
    internal float PlayerY => _mover.Y;
    internal CharaSlot? Chara => _save?.Slots[_slot];
    internal long Meso => _save?.Slots[_slot]?.Mesos ?? 0;
    internal IReadOnlyDictionary<int, ItemData> Items => _items;
    internal CashShopCatalog CashShop => _cashShop;

    private static string FindAssetsDir()
    {
        // run from bin/Debug/net10.0-windows -> walk up to the repo root (where MushTown.sln is)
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
}
