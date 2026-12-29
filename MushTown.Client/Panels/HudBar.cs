using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// Bottom bar + panel dispatch (panels live in HudBags/HudQuest). Art is
// official (StatusBar3, UIInventory, UICharacterInfo); all text baked.
// Plate/slot positions are WZ vectors; the rest is tuned rects. HP/MP
// numbers and EXP are live; the HP/MP fills ease toward the live share.
public partial class MushTownGame
{
    // Must match the exporter: the HUD names come from ExportHud. Every
    // name here must be exported, or LoadTexture throws. The quick slot caps
    // and the action icons load when a cell draws (QuickCell).
    private static readonly string[] HudFiles = new[]
    {
        "hud_plate.png", "hud_lvtag.png",
        "hud_hpbg.png", "hud_hpcover.png", "hud_hpfill.png", "hud_mpfill.png",
        "hud_expback.png", "hud_expcover.png", "hud_expgauge.png",
        "hud_qslot.png", "hud_qslot_sel.png",
        "hud_coin.png", "hud_stathilong.png", "hud_statx.png",
        "party_head_graduation.png", "party_head_bar.png", "party_head_gauge.png",
        // The MobGage fixed pieces (T-20261221230603): live play never load-on-reads,
        // so without these the top bar drew 1x1 transparent fallbacks and was invisible.
        "mobgage/frame.png", "mobgage/left.png", "mobgage/mid.png", "mobgage/right.png",
        "mobgage/number_0.png", "mobgage/number_1.png", "mobgage/number_2.png", "mobgage/number_3.png",
        "mobgage/number_4.png", "mobgage/number_5.png", "mobgage/number_6.png", "mobgage/number_7.png",
        "mobgage/number_8.png", "mobgage/number_9.png",
        // The two boxes of a boss battle map (BossRoomBoxes).
        "bosstimer/backgrnd.png",
        "bosstimer/number_0.png", "bosstimer/number_1.png", "bosstimer/number_2.png", "bosstimer/number_3.png",
        "bosstimer/number_4.png", "bosstimer/number_5.png", "bosstimer/number_6.png", "bosstimer/number_7.png",
        "bosstimer/number_8.png", "bosstimer/number_9.png",
        "deathcount/backgrd.png",
        "deathcount/number_0.png", "deathcount/number_1.png", "deathcount/number_2.png", "deathcount/number_3.png",
        "deathcount/number_4.png", "deathcount/number_5.png", "deathcount/number_6.png", "deathcount/number_7.png",
        "deathcount/number_8.png", "deathcount/number_9.png",
        "floatnotice/0.png", "floatnotice/1.png", "floatnotice/2.png", // the prompt frame (FloatNotice)
    };
    private readonly Dictionary<int, ItemData> _items = new();
    private readonly Dictionary<int, SetData> _sets = new(); // assets/set/<id>.json, loaded with the items
    private CashShopCatalog _cashShop = new();
    private ManifestData _manifest = null!;
    private double _hpShown = -1, _mpShown = -1; // bar shares chase the live pools; -1 = not posed yet
    private CharaSlot? _barOwner; // a new character snaps both bars instead of sliding from the old one

    // Scanned tab rosters (LoadItemDefs): consumables slot USE, equips slot
    // EQUIP, both in id order. Clicks and draws share them, so cell i is
    // always the same item on both paths.
    private List<int> _potions = new();
    private List<int> _equips = new();

    private readonly Dictionary<int, WzSkillData> _wzSkills = new(); // the Fire/Poison skills (shown, cast, passives applied)
    private readonly SkillCost _skillCost = new(); // what a cast pays
    private int _skillTab = 1; // 0 Beginner (the default passives), 1..5 = I..V (the page names are FirePoisonTabNames in HudSkill)
    private bool _showInv, _showStat, _showSkill, _showQuest, _showSettings, _showShop;
    private readonly SceneManager _scenes = new();
    private Scene _uiScene = new(); // one tree, ordered by Z (a reload makes a fresh one); not null from the start: shots raise windows before the HUD is built
    private readonly NpcSayLayer _npcSay = new(); // the NPC bubbles, by NPC id: the layer owns them
    private readonly GameObject _npcSayLayer = new() { NoHit = true, Z = BalloonZ }; // one object per NPC, refilled by LoadMap
    private readonly GameObject _invHost = new(), _statHost = new(), _skillHost = new();
    private readonly GameObject _questHost = new(), _settingsHost = new(), _shopHost = new();
    private readonly GameObject _deathHost = new() { Modal = true, Z = DeathZ, Enabled = false }; // the revive popup: one modal root
    private readonly GameObject _fullHost = new() { Modal = true, Z = FullZ, Enabled = false }; // the full-screen enhancement show: one modal root, its body is set by OpenFullScreen
    private readonly GameObject[] _panelHosts; // panel-id order: 0 inventory .. 5 shop (filled by the constructor)
    private readonly CarryHand _hand = new(); // game-level: a panel rebuilds its content, the held piece survives
    private readonly GameObject _talkHost = new() { Modal = true, Z = TalkZ }; // the NPC dialog: one root carries the modal flag
    private bool _invBuilt, _statBuilt, _skillBuilt, _questBuilt, _settingsBuilt, _shopBuilt; // built at least once
    private int _invBuiltTab = -1, _skillBuiltTab = -1, _skillBuiltJob; // baked Rects follow tab flips (the skill pages also follow the job)
    private readonly int[] _invScroll = new int[TabCount]; // one scroll row per tab
    private ScrollBar? _invBar;
    private int _invWheel; // the last wheel value the inventory saw
    private string _questBuiltKey = "";
    private int _talkBuiltNpc, _talkBuiltQuest, _talkBuiltPage, _talkBuiltLines;
    private bool _talkBuiltChoices;
    private string _talkBuiltButtons = "", _talkBuiltEntries = "";
    private UiGfx _gfx = null!;
    private readonly TipScroll _tipScroll = new(); // the offset of the tip under the mouse: every tip shares it, the tips layer reads it
    internal TipScroll TipScroll => _tipScroll;
    private readonly Tips _tips; // the tip layer's content: the input step asks it what the hovered tip measures, so it exists before the HUD is built
    internal Tips TipLayer => _tips;
    private bool _contentLoaded; // the scene build needs textures (popup height reads them)
    private readonly Dictionary<int, ShopData> _shops = new(); // keeper stocks (LoadShops)
    private List<int> _shopStock = null!; // the open shop's stock (OpenShop snapshots it: talk state clears)
    private int _invTab; // 0 Equip 1 Use 2 Etc 3 Set-up 4 Cash 5 Dec

