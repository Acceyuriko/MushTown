using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The equipment window (UIEquip.img): the Equipment/Pet pages share one
// 366x444 frame, the Outfits/Android/Damage Skin pages share the other.
// The Equipment page shows the worn gear, the Outfits page the worn cash
// items, the Damage Skins page its saved skins; the Pet page sets potion thresholds.
public sealed class EquipWindow : UiWindow
{
    private readonly MushTownGame _game;
    public EquipWindow(MushTownGame game) : base(HotkeyAction.Equip) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-equip.json"));

    // The 7x6 slot grid on both pages: column and row in slots/, plus the
    // slot-name art (one file per part name; rings share one).
    private readonly record struct SlotCell(int Col, int Row, string Art);

    // The boxes both pages share. Equipment and Outfits only add their own
    // extra boxes, so a common slot is changed in one place.
    private static readonly Dictionary<string, SlotCell> SharedBoxes = new()
    {
        ["ring1"] = new(0, 0, "ring"),
        ["face_acc"] = new(1, 0, "face_acc"),
        ["hat"] = new(5, 0, "hat"),
        ["cape"] = new(6, 0, "cape"),
        ["ring2"] = new(0, 1, "ring"),
        ["eye_acc"] = new(1, 1, "eye_acc"),
        ["top"] = new(5, 1, "top"),
        ["gloves"] = new(6, 1, "gloves"),
        ["ring3"] = new(0, 2, "ring"),
        ["earrings"] = new(1, 2, "earrings"),
        ["bottom"] = new(5, 2, "bottom"),
        ["shoes"] = new(6, 2, "shoes"),
        ["ring4"] = new(0, 3, "ring"),
    };

    // Every visible box on the Equipment page, labels included. A new slot
    // adds one row here and its label art in UIEquip.img.
    private static readonly Dictionary<string, SlotCell> EquipBoxes = new(SharedBoxes)
    {
        ["pendant1"] = new(1, 3, "pendant"),
        ["shoulder"] = new(5, 3, "shoulder"),
        ["medal"] = new(6, 3, "medal"),
        ["belt"] = new(0, 4, "belt"),
        ["pendant2"] = new(1, 4, "pendant"),
        ["weapon"] = new(2, 4, "weapon"),
        ["secondary"] = new(3, 4, "secondary"),
        ["emblem"] = new(4, 4, "emblem"),
        ["android"] = new(5, 4, "android"),
        ["heart"] = new(6, 4, "heart"),
        ["pocket"] = new(0, 5, "pocket"),
        ["badge"] = new(6, 5, "badge"),
    };

    // The Outfits page uses the same 7x6 grid. It starts from the Equipment
    // boxes, then adds its own Hair / Face / Skin boxes in the last row.
    private static readonly Dictionary<string, SlotCell> DecoBoxes = new(EquipBoxes)
    {
        ["hair"] = new(2, 5, "hair"),
        ["face"] = new(3, 5, "face"),
        ["skin"] = new(4, 5, "skin"),
    };

    private enum EquipPage { Equipment, Pet, Outfits, Android, DamageSkins }

    private EquipPage _page = EquipPage.Equipment;
    private readonly List<Slider> _petSliders = new();
    private int _petClickUid;
    private double _petClickMs;
    private int _petGearUid;
    private double _petGearMs;
    private int _petPotionUid; // the auto-potion box clicked last: 1 HP, 2 MP
    private double _petPotionMs;

    // Damage Skins page: the notice, the picked-up storage cell (delete) and
    // the double-click state. The picked-up cell is not the current skin; it
    // is held in the shared hand, like a worn piece.
    private string _dmgNotice = "";
    private int _dmgSelCell = -1;
    private int _dmgDeleteIndex = -1;
    private bool _dmgDeleteAsk;
    private double _dmgLastMs;

    public override void OnClosed()
    {
        ReleasePetSliders();
        _game.ClearWornHand();
        if (_game.HandPetUid != 0 || _game.HandGearUid != 0 || _game.HandPetPotion) _game.DropHand(); // a carried pet, equipment or auto-potion stays in its box: put it back
        _dmgNotice = "";
        _dmgSelCell = -1;
        _dmgDeleteIndex = -1;
        _dmgDeleteAsk = false;
        _petClickUid = 0;
        _petGearUid = 0;
        _petPotionUid = 0;
    }

    private void CloseEquipWindow()
    {
        OnClosed();
        Show = false;
    }

