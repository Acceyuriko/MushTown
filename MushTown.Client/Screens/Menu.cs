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
    private MouseCursor _cursorNormal = null!; // scaled state 0 (never overwritten: release restores it)
    private MouseCursor _cursorAnim = null!; // latest anim frame (kept alive while shown)
    private CursorData _cursorHot = null!; // unscaled hotspot (SyncCursor scales it with the pixels)
    private readonly CursorSet _hoverSet = new(); // WZ state 1 (button hover blink)
    private readonly CursorSet _clickSet = new(); // WZ state 12 (pressed hand)
    private readonly CursorSet _itemSet = new(); // WZ state 5 (inventory grab)
    private Texture2D? _cursorTex; // scaled cursor pixels (the _textures source stays 24x28)
    private int _cursorH; // backbuffer height the OS cursor was last built for (0 = not built)
    private readonly CursorAnim _cursor = new(); // the brain: state + frame (the OS hands stay below)
    private bool _hoverGrab; // the mouse sits on something a click can pick up (no sfx: the cursor alone answers)
    private bool _hoverNpc; // the mouse sits on a world NPC: the same hover cursor, no button id and no sfx
    private string _hoverId = ""; // last hovered button id (hover sfx plays on change)

    // One looping overlay clip: frames plus their player state.
    private sealed class UiClip
    {
        public UiFramesData Data = new();
        public int Frame;
        public float Timer;
    }

    // One animated cursor set: WZ frames plus their scaled textures.
    private sealed class CursorSet
    {
        public CursorAnimData Data = new();
        public readonly List<Texture2D> Tex = new();
        public readonly List<Point> Hot = new();
    }

    private static readonly Color Ink = new(50, 50, 50); // dark text on white art
    private static readonly Color Hint = new(153, 153, 153); // official hint gray
    private static readonly Color ErrRed = new(220, 60, 50);
    private static readonly Color ListGray = new(140, 149, 153); // official font:charNumNormal #8C9599
    private static readonly Color MenuInk = new(43, 8, 5); // baked button text median, sampled off btn_astra

    // Must match Export.cs UiFiles: every name here must be exported, or LoadTexture throws.
    // Char-select, job and setup buttons carry real 3-state art (_n/_h/_p); frame sets
    // (cs_ghost/cs_portal/cs_motes) load through LoadUiClip instead.
    private static readonly string[] UiFiles = new[]
    {
        "worldbg.png",
        "selectworld.png",
        "cs_select_n.png", "cs_select_h.png", "cs_select_p.png",
        "cs_new_n.png", "cs_new_h.png", "cs_new_p.png",
        "cs_delete_n.png", "cs_delete_h.png", "cs_delete_p.png",
        "cs_back_n.png", "cs_back_h.png", "cs_back_p.png",
        "wm_pop_top.png", "wm_pop_mid.png", "wm_pop_bottom.png", "wm_pop_yes_n.png", "wm_pop_yes_h.png", "wm_pop_yes_p.png", "wm_pop_no_n.png", "wm_pop_no_h.png", "wm_pop_no_p.png", // the delete confirm is the system popup
        "cs_board.png", "cs_pillar.png", "cs_page_bg.png", "cs_page_base.png", "cs_delglass.png",
        "cs_page_l_n.png", "cs_page_l_h.png", "cs_page_l_p.png",
        "cs_page_r_n.png", "cs_page_r_h.png", "cs_page_r_p.png",
        "cs_page_1_n.png", "cs_page_1_h.png", "cs_page_1_p.png",
        "cs_page_2_n.png", "cs_page_2_h.png", "cs_page_2_p.png",
        "cs_page_3_n.png", "cs_page_3_h.png", "cs_page_3_p.png",
        "cs_page_4_n.png", "cs_page_4_h.png", "cs_page_4_p.png",
        "cs_page_5_n.png", "cs_page_5_h.png", "cs_page_5_p.png",
        "listbg.png", "btn_make_n.png", "btn_make_h.png", "btn_make_p.png",
        "job_bg.png", "job_cover.png",
        "job_page_l.png", "job_page_r.png",
        "setupbg.png", "setup_panel.png", "setup_panel_bot.png",
        "setup_ok_n.png", "setup_ok_h.png", "setup_ok_p.png",
        "setup_cancel_n.png", "setup_cancel_h.png", "setup_cancel_p.png",
    };

    // Wooden sign art (tracked art/menu/*.png, like custom quests/): the menu
    // board plus its pill buttons. Missing file fails loud, same as exports.
    private static readonly string[] MenuFiles = new[]
    {
        "sign_top.png", "sign_mid.png", "sign_bot.png",
        "btn_blank.png", "btn_exit.png",
        "btn_astra.png", "btn_blackveil.png", "btn_crimson.png",
    };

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
        if (_shotPath == null && !_host && _joinHost == null) // real menu session only: CLI never touches saves
        {
            _store = SaveStore.Load(_savesPath, InputController.IsSingleKey);
            _rollLog ??= new RollLog(NetLogPath());
            _screen = Screen.Saves; // every launch starts at saves (no session skip)
        }
        if (_shotPath != null) // every shot rides on the demo save: the HUD, the name plate and the panels read it
        {
            _store = DemoStore(_shotSkin ?? 0);
            _saveSlot = 0;
            _save = _store.Saves[0];
            // What each --screen poses (the options and the shots Program.cs already describes are not repeated):
            //   stat poses the character info window, stat2 its second page; stat200 poses a hero fresh from the
            //     create page (level 200); --job picks its class (default 110), stat/stat2/skill take --job too, so the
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
            //   keyskills is the key window with Slash Blast, Meditation, Flame Orb, Poison Breath, Explosion and Elemental Adaptation on the keys 2 to 7 (the strip shows them too; Meditation is a passive that an old save may keep on a key):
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
            if (shotScreen == "stat200" || (shotScreen == null && _shotJob != 0)) // a hero fresh from the create page: its level, vitals and stats ride on the demo hero
            {
                var fresh = new SaveStore().CreateHero(0, 0, "hero", _shotJob != 0 ? _shotJob : 110);
                var demo = _save!.Slots[0]!;
                (demo.Job, demo.Level, demo.Exp, demo.Hp, demo.Mp) = (fresh.Job, fresh.Level, fresh.Exp, fresh.Hp, fresh.Mp);
                (demo.Str, demo.Dex, demo.Int, demo.Luk) = (fresh.Str, fresh.Dex, fresh.Int, fresh.Luk);
            }
            if (shotScreen is "stat" or "stat2" or "stat200" or "equipui" or "equipsetpart" or "decorations" or "hud" || (shotScreen == null && _shotJob != 0))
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
            if (shotScreen is "skill" or "skillscroll") { _showSkill = true; _skillTab = _shotSkillTab; }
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
                table["D2"] = $"Skill:{SkillData.SlashBlast}";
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
                chara.Macros![0] = new List<int> { SkillData.SlashBlast, SkillData.IronBody, SkillData.LeapAttack };
                chara.Macros[2] = new List<int> { SkillData.WarLeap, SkillData.Brandish, 0 };
                if (shotScreen == "macrobind")
                {
                    KeyBindings.Ensure(chara);
                    KeyBindings.ApplyMacros(chara.KeyPresets![chara.ActivePreset], new() { [0] = "D1", [2] = "G" });
                    KeyWindow?.Open();
                }
                else
                {
                    _showSkill = true;
                    _skillTab = _shotSkillTab;
                    ShowWindow(HotkeyAction.MacroList);
                    if (shotScreen == "macromove") PickMacroSlot(0, 1); // the Iron Body slot comes up: its slot draws blank
                    if (shotScreen == "macrohold") Hold(new BindTarget(BindKind.Skill, SkillData.WarLeap)); // the hand holds an active skill over the slots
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

    // The invscroll shot: 40 filled cells make ten rows, so the small 4x8
    // window scrolls to its bottom at row 2 (the shot shows items 9..40).
    // The roster has fewer than 40 potion arts, so the cells cycle through it;
    // this demo bag only proves the grid moves, not the bag rules.
    private void FillInvScrollShot()
    {
        var chara = _save!.Slots[0]!;
        var ids = _potions.Where(id => !string.IsNullOrEmpty(_items[id].Image)).ToList();
        if (ids.Count == 0) throw new InvalidDataException("invscroll needs potion art");
        chara.Use = new Dictionary<int, int>();
        chara.UseOrder = new List<int>(new int[Inventory.Capacity]);
        for (int i = 0; i < 40; i++)
        {
            int id = ids[i % ids.Count];
            chara.UseOrder[i] = id;
            chara.Use[id] = 1;
        }
        _invScroll[1] = 2;
    }

    // The character info and the equipment window show the starter kit every
    // new hero gets: the six Pensalir pieces. The extended demo gear
    // fills the other slots of the equipment window only; the stat and hud shots wear the six alone.
    // The demo bag's old shop gear goes, so the inventory page keeps the demo
    // ring. The backup coupons and cash armor prove the W5 look in the static
    // shots.
    private void DressDemoForShot(bool extended = false)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Equips = new List<int>(ItemData.StarterEquips);
        foreach (int id in new[] { ItemData.LongSword, ItemData.LolicoArmor })
            Inventory.Remove(chara, "equip", id, 1);
        if (extended)
        {
            chara.Equips.Add(ItemData.IslandRing);
            Inventory.Remove(chara, "equip", ItemData.IslandRing, 1);
            foreach (int id in ItemData.DemoSlotGear)
            {
                if (chara.Equips.Any(worn => _items[worn].Slot == _items[id].Slot)) continue; // the starter kit already fills this slot
                chara.Equips.Add(id);
                Inventory.Remove(chara, "equip", id, 1);
            }
        }
        Inventory.Add(chara, "dec", ItemData.LolicoArmor, 1);
        Progression.WearCash(chara, ItemData.LolicoArmor, _items);
        Progression.WearCash(chara, ItemData.HairCouponAlt, _items);
        Progression.WearCash(chara, ItemData.FaceCouponAlt, _items);
    }

    // The shot dummy: Astra holds the Lv.7 hero plus a mage, Blackveil is empty.
    private static SaveStore DemoStore(int skin = 0)
    {
        var store = new SaveStore();
        store.Saves[0]!.Slots[0] = DemoChara(skin);
        var mage = new CharaSlot { Name = "mage", Level = 2, Map = 20000, Hp = Progression.MaxHp(2), Mp = Progression.MaxMp(2) };
        Inventory.GiveCashDefaults(mage);
        Inventory.Ensure(mage);
        store.Saves[0]!.Slots[2] = mage;
        return store;
    }

    // The Lv.7 shot dummy: leveled stats (6 level-ups at +4/+1), half-full
    // EXP bar, full pools, 3 SP spent on Slash Blast (Lv.7 casts Spirit
    // Blade, the only buff with loop art). Plain --skill buff shots (no
    // screen, no account) borrow it too. The bag holds the shop gear, one
    // ring and one sample for each extended slot (paper-doll art or icon
    // only), so --wear has every demo piece available.
    private static CharaSlot DemoChara(int skin = 0)
    {
        var chara = new CharaSlot
        {
            Skin = skin,
            Name = "hero",
            Level = 7,
            Map = 10000,
            X = 100,
            Y = 200,
            Mesos = SaveStore.NewHeroMesos,
            Exp = 77,
            Hp = Progression.MaxHp(7),
            Mp = Progression.MaxMp(7),
            Str = 28,
            Dex = 10,
            Use = new Dictionary<int, int> { { ItemData.RedPotion, 20 }, { ItemData.BluePotion, 10 } },
            Equips = new List<int>(ItemData.StarterEquips),
            EquipBag = new Dictionary<int, int> { { ItemData.IslandRing, 1 }, { ItemData.LongSword, 1 }, { ItemData.LolicoArmor, 1 } },
            KeyPresets = DemoPresets(),
        };
        foreach (int id in ItemData.DemoSlotGear) chara.EquipBag[id] = 1;
        Inventory.GiveCashDefaults(chara);
        Inventory.Ensure(chara);
        return chara;
    }

    // The demo bindings: the KMS defaults, plus the two potions on the item
    // cells of the first preset (the bottom strip shows two bound cells).
    private static List<Dictionary<string, string>> DemoPresets()
    {
        var first = KeyDefaults.Table();
        first["D1"] = $"Item:{ItemData.RedPotion}";
        first["D3"] = $"Item:{ItemData.BluePotion}";
        return new List<Dictionary<string, string>> { first, KeyDefaults.Table(), KeyDefaults.Table() };
    }

    // Item defs (Initialize phase: the doll art loop needs the roster before
    // LoadContent runs). The scan is the roster: every item/*.json and
    // cashitem/*.json loads, normal consumables slot the USE tab, cash items
    // slot CASH/DEC later, the rest the EQUIP tab, both in id order. Boot
    // checks fail loud on stale jsons.
    private static void RequireExportDir(string dir)
    {
        if (!Directory.Exists(dir))
            throw new FileNotFoundException(
                $"missing exported dir: {Path.GetFullPath(dir)} (run: dotnet run --project MushTown.Exporter -- export)", dir);
    }

    // Manifest first: the ship list every scan-loaded def set proves against.
    private void LoadManifest()
    {
        _manifest = LoadJson<ManifestData>(Path.Combine(_assetsDir, "manifest.json"));
    }

    private void LoadItemDefs()
    {
        string dir = Path.Combine(_assetsDir, "item");
        RequireExportDir(dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var item = LoadJson<ItemData>(f);
            _items[item.ItemId] = item;
        }
        string setDir = Path.Combine(_assetsDir, "set");
        RequireExportDir(setDir);
        foreach (string f in Directory.GetFiles(setDir, "*.json"))
        {
            var set = LoadJson<SetData>(f);
            _sets[set.Id] = set;
        }
        string cashDir = Path.Combine(_assetsDir, "cashitem");
        RequireExportDir(cashDir);
        foreach (string f in Directory.GetFiles(cashDir, "*.json"))
        {
            var item = LoadJson<ItemData>(f);
            _items[item.ItemId] = item;
        }
        _potions = _items.Values.Where(d => d.Slot == null && !d.Cash && d.DamageSkin == 0).Select(d => d.ItemId).OrderBy(id => id).ToList();
        _equips = _items.Values.Where(d => d.Slot != null && !d.Cash).Select(d => d.ItemId).OrderBy(id => id).ToList();
        foreach (int id in _manifest.Potions.Concat(_manifest.Equips).Concat(_manifest.CashItems)) // the ship list proves complete: listed but unscanned fails here
            if (!_items.ContainsKey(id))
                throw new InvalidDataException($"manifest lists item {id} with no exported def");
        foreach (int id in ItemData.StarterEquips) // the starter kit must be exported: an old assets/ lacks it
            if (!_items.ContainsKey(id))
                throw new InvalidDataException($"starter equip {id} has no exported def (rerun export)");
        foreach (int skin in _manifest.DamageSkins) // a listed skin needs its numbers and a coupon that gives it
        {
            if (!File.Exists(Path.Combine(_assetsDir, "effect", $"dmg{skin}.json")))
                throw new InvalidDataException($"manifest lists damage skin {skin} with no effect/dmg{skin}.json");
            if (!_items.Values.Any(d => d.DamageSkin == skin))
                throw new InvalidDataException($"manifest lists damage skin {skin} with no coupon def");
        }
        foreach (var (id, item) in _items)
        {
            if (item.SetId != 0 && !_sets.ContainsKey(item.SetId)) // the tooltip reads the set table
                throw new InvalidDataException($"item {id} names set {item.SetId} with no set/{item.SetId}.json (rerun export)");
            if (item.Slot != null && item.Category == "") // old jsons have no category line
                throw new InvalidDataException($"equip {id} has no category (rerun export)");
            if (item.Slot != null) // equips: every known slot has a box; rings name a plate
            {
                if (!EquipSlots.KnownSlots.Contains(item.Slot))
                    throw new InvalidDataException($"equip {id} has a bad slot");
                if (item.Slot == "Ri" && item.NameTag == 0 && item.ChatBalloon == 0) // a chat ring changes the balloon, not the plate
                    throw new InvalidDataException($"equip {id} has no nametag");
                if (ItemData.BeginnerImgs.ContainsKey(item.Slot) && !item.HasArt)
                    throw new InvalidDataException($"equip {id} has no art");
            }
            if (item.Price <= 0 && !item.Cash && item.NameTag == 0 && item.ChatBalloon == 0 && !ItemData.BeginnerKit.Contains(id) && !ItemData.DemoSlotGear.Contains(id)) // stale jsons price 0, except cash items, rings, the old beginner kit and demo samples
                throw new InvalidDataException($"item {id} has a bad price");
            if (item.Name == "") // pre-name jsons would print blank labels
                throw new InvalidDataException($"item {id} has no name");
        }
    }

    private void LoadCashShop()
    {
        _cashShop = LoadJson<CashShopCatalog>(Path.Combine(_assetsDir, "cashshop", "catalog.json"));
        if (!_cashShop.Validate(_items, out string error))
            throw new InvalidDataException(error);
    }

    // Drop tables name real items: the server rolls these ids straight into
    // Pickup, where an unknown id would crash, so boot proves them here.
    private void ValidateDropTables()
    {
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "drops");
        if (!Directory.Exists(dir))
            throw new FileNotFoundException($"missing drop tables: {Path.GetFullPath(dir)} (repo data: restore it from git)", dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var table = LoadJson<DropData>(f);
            foreach (var d in table.Items)
                if (!_items.ContainsKey(d.Item))
                    throw new InvalidDataException($"drop table {table.MobId} names item {d.Item} with no exported def");
        }
    }

    // Keeper stocks (shops/{npc}.json, repo data): Pio's potions today, more
    // keepers tomorrow. An NPC keeps a shop iff its file exists.
    private void LoadShops()
    {
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "shops");
        if (!Directory.Exists(dir))
            throw new FileNotFoundException($"missing shops: {Path.GetFullPath(dir)} (repo data: restore it from git)", dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var shop = LoadJson<ShopData>(f);
            if (shop.Npc == 0)
                throw new InvalidDataException($"shop {f} has no keeper");
            foreach (int id in shop.Stock) // the buy rows index defs by stock id: a missing def fails here
                if (!_items.ContainsKey(id))
                    throw new InvalidDataException($"shop {shop.Npc} stocks {id} with no exported def");
            _shops[shop.Npc] = shop;
        }
    }

    // Art that can be played: pictures, and an origin and a delay for each.
    private static bool ArtComplete(WzArt a) => a.Frames.Count > 0 && a.Frames.Count == a.Origins.Length && a.Frames.Count == a.Delays.Length;

    // Skill defs (Initialize phase, same reason). Tabs keep their own roster
    // (window placement); a tabbed skill without a def fails loud instead of
    // drawing blank.
    private void LoadSkillDefs()
    {
        string dir = Path.Combine(_assetsDir, "skill");
        RequireExportDir(dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var skill = LoadJson<SkillData>(f);
            _skills[skill.SkillId] = skill;
        }
        foreach (var tab in JobSkills.Pages(StatTables.Hero))
            foreach (int id in tab)
                if (!_skills.ContainsKey(id))
                    throw new InvalidDataException($"skill tab lists {id} with no exported def");
        foreach (int id in _manifest.Skills)
            if (!_skills.ContainsKey(id))
                throw new InvalidDataException($"manifest lists skill {id} with no exported def");
        // The Fire/Poison skills read from WZ: a table of their own (they are shown, not cast: no _skills entry).
        string wzDir = Path.Combine(dir, "wz");
        RequireExportDir(wzDir);
        foreach (string f in Directory.GetFiles(wzDir, "*.json"))
        {
            var wz = LoadJson<WzSkillData>(f);
            bool wall = wz.SkillId == WzSkillData.Ignite; // a passive whose art is the fire wall (tile0..tile2 and hit), not a cast effect
            bool drops = wz.SkillId == WzSkillData.MeteorPassive; // a passive whose art is the six meteor falls (drop0..drop5, checked below), not a cast effect
            if (wz.Common.ContainsKey("damage") && !wall && !drops && (wz.CastFrames.Count == 0 || wz.HitFrames.Count == 0))
                throw new InvalidDataException($"skill {wz.SkillId} has no effect or hit art: run the exporter (export)");
            if (wall && (wz.HitFrames.Count == 0 || !wz.Art.TryGetValue("hit", out var wallHit) || wallHit.Origins.Length != wz.HitFrames.Count || wallHit.Delays.Length != wz.HitFrames.Count
                || !Enumerable.Range(0, WzSkillData.WallTiles).All(i => wz.Art.TryGetValue($"tile{i}", out var tile) && ArtComplete(tile))))
                throw new InvalidDataException($"skill {wz.SkillId} has no fire wall art (tile0..tile{WzSkillData.WallTiles - 1}, hit): run the exporter (export)");
            if (wz.SkillId == WzSkillData.TeleportMastery && !(wz.Art.TryGetValue("mob", out var stunIcon) && ArtComplete(stunIcon)))
                throw new InvalidDataException($"skill {wz.SkillId} has no head icon (mob): run the exporter (export)");
            if (wz.SkillId == WzSkillData.ManaWave && !wz.Children.Any(c => c.SkillId == WzSkillData.ManaWaveFloat && c.HasFloatArt))
                throw new InvalidDataException($"skill {wz.SkillId} has no child {WzSkillData.ManaWaveFloat} (the slow fall) with its art (special, specialAffected): run the exporter (export)");
            if (WzSkillData.UserPassives.Contains(wz.SkillId) && wz.Kind != SkillData.KindPassive)
                throw new InvalidDataException($"skill {wz.SkillId} is not a passive: run the exporter (export)");
            if (wz.SkillId == WzSkillData.ElementalAdaptation && (wz.Kind != SkillData.KindBuff
                || !wz.Art.TryGetValue("effect0", out var second) || second.Frames.Count == 0 || second.Frames.Count != second.Origins.Length || second.Frames.Count != second.Delays.Length
                || !wz.Art.TryGetValue("block", out var block) || block.Frames.Count == 0 || block.Frames.Count != block.Origins.Length || block.Frames.Count != block.Delays.Length))
                throw new InvalidDataException($"skill {wz.SkillId} is not a buff, has no second cast layer (effect0) or no block art (block): run the exporter (export)");
            if (wz.IsGroundZone && !(wz.Art.TryGetValue("mob", out var icon) && ArtComplete(icon) && wz.Art.TryGetValue("effect1", out var front) && ArtComplete(front) && Enumerable.Range(0, WzSkillData.ZoneTiles).All(i => wz.Art.TryGetValue($"tile{i}", out var tile) && ArtComplete(tile))))
                throw new InvalidDataException($"skill {wz.SkillId} is a ground zone but has no head icon (mob), second cast layer (effect1) or tile0..tile{WzSkillData.ZoneTiles - 1} art: run the exporter (export)");
            if (wz.SkillId == WzSkillData.MistEruption && !(wz.Art.TryGetValue("blast", out var blast) && ArtComplete(blast)))
                throw new InvalidDataException($"skill {wz.SkillId} has no blast layer (WZ effect2): run the exporter (export)");
            if (wz.IsIfrit && !(new[] { "summoned", "stand", "move", "attack1", "die", "effect0" }.All(k => wz.Art.TryGetValue(k, out var ifritArt) && ArtComplete(ifritArt))
                && wz.Vectors.ContainsKey("lt") && wz.Info.ContainsKey("attackAfter") && wz.Info.ContainsKey("createDelay")))
                throw new InvalidDataException($"skill {wz.SkillId} is Ifrit but has no summoned, stand, move, attack1, die or effect0 art, no attack box or no attackAfter / createDelay: run the exporter (export)");
            if (wz.IsSummon && !(new[] { "summoned", "stand", "die", "blast", "effect0" }.All(k => wz.Art.TryGetValue(k, out var summonArt) && ArtComplete(summonArt))
                && Enumerable.Range(0, WzSkillData.ToxinTileKinds).All(k => WzSkillData.ToxinPhases.All(ph => Enumerable.Range(0, WzSkillData.ToxinLayers).All(l => wz.Art.TryGetValue(WzSkillData.ToxinTile(k, ph, l), out var tile) && ArtComplete(tile))))
                && wz.Children.Any(c => c.SkillId == WzSkillData.CreepingToxinBlast)))
                throw new InvalidDataException($"skill {wz.SkillId} is a summon but has no summoned, stand, die, blast or effect0 art, no pool tiles or no blast child: run the exporter (export)");
            if ((wz.Common.ContainsKey("damage") && !wall && !drops || wz.Kind == SkillData.KindBuff || wz.SkillId is WzSkillData.Teleport or WzSkillData.ManaWave) && (!wz.Art.TryGetValue("effect", out var effect) || effect.Origins.Length != wz.CastFrames.Count))
                throw new InvalidDataException($"skill {wz.SkillId} has no effect origins: run the exporter (export)");
            if (WzSkillData.ActionScripts.Contains(wz.SkillId) && wz.Script.Count == 0)
                throw new InvalidDataException($"skill {wz.SkillId} has no action script: run the exporter (export)");
            if (wz.Script.Any(step => !Net.Actions.Contains(step.Action)))
                throw new InvalidDataException($"skill {wz.SkillId} has an action script step with an unknown action");
            if (wz.SkillId == WzSkillData.EnergyBolt && (wz.BallFrames.Count == 0 || wz.SpecialFrames.Count == 0))
                throw new InvalidDataException($"skill {wz.SkillId} has no ball or special art: run the exporter (export)");
            if (wz.SkillId == WzSkillData.MeteorPassive && !Enumerable.Range(0, WzSkillData.MeteorDrops).All(i => wz.Art.TryGetValue($"drop{i}", out var fall) && ArtComplete(fall) && wz.Info.ContainsKey($"delayShowDamage{i}")))
                throw new InvalidDataException($"skill {wz.SkillId} has no meteor falls (drop0..drop{WzSkillData.MeteorDrops - 1}): run the exporter (export)");
            if (wz.SkillId == WzSkillData.MeteorShower && !(wz.Art.TryGetValue("effect0", out var meteorBack) && ArtComplete(meteorBack)
                && Enumerable.Range(0, WzSkillData.MeteorTiles).All(i => wz.Art.TryGetValue($"tile{i}", out var meteor) && ArtComplete(meteor) && meteor.Frames.Count > WzSkillData.MeteorImpactFrame)))
                throw new InvalidDataException($"skill {wz.SkillId} has no back layer (effect0) or meteor art (tile0..tile{WzSkillData.MeteorTiles - 1}): run the exporter (export)");
            if (wz.SkillId == WzSkillData.FlameHaze && (wz.BallFrames.Count == 0
                || !Enumerable.Range(0, WzSkillData.FlameHazeGroups).All(g => wz.Art.TryGetValue($"special{g}", out var burst) && ArtComplete(burst)))) // its special is four fire-burst groups, not a frame list
                throw new InvalidDataException($"skill {wz.SkillId} has no ball or special group art: run the exporter (export)");
            if (wz.SkillId != WzSkillData.FlameHaze && (wz.BallFrames.Count > 0 || wz.SpecialFrames.Count > 0) && (wz.BallFrames.Count == 0 || wz.SpecialFrames.Count == 0)) // a ball skill has both its ball and its special (a target box with no ball, Poison Breath, has neither)
                throw new InvalidDataException($"skill {wz.SkillId} throws a ball but has no ball or special art: run the exporter (export)");
            _wzSkills[wz.SkillId] = wz;
        }
        foreach (var tab in JobSkills.Pages(StatTables.FirePoisonMage))
            foreach (int id in tab)
                if (!_wzSkills.ContainsKey(id))
                    throw new InvalidDataException($"skill tab lists {id} with no exported wz def");
        // The beginner page: one row per default passive skill, in the order of the
        // Shared table (an old export fails loud).
        _passives = LoadJson<DefaultPassiveSkillData>(Path.Combine(dir, "passive", "passives.json"));
        if (!_passives.Rows.Select(r => r.Label).SequenceEqual(DefaultPassiveSkills.All.Select(p => p.Label)))
            throw new InvalidDataException("skill/passive/passives.json does not match DefaultPassiveSkills: run the exporter (panel passive)");
        _skillCost = new SkillCost(_skills);
        _skillDmg = new SkillDamage(_skills);
    }

    private void LoadMenuContent()
    {
        _ui = new UiText(GraphicsDevice, Path.Combine(_assetsDir, "fonts"));
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
        foreach (string f in UiFiles) LoadTexture("ui/" + f); // missing file fails loud here
        string selectDir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "art", "back");
        string selectBg = Path.Combine(selectDir, "charselect.png");
        if (!File.Exists(selectBg)) // select backdrop: the user's fig2 crop, tracked in art/ (not exporter output)
            throw new FileNotFoundException($"missing select art: {Path.GetFullPath(selectBg)}", selectBg);
        using (var stream = File.OpenRead(selectBg))
            _textures["back/charselect.png"] = Texture2D.FromStream(GraphicsDevice, stream);
        _ghost = LoadUiClip("cs_ghost");
        _portal = LoadUiClip("cs_portal");
        _motes = LoadUiClip("cs_motes");
        string menuDir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "art", "menu");
        foreach (string f in MenuFiles)
        {
            string path = Path.Combine(menuDir, f);
            if (!File.Exists(path))
                throw new FileNotFoundException($"missing menu art: {Path.GetFullPath(path)}", path);
            using var stream = File.OpenRead(path);
            _textures["menu/" + f] = Texture2D.FromStream(GraphicsDevice, stream);
        }
        foreach (string f in HudFiles) LoadTexture("ui/" + f);
        LoadBalloonStyles(); // the speech bubble over the character
        _jobs = LoadJson<JobListData>(Path.Combine(_assetsDir, "ui", "jobs.json")).Jobs; // class roster
        if (_jobs.Count == 0) throw new InvalidDataException("jobs.json has no classes: re-export");
        if (_shotJob != 0) // --job <id>: the shot poses that class instead of the page default
        {
            int at = _jobs.FindIndex(j => j.Id == _shotJob);
            if (at < 0) throw new InvalidDataException($"--job {_shotJob} is not on the roster");
            _jobPage = at / (JobCols * JobRows);
            _jobPick = at;
        }
        else if (_shotScreen == "job") PickDefaultJob(); // the job shot poses the page the real menu opens on (the roster loads here, after the shot setup)
        foreach (var job in _jobs) { LoadTexture(job.Card); LoadTexture(job.Name); LoadTexture(job.Mark); } // big art loads on pick
        for (int d = 0; d <= 9; d++) { LoadTexture($"ui/hud_lv{d}.png"); LoadTexture($"ui/hud_num{d}.png"); }
        foreach (var item in _items.Values) LoadTexture(item.Image); // icons for the scanned defs
        foreach (string f in MesoImages) LoadTexture(f); // the four ground meso tiers
        LoadNameTags(); // ring plates ride the defs above
        foreach (var skill in _skills.Values) // art for the scanned defs (frames ride the json)
        {
            LoadTexture(skill.Icon);
            LoadTexture(skill.Disabled);
            foreach (string f in skill.Effect) LoadTexture(f);
            foreach (string f in skill.Hit) LoadTexture(f);
            foreach (string f in skill.Affected) LoadTexture(f);
        }
        foreach (var wz in _wzSkills.Values)
        {
            LoadTexture(wz.Icon);
            LoadTexture(wz.Disabled);
            foreach (string f in wz.CastFrames) LoadTexture(f);
            foreach (string f in wz.HitFrames) LoadTexture(f);
            foreach (string f in wz.BallFrames) LoadTexture(f);
            foreach (string f in wz.SpecialFrames) LoadTexture(f);
            foreach (var art in wz.Art.Values.Concat(wz.Children.SelectMany(c => c.Art.Values))) // the slow fall's bubble and end, Elemental Adaptation's second layer
                foreach (string f in art.Frames) LoadTexture(f);
        }
        for (int i = 0; i < MacroBook.Count; i++) LoadTexture($"ui/macro_icon{i}.png"); // the keys and the quick slots draw them
        RoundTopCorners(Tex("hud_stathilong.png"), 2, 3);
        LoadNpcTextures(); // NPC stand textures (quest json already loaded in Initialize)
        if (_shotPath != null && _screen == Screen.Chars)
        {
            // frozen mid-motion: Update never runs in shots
            const int ghostPose = 4, portalPose = 2, motesPose = 1;
            if (_ghost.Data.Frames.Count < ghostPose + 1 || _portal.Data.Frames.Count < portalPose + 1 || _motes.Data.Frames.Count < motesPose + 1)
                throw new InvalidDataException("select clips lost frames: re-check shot poses");
            _ghost.Frame = ghostPose;
            _portal.Frame = portalPose;
            _motes.Frame = motesPose; // the mid-cycle flash frame would white out the shot
            _walkFrame = Math.Min(1, Delays("walk1", _save!.Slots[_slot]?.Skin ?? 0).Count - 1);
        }
        LoadTexture("ui/cursor.png"); // outside UiFiles (that table is plain pngs; the cursor ships origin jsons too)
        _cursorHot = LoadJson<CursorData>(Path.Combine(_assetsDir, "ui", "cursor.json"));
        LoadCursorSet(_hoverSet, "hover"); // WZ Cursor states 1 (buttons), 12 (pressed), 5 (items)
        LoadCursorSet(_clickSet, "click");
        LoadCursorSet(_itemSet, "item");
        SyncCursor(); // _cursorH starts 0, so this first call always builds
        _gfx = new UiGfx { Sb = _spriteBatch, Ui = _ui, Tex = TexByKey, Pixel = _pixel };
        PoseShotChat(); // the chat shots pose the window before the tree is built
        BuildScreenScene();
        if (_shotScreen == "delete") OpenDeleteConfirm();
        _contentLoaded = true;
    }

    private void LoadCursorSet(CursorSet set, string stem)
    {
        set.Data = LoadJson<CursorAnimData>(Path.Combine(_assetsDir, "ui", $"cursor_{stem}.json"));
        if (set.Data.Frames.Count == 0)
            throw new InvalidDataException($"cursor_{stem}.json has no frames: re-export");
        foreach (var f in set.Data.Frames) LoadTexture(f.Image);
    }

    // The OS cursor matches the scene zoom: same scale as the 1366x768 blit,
    // rebuilt when the window size changes. Bilinear sampling, like the blit.
    private void SyncCursor()
    {
        int screenH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        if (screenH == _cursorH) return;
        _cursorH = screenH;
        int screenW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var (_, _, _, h) = SceneMath.BlitRect(screenW, screenH, GameWidth, GameHeight);
        float s = (float)h / GameHeight;
        _cursorTex?.Dispose();
        _cursorTex = ScaleCursor(_textures["ui/cursor.png"], s);
        _cursorNormal = MouseCursor.FromTexture2D(_cursorTex, (int)Math.Round(_cursorHot.X * s), (int)Math.Round(_cursorHot.Y * s));
        BuildCursorSet(_hoverSet, s);
        BuildCursorSet(_clickSet, s);
        BuildCursorSet(_itemSet, s);
        ApplyCursor(); // a resize mid-press re-applies the current frame at the new zoom
    }

    private void BuildCursorSet(CursorSet set, float s)
    {
        foreach (var t in set.Tex) t.Dispose();
        set.Tex.Clear();
        set.Hot.Clear();
        foreach (var f in set.Data.Frames)
        {
            set.Tex.Add(ScaleCursor(_textures[f.Image], s));
            set.Hot.Add(new Point((int)Math.Round(f.X * s), (int)Math.Round(f.Y * s)));
        }
    }

    // One cursor texture at scene zoom (bilinear, like the blit).
    private Texture2D ScaleCursor(Texture2D src, float s)
    {
        var px = new Color[src.Width * src.Height];
        src.GetData(px);
        int w = (int)Math.Round(src.Width * s), h = (int)Math.Round(src.Height * s);
        var scaled = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                scaled[y * w + x] = Bilinear(px, src.Width, src.Height, x / s, y / s);
        var tex = new Texture2D(GraphicsDevice, w, h);
        tex.SetData(scaled);
        return tex;
    }

    // Bilinear sample of a pixel grid at (fx, fy); edges clamp to the border.
    // x0/y0 stay in range: x tops at round(sw*s)-1, so fx = x/s < sw (same for y).
    private static Color Bilinear(Color[] px, int sw, int sh, float fx, float fy)
    {
        int x0 = (int)fx, y0 = (int)fy;
        int x1 = Math.Min(x0 + 1, sw - 1), y1 = Math.Min(y0 + 1, sh - 1);
        float tx = fx - x0, ty = fy - y0;
        Color a = px[y0 * sw + x0], b = px[y0 * sw + x1], c = px[y1 * sw + x0], d = px[y1 * sw + x1];
        byte mix(byte v0, byte v1, byte v2, byte v3) => (byte)(v0 + (v1 - v0) * tx + (v2 - v0) * ty + (v0 - v1 - v2 + v3) * tx * ty);
        return new Color(mix(a.R, b.R, c.R, d.R), mix(a.G, b.G, c.G, d.G), mix(a.B, b.B, c.B, d.B), mix(a.A, b.A, c.A, d.A));
    }

    // Cursor states: pressed shows the click hand (state 12, static); a press
    // on an item freezes the grab on frame 0. Hover shows the blink (state 1)
    // over buttons, the grab (state 5) over inventory slots and over the things
    // a click can pick up. Something in hand (an item, or a target a click
    // picked up) keeps the grab anywhere.
    private void SyncCursorState(float dtMs)
    {
        bool pressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
        int want = CursorAnim.Select(_hoverId, _hoverGrab, CursorFree, pressed, _hoverNpc);
        if (_cursor.Tick(want, CursorData(want), dtMs)) ApplyCursor();
    }

    private CursorAnimData? CursorData(int state) => state switch
    {
        1 => _hoverSet.Data,
        2 => _clickSet.Data,
        3 => _itemSet.Data,
        _ => null,
    };

    private CursorSet CurSet() => _cursor.State == 1 ? _hoverSet : _cursor.State == 2 ? _clickSet : _itemSet;

    private void ApplyCursor()
    {
        if (_cursor.State == 0) { Mouse.SetCursor(_cursorNormal); return; }
        var set = CurSet();
        int frame = _cursor.State == 4 ? 0 : _cursor.Frame;
        var hot = set.Hot[frame];
        _cursorAnim = MouseCursor.FromTexture2D(set.Tex[frame], hot.X, hot.Y);
        Mouse.SetCursor(_cursorAnim);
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
        if (_shotPath != null || _save == null || _screen != Screen.Game) return;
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

    private UiClip LoadUiClip(string stem)
    {
        var c = new UiClip { Data = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "ui", $"{stem}.json")) };
        if (c.Data.Frames.Count == 0)
            throw new InvalidDataException($"{stem} has no frames");
        foreach (var f in c.Data.Frames)
        {
            if (f.Delay <= 0)
                throw new InvalidDataException($"{stem} has a bad delay");
            LoadTexture(f.Image);
        }
        return c;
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