    private static Rectangle PlateRect() => new(Layout.Plate.X, Layout.Plate.Y, 250, 35);
    private static Rectangle HpRect() => new(Layout.HpMp.X, Layout.HpMp.Y, 205, 46); // the bars art: 46 tall, its last 3px overlap the EXP band (the bars draw over it)
    private static Rectangle QslotRect() => new(Layout.Qslot.X, Layout.Qslot.Y, 557, 67);
    private static Rectangle ExpRect() => new(0, 758, 1366, 10);
    private Point _invPos = new(0, 0), _statPos = new(0, 0);
    private Point _skillPos = new(0, 0); // the skill window takes its spot from layouts/panel-skill.json
    private Point? _dragInv, _dragStat, _dragSkill, _dragQuest, _dragSettings, _dragShop; // title grab offsets while held
    // The Z bands: every layer keeps its own range, so one int decides draw and hit.
    private const int BalloonZ = -10;
    private const int HudTopZ = 100; // above the HUD roots, under the raise row
    private const int RaiseZ = 200; // panels and windows share one row: the last raised draws last
    private const int TalkZ = 500; // the NPC dialog: above every window, under the hand and the tips
    private const int FullZ = 520; // the full-screen enhancement show: over the dialog, under the death popup
    private const int DeathZ = 550; // the death popup: over the dialog, under the hand and the tips
    private const int HeldZ = 600;
    private const int TipZ = 700; // the last thing drawn: no layer can cover a tip

    // The UI actions the HUD consults, in one fixed order.
    private static readonly HotkeyAction[] UiHotkeyOrder =
    {
        HotkeyAction.Inventory, HotkeyAction.Stat, HotkeyAction.Equip, HotkeyAction.EnhanceEquip, HotkeyAction.Skill,
        HotkeyAction.Quest, HotkeyAction.Settings, HotkeyAction.WorldMap, HotkeyAction.Bosses, HotkeyAction.Medals,
        HotkeyAction.Party, HotkeyAction.KeyConfig, HotkeyAction.Guide, HotkeyAction.Menu,
        HotkeyAction.CashShop, HotkeyAction.Chat, HotkeyAction.Minimap, HotkeyAction.Sit,
    };

    private void HandleHotkey(HotkeyAction action, KeyboardState kb)
    {
        switch (action)
        {
            case HotkeyAction.Inventory: TogglePanel(Feature.Inventory); break;
            case HotkeyAction.Stat: QuickFeature(Feature.Stat); break; // Character Info is one page; the same key toggles it
            case HotkeyAction.Equip: QuickFeature(Feature.Equip); break;
            case HotkeyAction.Skill: TogglePanel(Feature.Skill); break;
            case HotkeyAction.Quest: TogglePanel(Feature.Quest); break;
            case HotkeyAction.Settings: TogglePanel(Feature.Settings); break;
            case HotkeyAction.Chat: _chatWindow.FocusInput(kb); break; // the input line takes the keys from here
            case HotkeyAction.Minimap: ShowWindow(HotkeyAction.Minimap); break; // always on the screen: a key only brings it back
            case HotkeyAction.Sit: ToggleSitHotkey(); break;
            case HotkeyAction.KeyConfig:
                if (DraftWindow != null) ToggleWindow(HotkeyAction.KeyConfig);
                else OpenKeyWindow();
                break;
            default: ToggleWindow(action); break;
        }
    }

    private Texture2D Tex(string file) => _textures["ui/" + file];

    private bool WorldInputBlocked => _menuWindow.Show || _uiScene.ModalOpen || _shopQtyId != 0 || _combat.Death.Dead;

    // The HUD step of a game frame: the panels and the hotkeys, then Talk, then the modals that stop the character.
    private void UpdateHudFrame(GameTime gameTime, ref FrameInput f)
    {
        float dtMs = (float)gameTime.ElapsedGameTime.TotalMilliseconds;
        UpdateHudInput(dtMs, ref f);
        if (_loadBeat > 0) _loadBeat--;
        _npcSayLayer.Enabled = _loadBeat == 0; // the black beat covers the world: the bubbles hide with it
    }

    private void UpdateHudInput(float dtMs, ref FrameInput f)
    {
        if (f.Blocked)
        {
            UpdateBarAnim(dtMs);
            return;
        }
        var kb = f.Kb;
        var ms = f.Ms;
        bool click = f.Click;
        bool held = f.Held;
        int mx = f.Mx;
        int my = f.My;
        if (_hud.RightEdge(ms) && HandFull) { ClearHeld(); _hand.Return(); PlaySfx("click"); } // the other way to put the piece back
        UpdateHud(kb, click, held, mx, my, dtMs);
        if (EnhancementInputLocked) // the click in this frame can start the show
        {
            _uiScene.ClearHover();
            f.Kb = new KeyboardState();
            f.Blocked = true;
            return;
        }
        // The MENU window and a confirmation box are modal for the character:
        // while either is open the character ignores the keys. The key window
        // is not: editing keys still leaves the saved preset live, so the
        // character keeps acting (MapleStory does the same), and Save swaps
        // the table at the next Update. The draft never reaches the live table
        // before Save.
        bool blocked = WorldInputBlocked;
        // A talk dialog is modal for the mouse but not for the feet: Space-opened
        // talk must close when the player walks out of reach. Only the other
        // modals take the movement keys.
        bool movementBlocked = _menuWindow.Show || _shopQtyId != 0 || (_uiScene.ModalOpen && _talkNpc == 0) || _combat.Death.Dead;
        // Talk runs after the HUD: a same-frame panel key and Talk both fire
        // (the HUD's guards see _talkNpc still 0; a modal window blocks Talk).
        if (_talkNpc == 0 && !blocked && !Holding && !_uiScene.ModalOpen && _hud.Input.Fresh(HotkeyAction.Talk)) TalkNearest(); // a piece in hand would float over the dialog; a confirmation box owns the screen
        if (movementBlocked) kb = new KeyboardState();
        SyncCursorState(dtMs);
        f.Kb = kb;
        f.Blocked = blocked;
    }