    private bool IsDeco => _page is EquipPage.Outfits or EquipPage.Android or EquipPage.DamageSkins;

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 366), _lay.Get("h", 444));

    // The totem window (T-20261211092222): closed by default, the VALUABLE button on the Equipment page opens and closes it. Persisted in GameSettings.PanelStates. It only shows on the Equipment page.
    private bool _totemOpen;
    internal bool TotemShown => _page == EquipPage.Equipment && _totemOpen;

    internal void ApplyTotemOpen(bool open)
    {
        _totemOpen = open;
        Dirty = true;
    }

    public void ToggleTotem()
    {
        _totemOpen = !_totemOpen;
        _game.SavePanelState(MushTownGame.StateEquipTotemOpen, _totemOpen);
        Pos = ClampPos(Pos); // opening may push the window right: the totem window must fit
        Dirty = true;
    }

    // The totem window hangs out on the left of the frame while it shows: the frame stops that far from the left edge, so the three cells stay on the screen.
    public override Point ClampPos(Point p)
    {
        var q = base.ClampPos(p);
        return TotemShown ? new Point(Math.Max(q.X, -_lay.Get("totemX", -198)), q.Y) : q;
    }
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 31));
    public override Point LayoutPos() => new(_lay.Get("x", 500), _lay.Get("y", 162));

    // The screenshot opens the decoration page directly.
    public void ShowOutfits() => SetPage(EquipPage.Outfits);
    public void ShowPet() => SetPage(EquipPage.Pet);
    internal void PosePetBagFull() { _dmgNotice = MushTownGame.CashBagFullText; Dirty = true; }
    public void ShowAndroid() => SetPage(EquipPage.Android);
    public void ShowDamageSkins() => SetPage(EquipPage.DamageSkins);

    public override void Build()
    {
        ReleasePetSliders();
        _petSliders.Clear();
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture(IsDeco ? "ui/deco_bg.png" : "ui/equip_bg.png",
            _lay.Get("bgX", 0), _lay.Get("bgY", 0)));
        root.Add(new Picture(PageArt(), _lay.Get("contentX", 12), _lay.Get("contentY", 61)));
        if ((_page is EquipPage.Equipment or EquipPage.Outfits) && _game.Chara != null)
        {
            var doll = new GameObject { NoHit = true };
            doll.Add(new Rect(new Rectangle(_lay.Get("dollX", 183), _lay.Get("dollY", 218), 1, 1)));
            doll.Add(new AvatarPreview(_game, "stand1", false, chara: () => _game.Chara));
            root.AddChild(doll);
        }
        if (_page == EquipPage.DamageSkins)
        {
            AddDamageSkins(root);
        }
        else
        {
            var slots = SlotsForPage();
            var occupied = slots.Select(s => s.Slot).ToHashSet();
            bool bottomLocked = BottomLocked();
            if (bottomLocked) occupied.Add("bottom");
            if (TotemShown) AddTotemWindow(root);
            AddSlotNames(root, occupied);
            AddWorn(root, slots);
            if (bottomLocked) AddLockedBottom(root);
        }
        if (IsDeco)
        {
            AddTab(root, _lay.Get("decoTab0X", 12), _lay.Get("decoTabW0", 113), "deco_tab", 0, EquipPage.Outfits);
            AddTab(root, _lay.Get("decoTab1X", 127), _lay.Get("decoTabW1", 114), "deco_tab", 1, EquipPage.Android);
            AddTab(root, _lay.Get("decoTab2X", 243), _lay.Get("decoTabW2", 113), "deco_tab", 2, EquipPage.DamageSkins);
        }
        else
        {
            AddTab(root, _lay.Get("equipTab0X", 11), _lay.Get("equipTabW", 171), "equip_tab", 0, EquipPage.Equipment);
            AddTab(root, _lay.Get("equipTab1X", 184), _lay.Get("equipTabW", 171), "equip_tab", 1, EquipPage.Pet);
        }
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));
        if (_page == EquipPage.Equipment)
            root.AddChild(ImageButton(
                new Rectangle(_lay.Get("switchX", 251), _lay.Get("switchY", 72),
                    _lay.Get("switchW", 89), _lay.Get("switchH", 22)),
                "ui/equip_deco", () => SetPage(EquipPage.Outfits)));
        else if (_page == EquipPage.Outfits)
            root.AddChild(ImageButton(
                new Rectangle(_lay.Get("switchX", 251), _lay.Get("switchY", 72),
                    _lay.Get("switchW", 89), _lay.Get("switchH", 22)),
                "ui/deco_equip", () => SetPage(EquipPage.Equipment)));
        root.AddChild(ImageButton(
            new Rectangle(_lay.Get("closeX", 343), _lay.Get("closeY", 12),
                _lay.Get("closeW", 11), _lay.Get("closeH", 11)),
            "ui/equip_close", CloseEquipWindow));
        // The SYMBOL button at the bottom right of the Equipment page opens the Arcane Equipment window (T-20261114000522):
        // the official way in (UIEquip.img/Equip/EquipTab/button:symbol, its origin -255,-414).
        if (_page == EquipPage.Equipment)
        {
            root.AddChild(ImageButton(
                new Rectangle(_lay.Get("symbolX", 255), _lay.Get("symbolY", 414),
                    _lay.Get("symbolW", 101), _lay.Get("symbolH", 23)),
                "ui/equip_symbol", _game.SwitchArcWindow, () => _game.ArcWindowShown)); // a plain switch, and the pressed art while the window is open
            // The totem button (UIEquip.img/Equip/EquipTab/button:totem, origin -98,-414; the art says VALUABLE): it shows its pressed art while the totem window is open.
            root.AddChild(ImageButton(
                new Rectangle(_lay.Get("totemBtnX", 98), _lay.Get("totemBtnY", 414),
                    _lay.Get("totemBtnW", 84), _lay.Get("totemBtnH", 23)),
                "ui/equip_totem_btn", ToggleTotem, () => _totemOpen));
        }
        if (NoJobButtons.TryGetValue(_page, out var names))
            foreach (string name in names)
            {
                Action onClick = name == "titleSkin" ? () => _game.ToggleWindow(HotkeyAction.Medals) : () => { };
                root.AddChild(ImageButton(
                    new Rectangle(_lay.Get(name + "X", 0), _lay.Get(name + "Y", 0), _lay.Get(name + "W", 0), _lay.Get(name + "H", 0)),
                    "ui/equip_btn_" + name,
                    onClick));
            }
        if (_page == EquipPage.Pet && _game.Chara != null)
        {
            AddPetLabels(root);
            AddPets(root);
            AddPetSkills(root);
            AddPetPotions(root);
            AddPetThresholds(root);
        }
        if (_dmgDeleteAsk) root.AddChild(DamageSkinDeleteAsk());
        else if (_dmgNotice != "") root.AddChild(DamageSkinNotice());
        Host.AddChild(root);
    }

    // The official buttons of each page that the window draws but gives no job (no preset, title, beauty salon, effect, pet pouch or pet cure): they change art
    // with the mouse and a click does nothing. Their boxes are <name>X/Y/W/H in layouts/panel-equip.json, their art ui/equip_btn_<name>_n/_h/_p. The three preset buttons also
    // have a checked art (_c) that is not drawn: no preset is ever the chosen one. presetSelected (UIEquip.img/Equip/EquipTab, 23x37, origin 11,18) is the ring a chosen preset
    // wears (20x21 opaque, centred on the button), not a state of the button, so it is not drawn either. The skill ring, the Dragon and Mechanic buttons, the Union Roid button
    // and symbolAni are not drawn (job only, or the same place as SYMBOL).
    private static readonly Dictionary<EquipPage, string[]> NoJobButtons = new()
    {
        [EquipPage.Equipment] = new[] { "titleSkin", "preset1", "preset2", "preset3", "presetApply" },
        [EquipPage.Pet] = new[] { "petPouch", "petCure" },
        [EquipPage.Outfits] = new[] { "coordiPreset", "beautySalon", "effectSetting" },
        [EquipPage.Android] = new[] { "androidShop" },
    };

    private static readonly string[] PetThresholdButtons = { "hpUp", "hpDown", "mpUp", "mpDown" };

    private void ReleasePetSliders()
    {
        foreach (var slider in _petSliders) slider.Release();
    }

    public override void DragPart(bool held, int gx, int gy)
    {
        foreach (var slider in _petSliders) slider.Drag(held, gx);
    }

    private void AddPetThresholds(GameObject root)
    {
        var chara = _game.Chara!;
        foreach (bool hp in new[] { true, false })
        {
            string prefix = hp ? "hp" : "mp";
            int Value() => hp ? chara.PetHpThreshold : chara.PetMpThreshold;
            void Set(int value)
            {
                if (hp) chara.PetHpThreshold = value;
                else chara.PetMpThreshold = value;
            }
            void Adjust(int amount)
            {
                int before = Value();
                Set(Math.Clamp(before + amount, 0, 100));
                if (before != Value()) _game.SaveEquipChange();
            }

            foreach (var (suffix, amount) in new[] { ("Up", 1), ("Down", -1) })
            {
                string name = prefix + suffix;
                root.AddChild(ImageButton(new Rectangle(_lay.Get(name + "X", 0), _lay.Get(name + "Y", 0),
                    _lay.Get(name + "W", 0), _lay.Get(name + "H", 0)), "ui/equip_btn_" + name, () => Adjust(amount)));
            }
            var number = new GameObject { NoHit = true };
            number.Add(new Rect(new Rectangle(_lay.Get(prefix + "ValueX", 0), _lay.Get("petValueY", 0),
                _lay.Get("petValueW", 0), _lay.Get("petValueH", 0))));
            number.Add(new Text { Value = () => Value().ToString(), Align = TextAlign.Center, Ink = new Color(45, 55, 57) });
            root.AddChild(number);

            int x = _lay.Get(prefix + "SliderX", 0), y = _lay.Get("petSliderY", 0);
            int w = _lay.Get("petSliderW", 0), h = _lay.Get("petSliderH", 0), knob = _lay.Get("petSliderKnob", 0);
            var line = new GameObject { NoHit = true };
            line.Add(new Rect(new Rectangle(x, y + (h - _lay.Get("petSliderLineH", 0)) / 2, w, _lay.Get("petSliderLineH", 0))));
            line.Add(new Round(_lay.Get("petSliderLineH", 0) / 2, new Color(128, 149, 133)));
            root.AddChild(line);
            var track = new GameObject();
            track.Add(new Rect(new Rectangle(x, y, w, h)));
            var slider = track.Add(new Slider(() => Value(), Set, _game.SaveEquipChange, knob));
            track.Add(new Button { Kind = ButtonKind.Click, OnClick = () => slider.Grab(Scene.LastClick.X) });
            _petSliders.Add(slider);
            root.AddChild(track);
        }
    }

    private void AddPets(GameObject root)
    {
        var chara = _game.Chara!;
        for (int i = 0; i < PetEquipment.Capacity; i++)
        {
            int slot = i;
            if (PetEquipment.At(chara, slot) is not { } piece || !_game.Items.TryGetValue(piece.ItemId, out var data)) continue;
            // A pet carried off the page keeps drawing its box: it is still in PetSlots, and the same box ends the carry (click)
            // or takes it back to CASH with the equipment it wears (double click).
            var cell = new GameObject();
            cell.Add(new Rect(PetSlotBox(slot)));
            cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => ClickPet(slot, piece.Uid) });
            cell.Add(new Grab(() => true)); // the grab hand over a pet, like every box that holds something
            cell.Add(new ItemTip(() => piece.ItemId));
            _game.LoadTexture(data.Image);
            cell.Add(new InvItem(() => data.Image));
            root.AddChild(cell);
            var name = new GameObject { NoHit = true };
            name.Add(new Rect(new Rectangle(_lay.Get("contentX", 12) + _lay.Get("petNameX", 17) + slot * _lay.Get("petSlotPitch", 108),
                _lay.Get("contentY", 61) + _lay.Get("petNameY", 104), _lay.Get("petNameW", 92), _lay.Get("petNameH", 17))));
            name.Add(new Text { Value = () => data.Name, Ink = Color.White, Align = TextAlign.Center });
            root.AddChild(name);
            // The equipment the pet wears sits in its own box beside it (UIEquip.img/Equip/PetTab/Slots/114). An empty box shows
            // only the official art, so the grab hand never answers where there is nothing to take off.
            if (piece.Gear is not { } gear || !_game.Items.TryGetValue(gear.ItemId, out var gearData)) continue;
            var gearCell = new GameObject();
            gearCell.Add(new Rect(PetGearBox(slot)));
            gearCell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => ClickPetGear(slot, gear.Uid) });
            gearCell.Add(new Grab(() => true));
            gearCell.Add(new ItemTip(() => gear.ItemId));
            _game.LoadTexture(gearData.Image);
            gearCell.Add(new InvItem(() => gearData.Image));
            root.AddChild(gearCell);
        }
    }

    private Rectangle PetSlotBox(int slot) => new(
        _lay.Get("contentX", 12) + _lay.Get("petSlotX", 19) + slot * _lay.Get("petSlotPitch", 108),
        _lay.Get("contentY", 61) + _lay.Get("petSlotY", 53),
        _lay.Get("petSlotSize", 42), _lay.Get("petSlotSize", 42));

    // The pet's equipment box: the right box of the same panel row (the WZ origin -77,-114 against the contents canvas at 12,61).
    private Rectangle PetGearBox(int slot) => new(
        _lay.Get("contentX", 12) + _lay.Get("petGearX", 65) + slot * _lay.Get("petSlotPitch", 108),
        _lay.Get("contentY", 61) + _lay.Get("petSlotY", 53),
        _lay.Get("petSlotSize", 42), _lay.Get("petSlotSize", 42));

    // The two PET SKILL boxes of a pet: auto HP potion (left) and expanded pickup range (right). Their art is 32x32 at +5,+5
    // in the 42x42 box (WZ PetTab/vector:skillIconRelPos = 5,5).
    private Rectangle PetSkillBox(int slot, bool autoHp) => new(
        _lay.Get("contentX", 12) + _lay.Get(autoHp ? "petSlotX" : "petGearX", autoHp ? 19 : 65) + slot * _lay.Get("petSlotPitch", 108),
        _lay.Get("contentY", 61) + _lay.Get("petSkillY", 139),
        _lay.Get("petSlotSize", 42), _lay.Get("petSlotSize", 42));

    // The empty boxes' official part names: PET, PET ACC, and two PET SKILL per pet. The two auto-potion boxes have HP / MP
    // baked into the canvas, so they get no label. A filled box hides only its own label; clearing it brings the label back.
    private void AddPetLabels(GameObject root)
    {
        var chara = _game.Chara!;
        for (int i = 0; i < PetEquipment.Capacity; i++)
        {
            var pet = PetEquipment.At(chara, i);
            if (pet == null) AddPetLabel(root, PetSlotBox(i), "ui/equip_petlabel_pet.png");
            if (pet?.Gear == null) AddPetLabel(root, PetGearBox(i), "ui/equip_petlabel_acc.png");
            if (pet == null || pet.PetSkillAutoHpHidden) AddPetLabel(root, PetSkillBox(i, true), "ui/equip_petlabel_skill.png");
            if (pet == null || pet.PetSkillLongRangeHidden) AddPetLabel(root, PetSkillBox(i, false), "ui/equip_petlabel_skill.png");
        }
    }

    private void AddPetLabel(GameObject root, Rectangle box, string art)
    {
        _game.LoadTexture(art);
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(box));
        o.Add(new Picture(art, 0, 0));
        root.AddChild(o);
    }

    // The two PET SKILL boxes of each pet: both fixed icons show by default, and a click hides or shows one again. The pet already has
    // both effects (auto HP potion and its pickup radius). Unverified: the official client may not show a pet's built-in
    // skills in these cells; this placement is the user's requested behavior, not an official restoration.
    // WZ has no node that says whether the official client shows a pet's built-in skills in these cells.
    private void AddPetSkills(GameObject root)
    {
        var chara = _game.Chara!;
        for (int i = 0; i < PetEquipment.Capacity; i++)
        {
            if (PetEquipment.At(chara, i) is not { } pet) continue;
            foreach (bool autoHp in new[] { true, false })
            {
                int slot = i;
                bool hp = autoHp;
                bool on = !(autoHp ? pet.PetSkillAutoHpHidden : pet.PetSkillLongRangeHidden);
                if (on)
                {
                    var icon = new GameObject { NoHit = true };
                    icon.Add(new Rect(PetSkillBox(slot, hp)));
                    icon.Add(new Picture(autoHp ? "ui/equip_petskill_autohp.png" : "ui/equip_petskill_longrange.png", 5, 5));
                    root.AddChild(icon);
                }
                var cell = new GameObject();
                cell.Add(new Rect(PetSkillBox(slot, hp)));
                cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => ClickPetSkill(slot, hp) });
                root.AddChild(cell);
            }
        }
    }

    private void ClickPetSkill(int slot, bool autoHp)
    {
        if (_game.PetHandBusy) return;
        if (_game.Chara is not { } chara || PetEquipment.At(chara, slot) is not { } pet) return;
        if (autoHp) pet.PetSkillAutoHpHidden = !pet.PetSkillAutoHpHidden;
        else pet.PetSkillLongRangeHidden = !pet.PetSkillLongRangeHidden;
        _game.SaveEquipChange();
        Dirty = true;
    }

    // The pet whose equipment box holds a point (null: none), for a pet equipment piece dropped on it.
    internal int? PetGearSlotAt(int gx, int gy)
    {
        if (_page != EquipPage.Pet || _game.Chara is not { } chara) return null;
        for (int i = 0; i < PetEquipment.Capacity; i++)
            if (PetEquipment.At(chara, i) != null && OnScreen(PetGearBox(i)).Contains(gx, gy)) return i;
        return null;
    }

    // The empty pet box under a point (null: none), for a pet dropped from the CASH bag. A box that holds a pet refuses.
    internal int? PetSlotAt(int gx, int gy)
    {
        if (_page != EquipPage.Pet || _game.Chara is not { } chara) return null;
        for (int i = 0; i < PetEquipment.Capacity; i++)
            if (PetEquipment.At(chara, i) == null && OnScreen(PetSlotBox(i)).Contains(gx, gy)) return i;
        return null;
    }

    // The two auto-potion boxes (UIEquip.img/Equip/PetTab/Slots 200 HP and 201 MP, titled "Pet Auto-Potion"): one
    // registration per pool for all three pets. A USE potion dropped on one (HudInventory) registers there; a click picks
    // the registered potion up, a second click puts it back, and a double click or a drop outside the box clears it. The
    // bottles always stay in the bag.
    private void AddPetPotions(GameObject root)
    {
        var chara = _game.Chara!;
        foreach (bool hp in new[] { true, false })
        {
            int id = PetPotion.Of(chara, hp);
            if (id == 0 || !_game.Items.TryGetValue(id, out var data)) continue;
            var box = new GameObject();
            box.Add(new Rect(PetPotionBox(hp)));
            box.Add(new Button { Kind = ButtonKind.Click, OnClick = () => ClickPetPotion(hp) });
            box.Add(new Grab(() => true)); // the grab hand over a registered potion, like every box that holds something
            box.Add(new ItemTip(() => PetPotion.Of(_game.Chara!, hp)));
            _game.LoadTexture(data.Image);
            box.Add(new InvItem(() => data.Image));
            box.Add(new CellTimer(() => data.Image, () => _game.PotionTimer(data.ItemId))); // the pets' drinks wait for the potion cooldown too
            root.AddChild(box);
        }
    }

    // The box of one auto-potion (the two boxes above the threshold numbers): the canvas offsets below plus contentX/contentY,
    // like the pet and equipment boxes above; the WZ origins are -236,-306 and -295,-306.
    private Rectangle PetPotionBox(bool hp) => new(
        _lay.Get("contentX", 12) + _lay.Get(hp ? "petHpPotionX" : "petMpPotionX", 224),
        _lay.Get("contentY", 61) + _lay.Get("petPotionY", 245),
        _lay.Get("petPotionSize", 42), _lay.Get("petPotionSize", 42));

    // The auto-potion box under a point: true = HP, false = MP, null = neither.
    internal bool? PetPotionAt(int gx, int gy)
    {
        if (_page != EquipPage.Pet || !Show) return null;
        if (OnScreen(PetPotionBox(true)).Contains(gx, gy)) return true;
        if (OnScreen(PetPotionBox(false)).Contains(gx, gy)) return false;
        return null;
    }

    // A click on an auto-potion box: the first click takes the registered potion into the hand (the box keeps it), a later
    // click puts it back, and a double click inside the window clears that registration. The bottles stay in the bag.
    private void ClickPetPotion(bool hp)
    {
        if (_game.HandPetPotion)
        {
            if (_game.HandPetPotionHp != hp) return;
            bool toBag = SecondClick(hp ? 1 : 2, ref _petPotionUid, ref _petPotionMs);
            _game.DropHand();
            if (!toBag) return; // put back: the registration stays
            PetPotion.Clear(_game.Chara!, hp);
            _game.SaveEquipChange();
            Dirty = true;
            return;
        }
        if (_game.PetHandBusy) { _petPotionUid = 0; return; }
        _game.PickPetPotion(hp);
        _petPotionUid = hp ? 1 : 2;
        _petPotionMs = _game.TimeMs;
    }

    internal void BeforePetClick(int gx, int gy)
    {
        if (_page != EquipPage.Pet || !Show || _game.Chara is not { } chara
            || MushTownGame.RootOf(Scene.TopAt(gx, gy)) != Host)
        {
            _petClickUid = 0;
            _petGearUid = 0;
            _petPotionUid = 0;
            return;
        }
        if (_petClickUid != 0 && !Enumerable.Range(0, PetEquipment.Capacity).Any(i => PetEquipment.At(chara, i)?.Uid == _petClickUid
            && OnScreen(PetSlotBox(i)).Contains(gx, gy))) _petClickUid = 0;
        if (_petGearUid != 0 && !Enumerable.Range(0, PetEquipment.Capacity).Any(i => PetEquipment.GearAt(chara, i)?.Uid == _petGearUid
            && OnScreen(PetGearBox(i)).Contains(gx, gy))) _petGearUid = 0;
        if (_petPotionUid != 0 && PetPotionAt(gx, gy) != (_petPotionUid == 1)) _petPotionUid = 0;
    }

    // A click on an equipped pet: the first click takes it into the hand (its box keeps it until it lands in a CASH cell), a
    // second click puts it back, and a double click sends it to the CASH bag with the equipment it wears.
    private void ClickPet(int slot, int uid)
    {
        if (_game.HandPetUid == uid) // this pet is in hand: the click ends the carry
        {
            bool toBag = SecondClick(uid, ref _petClickUid, ref _petClickMs);
            _game.DropHand();
            if (!toBag) return; // put back
            if (!PetEquipment.TakeOff(_game.Chara!, slot)) _dmgNotice = MushTownGame.CashBagFullText;
            else _game.SaveEquipChange();
            Dirty = true;
            return;
        }
        if (_game.PetHandBusy) { _petClickUid = 0; return; } // the hand carries something else: the click is not ours
        _game.PickPet(slot);
        _petClickUid = uid;
        _petClickMs = _game.TimeMs;
        Dirty = true;
    }

    // A click on a pet's equipment: the first click takes it into the hand (its box keeps it until it lands in a CASH cell), a
    // second click puts it back, and a double click takes it off to the first free CASH cell.
    private void ClickPetGear(int slot, int uid)
    {
        if (_game.HandGearUid == uid) // this piece is in hand: the click ends the carry
        {
            bool toBag = SecondClick(uid, ref _petGearUid, ref _petGearMs);
            _game.DropHand();
            if (!toBag) return; // put back
            if (!PetEquipment.TakeOffGear(_game.Chara!, slot)) _dmgNotice = MushTownGame.CashBagFullText;
            else _game.SaveEquipChange();
            Dirty = true;
            return;
        }
        if (_game.PetHandBusy) { _petGearUid = 0; return; } // the hand carries something else: the click is not ours
        _game.PickPetGear(slot);
        _petGearUid = uid;
        _petGearMs = _game.TimeMs;
        Dirty = true;
    }

    // The second click on the same box inside the double-click window: true, and the remembered box is cleared (the next click
    // starts over). A first click only remembers the box and its time.
    private bool SecondClick(int uid, ref int lastUid, ref double lastMs)
    {
        if (lastUid == uid && _game.TimeMs - lastMs <= CarryHand.DoubleMs)
        {
            lastUid = 0;
            return true;
        }
        lastUid = uid;
        lastMs = _game.TimeMs;
        return false;
    }

    private string PageArt() => _page switch
    {
        EquipPage.Equipment => "ui/equip_panel.png",
        EquipPage.Pet => "ui/equip_pet.png",
        EquipPage.Outfits => "ui/deco_panel.png",
        EquipPage.Android => "ui/deco_android.png",
        _ => "ui/deco_damage.png",
    };

    // One tab: the selected art while its page is open, the normal art otherwise.
    private void AddTab(GameObject root, int x, int w, string stem, int index, EquipPage page)
    {
        int y = _lay.Get("tabY", 31);
        int h = _lay.Get("tabH", 22);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => SetPage(page) });
        o.Add(new Picture($"ui/{stem}_{(_page == page ? "s" : "n")}{index}.png", 0, 0));
        root.AddChild(o);
    }

    // The totem window (T-20261208121122): its own box on the left of the window, drawn while the totem window is open (TotemShown). The canvas carries the title and
    // the three empty cells; the boxes are drawn and hit by SlotBox like the grid ones.
    private void AddTotemWindow(GameObject root)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("totemX", -198), _lay.Get("totemY", -8), _lay.Get("totemW", 198), _lay.Get("totemH", 127))));
        o.Add(new Picture("ui/equip_totem.png", 0, 0));
        root.AddChild(o);
    }

    // Every empty box carries its part name; worn items draw over them.
    private void AddSlotNames(GameObject root, HashSet<string> occupied)
    {
        if (_page is not (EquipPage.Equipment or EquipPage.Outfits)) return;
        if (TotemShown)
            foreach (string box in EquipSlots.TotemBoxes)
            {
                if (occupied.Contains(box)) continue;
                _game.LoadTexture($"ui/equip_slot_{box}.png");
                var t = new GameObject { NoHit = true };
                t.Add(new Rect(SlotBox(box)));
                t.Add(new Picture($"ui/equip_slot_{box}.png", 0, 0));
                root.AddChild(t);
            }
        foreach (var (slot, cell) in (IsDeco ? DecoBoxes : EquipBoxes))
        {
            if (occupied.Contains(slot)) continue;
            _game.LoadTexture($"ui/equip_slot_{cell.Art}.png");
            var o = new GameObject { NoHit = true };
            o.Add(new Rect(SlotBox(cell)));
            o.Add(new Picture($"ui/equip_slot_{cell.Art}.png", 0, 0));
            root.AddChild(o);
        }
    }

    // The items of the open page. Pet / Android show no items; Damage Skins
    // maps each saved skin to its coupon (the coupon carries the icon).
    private List<(string Slot, int Id)> SlotsForPage()
    {
        if (_page == EquipPage.DamageSkins) return DamageSkinSlots();
        if (_page is not (EquipPage.Equipment or EquipPage.Outfits)) return new();
        if (_game.Chara is not { } chara) return new();
        if (IsDeco) return EquipSlots.Cash(chara, _game.Items);
        return EquipSlots.Worn(chara, _game.Items).Where(s => TotemShown || EquipSlots.TotemNumber(s.Slot) == 0).ToList(); // a closed totem window draws no totem
    }

    private List<(string Slot, int Id)> DamageSkinSlots()
    {
        var list = new List<(string Slot, int Id)>();
        if (_game.Chara?.DamageSkins is not { } skins) return list;
        for (int i = 0; i < skins.Count && i < Progression.DamageSkinSlots; i++)
            if (CouponForSkin(skins[i]) is { } coupon)
                list.Add(($"dmg{i}", coupon.ItemId));
        return list;
    }

    private bool BottomLocked()
    {
        if (_page is not (EquipPage.Equipment or EquipPage.Outfits)) return false;
        if (_game.Chara is not { } chara) return false;
        return EquipSlots.BottomLocked(IsDeco ? chara.CashWorn : chara.WornIds(), _game.Items);
    }

    // An overall shows Top and paints Bottom red with a lock: no pants can go
    // under it.
    private void AddLockedBottom(GameObject root)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(SlotBox("bottom")));
        o.Add(new Picture("ui/equip_disabled.png", 0, 0) { Tint = new Color(255, 120, 120) });
        root.AddChild(o);
    }

    // The worn items: the Equipment page shows the gear, the Outfits page the
    // cash items. Pet / Android stay empty.
    private void AddWorn(GameObject root, List<(string Slot, int Id)> slots)
    {
        var items = _game.Items;
        foreach (var (slot, id) in slots)
        {
            var box = SlotBox(slot);
            var data = items[id];
            var o = new GameObject();
            o.Add(new Rect(box));
            o.Add(new Button { OnClick = () => ClickWorn(slot, id) });
            o.Add(new Grab(() => true));
            o.Add(new ItemTip(() => id, IsDeco ? null : () => EquipSlots.WornPieces(_game.Chara!, _game.Items).FirstOrDefault(x => x.Slot == slot).Piece)); // the worn piece in this box
            int cosmetic = _game.CouponBust(id);
            if (cosmetic != 0)
                o.Add(new LookBust(() => cosmetic, (gfx, rect, c) => _game.DrawLookBust(gfx, rect, c)));
            else
            {
                _game.LoadTexture(data.Image);
                o.Add(new InvItem(() => data.Image));
            }
            root.AddChild(o);
        }
    }

    // A click on a worn item picks it up. Dropping it on the bag takes it off; so does a second click on the same box inside the
    // double-click window (TakeOffByDoubleClick, the same window and the same take-off the bag drop uses).
    private void ClickWorn(string slot, int id)
    {
        int uid = IsDeco ? 0 : EquipSlots.WornPieces(_game.Chara!, _game.Items).First(x => x.Slot == slot).Piece.Uid; // the piece in this box
        if (_game.PickUpWorn(id, IsDeco, uid)) _game.PlaySfx("click"); // a refused pick-up (the hand holds something else) stays silent
        _wornPickSlot = slot;
        _wornPickMs = _game.TimeMs;
    }

    private string _wornPickSlot = "";
    private double _wornPickMs;

    // The click that follows a worn pick-up: on the same box of this (front) window inside the double-click window it takes the piece off to the bag.
    // A full bag refuses (the piece stays worn) and the click still puts the piece back in the box.
    internal bool TakeOffByDoubleClick(int gx, int gy)
    {
        if (_page == EquipPage.DamageSkins || !_game.WornHeld || SlotAt(gx, gy) != _wornPickSlot
            || _game.TimeMs - _wornPickMs > CarryHand.DoubleMs
            || MushTownGame.RootOf(Scene.TopAt(gx, gy)) != Host) return false;
        _wornPickSlot = "";
        if (!_game.TakeOffWorn() && _game.WornBagFull()) _dmgNotice = MushTownGame.BagFullText;
        _game.ClearWornHand();
        return true;
    }

    // The Damage Skins page: the current skin at the top, then the 7x5
    // storage grid. Empty cells and saved ids without exported art use the
    // official disabled cover.
    private void AddDamageSkins(GameObject root)
    {
        var chara = _game.Chara;
        var skins = chara?.DamageSkins;
        int current = chara?.DamageSkin ?? 0;
        var saved = SlotsForPage().ToDictionary(s => s.Slot, s => s.Id);
        int picked = PickedCell;

        var currentCoupon = CouponForSkin(current);
        if (currentCoupon != null)
        {
            _game.LoadTexture(currentCoupon.Image);
            int size = _lay.Get("dmgCurrentIconSize", 48);
            var icon = new GameObject { NoHit = true };
            icon.Add(new Rect(new Rectangle(
                _lay.Get("contentX", 12) + _lay.Get("dmgCurrentIconX", 17),
                _lay.Get("contentY", 61) + _lay.Get("dmgCurrentIconY", 18), size, size)));
            icon.Add(new InvItem(() => currentCoupon.Image));
            root.AddChild(icon);
        }
        var name = new GameObject { NoHit = true };
        name.Add(new Rect(new Rectangle(
            _lay.Get("contentX", 12) + _lay.Get("dmgNameX", 74),
            _lay.Get("contentY", 61) + _lay.Get("dmgNameY", 45),
            _lay.Get("dmgNameW", 251), _lay.Get("dmgNameH", 26))));
        name.Add(new Text { Value = () => DamageSkinName(), Ink = Color.White, Align = TextAlign.Center });
        root.AddChild(name);

        for (int i = 0; i < Progression.DamageSkinSlots; i++)
        {
            int index = i;
            var cell = new GameObject();
            cell.Add(new Rect(DamageSlotBox(index)));
            int skin = skins != null && index < skins.Count ? skins[index] : 0;
            if (skin != 0 && saved.TryGetValue($"dmg{index}", out int couponId))
            {
                // One highlight at a time: while a storage cell is in hand,
                // the cyan tile marks it instead of the current skin.
                if ((skin == current && picked < 0) || index == picked)
                    cell.Add(new Picture("ui/deco_dmg_activated.png", 0, 0));
                var data = _game.Items[couponId];
                _game.LoadTexture(data.Image);
                cell.Add(new Picture(data.Image, _lay.Get("dmgIconX", 5), _lay.Get("dmgIconY", 6)));
                cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => PickUpDamageSkin(index, couponId) });
                cell.Add(new Grab(() => true));
                cell.Add(new ItemTip(() => couponId));
            }
            else
            {
                cell.Add(new Picture("ui/deco_dmg_disabled.png", 0, 0));
            }
            root.AddChild(cell);
        }

        AddCountText(root, _lay.Get("dmgCountX", 69), AlignRight: true,
            () => Math.Min(skins?.Count ?? 0, Progression.DamageSkinSlots).ToString());
        AddCountText(root, _lay.Get("dmgCount2X", 84), AlignRight: false,
            () => Progression.DamageSkinSlots.ToString());

        bool canRegist = chara is { DamageSkin: not 0 } &&
            (chara.DamageSkins?.Count ?? 0) < Progression.DamageSkinSlots;
        AddDamageSkinButton(root, "deco_dmg_regist", _lay.Get("dmgRegistX", 272),
            _lay.Get("dmgRegistY", 18), _lay.Get("dmgRegistW", 54), _lay.Get("dmgRegistH", 22),
            canRegist ? RegistDamageSkin : null);
        AddDamageSkinButton(root, "deco_dmg_gather", _lay.Get("dmgGatherX", 242),
            _lay.Get("dmgGatherY", 318), _lay.Get("dmgGatherW", 92), _lay.Get("dmgGatherH", 22),
            null);
        AddDamageSkinButton(root, "deco_dmg_faq", _lay.Get("dmgFaqX", -1),
            _lay.Get("dmgFaqY", 353), _lay.Get("dmgFaqW", 37), _lay.Get("dmgFaqH", 23),
            null);
    }

    private Rectangle DamageSlotBox(int index)
    {
        int pitch = _lay.Get("dmgSlotPitch", 46);
        int cols = _lay.Get("dmgSlotCols", 7);
        int size = _lay.Get("dmgSlotSize", 42);
        return new Rectangle(
            _lay.Get("contentX", 12) + _lay.Get("dmgSlotStartX", 10) + index % cols * pitch,
            _lay.Get("contentY", 61) + _lay.Get("dmgSlotStartY", 83) + index / cols * pitch,
            size, size);
    }

    private void AddCountText(GameObject root, int x, bool AlignRight, Func<string> value)
    {
        int w = _lay.Get("dmgCountW", 30);
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(_lay.Get("contentX", 12) + x - (AlignRight ? w : 0),
            _lay.Get("contentY", 61) + _lay.Get("dmgCountY", 321), w, _lay.Get("dmgCountH", 19))));
        o.Add(new Text
        {
            Value = value,
            Ink = Color.White,
            Align = AlignRight ? TextAlign.Right : TextAlign.Left,
        });
        root.AddChild(o);
    }

    // A Damage Skins button: the real button when it has an action, the
    // official disabled art when it does not (Consolidate and ? are not built).
    private void AddDamageSkinButton(GameObject root, string stem, int x, int y, int w, int h,
        Action? onClick)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("contentX", 12) + x, _lay.Get("contentY", 61) + y, w, h)));
        if (onClick != null)
        {
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = onClick });
            o.Add(new Image("ui/" + stem));
        }
        else
        {
            o.Add(new Picture($"ui/{stem}_d.png", 0, 0));
        }
        root.AddChild(o);
    }

    private ItemData? CouponForSkin(int skin) =>
        skin == 0 ? null : _game.Items.Values.FirstOrDefault(d => d.DamageSkin == skin);

    private string DamageSkinName()
    {
        int skin = _game.Chara?.DamageSkin ?? 0;
        if (skin == 0) return "Basic Damage Skin";
        return CouponForSkin(skin)?.Name ?? "";
    }

    private void RegistDamageSkin()
    {
        if (_game.Chara is not { } chara) return;
        if (!Progression.SaveCurrentDamageSkin(chara)) return;
        _game.SaveEquipChange();
        Dirty = true;
    }

    // A click picks the skin up (grab cursor, its icon in hand). The hand
    // swallows the next click (HudBar): DropDamageSkin decides what it does.
    private void PickUpDamageSkin(int index, int couponId)
    {
        _dmgSelCell = index;
        _dmgLastMs = _game.TimeMs;
        _game.PickUpSkin(couponId);
        Dirty = true;
    }

    // The cell in hand, or -1 (the hand may have been cleared elsewhere).
    private int PickedCell => _game.WornHeld || _dmgDeleteAsk ? _dmgSelCell : -1;

    // The click that follows a pick-up: outside the window asks to delete the
    // skin, a second click on the same cell inside the double-click window
    // switches to it, anything else puts it back.
    internal bool DropDamageSkin(int gx, int gy)
    {
        if (_page != EquipPage.DamageSkins || !_game.WornHeld || _dmgSelCell < 0) return false;
        int index = _dmgSelCell;
        _game.ClearWornHand();
        if (!ScreenBox().Contains(gx, gy))
        {
            _dmgDeleteIndex = index;
            _dmgDeleteAsk = true;
            _dmgNotice = "";
        }
        else if (SlotAt(gx, gy) == $"dmg{index}" && _game.TimeMs - _dmgLastMs <= CarryHand.DoubleMs)
        {
            _dmgSelCell = -1;
            SwitchDamageSkin(index);
        }
        else
        {
            _dmgSelCell = -1;
        }
        Dirty = true;
        return true;
    }

    private void SwitchDamageSkin(int index)
    {
        var chara = _game.Chara;
        if (chara?.DamageSkins == null || index >= chara.DamageSkins.Count) return;
        int skin = chara.DamageSkins[index];
        if (skin == chara.DamageSkin) return;
        if (chara.Mesos < Progression.DamageSkinChangeFee)
        {
            _dmgNotice = $"Not enough mesos.\nYou need {Progression.DamageSkinChangeFee:#,##0} mesos.";
            Dirty = true;
            return;
        }
        if (!Progression.SwitchDamageSkin(chara, skin))
        {
            _dmgNotice = "Your damage skin storage is full.";
            Dirty = true;
            return;
        }
        _game.SaveEquipChange();
        Dirty = true;
    }

    private GameObject DamageSkinNotice()
    {
        int w = _lay.Get("noticeW", 318), h = _lay.Get("noticeH", 160);
        var box = new Rectangle(_lay.Get("noticeX", 24), _lay.Get("noticeY", 142), w, h);
        var popup = SysPopUi.BuildOk(box, _game.Ui.Wrap(_dmgNotice, _lay.Get("noticeTextW", 286)),
            () => { _dmgNotice = ""; Dirty = true; },
            _lay.Get("noticeTextY", 34), _lay.Get("noticeLineStep", 17), _lay.Get("noticeTextPad", 32),
            _lay.Get("noticeOkY", 115), _lay.Get("noticeFontPx", 12), _lay);
        return ModalPopup(popup);
    }

    // The original asks before deleting a stored skin; the selected cell stays
    // highlighted behind this modal.
    private GameObject DamageSkinDeleteAsk()
    {
        int w = _lay.Get("noticeW", 318), h = _lay.Get("noticeH", 160);
        var box = new Rectangle(_lay.Get("noticeX", 24), _lay.Get("noticeY", 142), w, h);
        var lines = _game.Ui.Wrap("Delete this saved damage skin?\nContinue?", _lay.Get("noticeTextW", 286));
        var popup = SysPopUi.Build(box, lines, ConfirmDamageSkinDelete, CancelDamageSkinDelete, _lay,
            _lay.Get("noticeTextY", 34));
        return ModalPopup(popup);
    }

    private void ConfirmDamageSkinDelete()
    {
        var chara = _game.Chara;
        if (chara == null || !Progression.DeleteDamageSkin(chara, _dmgDeleteIndex))
        {
            CancelDamageSkinDelete();
            return;
        }
        _game.SaveEquipChange();
        _dmgDeleteAsk = false;
        _dmgDeleteIndex = -1;
        _dmgSelCell = -1;
        Dirty = true;
    }

    private void CancelDamageSkinDelete()
    {
        _dmgDeleteAsk = false;
        _dmgDeleteIndex = -1;
        _dmgSelCell = -1;
        Dirty = true;
    }

    // The shot entries pose the delete selection and its question; production
    // selection always starts from a click.
    internal void SelectDamageSkinForShot(int index)
    {
        _dmgSelCell = index;
        _game.PickUpSkin(DamageSkinSlots().First(s => s.Slot == $"dmg{index}").Id);
        Dirty = true;
    }

    internal void AskDeleteDamageSkinForShot(int index)
    {
        _dmgSelCell = index;
        _dmgDeleteIndex = index;
        _dmgDeleteAsk = true;
        _dmgNotice = "";
        Dirty = true;
    }

    // Esc closes the delete question or the notice before it closes the window.
    internal bool EscNotice()
    {
        if (_dmgDeleteAsk)
        {
            CancelDamageSkinDelete();
            return true;
        }
        if (_dmgNotice == "") return false;
        _dmgNotice = "";
        Dirty = true;
        return true;
    }

    // The box under a point, or null. The drop uses it to decide whether the
    // item belongs in that slot.
    internal string? SlotAt(int gx, int gy)
    {
        if (_page == EquipPage.DamageSkins)
        {
            for (int i = 0; i < Progression.DamageSkinSlots; i++)
                if (OnScreen(DamageSlotBox(i)).Contains(gx, gy)) return $"dmg{i}";
            return null;
        }
        if (_page is not (EquipPage.Equipment or EquipPage.Outfits)) return null;
        foreach (var (slot, cell) in IsDeco ? DecoBoxes : EquipBoxes)
            if (OnScreen(SlotBox(cell)).Contains(gx, gy)) return slot;
        if (TotemShown)
            foreach (string box in EquipSlots.TotemBoxes)
                if (OnScreen(SlotBox(box)).Contains(gx, gy)) return box;
        return null;
    }

    // A worn multi-slot piece (ring, pendant, totem) in hand dropped on another box of the same group moves there; the piece that sits there takes its old box. A drop on its own box, another group, or anywhere else, is not this: false.
    internal bool DropTotem(int gx, int gy)
    {
        if (!EquipmentPage || !_game.WornHeld || _game.Chara is not { } chara
            || SlotAt(gx, gy) is not { } box || MushTownGame.RootOf(Scene.TopAt(gx, gy)) != Host) return false;
        if (EquipSlots.MultiBoxInfo(box).Slot == "To" && !TotemShown) return false;
        if (!Progression.MoveSlotPiece(chara, _game.WornHeldUid, box, _game.Items)) return false;
        _game.ClearWornHand();
        _game.GearChanged();
        return true;
    }

    internal bool EquipmentPage => _page == EquipPage.Equipment;
    internal bool CashPage => IsDeco;

    internal Rectangle SlotBoxScreen(string slot)
    {
        var b = SlotBox(slot);
        return new Rectangle(Pos.X + b.X, Pos.Y + b.Y, b.Width, b.Height);
    }

    // The box of one window slot: the page's table names its grid cell.
    private Rectangle SlotBox(string slot) =>
        EquipSlots.TotemNumber(slot) is > 0 and var totem ? TotemBox(totem) : SlotBox((IsDeco ? DecoBoxes : EquipBoxes)[slot]);

    // The box of totem 1 to 3: in the totem window, so it hangs left of the window (a negative x).
    private Rectangle TotemBox(int number)
    {
        int size = _lay.Get("slotSize", 42);
        return new Rectangle(_lay.Get("totemX", -198) + _lay.Get("totemSlotX", 33) + (number - 1) * _lay.Get("totemSlotPitch", 45),
            _lay.Get("totemY", -8) + _lay.Get("totemSlotY", 46), size, size);
    }

    private Rectangle SlotBox(SlotCell cell)
    {
        int size = _lay.Get("slotSize", 42);
        return new Rectangle(_lay.Get("slotX", 27) + cell.Col * _lay.Get("slotPitchX", 45),
            _lay.Get("slotY", 100) + cell.Row * _lay.Get("slotPitchY", 45), size, size);
    }

    private void SetPage(EquipPage page)
    {
        if (_page == page) return;
        ReleasePetSliders();
        _game.ClearWornHand();
        if (_game.HandPetUid != 0 || _game.HandGearUid != 0 || _game.HandPetPotion) _game.DropHand(); // a carried pet, equipment or auto-potion stays in its box: put it back
        _petClickUid = 0;
        _petGearUid = 0;
        _petPotionUid = 0;
        _dmgLastMs = -CarryHand.DoubleMs * 2; // a skin cell clicked just before the change is not half of a double click
        _page = page;
        Pos = ClampPos(Pos); // back on the Equipment page the totem window must fit
        _dmgSelCell = -1;
        _dmgDeleteIndex = -1;
        _dmgDeleteAsk = false;
        Dirty = true; // the frame, tabs and canvas change together
    }

    private void LoadArt()
    {
        foreach (string f in new[]
        {
            "equip_bg.png", "deco_bg.png", "equip_totem.png", "equip_panel.png", "equip_pet.png",
            "equip_petlabel_pet.png", "equip_petlabel_acc.png", "equip_petlabel_skill.png",
            "equip_petskill_autohp.png", "equip_petskill_longrange.png",
            "deco_panel.png", "deco_android.png", "deco_damage.png",
            "equip_deco_n.png", "equip_deco_h.png", "equip_deco_p.png", "deco_equip_n.png", "deco_equip_h.png", "deco_equip_p.png",
            "equip_close_n.png", "equip_close_h.png", "equip_close_p.png", "equip_disabled.png",
            "equip_totem_btn_n.png", "equip_totem_btn_h.png", "equip_totem_btn_p.png",
            "equip_symbol_n.png", "equip_symbol_h.png", "equip_symbol_p.png",
            "deco_dmg_activated.png", "deco_dmg_disabled.png",
            "deco_dmg_regist_n.png", "deco_dmg_regist_h.png", "deco_dmg_regist_p.png",
            "deco_dmg_regist_d.png", "deco_dmg_gather_d.png", "deco_dmg_faq_d.png",
            "wm_pop_top.png", "wm_pop_mid.png", "wm_pop_bottom.png",
            "wm_pop_yes_n.png", "wm_pop_yes_h.png", "wm_pop_yes_p.png",
            "wm_pop_no_n.png", "wm_pop_no_h.png", "wm_pop_no_p.png",
        })
            _game.LoadTexture("ui/" + f);
        foreach (string name in NoJobButtons.Values.SelectMany(n => n).Concat(PetThresholdButtons))
            foreach (string s in new[] { "n", "h", "p" })
                _game.LoadTexture($"ui/equip_btn_{name}_{s}.png");
        for (int t = 0; t < 2; t++)
            foreach (string s in new[] { "n", "s" })
                _game.LoadTexture($"ui/equip_tab_{s}{t}.png");
        for (int t = 0; t < 3; t++)
            foreach (string s in new[] { "n", "s" })
                _game.LoadTexture($"ui/deco_tab_{s}{t}.png");
    }
}

