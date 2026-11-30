using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Lobby: saves -> server -> characters -> job -> setup -> game.
// Art is official modern UI from assets/ui (normal states only, hover is a
// white overlay); every string is baked white and tinted at draw time.
public partial class MushTownGame
{
    private enum Screen { Saves, Server, Chars, Job, Setup, Game }

    private Screen _screen = Screen.Game;
    private SaveStore _store = new();
    private string _savesPath = "";
    private SaveData? _save;
    private int _saveSlot;
    private int _slot;
    private string? _hostPick; // null = this PC (host here), else the LAN IP to join
    private Task<List<FoundHost>>? _scanTask; // a running LAN scan (UpdateServer collects it; shots never start one)
    private List<FoundHost> _hosts = new();
    private bool _scanWasDown;
    private Scene _menuScene = null!; // rebuilt on every menu entry (rows/slots follow live data)
    private GameObject _csDeleteModal = null!; // delete root; Enabled is the open flag
    private GameObject _pager = null!; // pager container (enter-select yields to it)
    private string _focus = "";
    private string _name = "";
    private string _error = "";
    private bool _mouseWasDown, _rightWasDown, _enterWasDown, _escWasDown, _backWasDown;
    private float _backTimer;
    private UiText _ui = null!;
    private Texture2D _pixel = null!;
    private RollLog? _rollLog;
    private int _page; // char-select page 0-4 (12 slots each)
    private List<JobData> _jobs = new(); // class roster (assets/ui/jobs.json)
    private int _jobPick; // picked class: index into _jobs
    private int _jobPage; // class card page (14 cards each)
    private int _walkFrame;
    private float _walkT;
    private int _walkSlot = -1; // walk restarts when the selection moves
    private UiClip _ghost = null!;
    private UiClip _portal = null!;
    private UiClip _motes = null!;
    private string _hoverId = ""; // last hovered button id (hover sfx plays on change)

    // One looping overlay clip: frames plus their player state.
    private sealed class UiClip
    {
        public UiFramesData Data = new();
        public int Frame;
        public float Timer;
    }

    private static readonly Color Ink = new(50, 50, 50); // dark text on white art
    private static readonly Color Hint = new(153, 153, 153); // official hint gray
    private static readonly Color ErrRed = new(220, 60, 50);
    private static readonly Color ListGray = new(140, 149, 153); // official font:charNumNormal #8C9599
    private static readonly Color MenuInk = new(43, 8, 5); // baked button text median, sampled off btn_astra

    private Texture2D MenuTex(string file) => _textures["menu/" + file];

    // Wooden sign board (saves + server): a header sign, a stretchable cream
    // body, a mushroom base. Rows are baked pill buttons with gaps between;
    // the Exit and Cancel plaques match each other. All numbers live in
    // layouts/menu-layout.json (DEBUG builds reload it live); code only centers.
    private int PanelTop(int bodyH) => (GameHeight - (MenuTex("sign_top.png").Height + bodyH + MenuTex("sign_bot.png").Height - MenuLayout.OverlapTop - MenuLayout.BotUp)) / 2;
    private int BodyY(int bodyH) => PanelTop(bodyH) + MenuTex("sign_top.png").Height - MenuLayout.OverlapTop;
    private int PanelBottom(int bodyH) => BodyY(bodyH) + bodyH - MenuLayout.BotUp + MenuTex("sign_bot.png").Height;
    // Menu space shrinks toward the panel center: layout math above runs
    // full-size (the file's numbers), every rect below comes out scaled.
    private float MS => MenuLayout.Scale;
    private int MSS(int v) => (int)(v * MS);
    private int MSX(int x) => GameWidth / 2 + (int)((x - GameWidth / 2) * MS);
    private int PanelTopS(int bodyH) => (GameHeight - (int)((MenuTex("sign_top.png").Height + bodyH + MenuTex("sign_bot.png").Height - MenuLayout.OverlapTop - MenuLayout.BotUp) * MS)) / 2;
    private int MSY(int y, int bodyH) => PanelTopS(bodyH) + (int)((y - PanelTop(bodyH)) * MS);
    private Rectangle MSR(Rectangle r, int bodyH) => new(MSX(r.X), MSY(r.Y, bodyH), MSS(r.Width), MSS(r.Height));
    private int PanelBottomS(int bodyH) => MSY(PanelBottom(bodyH), bodyH);