    private void UpdateHud(KeyboardState kb, bool click, bool held, int gx, int gy, float dtMs)
    {
        UpdateBarAnim(dtMs);
        UpdateHudHover(gx, gy); // every frame (clicks return early below)
        if (_cashUseId != 0) UpdateCashUseKeys(kb, dtMs); // the CASH Utility input keeps its keys
        MenuKeys(kb); // the open MENU window takes the arrows, Tab and Enter
        bool modal = _uiScene.ModalOpen || _cashShopWindow.Show; // a confirmation box or the shop owns the keys
        // The key window does not block anything: the character keeps moving
        // and fighting on the saved preset, the item keys keep drinking, and
        // every panel key stays alive, so a skill can be dropped onto a key.
        // The draft only reaches the live keys on Save.
        ItemHeld(_talkNpc == 0 && !_menuWindow.Show && !modal); // the item keys drink their potion
        if (_talkNpc == 0 && !modal)
        {
            bool any = false;
            foreach (var action in UiHotkeyOrder)
            {
                if (!_hud.Input.Fire(action)) continue;
                HandleHotkey(action, kb);
                any = true;
                if (action != HotkeyAction.Menu) _menuWindow.Close();
            }
            if (any) PlaySfx("click");
        }
        // Title drag runs on held (down starts it in the chain below); saves once on release if moved.
        UpdateLegacyDrag(InvPanelKey, ref _dragInv, ref _dragStartInv, ref _invPos, held, gx, gy, InvW, InvH);
        UpdateLegacyDrag(StatPanelKey, ref _dragStat, ref _dragStartStat, ref _statPos, held, gx, gy, StatW, StatH);
        UpdateLegacyDrag(SkillPanelKey, ref _dragSkill, ref _dragStartSkill, ref _skillPos, held, gx, gy, SkillW, SkillBodyH);
        if (_dragQuest.HasValue && held) _questDragged = true;
        UpdateLegacyDrag(QuestPanelKey, ref _dragQuest, ref _dragStartQuest, ref _questPos, held, gx, gy, QuestW, QuestH);
        UpdateSettingsDrag(held, gx, gy);
        UpdateInvWheel(gx, gy); // the wheel scrolls the open inventory under the mouse
        UpdateSkillWheel(); // the wheel scrolls the beginner list of the skill window
        if (_showSkill) _skillBar?.Drag(held, gy); else _skillBar?.Release();
        if (_showInv) _invBar?.Drag(held, gy); else _invBar?.Release();
        UpdateShopWheel(gx, gy);
        if (_showShop) { _shopBar?.Drag(held, gy); _shopInvBar?.Drag(held, gy); }
        else { _shopBar?.Release(); _shopInvBar?.Release(); }
        if (_cashShopWindow.Show) _cashShopWindow.DragScroll(held, gy); // the cash shop list's scroll bar
        UpdateLegacyDrag(ShopPanelKey, ref _dragShop, ref _dragStartShop, ref _shopPos, held, gx, gy, ShopW, ShopH);
        int qhH = _qhDrag.HasValue && held && _qhListOpen && _qhCount > 0
            ? QuestHelperBodyH(_qhLay, _qhCount, Tex("qhelper_bottom.png").Height)
            : HelperBarH;
        UpdateLegacyDrag(QuestHelperPanelKey, ref _qhDrag, ref _dragStartQh, ref _qhPos, held, gx, gy, HelperBarW, qhH, PlaceQuestHelper);
        SyncPanels(); // tab flips and new rows rebuild (a drag only moves the host; hover ran first, so it lags one frame, like legacy)
        _uiScene.Drag(held, gx, gy); // a system popup follows the mouse while it is held
        DragWindows(held, gx, gy); // the new windows move by their title
        _worldMapWindow.UpdateWheel(); // the wheel scrolls the search results: after the drag, so it uses this frame position
        _bossWindow.UpdateWheel(); // the wheel scrolls the boss list
        SyncWindowsAt(new Point(gx, gy)); // a window rebuilds when its state changed (a drag only moves the root); a rebuilt one takes the hover of this mouse
        if (!click) return;
        UpdateHudClick(gx, gy); // click sounds play by Button Kind inside ClickTree (the flag funnel is gone)
    }

    // The panel a feature opens, or -1 when the feature opens a window or runs an action.
    private static int PanelId(Feature feature) => feature switch
    {
        Feature.Inventory => 0,
        Feature.Stat => 1,
        Feature.Skill => 2,
        Feature.Quest => 3,
        Feature.Settings => 4,
        _ => -1,
    };

    // A quick icon or a panel key: open on top, raise when behind, close when in front.
    private void TogglePanel(Feature feature)
    {
        int id = PanelId(feature);
        if (!PanelOn(id)) { OpenFeature(feature); return; }
        if (FrontHost() == _panelHosts[id]) { HidePanel(id); return; }
        RaisePanel(id);
    }

    // Is this panel open? The order is the panel-id order.
    private bool PanelOn(int id) => id switch
    {
        0 => _showInv,
        1 => _showStat,
        2 => _showSkill,
        3 => _showQuest,
        4 => _showSettings,
        5 => _showShop,
        _ => false,
    };

    // The front layer of the raise row: the last one that is on screen.
    private GameObject? FrontHost()
    {
        return _hud.Front(host =>
        {
            int id = PanelOf(host);
            return id >= 0 ? PanelOn(id) : WindowOf(host) is UiWindow { Show: true };
        });
    }

    // Hide one panel; hiding mid-drag drops the grab.
    private void HidePanel(int i)
    {
        switch (i)
        {
            case 0:
                ClearWornHand(); // a worn piece in hand goes back (and the window repaints)
                if (!_hand.Empty) _hand.Return(); // the hidden panel cannot drop the preview back
                _showInv = false; _dragInv = null; _dragStartInv = null;
                break;
            case 1: _showStat = false; _dragStat = null; _dragStartStat = null; break;
            case 2: CloseSkillWindow(); break;
            case 3: _showQuest = false; _dragQuest = null; _dragStartQuest = null; break;
            case 4: CloseSettings(); break; // the one close path for the options window
            case 5: _showShop = false; _dragShop = null; _dragStartShop = null; _shopQtyId = 0; _shopNotice = ""; _shopQtyField.Unfocus(); break;
        }
    }

    // One hover answer for the live cursor and the shots: the legacy id, the
    // grab flag, and the world-NPC flag.
    private (string Id, bool Grab, bool Npc) HudHover(int gx, int gy)
    {
        string id = _uiScene.Hover(gx, gy); // one tree: the topmost object by Z takes the hover (the modal blanks the rest)
        bool npc = id == "" && _uiScene.Hovered == null && !_uiScene.ModalOpen && _talkNpc == 0 && (NpcAt(gx, gy) != null || ReactorAt(gx, gy) != null || PortalAt(gx, gy) != null);
        bool grab = _uiScene.HoverButton is Slot || Grabbable(_uiScene.Hovered);
        return (id, grab, npc);
    }

    // One "over" per frame (clicks live in UpdateHudClick below): the tree
    // answers with its topmost object, so a covered panel stays dark.
    private void UpdateHudHover(int gx, int gy)
    {
        var (id, grab, npc) = HudHover(gx, gy);
        _hoverNpc = npc;
        SfxOnHover(id);
        _hoverGrab = grab;
    }

    // The object under the mouse can be picked up by a click, and the inventory
    // hand is empty (a full hand refuses the pick).
    private bool Grabbable(GameObject? o)
    {
        if (!_hand.Empty || Holding) return false;
        for (; o != null; o = o.Parent)
            if (o.Get<Grab>() is { Can: true }) return true;
        return false;
    }