public partial class MushTownGame
{
    internal bool PetHandBusy => HandFull;

    // The pet the hand carries off the Pet page (0 = none).
    internal int HandPetUid => _hand.PetUid;

    // The pet equipment the hand carries off the Pet page (0 = none).
    internal int HandGearUid => _hand.PetGearUid;

    // A registered auto-potion carried off its box (its box keeps the registration).
    internal bool HandPetPotion => _hand.PetPotionBox != 0;

    internal bool HandPetPotionHp => _hand.PetPotionBox == 1;

    // Takes a registered auto-potion into the hand: its box and the bag bottles stay untouched.
    internal void PickPetPotion(bool hp)
    {
        if (Chara is not { } chara) return;
        int id = PetPotion.Of(chara, hp);
        if (id != 0) _hand.CarryPotion(hp, id);
    }

    // Clears one auto-potion registration (a carried potion dropped outside its box): the bottles stay in the bag.
    internal void ClearPetPotion(bool hp)
    {
        if (Chara is not { } chara) return;
        PetPotion.Clear(chara, hp);
        _hand.Return();
        if (WindowFor(HotkeyAction.Equip) is { } window) window.Dirty = true;
        SaveChara();
    }

    // Takes an equipped pet into the hand: its box keeps it until it lands in a CASH cell.
    internal void PickPet(int slot)
    {
        if (Chara is not { } chara || PetEquipment.At(chara, slot) is not { } pet) return;
        _hand.CarryPet(pet.ItemId, pet.Uid);
    }