    private void InitializeMenu(string? shotScreen)
    {
        if (SaveNames.Length != SaveStore.MaxSaves || SaveBtnFiles.Length != SaveStore.MaxSaves)
            throw new InvalidDataException("save names/buttons drifted from MaxSaves");
        if (PageSlots * Pages != SaveStore.MaxHeroes)
            throw new InvalidDataException("char pages drifted from MaxHeroes");
        string dataDir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "data");
        _savesPath = Path.Combine(dataDir, "saves.json");
        Window.TextInput += (_, e) => MenuTextInput(e.Character);
        if (_shot.Path == null && !_host && _joinHost == null) // real menu session only: CLI never touches saves
        {
            _store = SaveStore.Load(_savesPath, InputController.IsSingleKey);
            _rollLog ??= new RollLog(NetLogPath());
            _screen = Screen.Saves; // every launch starts at saves (no session skip)
        }
        if (_shot.Path != null) // every shot rides on the demo save: the HUD, the name plate and the panels read it
        {
            _store = DemoStore(_shot.Skin ?? 0);
            _saveSlot = 0;
            _save = _store.Saves[0];
            // What each --screen poses (the options and the shots Program.cs already describes are not repeated):
            //   stat poses the character info window, stat2 its second page; stat200 poses a hero fresh from the
            //     create page (level 200); --job picks its class (default 210), stat/stat2/skill take --job too, so the
            //     demo plays that class (look at a mage's attack speed, or a job's skill pages).
            //   --job on a game pose shot (--hit, --skill, --hurt; no --screen) poses a fresh level 200 hero of that class, in the
            //     starter kit, like stat200 (the demo is level 7: a Fire/Poison cast on a level 200 mob would do 1 damage).
            //     --skill with a WZ skill (Energy Bolt) follows --facing, lets --aiticks gather the mobs first and --weak
            //     marks them first (the cast is the last thing the shot does). A ball skill judges when its ball arrives:
            //     --flyms <ms> then runs the world that long after the cast. The cast effect starts at once; the ball
            //     appears at the body action's attack frame (Energy Bolt: 390 ms), then flies, explodes and shows numbers
            //     one server tick later. --recast <ms> (with --flyms) then casts again at the same mobs (never a crit, so
            //     the two casts look different) and runs the world that long: the second numbers start at the heads
            //     while the first are still up.
            //     --standoff <px> moves the caster away from the first mob (default 250): out of
            //     reach, the ball has no target. The big blue shape in front of the caster is the cast effect (WZ effect,
            //     16 frames x 60 ms = 960 ms), not a second ball.
            //   --teleport <dir> --at <x>[,<y>] (no --screen) poses a level 200 Fire/Poison hero (--job 210) standing at feet x <x>,
            //     on the ground nearest below feet height <y> (default: the map's spawn height), the key of <dir> held, and casts
            //     Teleport that way through the real cast path (CastTeleport: the keys, the landing rules, the MP, the effect); the
            //     shot is the landing, with the effect posed at its fourth frame. --teleportpre stops before the cast. The camera stays
            //     where the pre shot has it, so the two shots show the move. --hold <ms> keeps the key held after the cast and lets the
            //     mover run that long (the hero walks on, as with a real key held): it shows a wall stopping the walk. --teleportpre --hold walks
            //     with the key held and does not cast.
            //     --teleportfrom <rope|swing> starts the cast from a rope or ladder (the one at --at) or in the middle of a weapon swing.
            //   --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>] (no --screen) poses a level 200 Fire/Poison hero (--job 210) and
            //     plays Mana Wave through the Client's own check (UpdateManaWave) and the air state: boost = Up and Jump together on the
            //     ground, air = a jump, then Up and Jump together in the air, float = a boost, then Jump pressed again and held (the
            //     slow fall), release / timeout = the slow fall ended by letting Jump go / by the 5 s limit (the end effect shows).
            //     The shot is <ms> after the move starts; the feet height and speed are printed. See Program.cs.
            //   death poses the death scene: the tombstone landed, the ghost with its head, the name, the revive popup.
            //   fashionworn poses a world character wearing cash fashion. settings poses the volume window.
            //   shop (with --talk) poses the shop.
            //   skill poses the skill window; skillscroll poses the beginner page scrolled to its end (needs --skilltab 0).
            //   minimap / minimapbig pose the small and the large layout; minimapnpc / minimapfilter add the NPC list
            //     or the filter. --hover on an NPC dot of the minimap shows that NPC's tip.
            //   worldmap poses the world map window: worldmapsearch with the search window, worldmapask the confirm box,
            //     worldmapcombo the open area list, worldmapworld the open world list, worldmapmaps the open map list,
            //     worldmaproot the Arcane River root page after Arcane River is picked in the first list.
            //   keyskills is the key window with Energy Bolt, Meditation, Flame Orb, Poison Breath, Explosion and Elemental Adaptation on the keys 2 to 7 (the strip shows them too; Meditation is a passive that an old save may keep on a key):
            //     park --hover on a key of the keyboard or a cell of the strip to see the skill tooltip.
            //   keys poses the key window: quickedit has the Quick Slots button clicked and the Q cell picked, quickeditswap
            //     has W pressed on the Q cell (two cells swap keys), quickeditnocap has Backspace, CapsLock, right Shift,
            //     numpad 0 and the Windows key pressed on the first five cells (keys with no cap art: the cell draws the key name).
            //   menu poses the big MENU window; guide the GUIDE content window, guidecard the small GUIDE card.
            //   macro poses the skill window with the macro list (row 1 holds three skills, row 3 two); macrohold holds
            //     an active skill in the hand (--hover points at a macro slot); macromove picks a skill up from a macro
            //     slot (its slot draws blank; --hover); macrobind binds the macros to the 1 key and the G key of the key
            //     window and to the first quick slot.
            //   party poses the party window, partysearch the party search window, partyask the party invite popup.
            //   cashshop poses Utility / Convenience, cashshopfashion Fashion / Weapons, cashshopfashionoutfits
            //     Fashion / Outfits, cashshopreset and cashshopempty the search results, cashshopcart the preview cart,
            //     cashshopladder the standing on the top of the ladder, cashshopbeauty Beauty / Hair Styles,
            //     cashshopbeautygear Beauty + Fashion combined, cashshopface Beauty / Faces, cashshopfacegear
            //     Beauty / Faces + Fashion combined, cashshopcheckout and cashshopbuyall the checkout and buy-all steps,
            //     cashshopnotice the cash shop notice box ("The cart is full.").
            //   job / job2 pose the job screen (--job picks the class; job2 the second card page); setup poses the
            //     name confirm box (--job picks the class).
            _screen = shotScreen switch
            {
                null => Screen.Game,
                "saves" => Screen.Saves,
                "server" => Screen.Server,
                "chars" or "chars2" or "delete" => Screen.Chars,
                "job" or "job2" => Screen.Job,
                "setup" => Screen.Setup,
                "inv" or "use" or "cashuserename" or "invscroll" or "stat" or "stat2" or "stat200" or "death" or "equipui" or "equipsetpart" or "decorations" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask" or "dec" or "dropqty" or "dropqtymax" or "hud" or "fashionworn" or "skill" or "skillscroll" or "quest" or "questask" or "questforfeit" or "questpick" or "talk" or "settings" or "shop" or "shopscroll" or "shopnotice" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter" or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "keys" or "keyskills" or "quickedit" or "quickeditswap" or "quickeditnocap" or "menu" or "guide" or "guidecard" or "macro" or "macrohold" or "macrobind" or "macromove" or "party" or "partysearch" or "partyask" or "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice" => Screen.Game,
                _ => Screen.Saves,
            };
            _slot = _screen == Screen.Job || _screen == Screen.Setup ? 1 : 0; // job/setup target the empty slot
            if (shotScreen == "chars2") _slot = PageSlots; // empty slot: no start/delete on the empty-page shot
            if (shotScreen == "use") // the coupon tooltip shot: one damage skin coupon in the USE tab
                Inventory.Add(_save!.Slots[_slot]!, "use", _items.Values.First(d => d.DamageSkin == 1426).ItemId, 1);
            if (shotScreen is "inv" or "use" or "dropqty" or "dropqtymax" or "cashuserename" or "dec" or "hud") _showInv = true;
            if (shotScreen == "use") _invTab = 1;
            if (shotScreen == "dec") _invTab = 5; // the DEC bag only: no equipment window
            if (shotScreen == "cashuserename") PoseCashUse(5400000);
            if (shotScreen is "dropqty" or "dropqtymax") PoseDropQuantity(shotScreen == "dropqtymax");
            if (shotScreen == "invscroll") { _showInv = true; _invTab = 1; FillInvScrollShot(); }
            if (shotScreen == "stat200" || (shotScreen == null && _shot.Job != 0)) // a hero fresh from the create page: its level, vitals and stats ride on the demo hero
            {
                var fresh = new SaveStore().CreateHero(0, 0, "hero", _shot.Job != 0 ? _shot.Job : StatTables.FirePoisonMage);
                var demo = _save!.Slots[0]!;
                (demo.Job, demo.Level, demo.Exp, demo.Hp, demo.Mp) = (fresh.Job, fresh.Level, fresh.Exp, fresh.Hp, fresh.Mp);
                (demo.Str, demo.Dex, demo.Int, demo.Luk) = (fresh.Str, fresh.Dex, fresh.Int, fresh.Luk);
            }
            if (shotScreen is "stat" or "stat2" or "stat200" or "equipui" or "equipsetpart" or "decorations" or "hud" || (shotScreen == null && _shot.Job != 0))
                DressDemoForShot(shotScreen is "equipui" or "decorations");
            if (shotScreen == "equipsetpart") // three of the six set pieces worn: hat, overall, wand
                _save!.Slots[_slot]!.Equips!.RemoveAll(id => id is ItemData.StarterGloves or ItemData.StarterShoes or ItemData.StarterCape);
            if (shotScreen == "fashionworn")
            {
                DressDemoForShot();
                var chara = _save!.Slots[_slot]!;
                foreach (int id in new[] { 1702522, 1040001 })
                {
                    Inventory.Add(chara, "dec", id, 1);
                    Progression.WearCash(chara, id, _items);
                }
            }
            if (shotScreen is "stat" or "stat2" or "stat200" or "hud") _showStat = true;
            if (shotScreen == "stat2") _statPage = 1;
            if (shotScreen is "equipui" or "equipsetpart" or "decorations" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask")
            {
                var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
                if (shotScreen == "decorations") equip.ShowOutfits();
                if (shotScreen is "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask")
                {
                    if (shotScreen != "damageskinsempty")
                    {
                        var chara = _save!.Slots[_slot]!;
                        chara.DamageSkin = shotScreen == "damageskinsdeleted" ? 1332 : 1354;
                        chara.DamageSkins = new List<int> { 1332, 1354, 1426, 1606 };
                        if (shotScreen == "damageskinsdeleted") Progression.DeleteDamageSkin(chara, 0);
                    }
                    equip.ShowDamageSkins();
                    if (shotScreen == "damageskinsselect") equip.SelectDamageSkinForShot(2);
                    if (shotScreen == "damageskinsask") equip.AskDeleteDamageSkinForShot(2);
                }
                ShowWindow(HotkeyAction.Equip);
            }
            if (shotScreen is "skill" or "skillscroll") { _showSkill = true; _skillTab = _shot.SkillTab; }
            if (shotScreen == "skillscroll") _skillScroll = int.MaxValue; // the beginner list at its end (the build clamps it)
            if (shotScreen is "quest" or "questask" or "questforfeit" or "questpick") _showQuest = true;
            if (shotScreen == "settings") _showSettings = true;
            if (shotScreen == "minimap") ShowWindow(HotkeyAction.Minimap);
            if (shotScreen is "minimapbig" or "minimapnpc" or "minimapfilter" && WindowFor(HotkeyAction.Minimap) is MinimapWindow mini)
            {
                if (shotScreen == "minimapbig") mini.SetBig();
                if (shotScreen == "minimapnpc") mini.SetNpcList();
                if (shotScreen == "minimapfilter") mini.SetFilter();
            }
            if (shotScreen is "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot") ShowWindow(HotkeyAction.WorldMap);
            if (shotScreen == "worldmapsearch") _worldMapWindow.OpenSearch("a");
            if (shotScreen == "worldmapask") _worldMapWindow.OpenConfirm();
            if (shotScreen == "worldmapcombo") _worldMapWindow.PoseCombo(1);
            if (shotScreen == "worldmapworld") _worldMapWindow.PoseCombo(0);
            if (shotScreen == "worldmapmaps") _worldMapWindow.PoseCombo(2);
            if (shotScreen == "worldmaproot") _worldMapWindow.PoseWorld(1);
            if (shotScreen == "keys") KeyWindow?.Open();
            if (shotScreen == "keyskills") // the key window with six skills on keys 2 to 7 (the same keys sit on the strip): --hover on a key or a strip cell shows the skill tooltip
            {
                var chara = _save!.Slots[_slot]!;
                KeyBindings.Ensure(chara);
                var table = chara.KeyPresets![chara.ActivePreset];
                table["D2"] = $"Skill:{WzSkillData.EnergyBolt}";
                table["D3"] = $"Skill:{WzSkillData.Meditation}"; // a passive (an old save may keep it on a key)
                table["D4"] = $"Skill:{WzSkillData.FlameOrb}";
                table["D5"] = $"Skill:{WzSkillData.PoisonBreath}";
                table["D6"] = $"Skill:{WzSkillData.Explosion}";
                table["D7"] = $"Skill:{WzSkillData.ElementalAdaptation}";
                KeyWindow?.Open();
            }
            if (shotScreen is "quickedit" or "quickeditswap" or "quickeditnocap") // the strip key editing: the Q cell picked; the swap shot has pressed W on it; the nocap shot has pressed five keys without cap art on cells 0..4
            {
                KeyWindow!.Open();
                if (shotScreen == "quickeditnocap")
                {
                    string[] noCap = { "Back", "CapsLock", "RightShift", "NumPad0", "LeftWindows" };
                    for (int cell = 0; cell < noCap.Length; cell++) KeyWindow.PoseQuickEdit(cell, noCap[cell]);
                }
                else KeyWindow.PoseQuickEdit(0, shotScreen == "quickeditswap" ? "W" : null);
            }
            if (shotScreen == "menu") ShowWindow(HotkeyAction.Menu);
            if (shotScreen == "guide") ShowWindow(HotkeyAction.Guide);
            if (shotScreen == "guidecard") ShowWindow(HotkeyAction.GuideCard);
            if (shotScreen is "macro" or "macrohold" or "macrobind" or "macromove")
            {
                // The demo macros: row 1 holds three skills, row 3 holds two; macrobind puts row 1 on D1 and row 3 on G.
                var chara = _save!.Slots[_slot]!;
                MacroBook.Ensure(chara);
                chara.Macros![0] = new List<int> { WzSkillData.FlameOrb, WzSkillData.ElementalAdaptation, WzSkillData.PoisonBreath };
                chara.Macros[2] = new List<int> { WzSkillData.EnergyBolt, WzSkillData.Explosion, 0 };
                if (shotScreen == "macrobind")
                {
                    KeyBindings.Ensure(chara);
                    KeyBindings.ApplyMacros(chara.KeyPresets![chara.ActivePreset], new() { [0] = "D1", [2] = "G" });
                    KeyWindow?.Open();
                }
                else
                {
                    _showSkill = true;
                    _skillTab = _shot.SkillTab;
                    ShowWindow(HotkeyAction.MacroList);
                    if (shotScreen == "macromove") PickMacroSlot(0, 1); // the Elemental Adaptation slot comes up: its slot draws blank
                    if (shotScreen == "macrohold") Hold(new BindTarget(BindKind.Skill, WzSkillData.EnergyBolt)); // the hand holds an active skill over the slots
                }
            }
            if (shotScreen is "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice")
            {
                if (shotScreen == "cashshopfashion") _cashShopWindow.PoseFashion();
                if (shotScreen == "cashshopbeauty") _cashShopWindow.PoseBeauty();
                if (shotScreen == "cashshopface") _cashShopWindow.PoseFace();
                if (shotScreen == "cashshopfashionoutfits") _cashShopWindow.PoseFashionOutfits();
                if (shotScreen is "cashshopreset" or "cashshopempty")
                    _cashShopWindow.PoseSearch(shotScreen == "cashshopreset" ? "reset" : "zzz");
                ShowWindow(HotkeyAction.CashShop);
                if (shotScreen == "cashshopbeautygear") _cashShopWindow.PoseBeautyGear();
                if (shotScreen == "cashshopfacegear") _cashShopWindow.PoseFaceGear();
                if (shotScreen == "cashshopcart") _cashShopWindow.PoseCart();
                if (shotScreen == "cashshopladder") _cashShopWindow.PoseLadder();
                if (shotScreen == "cashshopcheckout") _cashShopWindow.PoseCheckout();
                if (shotScreen == "cashshopbuyall") _cashShopWindow.PoseBuyAll();
                if (shotScreen == "cashshopnotice") _cashShopWindow.PoseNotice();
            }
            if (shotScreen is "party" or "partysearch" or "partyask")
            {
                // the demo party: the shot shows the member rows and the HP panel
                PartyMembers = new[] { new PartyMember(1, "Sugar", 42, 100), new PartyMember(2, "hero", 7, 62) };
                PartyPlayers = new[] { new PartyMember(3, "Sugar", 42), new PartyMember(4, "hero", 7) };
                PartyAsk = new PartyAskEvent(1, "Sugar");
                if (shotScreen == "party")
                {
                    // one live peer, so the shot also shows the bar over a head
                    // (left of the party window, so the whole bar is visible)
                    ApplyRemote(new RemoteEvent(false, 2, _mapId, _mover.X - 150, _mover.Y, Net.ActStand, 0, true));
                    PartyHpVisible = true;
                    ShowWindow(HotkeyAction.PartyHp);
                }
                ShowWindow(HotkeyAction.Party);
                if (shotScreen == "partysearch") ShowWindow(HotkeyAction.PartySearch);
                if (shotScreen == "partyask") ShowWindow(HotkeyAction.PartyAsk);
            }
            if (shotScreen == "chars2") _page = 1; // empty page: the demo fills page 1 only
            if (shotScreen == "job2") { _jobPage = 1; _jobPick = 14; } // second card page: proves paging draws other classes
            if (_screen != Screen.Game) ZeroCamera(); // menu shots draw in screen pixels
            if (shotScreen == "server") _hosts = new List<FoundHost> { new("192.168.1.4", Net.Port, "ACCEYURIKO") };
            if (_screen == Screen.Setup) { _name = "newhero"; _focus = "name"; }
            if (shotScreen != null) GameLog("MushTown saves menu shot");
        }
    }