    private void UpdateHudClick(int gx, int gy)
    {
        if (WindowFor(HotkeyAction.Equip) is EquipWindow petWindow) petWindow.BeforePetClick(gx, gy);
        if (_save?.Slots[_slot] is { } heldChara && !_hand.Empty && !_hand.StillThere(heldChara))
            _hand.Return(); // an external bag change invalidated the preview
        // A click while something is in hand is a drop: a key of the key
        // window, a quick slot cell or the action pool. A bag equip dropped
        // on its equipment slot goes on; a worn piece dropped on the bag comes
        // off. A worn piece dropped anywhere else goes back and swallows this
        // click; other held pieces go back and the click runs as usual.
        if (DropBagOnEquip(gx, gy)) { PlaySfx("click"); return; }
        if (DropBagOnCashSlot(gx, gy)) { PlaySfx("click"); return; }
        if (DropBagOnPetSlot(gx, gy)) { PlaySfx("click"); return; } // a pet dropped on an empty pet box goes there
        if (DropBagOnPetGear(gx, gy)) { PlaySfx("click"); return; } // a pet equipment piece dropped on a pet's box
        if (DropBagOnPetPotion(gx, gy)) { PlaySfx("click"); return; } // a potion dropped on a pet page auto-potion box
        if (DropPetPotion(gx, gy)) { PlaySfx("click"); return; } // a carried auto-potion dropped outside its box cancels
        if (DropIntoEnhance(gx, gy)) { PlaySfx("click"); return; }
        if (WindowFor(HotkeyAction.Equip) is EquipWindow skins && skins.DropDamageSkin(gx, gy)) { PlaySfx("click"); return; }
        if (WindowFor(HotkeyAction.Equip) is EquipWindow totem && totem.DropTotem(gx, gy)) { PlaySfx("click"); return; } // a worn ring/pendant/totem dropped on another box of its group moves there
        if (WindowFor(HotkeyAction.Equip) is EquipWindow worn && worn.TakeOffByDoubleClick(gx, gy)) return; // a double click on a worn box takes it off
        if (DropWornHeld(gx, gy)) return;
        if (WornHeld) { ClearWornHand(); return; } // the click put the worn piece back
        if (DropBagHeld(gx, gy)) { PlaySfx("click"); return; } // a bag item dropped on a key or slot
        if (Holding && DropHeld(gx, gy)) { PlaySfx("click"); return; } // a drop is a click too
        // What the click is about to hit, read before any button runs: a
        // button may rebuild its own layer and detach the hit object.
        var top = _uiScene.TopAt(gx, gy);
        if (!_uiScene.ModalOpen && top == null && DropBagOnWorld()) { PlaySfx("click"); return; } // a bag item dropped on the world leaves the bag
        if (CancelSlotHoldOnWorldClick(gx, gy, top)) return; // a held quick slot dropped on the world: its key is cleared
        if (CancelMacroHoldOnWorldClick(gx, gy, top)) return; // a skill taken from a macro slot dropped on the world: the slot is cleared
        ClearHeld(); // nothing there: the piece goes back where it came from
        if (_talkNpc == 0)
        {
            int panel = PanelOf(top);
            if (WindowOf(top) is UiWindow w && !Pinned(w)) Raise(w); // a window comes to the front, then its button runs
            else if (panel >= 0) { RaisePanel(panel); } // a panel too: windows and panels share the row
        }
        var hit = ClickTree(_uiScene, gx, gy); // one tree: the topmost object by Z takes the click
        if (hit == null && _talkNpc == 0 && !_uiScene.ModalOpen)
        {
            if (NpcAt(gx, gy) != null) NpcClick(gx, gy);
            else if (!ReactorClick(gx, gy)) PortalClick(gx, gy);
        }
    }

    // An equipment piece in hand, dropped on the enhancement window's item slot, goes in: the window shows and enhances
    // that piece. A worn piece or a bag equip both work (the shared pick-up/drop system); only a front-window slot takes
    // the drop, and only any non-cash enhanceable equip, any slot, goes in.
    private bool DropIntoEnhance(int gx, int gy)
    {
        if (WindowFor(HotkeyAction.EnhanceEquip) is not EnhanceWindow window || !window.Show) return false;
        if (RootOf(_uiScene.TopAt(gx, gy)) != window.Host) return false;
        bool traceSlot = window.TraceSlotContains(gx, gy), recSlot = window.RecipientSlotContains(gx, gy), itemSlot = window.ItemSlotContains(gx, gy);
        if (!traceSlot && !recSlot && !itemSlot) return false;
        int id, uid;
        if (WornHeld) { if (_hand.Kind == "worndec" || WornHeldUid == 0) return false; id = _hand.Id; uid = WornHeldUid; }
        else if (!_hand.Empty && _hand.Kind == "equip") { id = _hand.Id; uid = _hand.Uid; }
        else return false;
        bool taken = traceSlot ? window.SelectTrace(uid)
            : recSlot ? window.SelectRecipient(uid)
            : window.CanEnhancePiece(id) && window.SelectPiece(uid);
        if (!taken) return false;
        if (WornHeld) ClearWornHand(); else _hand.Return();
        return true;
    }

    // A click or Esc changed what is open: the draw runs right after Update,
    // so the new state has to be in the tree this frame (a ghost frame shows).
    // The only two sync points: UpdateHud (after the hover, before the click,
    // so the hit test sees this frame's rects) and this one, which catches
    // what changed after it (net, map, death) and the shots, which never run
    // Update. A third, deliberate early write lives where the walk-away closes
    // the dialog: the hover and the click of that frame read the modal first.
    // The three syncs of a frame; the mouse is for SyncWindowsAt (windows only, see there).
    private void SyncLayers(Point? mouse = null)
    {
        SyncPanels();
        SyncWindowsAt(mouse);
        SyncQuestHelper();
    }

    // The windows' sync. A window that was built again (a click turned its page, opened its totem window) holds new buttons, and the scene's hover still points at the dead ones:
    // without a fresh hover the button under the mouse would draw its normal art for this one frame (a flash). So when one was built, the hover is read again at the mouse (the
    // draw passes it; the shots pose their own hover and pass none). The hover sound is not played here (UpdateHudHover does that, from the buttons' own ids): nothing sounds twice.
    // It covers the windows only: the panels (the bag, the skills, the stats, the shop, SyncPanels) are not read again here.
    internal void SyncWindowsAt(Point? mouse)
    {
        if (SyncWindows() && mouse is { } at) _uiScene.Hover(at.X, at.Y);
    }

    // The panel id a hit object belongs to, or -1 (HUD, window, world).
    private int PanelOf(GameObject? o)
    {
        var root = RootOf(o);
        return root == null ? -1 : Array.IndexOf(_panelHosts, root);
    }

    // The scene root a hit object belongs to (null = no hit).
    internal static GameObject? RootOf(GameObject? o)
    {
        while (o?.Parent != null) o = o.Parent;
        return o;
    }

    // The one clamp of the UI: 80px of the window stays on screen sideways, the
    // title never goes above the top. maxX and maxY limit the top-left corner;
    // x >= -w + 80 keeps the right 80px visible. Windows with side panels pass
    // tighter limits so the panels stay reachable.
    internal static Point ClampBox(Point p, int w, int maxX, int maxY) =>
        new(Math.Clamp(p.X, -w + 80, maxX), Math.Clamp(p.Y, 0, Math.Max(0, maxY)));

    private static Point ClampPanel(Point p, int w, int h = 40) => ClampBox(p, w, 1366 - 80, 768 - h);

    private Texture2D TexByKey(string key) => _textures[key]; // full keys ("ui/..."): all screens share one lookup