    // Takes the equipment a pet wears into the hand: its box keeps it until it lands in a CASH cell.
    internal void PickPetGear(int slot)
    {
        if (Chara is not { } chara || PetEquipment.GearAt(chara, slot) is not { } gear) return;
        _hand.CarryGear(gear.ItemId, gear.Uid);
    }

    internal void DropHand() => _hand.Return();

    // The worn set is carried through the shared hand (HandOrigin.Worn): a worn piece, a worn cash item or a damage skin.
    internal bool WornHeld => _hand.IsWorn;
    internal int WornHeldUid => _hand.WornUid;

    // A worn item can be picked up while neither hand holds anything. Any
    // later click is a drop or puts the piece back (HudBar handles that
    // before a button can run).
    internal bool PickUpWorn(int id, bool cash, int uid = 0)
    {
        if (!_hand.Empty || Holding) return false;
        _hand.CarryWorn(cash ? "worndec" : "worn", id, uid);
        return true;
    }

    // A damage skin coupon of the Damage Skins page: not a worn piece, its own kind in the hand.
    internal void PickUpSkin(int couponId)
    {
        if (!_hand.Empty || Holding) return;
        _hand.CarryWorn("skin", couponId);
    }

    internal void ClearWornHand()
    {
        // ClearHeld runs on every click that hit nothing else: only an actual drop
        // may rebuild the window, or a click on the delete popup would replace
        // the popup it just grabbed and the drag would end at once.
        if (!WornHeld) return;
        _hand.Return();
        if (WindowFor(HotkeyAction.Equip) is { } window) window.Dirty = true; // a picked-up skin cell loses its highlight
    }