    protected override void UnloadContent()
    {
        if (_ui != null) _ui.Dispose(); // Initialize may have thrown before LoadMenuContent ran
        if (_pixel != null) _pixel.Dispose();
        _cursorTex?.Dispose();
        foreach (var t in _hoverSet.Tex) t.Dispose();
        foreach (var t in _clickSet.Tex) t.Dispose();
        foreach (var t in _itemSet.Tex) t.Dispose();
        base.UnloadContent();
    }

    // One sink for the log files. Socket threads call it too, so a dead disk
    // must never throw here: the write is best-effort.
    private void GameLog(string line)
    {
        try
        {
            _rollLog?.Write(line);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private string NetLogPath() =>
        Path.Combine(Path.GetDirectoryName(_assetsDir)!, "logs", $"net-{Environment.ProcessId}.log");

    private void StartNet(bool host, string? joinHost)
    {
        // net play often runs two instances on one PC; keep the unfocused one at full speed
        InactiveSleepTime = TimeSpan.Zero;
        _rollLog ??= new RollLog(NetLogPath());
        if (host)
        {
            _server = new GameServer(GameLog, _assetsDir, onFatal: ex => { CrashFile.Write(ex); Environment.Exit(1); }); // a tick that throws ends the whole host: a crash file, then out
            try
            {
                _server.Start();
            }
            catch (Exception ex)
            {
                _server = null;
                throw new IOException($"cannot host: port {Net.Port} busy? ({ex.Message})", ex);
            }
        }
        _net = new NetClient(GameLog);
        _net.Connect(host ? "127.0.0.1" : joinHost!);
        var chara = _save?.Slots[_slot];
        if (chara != null) { PushBuild(); PushName(); PushAppearance(); PushQuestSync(); } // CLI sessions skip: the server defaults them to beginner
    }

    // One hit test for clicks and hovers (the menu Update keeps a short closure over this).
    private static bool HitRect(Rectangle r, int gx, int gy) =>
        gx >= r.X && gx < r.X + r.Width && gy >= r.Y && gy < r.Y + r.Height;

    internal (int gx, int gy) MouseGamePos(MouseState ms)
    {
        int screenW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int screenH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var (bx, by, w, h) = SceneMath.BlitRect(screenW, screenH, GameWidth, GameHeight);
        return ((int)Math.Floor((ms.X - bx) * (float)GameWidth / w), (int)Math.Floor((ms.Y - by) * (float)GameHeight / h));
    }

    // One click edge: remembers the button state and reports the press that
    // starts a click.
    private static bool Edge(bool down, ref bool was)
    {
        bool edge = down && !was;
        was = down;
        return edge;
    }

    // One left-click edge for menu and game updates (both share _mouseWasDown).
    private bool ClickEdge(MouseState ms) => Edge(ms.LeftButton == ButtonState.Pressed, ref _mouseWasDown);

    // One right-click edge (the click puts a piece back with it).
    private bool RightEdge(MouseState ms) => Edge(ms.RightButton == ButtonState.Pressed, ref _rightWasDown);

    private void UpdateMenu(float dtMs)
    {
        _hoverGrab = false; // menus have nothing to pick up
        _hoverNpc = false; // the game's NPC hover ends with the game
        var ms = Mouse.GetState();
        var (gx, gy) = MouseGamePos(ms);
        bool click = ClickEdge(ms);
        bool held = ms.LeftButton == ButtonState.Pressed;

        var kb = Keyboard.GetState();
        bool enter = kb.IsKeyDown(Keys.Enter) && !_enterWasDown;
        _enterWasDown = kb.IsKeyDown(Keys.Enter);
        bool esc = kb.IsKeyDown(Keys.Escape) && !_escWasDown;
        _escWasDown = kb.IsKeyDown(Keys.Escape);
        bool r = kb.IsKeyDown(Keys.R) && !_scanWasDown;
        _scanWasDown = kb.IsKeyDown(Keys.R);
        if (click || enter || esc || r) _error = ""; // old errors die on the next click, key, or Esc

        // backspace with key repeat (fresh press deletes one at once)
        bool back = kb.IsKeyDown(Keys.Back);
        if (back && !_backWasDown) { MenuBackspace(); _backTimer = 0.4f; }
        else if (back)
        {
            _backTimer -= 1f / 60;
            if (_backTimer <= 0) { MenuBackspace(); _backTimer = 0.05f; }
        }
        _backWasDown = back;

        switch (_screen)
        {
            case Screen.Saves: UpdateSaves(click, enter, gx, gy); break;
            case Screen.Server: UpdateServer(click, enter, esc, gx, gy, r); break;
            case Screen.Chars: UpdateChars(click, held, enter, esc, gx, gy, dtMs); break;
            case Screen.Job: UpdateJob(click, enter, esc, gx, gy, dtMs); break;
            case Screen.Setup: UpdateSetup(click, enter, esc, gx, gy, dtMs); break;
        }
    }

    // Hover sfx plays once per row entry (leaving plays nothing).
    private void SfxOnHover(string id)
    {
        if (id == _hoverId) return;
        _hoverId = id;
        if (id != "") PlaySfx("over");
    }

    // Menu scenes hold invisible Buttons (input only): row art, alpha
    // states, glass underlays and conditional buttons stay legacy-drawn.
    // Click sounds play by Button Kind; conditional clicks play their own.
    private static GameObject MenuButton(Rectangle r, string id, Action onClick, ButtonKind kind = ButtonKind.Silent)
    {
        var o = new GameObject();
        o.Add(new Rect(r));
        o.Add(new Button { LegacyId = id, Kind = kind, OnClick = onClick });
        return o;
    }

    private static GameObject MenuBg()
    {
        var bg = new GameObject { NoHit = true };
        bg.Add(new Rect(new Rectangle(0, 0, GameWidth, GameHeight)));
        bg.Add(new Picture("ui/worldbg.png", 0, 0));
        return bg;
    }

    // Menu screens rebuild on every entry (rows/slots follow live data);
    // layout reload reuses the same switch. A rebuild resets open-state
    // (MENU window, modal), same as the panel positions.
    private void BuildScreenScene()
    {
        switch (_screen)
        {
            case Screen.Saves: BuildSavesScene(); _scenes.Show(_menuScene); break;
            case Screen.Server: BuildServerScene(); _scenes.Show(_menuScene); break;
            case Screen.Chars: BuildCharsScene(); _scenes.Show(_menuScene); break;
            case Screen.Job: BuildJobScene(); _scenes.Show(_menuScene); break;
            case Screen.Setup: BuildSetupScene(); _scenes.Show(_menuScene); break;
            case Screen.Game: BuildGameScene(); break;
            default: break;
        }
    }

    // Char select draws in screen pixels (no map behind it now): park the
    // camera at the origin; StartGame snaps it back on entry.
    private void ZeroCamera() { _camera.FX = _camera.FY = _camera.X = _camera.Y = 0; }

    // mode: "host" = host here, else join that IP.
    private void StartGame(string mode)
    {
        var chara = _save!.Slots[_slot]!;
        _questLog.Sync(chara); // slot switches swap the chara: rebuild live states from the save
        if (chara.Map != _mapId) LoadMapData(chara.Map);
        LoadMapTextures(); // always: a failed texture load must retry, not skip into missing art
        if (chara.X != null && chara.Y != null)
        {
            _mover.X = chara.X.Value;
            _mover.Y = chara.Y.Value;
            _mover.Ground = null; // falls onto whatever is below (or respawns from the void)
            ResetMotion();
        }
        else
        {
            Spawn();
        }
        SnapCamera();
        ClearPeers();
        _names.Clear(); // ids restart every server run: peer tags must not cross sessions
        try
        {
            StartNet(mode == "host", mode == "host" ? null : mode);
        }
        catch
        {
            _net?.Dispose(); // failed join/host must not leak a half server
            _server?.Dispose();
            _net = null;
            _server = null;
            throw;
        }
        GameLog($"{chara.Name} entered the game ({mode})");
        _localWorld = null; ClearMobs(); ClearDrops(); DropNumbers(); DropFx(); _fighter.Reset(); _hurt.Clear(); // net: the server pushes mobs
        var kb = Keyboard.GetState(); // menu trips don't track game keys: seed edges from live state
        _input.Seed(kb);
        ReseedPortalState(); // the arrival spot, not the old one
        RefreshStats(); // a new hero's FullPool must be real before the first frame draws (Update only clamps one frame later)
        ClampPoolsToMax();
        _screen = Screen.Game;
        BuildGameScene();
        PlayScreenBgm(); // the map's own track takes over from the login theme
    }

    private void ToChars()
    {
        try
        {
            SaveChara();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _error = ex.Message; } // disk full: say so on the menu, still step out
        _net?.Dispose();
        _server?.Dispose();
        _net = null;
        _server = null;
        ClearPeers();
        ClearParty(); // the party dies with the session (the members, the ask and the chat target)
        _localWorld = null;
        ClearMobs();
        ClearDrops();
        DropNumbers();
        _talkNpc = 0; _talkQuest = 0; _talkPage = 0; // modals never survive the exit (same map skips the reload that clears them)
        CloseQuestConfirm(); // a stale teleport/forfeit question must not follow the character out
        _showShop = false; // NPC-bound like talk
        _shopPlaced = false; // the next character starts at the layout spot
        _shopPos = new Point(0, 0);
        _shopBuybacks.Clear(); // the next character must not see this one's sold items
        _shopQtyId = 0;
        _shopNotice = "";
        _shopQtyField.Unfocus();
        _shopBuilt = false;
        // In-game windows never survive the exit: a map list left open would
        // keep its wheel baseline across the character screen.
        CloseAllWindows();
        ClearHeld(); // a target a click picked up does not follow the character out
        _macro.Stop(); // a running macro does not follow the character out
        _talkKey = ""; _questKey = ""; _qhBuiltKey = ""; _qhHidden = false; _qhListOpen = true; _qhCount = 0; _qhPos = QuestHelperLayoutPos(); _qhDrag = null; // cached helper rows die with the char
        _questBuilt = false; _questBuiltKey = ""; _questSel = 0; _questDetail = null; _questDragged = false; _questPos = new Point(0, 0); _showQuest = false; // the next character starts with a closed, unselected window
        for (int i = 0; i < _questGroupOpen.Length; i++) _questGroupOpen[i] = true;
        DropFx();
        _fighter.Reset();
        ZeroCamera(); // no map behind the select screen anymore
        var kb = Keyboard.GetState(); // held Enter/Back must not fall through as a fresh press
        _enterWasDown = kb.IsKeyDown(Keys.Enter);
        _backWasDown = kb.IsKeyDown(Keys.Back);
        _backTimer = 0;
        _focus = "";
        _escWasDown = true; // the held Esc must not fall through into menu nav
        _screen = Screen.Chars;
        BuildCharsScene();
        _scenes.Show(_menuScene);
        PlayScreenBgm(); // back to the login theme
    }

    // Leaving the game closes every window: the minimap and the chat log
    // re-show themselves in OnClosed.
    private void CloseAllWindows()
    {
        foreach (var w in UiWindow.List) { w.Show = false; w.OnClosed(); }
    }

    // Write the character snapshot at the current position. The key window's
    // Save uses it too: a preset cannot be written without the whole file.
    private void SaveChara()
    {
        // CLI bypass has no save; menus never entered the game either:
        // saving menu-time coordinates would wipe the real saved position.
        // Shots never save: shot mode rides on a demo store, so saving
        // would wipe the player's real saves file.
        if (_shot.Path != null || _save == null || _screen != Screen.Game) return;
        var chara = _save.Slots[_slot]!;
        _hand.Return(); // the held cell preview clears; bag counts never moved (the hand is never saved)
        chara.Map = _mapId;
        chara.X = (int)Math.Floor(_mover.X);
        chara.Y = (int)Math.Floor(_mover.Y);
        _store.Save(_savesPath);
        GameLog($"saved {chara.Name} at map {chara.Map} ({chara.X},{chara.Y})");
    }

    private void DrawMenu()
    {
        GraphicsDevice.Clear(_screen == Screen.Chars ? new Color(120, 170, 210) : _screen == Screen.Job ? new Color(16, 24, 64) : new Color(20, 24, 48));
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        var ms0 = Mouse.GetState();
        var (gx, gy) = MouseGamePos(ms0);
        bool down = ms0.LeftButton == ButtonState.Pressed;

        _gfx.Pressed = down;
        _scenes.Current?.Draw(_gfx); // menus render from the tree now
        _spriteBatch.End();
    }

    private static void AdvanceClip(UiClip c, float dtMs)
    {
        c.Timer += dtMs;
        if (c.Timer < c.Data.Frames[c.Frame].Delay) return;
        c.Timer -= c.Data.Frames[c.Frame].Delay; // keep the overflow (single step: 100ms+ delays, 16ms ticks)
        c.Frame = (c.Frame + 1) % c.Data.Frames.Count;
    }

    // One overlay frame: the anchor is the slot feet plus the set offset,
    // alpha runs A0->A1 across the frame's delay. Flip mirrors the art
    // around the anchor (ghosts face the shelf middle).
    private void DrawClip(UiClip c, int fx, int fy, bool flip = false)
    {
        var f = c.Data.Frames[c.Frame];
        float k = Math.Clamp(c.Timer / f.Delay, 0f, 1f);
        int a = f.A0 + (int)((f.A1 - f.A0) * k);
        var tex = _textures[f.Image];
        int ox = flip ? tex.Width - f.Ox : f.Ox;
        _spriteBatch.Draw(tex, new Vector2(fx + c.Data.OffX - ox, fy + c.Data.OffY - f.Oy), null,
            new Color(255, 255, 255, a), 0f, Vector2.Zero, 1f,
            flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    private void DrawUi(string file, int x, int y, bool flip = false)
    {
        _spriteBatch.Draw(_textures["ui/" + file], new Vector2(x, y), null, Color.White, 0f,
            Vector2.Zero, 1f, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

}