    // The one UI tree: HUD furniture, exp, plate, bars, quick slots,
    // tracker, buffs, boss bar, quick menu, then the panel and window
    // hosts, the dialog, the hand and the tips. Built after textures
    // load, rebuilt on layout reload.
    private void BuildGameScene()
    {
        InstallInput();
        _uiScene = new Scene(); // a reload starts over: no stale hover, click or root list
        var balloon = new GameObject { NoHit = true, Z = BalloonZ }; // the speech bubble over the character: under every HUD piece
        balloon.Add(MakeBalloon());
        _uiScene.Add(balloon);
        _uiScene.Add(_npcSayLayer); // the NPC bubbles: one child per NPC, refilled by LoadMap
        var furniture = new GameObject(); // HUD furniture: hit-rects with no Buttons (clicks stop here, silent)
        furniture.AddChild(HitBox(PlateRect()));
        var hp = HitBox(HpBox()); // the bars split at the line of their own numbers
        hp.Add(new HoverTip(() => "HP (Health Point)"));
        furniture.AddChild(hp);
        var mp = HitBox(MpBox()); // it stops where the EXP line starts, or the EXP object would win there
        mp.Add(new HoverTip(() => "MP (Mana Point)"));
        furniture.AddChild(mp);
        furniture.AddChild(HitBox(QslotRect()));
        _uiScene.Add(furniture); // Z 0, first: the art roots added after draw over it, its rects swallow the clicks
        var exp = new GameObject(); // the EXP line: the hit is this object (its rect), the tip rides it
        exp.Add(new Rect(ExpRect()));
        exp.Add(new Bar("ui/hud_expback.png", "ui/hud_expgauge.png", "ui/hud_expcover.png", ExpFill));
        exp.Add(new HoverTip(ExpTipText, above: true));
        _uiScene.Add(exp); // the EXP line: same pixels as the legacy draw, owned by the tree now
        var plate = new GameObject { NoHit = true }; // art-only roots below: the furniture keeps swallowing plate/HP/quickslot and the exp object its own line; tracker/boss/minimap pass clicks through like before
        plate.Add(new Rect(PlateRect()));
        plate.Add(new Picture("ui/hud_plate.png"));
        plate.Add(new PlateLevel(() => _save?.Slots[_slot]?.Level ?? 1));
        plate.Add(new Picture("ui/hud_lvtag.png", 8, 13));
        plate.Add(new LiveLabel(() => _save?.Slots[_slot]?.Name ?? "", 67, 13, Color.White)); // WZ namePos; CLI sessions have no name (empty draws nothing)
        _uiScene.Add(plate);
        var hpmp = new GameObject { NoHit = true };
        hpmp.Add(new Rect(HpRect()));
        hpmp.Add(new Picture("ui/hud_hpbg.png"));
        hpmp.Add(new FillPicture("ui/hud_hpfill.png", 4, 4, HpFill)); // fills at bg+(4,4)/(4,25), cover at bg+(3,3), numbers centered on x+101. Each fill is cut from the left to HP/max and MP/max.
        hpmp.Add(new FillPicture("ui/hud_mpfill.png", 4, 25, MpFill));
        hpmp.Add(new BarNumber(HpText, 101, 7));
        hpmp.Add(new BarNumber(MpText, 101, 28));
        hpmp.Add(new Picture("ui/hud_hpcover.png", 3, 3));
        _uiScene.Add(hpmp);
        var qslot = new GameObject { NoHit = true };
        qslot.Add(new Rect(QslotRect()));
        qslot.Add(new Picture("ui/hud_qslot.png"));
        _uiScene.Add(qslot); // the strip: the plain official cells, no gloss layer (the official cover is a second layer that has to keep its own 562x73 size and -2,-3 spot; the plain cells are the look we want)
        _uiScene.Add(BuildQuickSlots()); // the 32 key cells of the same strip, then the blue frame of the picked one above them
        _uiScene.Add(BuildQuestHelper()); // the quest helper bar: the count, the buttons, the quest list
        _uiScene.Add(BuildBuffBar()); // the buff bar: the live buffs, top right
        var bossBar = new GameObject { NoHit = true };
        bossBar.Add(new BossBar(FindBoss));
        bossBar.Add(new BossRoomBoxes(() => _bossRoomNumbers));
        bossBar.Add(new Invoke(DrawGolluxHud));
        bossBar.Add(new Invoke(DrawPapulatusHud));
        bossBar.Add(new FloatNotice(CurrentNotice));
        _uiScene.Add(bossBar);
        _uiScene.Add(BuildQuickMenu()); // the quick menu icon row: the top of the HUD band, so the clicks land there
        foreach (var host in _panelHosts) _uiScene.Add(host); // the panels ride the same tree: their Z is the whole order
        foreach (var w in UiWindow.List) { w.Scene = _uiScene; _uiScene.Add(w.Host); } // the windows too: one tree, one Z order
        _uiScene.Add(_talkHost); // the modal: clicks outside it blank in Scene.Hit
        _uiScene.Add(_fullHost);
        BuildDeathScene();
        _uiScene.Add(_deathHost);
        var held = new GameObject { NoHit = true, Z = HeldZ }; // the piece on the cursor: above the modal, under the tips
        held.Add(new HeldItem(HeldArt, HeldBust, _invLay.Get("cellSize", 42), (gfx, rect, c) => DrawLookBust(gfx, rect, c))); // the piece in the inventory hand, or the action or skill a click picked up
        _uiScene.Add(held);
        var tips = new GameObject { NoHit = true, Z = TipZ }; // the last thing drawn: no layer can cover a tip
        tips.Add(new TipAnchor());
        tips.Add(new EquipTip(() => Chara?.WornIds(), () => Chara?.Job ?? 0, _sets, PanelLayout.Load(Path.Combine(LayoutsDir, "panel-itemtip.json"))));
        tips.Add(_tips);
        _uiScene.Add(tips);
        SyncLayers(); // shots skip Update: without this the panels and windows draw empty there (first Update no-ops)
    }

    private static GameObject HitBox(Rectangle r)
    {
        var o = new GameObject();
        o.Add(new Rect(r));
        return o;
    }

    // The HP/MP hit boxes: the numbers sit at +7 and +28 of the plate, and the
    // bottom stops at the EXP line (y 758).
    private static Rectangle HpBox() => new(Layout.HpMp.X, Layout.HpMp.Y, 205, 24);
    private static Rectangle MpBox() => new(Layout.HpMp.X, Layout.HpMp.Y + 24, 205, 19);

    private int _bossBarLogMob; // the mob id FindBoss's last locating line named (0 = none told)

    // The living Gage boss on this map, if any: only a MobGage main body wears the top
    // bar, so Zakum's arms (Boss but not Gage) never steal it. A pick change logs one
    // line (T-20261221213322 locating): HP moves every hit, so only identity changes log.
    private (MobData Data, long Hp, long MaxHp)? FindBoss()
    {
        (MobData Data, long Hp, long MaxHp)? found = null;
        foreach (var m in _mobs.Values)
            if (m.Hp > 0 && m.Data.Gage) { found = (m.Data, m.Hp, m.MaxHp); break; }
        int mobId = found?.Data.MobId ?? 0;
        if (mobId != _bossBarLogMob)
        {
            _bossBarLogMob = mobId;
            GameLog(found is { } f
                ? $"bossbar: FindBoss picked mob {f.Data.MobId} (gage {f.Data.Gage}, color {f.Data.HpTagColor}, bgcolor {f.Data.HpTagBgcolor})"
                : "bossbar: FindBoss picked none");
        }
        return found;
    }