    // The Damage Skins page changed a saved value: write it to the save file.
    internal void SaveEquipChange() => SaveChara();

    // Forces the legacy Inventory panel to rebuild on the next HUD pass after external bag changes (e.g. medal reissue).
    internal void MarkInventoryDirty() => _invBuilt = false;

    // The character's gear changed (a piece went on, came off, was enhanced or destroyed): repaint the equipment window (its boxes hold the piece they were built
    // with, a click on a box of a destroyed piece crashed), save, and refresh the stats, the name tag and the doll that the others see.
    internal void GearChanged()
    {
        if (WindowFor(HotkeyAction.Equip) is { } window) window.Dirty = true;
        SaveChara();
        PushBuild();
        PushName();
        PushAppearance();
    }

    // The bust a coupon draws, or 0 when this build has no exported look.
    internal int CouponBust(int id) =>
        _items.TryGetValue(id, out var data) && data.Cosmetic != 0 && HasLookBust(data.Cosmetic)
            ? data.Cosmetic
            : 0;

    // The held worn piece or fashion has no room in its bag tab (so a failed take-off is the full-bag case, not another refusal).
    internal bool WornBagFull() =>
        Chara is { } chara && _hand.Kind switch
        {
            "worndec" => !Inventory.CanAdd(chara, "dec", _hand.Id, 1),
            "worn" => !Inventory.CanAdd(chara, "equip", _hand.Id, 1),
            _ => false, // a damage skin has no bag cell
        };