    // Gollux battle map status pill (stacks 0..5 + P3 90s jewel countdown). Drawn only on 863010600 during phases 1..3.
    private void DrawGolluxHud(UiGfx gfx)
    {
        if (_mapSession.Id != GolluxData.HeadMap || _bossStage is < 1 or > 3) return;
        string statusTag = "";
        if ((_bossFlags & GolluxData.FlagReflect) != 0) statusTag += "   |   REFLECT (145)";
        if ((_bossFlags & GolluxData.FlagHardSkin) != 0) statusTag += "   |   HARDSKIN (142)";
        if (_golluxBombLeftMs > 0f) statusTag += $"   |   BOMB: {(int)Math.Ceiling(_golluxBombLeftMs / 1000f)}s";
        string text = _bossStage == 3
            ? $"Veilstone Stacks: {_bossStacks}/{GolluxData.MaxStacks}" + (_bossStacks > 0 ? "  (Exit Sealed)" : "") + $"   |   Jewel Timer: {Math.Max(0, (_bossPhaseLeftMs + 999) / 1000)}s" + statusTag
            : $"Veilstone Stacks: {_bossStacks}/{GolluxData.MaxStacks}" + (_bossStacks > 0 ? "  (Exit Sealed)" : "") + statusTag;
        var tex = gfx.Ui.GetSized(text, 14);
        int padX = 14, padY = 5;
        int w = tex.Width + padX * 2, h = tex.Height + padY * 2;
        int x = (GameWidth - w) / 2, y = 92; // BossDeath/BossTimer sit at y=30, h=56 (bottom=86)
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(x, y, w, h), new Color(16, 18, 26, 210));
        Color accent = _bossStacks >= 4 || _golluxBombLeftMs > 0f || (_bossFlags & GolluxData.FlagReflect) != 0 || (_bossStage == 3 && _bossPhaseLeftMs <= 15_000) ? new Color(255, 110, 110) : new Color(255, 224, 102);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(x, y + h - 2, w, 2), accent);
        gfx.Sb.Draw(tex, new Vector2(x + padX, y + padY), accent);
        DrawGolluxStatusIcons(x + w, y + h / 2);
        if (_golluxShotLabel != null)
        {
            var cap = gfx.Ui.GetSized(_golluxShotLabel, 13);
            int cx = (GameWidth - cap.Width - 24) / 2, cy = y + h + 8;
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx, cy, cap.Width + 24, cap.Height + 10), new Color(10, 12, 18, 220));
            gfx.Sb.Draw(cap, new Vector2(cx + 12, cy + 5), Color.White);
        }
    }

    // Chaos Papulatus (220080300) Alarm countdown banner (independent of DrawGolluxHud).
    private void DrawPapulatusHud(UiGfx gfx)
    {
        if (_mapSession.Id != PapulatusData.BattleMap || _cpapRoom is not { } room) return;
        if (room.AlarmLeftMs > 0)
        {
            int sec = (room.AlarmLeftMs + 999) / 1000;
            var alarmTex = gfx.Ui.GetSized($"ALARM  00:{sec:D2}", 13);
            int ax = (GameWidth - alarmTex.Width - 28) / 2, ay = 92;
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(ax, ay, alarmTex.Width + 28, alarmTex.Height + 10), new Color(110, 18, 42, 225));
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(ax, ay + alarmTex.Height + 8, alarmTex.Width + 28, 2), new Color(255, 110, 110));
            gfx.Sb.Draw(alarmTex, new Vector2(ax + 14, ay + 5), Color.White);
        }
        if (room.BombLeftMs > 0)
        {
            int bsec = (room.BombLeftMs + 999) / 1000;
            var bombTex = gfx.Ui.GetSized($"BOMB  00:{bsec:D2}  DEAL {PapulatusData.BombDamageThresholdPct}% DMG!", 13);
            int bx = (GameWidth - bombTex.Width - 28) / 2, by = room.AlarmLeftMs > 0 ? 128 : 92;
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(bx, by, bombTex.Width + 28, bombTex.Height + 10), new Color(145, 72, 12, 230));
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(bx, by + bombTex.Height + 8, bombTex.Width + 28, 2), new Color(255, 200, 75));
            gfx.Sb.Draw(bombTex, new Vector2(bx + 14, by + 5), Color.White);
        }
        if (room.RouletteLeftMs > 0 && room.RoulettePcts is { Length: PapulatusData.RouletteSectorCount })
            DrawPapulatusRouletteHud(gfx, room);
    }

    private void DrawPapulatusRouletteHud(UiGfx gfx, PapulatusRoomEvent room)
    {
        int cx = PapulatusData.ClockfaceCenterX - _camera.X;
        int cy = PapulatusData.ClockfaceCenterY - _camera.Y + ShakeY;
        int r = PapulatusData.ClockfaceRadius;
        int active = PapulatusData.RouletteSectorOf(room.RouletteMinutes);

        // Dark circular clock dial backing drawn from horizontal scanline spans (no extra textures needed).
        for (int dy = -r; dy <= r; dy++)
        {
            int halfW = (int)MathF.Sqrt(Math.Max(0, r * r - dy * dy));
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx - halfW, cy + dy, halfW * 2, 1), new Color(14, 18, 32, 200));
        }

        // Six sector spokes and per-sector value labels / sealed badges / active white border.
        for (int i = 0; i < PapulatusData.RouletteSectorCount; i++)
        {
            float a0 = (-90f + i * 60f) * MathF.PI / 180f;
            float a1 = (-90f + (i + 1) * 60f) * MathF.PI / 180f;
            float am = (a0 + a1) * 0.5f;
            bool sealed_ = (room.RouletteSealedMask & (1 << i)) != 0;
            bool isActive = i == active;

            // Spoke divider
            DrawHudLine(gfx, cx, cy, cx + MathF.Cos(a0) * r, cy + MathF.Sin(a0) * r, 2f, new Color(165, 185, 220, 175));

            // Outer sector arc (white thick highlight on active sector, muted rim otherwise)
            Color rimColor = isActive ? Color.White : sealed_ ? new Color(75, 80, 95, 180) : new Color(130, 165, 215, 200);
            float rimThick = isActive ? 5f : 2f;
            for (int step = 0; step < 6; step++)
            {
                float s0 = a0 + (a1 - a0) * (step / 6f);
                float s1 = a0 + (a1 - a0) * ((step + 1) / 6f);
                DrawHudLine(gfx, cx + MathF.Cos(s0) * r, cy + MathF.Sin(s0) * r, cx + MathF.Cos(s1) * r, cy + MathF.Sin(s1) * r, rimThick, rimColor);
            }
            if (isActive)
            {
                DrawHudLine(gfx, cx, cy, cx + MathF.Cos(a0) * r, cy + MathF.Sin(a0) * r, 3.5f, Color.White);
                DrawHudLine(gfx, cx, cy, cx + MathF.Cos(a1) * r, cy + MathF.Sin(a1) * r, 3.5f, Color.White);
            }

            // Sector label pill
            byte pct = room.RoulettePcts![i];
            int lx = cx + (int)(MathF.Cos(am) * (r * 0.63f));
            int ly = cy + (int)(MathF.Sin(am) * (r * 0.63f));
            Color pillBg = sealed_
                ? new Color(55, 58, 68, 235)
                : pct switch
                {
                    0 => new Color(40, 88, 145, 230),
                    1 => new Color(36, 128, 72, 230),
                    10 => new Color(195, 130, 22, 230),
                    _ => new Color(185, 38, 48, 235),
                };
            string text = sealed_ ? "SEALED" : $"{pct}%";
            var lbl = gfx.Ui.GetSized(text, sealed_ ? 10 : 12);
            int pw = lbl.Width + 10, ph = lbl.Height + 4;
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(lx - pw / 2, ly - ph / 2, pw, ph), pillBg);
            if (isActive)
            {
                gfx.Sb.Draw(gfx.Pixel, new Rectangle(lx - pw / 2 - 1, ly - ph / 2 - 1, pw + 2, 1), Color.White);
                gfx.Sb.Draw(gfx.Pixel, new Rectangle(lx - pw / 2 - 1, ly + ph / 2, pw + 2, 1), Color.White);
            }
            gfx.Sb.Draw(lbl, new Vector2(lx - lbl.Width / 2, ly - lbl.Height / 2), sealed_ ? new Color(195, 195, 205) : Color.White);
        }

        // Red short hand pointing clockwise at current minute angle
        float handRad = (-90f + (room.RouletteMinutes / (float)PapulatusData.RouletteTotalMinutes) * 360f) * MathF.PI / 180f;
        DrawHudLine(gfx, cx, cy, cx + MathF.Cos(handRad) * (r * 0.72f), cy + MathF.Sin(handRad) * (r * 0.72f), 5f, new Color(255, 58, 68));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx - 7, cy - 7, 14, 14), new Color(255, 230, 140));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(cx - 4, cy - 4, 8, 8), new Color(185, 30, 40));

        // Countdown banner above dial
        int sec = (room.RouletteLeftMs + 999) / 1000;
        var timerTex = gfx.Ui.GetSized($"TIME TRAVEL  00:{sec:D2}", 13);
        int tx = cx - timerTex.Width / 2 - 10, ty = cy - r - 30;
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(tx, ty, timerTex.Width + 20, timerTex.Height + 6), new Color(24, 34, 68, 225));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(tx, ty + timerTex.Height + 4, timerTex.Width + 20, 2), new Color(130, 195, 255));
        gfx.Sb.Draw(timerTex, new Vector2(tx + 10, ty + 3), Color.White);

        // Prompt above timeGate00 (-185, 52)
        int gx = PapulatusData.TimeGateX - _camera.X;
        int gy = PapulatusData.TimeGateY - _camera.Y + ShakeY - 78;
        var gateTex = gfx.Ui.GetSized("SEAL [UP]", 11);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(gx - gateTex.Width / 2 - 6, gy - 2, gateTex.Width + 12, gateTex.Height + 4), new Color(22, 32, 58, 210));
        gfx.Sb.Draw(gateTex, new Vector2(gx - gateTex.Width / 2, gy), new Color(255, 240, 140));
    }

    private static void DrawHudLine(UiGfx gfx, float x0, float y0, float x1, float y1, float thick, Color color)
    {
        float dx = x1 - x0, dy = y1 - y0;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.5f) return;
        float angle = MathF.Atan2(dy, dx);
        gfx.Sb.Draw(gfx.Pixel, new Vector2(x0, y0), null, color, angle, new Vector2(0, 0.5f), new Vector2(len, thick), SpriteEffects.None, 0f);
    }

    // The HP/MP bars chase the live share instead of jumping: a simple
    // exponential ease, snapped when the character changes.
    private void UpdateBarAnim(float dtMs)
    {
        var chara = _save?.Slots[_slot];
        long maxHp = MaxHpNow(), maxMp = MaxMpNow();
        if (_barOwner != chara || _hpShown < 0)
        {
            _barOwner = chara;
            _hpShown = BarShare(chara?.Hp ?? maxHp, maxHp);
            _mpShown = BarShare(chara?.Mp ?? maxMp, maxMp);
            return;
        }
        double step = 1 - Math.Exp(-dtMs / 80.0);
        _hpShown += (BarShare(chara?.Hp ?? maxHp, maxHp) - _hpShown) * step;
        _mpShown += (BarShare(chara?.Mp ?? maxMp, maxMp) - _mpShown) * step;
    }

    private static double BarShare(long value, long max) => max <= 0 ? 0 : Math.Clamp((double)value / max, 0, 1);

    // The share of the bars: the displayed share over max (CLI sessions have no character: full).
    private (long Value, long Max) HpFill()
    {
        long max = MaxHpNow();
        return (_hpShown < 0 ? (_save?.Slots[_slot]?.Hp ?? max) : (long)Math.Round(_hpShown * max), max);
    }

    private (long Value, long Max) MpFill()
    {
        long max = MaxMpNow();
        return (_mpShown < 0 ? (_save?.Slots[_slot]?.Mp ?? max) : (long)Math.Round(_mpShown * max), max);
    }

    private string HpText()
    {
        var chara = _save?.Slots[_slot];
        long maxHp = MaxHpNow();
        return $"{(chara?.Hp ?? maxHp):#,##0}/{maxHp:#,##0}";
    }

    private string MpText()
    {
        var chara = _save?.Slots[_slot];
        long maxMp = MaxMpNow();
        return $"{(chara?.Mp ?? maxMp):#,##0}/{maxMp:#,##0}";
    }

    // Live EXP for the bar (CLI sessions have none: the fill stays empty).
    private (long Value, long Max) ExpFill()
    {
        var chara = _save?.Slots[_slot];
        return chara == null ? (0, 1) : (chara.Exp, Progression.ExpNext(chara.Level));
    }

    // The raise row (HudSession): panels and windows, back to front. The row index is the
    // whole Z of that band, so one list decides draw and hit.
    private void RenumberRow() => _hud.Renumber(RaiseZ, SetRootZ);

    // Put a layer on top of the row (a click, a hotkey or a window opening).
    private void RaiseHost(GameObject host) => _hud.Raise(host, RaiseZ, SetRootZ);

    // Repoint a root only when its Z moved: every Move is a remove + insert.
    private void SetRootZ(GameObject host, int z)
    {
        if (host.Z != z) _uiScene.Move(host, z);
    }

    // A click or a hotkey opened a panel: it goes to the front of the row, and
    // the MENU closes (it would stay open behind it and keep the keys).
    private void RaisePanel(int id)
    {
        if (_menuWindow.Show) _menuWindow.Close();
        RaiseHost(_panelHosts[id]);
    }

    // The full-screen enhancement show (EnhanceWindow builds the body: it takes every click and draws the show). Close frees the pictures it loaded.
    internal void OpenFullScreen(GameObject body)
    {
        _fullHost.Clear();
        _fullHost.AddChild(body);
        _fullHost.Enabled = true;
    }

    internal void CloseFullScreen()
    {
        _fullHost.Enabled = false;
        _fullHost.Clear();
    }

    internal void UnloadTexture(string image)
    {
        if (_textures.Remove(image, out var tex)) tex.Dispose();
    }

    // Panel trees are pure functions of (tab, layout): a drag only moves the
    // host, so only a tab flip or the window form rebuilds. Inventory cells
    // read their item, count and scroll row live. Also the dialog root: its
    // visibility follows the talk state.
    private void SyncPanels()
    {
        _invHost.Enabled = _showInv; _statHost.Enabled = _showStat; _skillHost.Enabled = _showSkill; // a hidden panel stays in the tree, it just stops drawing and hitting
        _questHost.Enabled = _showQuest; _shopHost.Enabled = _showShop;
        if (!_showQuest && _questConfirm != QuestConfirmKind.None) CloseQuestConfirm(); // a hidden window never keeps its question
        _talkHost.Enabled = _talkNpc != 0; // the dialog root is in the tree: showing it is all it takes
        SyncDeathPopup();
        InvClampScroll(); // a count change can make the remembered row too far
        if (!_invBuilt || _invTab != _invBuiltTab)
        {
            BuildInvScene();
            _invBuilt = true;
        }
        if (!_statBuilt) { BuildStatScene(); _statBuilt = true; }
        if (!_skillBuilt || _skillTab != _skillBuiltTab || SkillJob != _skillBuiltJob) { BuildSkillScene(); _skillBuilt = true; _skillBuiltTab = _skillTab; _skillBuiltJob = SkillJob; }
        if (_showQuest) // the rows cost a list each call, and a hidden panel is not drawn: skip it
        {
            string key = QuestWindowKey();
            if (!_questBuilt || key != _questBuiltKey) { BuildQuestScene(); _questBuilt = true; _questBuiltKey = key; }
        }
        SyncSettings();
        if (_showShop && _shopStock != null)
        {
            ShopClampScroll(); // a sold row can shorten the list
            string key = ShopSceneKey();
            if (!_shopBuilt || key != _shopBuiltKey)
            {
                BuildShopScene();
                _shopBuilt = true;
                _shopBuiltKey = key;
            }
        }
        if (_talkNpc != 0) // gated: TalkButtons needs an open talk (same exposure as the legacy chain)
        {
            string buttons = string.Join(",", TalkButtons());
            string entriesKey = _talkQuest == 0 ? string.Join(",", TalkEntries(_talkNpc).Select(e => $"{e.quest}:{(e.offer ? 1 : 0)}")) : ""; // offers are level-gated: the flag and ids, not the count
            bool choices = TalkShowChoices();
            int lines = TalkLines().Count;
            if (_talkNpc != _talkBuiltNpc || _talkQuest != _talkBuiltQuest || _talkPage != _talkBuiltPage
                || buttons != _talkBuiltButtons || entriesKey != _talkBuiltEntries
                || choices != _talkBuiltChoices || lines != _talkBuiltLines)
            {
                BuildTalkScene();
                _talkBuiltNpc = _talkNpc; _talkBuiltQuest = _talkQuest; _talkBuiltPage = _talkPage;
                _talkBuiltButtons = buttons; _talkBuiltEntries = entriesKey;
                _talkBuiltChoices = choices; _talkBuiltLines = lines;
            }
        }
        // The spots go on the hosts last: a build may clamp or place its panel.
        PlaceHost(_invHost, _invPos, InvW, InvH);
        PlaceHost(_statHost, _statPos, StatW, StatH);
        PlaceHost(_skillHost, _skillPos, SkillW, SkillBodyH);
        PlaceHost(_questHost, _questPos, QuestW, QuestH);
        PlaceHost(_shopHost, _shopPos, ShopW, ShopH);
    }

    private static GameObject PanelButton(Rectangle r, string id, Action onClick, ButtonKind kind = ButtonKind.Silent)
    {
        var o = new GameObject();
        o.Add(new Rect(r));
        o.Add(new Button { LegacyId = id, Kind = kind, OnClick = onClick });
        return o;
    }

    // The host rect carries the panel's spot on the screen: a drag repoints it
    // and the built body rides along, so nothing is rebuilt for a move.
    private static void PlaceHost(GameObject host, Point pos, int w, int h) => UiWindow.Place(host, pos, new Point(w, h));

    // One art button (the art has normal, hover and pressed states).
    internal static GameObject ArtButton(Rectangle r, string stem, Action onClick)
    {
        var o = new GameObject();
        o.Add(new Rect(r));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = onClick });
        o.Add(new Image(stem));
        return o;
    }

    // Dispatches a click and plays the hit Button's Kind. Conditional
    // sounds (shopbuy, gated clicks) stay explicit in their callbacks;
    // the old flag-snapshot funnel is gone.
    private GameObject? ClickTree(Scene? scene, int gx, int gy)
    {
        var hit = scene?.Click(gx, gy);
        if (scene?.ClickButton?.Kind == ButtonKind.Click) PlaySfx("click");
        return hit;
    }

    private Point _questPos = new(0, 0); // quest window opens centered-ish, drags after
    private Point _settingsPos = SettingsLayoutPos(); // settings window opens centered-ish, drags after
    private Point _shopPos = new(0, 0); // the shop window opens at the spot in panel-shop.json, drags after

    // The chat shots: "chatmin" folds the chat, "chattype" types a line longer
    // than the input field. A shot never runs Update, so it is posed here.
    private void PoseShotChat()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (name.Contains("chatmin")) _chatWindow.FoldForShot();
        if (name.Contains("chattype")) _chatWindow.TypeForShot("asdfasdfasdfasdfasdfasdfasdfasdfasdfasdf");
        if (name.Contains("chatlong")) _chatWindow.LongForShot();
    }

    private void DrawHud(int gx, int gy, bool pressed)
    {
        _gfx.Pressed = pressed;
        _gfx.Time = (float)_timeMs;
        _gfx.Mouse = new Point(gx, gy); // the held piece and the tips ride this
        // one tree, one Z order: balloon, HUD, panels, windows, dialog, hand, tips.
        // The shop scene hides the HUD roots below the raise row.
        _uiScene.Draw(_gfx, _cashShopWindow.Show ? RaiseZ : int.MinValue);
        if (_perf && _shot.Path == null) DrawPerfOverlay(); // --perf: last, so nothing covers it (never in a --shot)
    }

    // The art on the cursor: the piece in the inventory hand, or the action or
    // skill a click picked up (one thing at a time, so only one is set).
    private string HeldArt()
    {
        int id = HeldItemId();
        if (id != 0 && _items.TryGetValue(id, out var item)) return item.Image;
        return Held is { } target ? TargetArt(target) : "";
    }

    // The item the cursor carries: the item in hand (a worn piece too) while it is
    // still where it was taken from. 0 means no item; the action or skill target is
    // not an item and stays with HeldArt / HeldBust.
    private int HeldItemId()
    {
        if (DropQtyOpen) return 0; // the popup owns the screen: the hand stays in data only
        if (_hand.Empty) return 0;
        var chara = _save?.Slots[_slot];
        return chara != null && _hand.StillThere(chara) ? _hand.Id : 0;
    }

    // The bust on the cursor: a hair or face coupon shows its look instead of
    // the gift-box icon. Everything else answers 0.
    private int HeldBust() => CouponBust(HeldItemId());

    // The EXP tip has the numbers: the official writes them as
    // "EXP : 116 / 19,112 [0.61%]".
    private string ExpTipText()
    {
        var (value, max) = ExpFill();
        double pct = value * 100.0 / max;
        return $"EXP : {value:#,##0} / {max:#,##0} [{pct:0.00}%]";
    }

    private static Rectangle QslotCell(int i) => new(
        QslotRect().X + i % QslotColumns * Layout.QslotPitch.X, QslotRect().Y + i / QslotColumns * Layout.QslotPitch.Y, 32, 32); // the official cells: 32x32

    // Rounds the title strip's top corners in place (drawn stretched ~2x wide,
    // so the native ellipse is rx=2 by ry=3).
    private static void RoundTopCorners(Texture2D tex, int rx, int ry)
    {
        Color[] px = new Color[tex.Width * tex.Height];
        tex.GetData(px);
        for (int y = 0; y < ry; y++)
            for (int x = 0; x < tex.Width; x++)
            {
                int dx = Math.Min(x, tex.Width - 1 - x);
                if (dx < rx && (dx - rx) * (dx - rx) * ry * ry + (y - ry) * (y - ry) * rx * rx > rx * rx * ry * ry)
                    px[y * tex.Width + x] = Color.Transparent;
            }
        tex.SetData(px);
    }

}