    // Takes the held worn item off into the bag. A worn piece goes to the EQUIP cell asked for (cell >= 0), or the first empty one; a worn
    // fashion has no cell (DEC stacks).
    internal bool TakeOffWorn(int cell = -1)
    {
        if (Chara is not { } chara) return false;
        bool changed = _hand.Kind == "worndec" ? Progression.TakeOffCashFashion(chara, _hand.Id, _items)
            : cell >= 0 ? Progression.TakeOffPieceTo(chara, _hand.WornUid, cell)
            : Progression.TakeOffPiece(chara, _hand.WornUid);
        if (!changed) return false;
        PlaySfx("click");
        GearChanged(); // the window, the save, the stats, the name plate and the doll
        return true;
    }
}

// A hair or face coupon in its slot: the doll's upper body, cropped by the
// slot box (the game draws it, so the item tip shows the same bust).
public sealed class LookBust : Component, IDrawable
{
    private readonly Func<int> _cosmetic;
    private readonly Action<UiGfx, Rectangle, int> _draw;
    public LookBust(Func<int> cosmetic, Action<UiGfx, Rectangle, int> draw)
    {
        _cosmetic = cosmetic;
        _draw = draw;
    }
    public void Draw(UiGfx gfx)
    {
        int cosmetic = _cosmetic();
        if (cosmetic == 0) return;
        _draw(gfx, Owner.Get<Rect>()!.Screen, cosmetic);
    }
}
