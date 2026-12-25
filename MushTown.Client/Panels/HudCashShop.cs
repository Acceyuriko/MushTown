using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The art of every CHECK OUT row: drawn without its printed NX label, because every price is in mesos (CheckoutRow writes "meso" there).
internal sealed class CheckoutRowArt(int cutY, int cutW) : Component, IDrawable
{
    public void Draw(UiGfx gfx)
    {
        var rect = Owner.Get<Rect>()!.Screen;
        var texture = gfx.Tex("ui/cashshop_checkout_entity.png");
        gfx.Sb.Draw(texture, new Rectangle(rect.X, rect.Y, rect.Width, cutY), new Rectangle(0, 0, rect.Width, cutY), Color.White);
        gfx.Sb.Draw(texture, new Rectangle(rect.X, rect.Y + cutY, cutW, rect.Height - cutY),
            new Rectangle(0, cutY, cutW, rect.Height - cutY), Color.White);
    }
}

// Which cash shop page the player is on. Beauty uses one state per preview.
public enum CashShopPage { Utility, Fashion, BeautyHair, BeautyFace }

// The full-screen cash shop window. Week 8 adds CHECK OUT and the Utility
// purchase path; the preview actor and cart come from week 7.
public sealed class CashShopWindow : UiWindow
{
    private readonly MushTownGame _game;
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-cashshop.json"));

    // Load the art when its owner is built. Hover and press can change without another Build.
    private string Art(string file)
    {
        string path = "ui/" + file;
        _game.LoadTexture(path);
        return path;
    }

    private string ButtonArt(string stem)
    {
        Art(stem + "_n.png");
        Art(stem + "_h.png");
        Art(stem + "_p.png");
        return "ui/" + stem;
    }

    private void LoadCardArt()
    {
        Art("cashshop_item_bg.png");
        Art("cashshop_item_bg_main.png");
        ButtonArt("cashshop_item_price");
    }

    private static readonly int[] GroupIds = { 100, 200, 300, 400, 500, 600, 700, 800, 900, 1000 };
    private static readonly Color TextInk = new(35, 40, 48);

    private enum CashShopDialog { None, Single, Multi }

    private CashShopPage _page = CashShopPage.Utility;
    private int _tab = 2; // Convenience is the third Utility sub tab
    private int _selectedId;
    private string _search = "";
    private TextField? _searchField;
    private Rectangle _searchBox;
    private GameObject? _noResult;

    // Week 7: the preview actor and the cart. The cart is the Fashion
    // preview list; the extra list stays separate so a checkout can keep the
    // preview after the cart loses a bought row.
    private readonly PlayerMover _preview = new();
    private readonly List<int> _cart = new();
    private bool _previewUndressed;
    private readonly List<int> _previewFashion = new();
    private Rect? _previewFeetRect;
    private CharaSlot? _previewChara;
    private MapData? _previewMap;
    private const int SkinTab = 4;
    private bool SkinPage => Beauty && _tab == SkinTab;
    private int? _previewSkin; // 0 is a real choice, null keeps the player's own tone
    private readonly List<int> _skinMatches = new();
    private int _previewHair;
    private int _previewFace;
    // The one pet beside the preview actor (T-20261212200505): another pet replaces it, the same pet again takes it away.
    private PetView? _previewPet;
    private int _previewGear; // the pet equipment on the previewed pet (0 = none); it comes from the shop, never from the Pet page
    private int _lastClickId;
    private float _lastClickMs;
    private readonly SwingActions _swing = new(new Random()); // the preview's swing
    private float _attackLeftMs;
    private float _attackStartMs;
    private int _previewFrame;
    private float _previewFrameMs;
    private string _previewFrameAction = "";
    private KeyboardState _previewWas;
    private CashShopDialog _dialog;
    private int _checkoutId;
    private int _checkoutScroll;
    private int _firstRow;
    private int _maxRow;
    private readonly List<CashShopItem> _itemMatches = new();
    private readonly List<CashShopLook> _beautyMatches = new();
    private GameObject _cards = null!;
    private ScrollBar? _listBar;
    private int _lastWheel;
    private string _noticeText = "";

    public CashShopWindow(MushTownGame game) : base(HotkeyAction.CashShop)
    {
        _game = game;
        Host.Modal = true; // the shop owns the input and the player leaves the map; the world keeps ticking
        Host.Enabled = false;
    }

    private int L(string key) => _lay.Get(key, 0);

    public override Rectangle Rect() => new(0, 0, L("w"), L("h"));
    public override Rectangle TitleRect() => Rectangle.Empty;
    public override Point LayoutPos() => new(L("x"), L("y"));

    public bool SearchFocused => _searchField?.Focused == true;

    // The shot pose: Fashion opens on Weapons.
    public void PoseFashion()
    {
        _page = CashShopPage.Fashion;
        _tab = 0;
        _selectedId = 0;
        Dirty = true;
    }

    // Screenshot pose for the actual Utility/Pets and Utility/Pet Equip catalogs.
    public void PosePets(bool equipment)
    {
        _page = CashShopPage.Utility;
        _tab = equipment ? 4 : 3;
        _selectedId = 0;
        Dirty = true;
    }

    public void PosePetCheckout(bool equipment)
    {
        PosePets(equipment);
        OpenCheckout(_game.CashShop.Items.First(i => i.Group == "Utility" && i.Tab == (equipment ? "Pet Equip" : "Pets")));
    }

    // The pet preview shots (T-20261212200505), set after ShowWindow on Utility / Pets: each step is the real double click on a card
    // (two clicks at the same time), the real CHECK OUT or the real Remove All. shop-pet-preview previews Dusk (5002197) alone; every
    // other name previews the Fashion weapon 1701000 first and Dusk second (shop-pet-mix stops there). -swap then double clicks
    // 5002561, -off double clicks Dusk again, -single buys Dusk alone, -buyall opens the CHECK OUT of the cart, -bought buys the cart,
    // -removeall presses Remove All, -poor leaves 1,000 mesos and buys the cart, -full fills the CASH bag and buys the cart.
    public void PosePetShot(string name)
    {
        void Double(int id)
        {
            OnCardClick(id);
            OnCardClick(id);
        }
        if (name.StartsWith("shop-pet-gear-", StringComparison.Ordinal))
        {
            // The pet equipment preview (T-20261213205906), on Utility / Pet Equip: -nopet double clicks the generic Luna Crystal Key 1802653 with no pet in
            // preview (the notice), -generic previews Dusk (5002197) and then 1802653, -specific previews Mazurka (5002561) and then its own 1802969,
            // -wrong previews Dusk and then 1802969 (the notice: it fits another set).
            if (name is not ("shop-pet-gear-nopet" or "shop-pet-gear-generic" or "shop-pet-gear-specific" or "shop-pet-gear-wrong"))
                throw new InvalidDataException($"unknown cash shop pet shot {name}");
            if (name != "shop-pet-gear-nopet") Double(name == "shop-pet-gear-specific" ? 5002561 : 5002197);
            Double(name == "shop-pet-gear-generic" || name == "shop-pet-gear-nopet" ? 1802653 : 1802969);
            return;
        }
        if (name is not ("shop-pet-preview" or "shop-pet-mix" or "shop-pet-swap" or "shop-pet-off" or "shop-pet-single" or "shop-pet-buyall"
            or "shop-pet-bought" or "shop-pet-removeall" or "shop-pet-poor" or "shop-pet-full"))
            throw new InvalidDataException($"unknown cash shop pet shot {name}");
        var chara = _game.Chara!;
        if (name != "shop-pet-preview") Double(1701000);
        Double(5002197);
        if (name == "shop-pet-swap") Double(5002561);
        if (name == "shop-pet-off") Double(5002197);
        if (name == "shop-pet-single")
        {
            OpenCheckout(CatalogItem(5002197)!);
            BuySingle();
        }
        if (name == "shop-pet-poor") chara.Mesos = 1000;
        if (name == "shop-pet-full")
            while (Inventory.CanAdd(chara, "cash", 1802771, 1)) Inventory.Add(chara, "cash", 1802771, 1);
        if (name is "shop-pet-buyall" or "shop-pet-bought" or "shop-pet-poor" or "shop-pet-full") OpenBuyAll();
        if (name is "shop-pet-bought" or "shop-pet-poor" or "shop-pet-full") BuyAll();
        if (name == "shop-pet-removeall") RemoveAll();
    }

    // The shot pose: Beauty opens on Hair.
    public void PoseBeauty()
    {
        _page = CashShopPage.BeautyHair;
        _tab = 0;
        _selectedId = 0;
        _firstRow = 0;
        Dirty = true;
    }

    // The shot pose: Beauty opens on Faces.
    public void PoseFace()
    {
        _page = CashShopPage.BeautyFace;
        _tab = 1;
        _selectedId = 0;
        _firstRow = 0;
        Dirty = true;
    }

    // The shot pose: the Beauty list (Hair or Faces, as posed before) on its last row, with its last look on the preview.
    public void PoseBeautyBottom()
    {
        bool face = _page == CashShopPage.BeautyFace;
        PreviewBeauty((face ? _game.CashShop.Faces : _game.CashShop.Hairs)[^1], face);
        _firstRow = int.MaxValue; // the build clamps it to the last row
    }

    // The shot pose: one Fashion preview plus a selected hair, so the Beauty
    // cards and the right preview show the same gear and hair.
    public void PoseBeautyGear()
    {
        _page = CashShopPage.Fashion;
        _tab = 0;
        _selectedId = 0;
        AddPreview(1701000);
        PoseBeauty();
        PreviewBeauty(_game.CashShop.Hairs.First(hair => hair.ItemId == 5157000), false);
    }

    // The shot pose: the Face cards keep the same Fashion and hair preview.
    public void PoseFaceGear()
    {
        PoseBeautyGear();
        PoseFace();
    }

    public void PoseSkin(int? skin, bool scrollTo = false)
    {
        SetTab(SkinTab);
        PreviewSkin(skin);
        if (scrollTo && skin.HasValue)
        {
            int maxRow = Math.Max(0, (CharaSlot.SkinCount + Columns - 1) / Columns - VisibleRows);
            _firstRow = Math.Clamp(skin.Value / Columns, 0, maxRow);
        }
    }

    // The shot pose: Fashion opens on Outfits.
    public void PoseFashionOutfits()
    {
        _page = CashShopPage.Fashion;
        _tab = 2;
        _selectedId = 0;
        Dirty = true;
    }

    // The shot pose: Fashion opens on the requested sub-tab (e.g. Tops 3, Bottoms 4).
    public void PoseFashionTab(int tab)
    {
        _page = CashShopPage.Fashion;
        _tab = tab;
        _selectedId = 0;
        _firstRow = 0;
        Dirty = true;
    }

    // The shot pose: scroll the open Fashion tab to its last row and preview its last item.
    public void PoseFashionBottom()
    {
        var item = _game.CashShop.Items.LastOrDefault(i => i.Group == "Fashion" && CashShopCatalog.TabIndex("Fashion", i.Tab) == _tab);
        if (item != null) AddPreview(item.Id);
        _firstRow = int.MaxValue; // the build clamps it to the last row
    }

    // The shot pose: Utility / Convenience with a search term.
    public void PoseSearch(string text)
    {
        _page = CashShopPage.Utility;
        _tab = 2;
        _search = text;
        _selectedId = 0;
        Dirty = true;
    }

    public override void OnShown()
    {
        _game.PerfShopStart();
        ResetPreview();
        _lastWheel = _game.Input.Wheel;
        _game.EnterCashShop();
    }

    public override void OnClosed()
    {
        _page = CashShopPage.Utility;
        _tab = 2;
        _selectedId = 0;
        _search = "";
        _firstRow = 0;
        ClearPreview();
        _searchField?.Unfocus();
        _searchField = null;
        Dirty = true;
        _game.LeaveCashShop();
    }

    public void Close()
    {
        Show = false;
        OnClosed();
    }

    public void UnfocusSearch() => _searchField?.Unfocus();

    public bool SearchPanelAt(Point p) => OnScreen(_searchBox).Contains(p);

    public void UpdateKeys(KeyboardState kb, float dtMs)
    {
        if (_searchField is not { Focused: true }) return;
        FieldKey key = _searchField.Read(kb, dtMs);
        if (_searchField.Text != _search)
        {
            _search = _searchField.Text;
            _firstRow = 0;
            ApplyFilter();
        }
        if (key == FieldKey.Leave) _searchField.Unfocus();
    }

    // A notice blocks the checkout beneath it. The cart and avatar are outside the catalog.
    public void UpdateWheel(int wheel)
    {
        int delta = wheel - _lastWheel;
        _lastWheel = wheel;
        if (delta == 0 || _noticeText != "") return;
        int step = delta > 0 ? -1 : 1;
        if (_dialog == CashShopDialog.Multi)
        {
            int max = Math.Max(0, _cart.Count - L("checkoutMultiVisible"));
            int next = Math.Clamp(_checkoutScroll + step, 0, max);
            if (next == _checkoutScroll) return;
            _checkoutScroll = next;
            Dirty = true;
        }
        else if (_dialog == CashShopDialog.None && _listBar != null && _game.Input.Mouse.X < L("listBgW"))
        {
            ScrollList(Math.Clamp(_firstRow + step, 0, _maxRow));
        }
    }

    public void DragScroll(bool held, int gy)
    {
        if (_dialog == CashShopDialog.None && _noticeText == "") _listBar?.Drag(held, gy);
        else _listBar?.Release();
    }

    public override void Build()
    {
        Host.Clear();
        _cards = new GameObject();
        _searchField = null;
        _noResult = null;
        _listBar = null;

        var root = new GameObject();
        root.Add(new Rect(Rect()));
        var tabs = VisibleTabs();
        if (!tabs.Any(t => t.Id == _tab))
            SelectTab(tabs.Count == 0 ? -1 : tabs[0].Id);
        BuildPreview(root);
        BuildList(root);
        BuildTopBar(root);
        BuildBottom(root, tabs);
        if (_dialog != CashShopDialog.None) BuildCheckout(root);
        if (_noticeText != "") BuildNotice(root);
        Host.AddChild(root);
        _game.PerfShopBuilt();
    }

    private void BuildPreview(GameObject root)
    {
        AddPicture(root, "cashshop_scene_bg.png", "sceneBgX", "sceneBgY", "sceneBgW", "sceneBgH");
        AddPicture(root, "cashshop_preview_back.png", "previewBackX", "previewBackY", "previewBackW", "previewBackH");

        var feet = new GameObject { NoHit = true };
        _previewFeetRect = new Rect(new Rectangle((int)_preview.X, (int)_preview.Y, 1, 1));
        feet.Add(_previewFeetRect);
        feet.Add(new PreviewDoll(this));
        root.AddChild(feet);

        AddPicture(root, "cashshop_preview_bottom.png", "previewBottomX", "previewBottomY", "previewBottomW", "previewBottomH");
        AddPicture(root, "cashshop_preview_frame.png", "previewFrameX", "previewFrameY", "previewFrameW", "previewFrameH");
        BuildCart(root);
        BuildPreviewButtons(root);
    }

    private void BuildCart(GameObject root)
    {
        for (int i = 0; i < L("cartSlots"); i++)
        {
            int x = L("cartX") + i * (L("cartW") + L("cartGap"));
            AddPictureAt(root, "cashshop_cart_item_bg.png", x, L("cartY"), L("cartW"), L("cartH"));
            if (i >= _cart.Count) continue;
            int id = _cart[i];
            var cell = new GameObject { NoHit = true };
            var box = new Rectangle(x, L("cartY"), L("cartW"), L("cartH"));
            if (ItemData.IsSkinItem(id))
            {
                int size = L("cartIconSize");
                box = new Rectangle(box.Center.X - size / 2, box.Center.Y - size / 2, size, size);
                cell.Add(new LookBust(() => id, _game.DrawLookBust));
            }
            else cell.Add(new InvItem(() => _game.Items[id].Image, L("cartIconSize")));
            cell.Add(new Rect(box));
            root.AddChild(cell);
        }
    }

    private void BuildPreviewButtons(GameObject root)
    {
        if (_previewSkin.HasValue || _previewUndressed || _previewFashion.Count > 0 || _previewHair != 0 || _previewFace != 0 || _previewPet != null)
            AddStateButton(root, "cashshop_defaultavatar", "defaultAvatarX", "defaultAvatarY", "defaultAvatarW", "defaultAvatarH", ClearPreview);
        else
            AddDisabled(root, "cashshop_defaultavatar_disabled.png", "defaultAvatarX", "defaultAvatarY", "defaultAvatarW", "defaultAvatarH");
        AddStateButton(root, "cashshop_takeoffavatar", "takeoffAvatarX", "takeoffAvatarY", "takeoffAvatarW", "takeoffAvatarH", RemoveAll);
        AddDisabledDim(root, "cashshop_saveavatar.png", "saveAvatarX", "saveAvatarY", "saveAvatarW", "saveAvatarH");
        AddDisabledDim(root, "cashshop_mycoordi.png", "myCoordiX", "myCoordiY", "myCoordiW", "myCoordiH");
        AddDisabledDim(root, "cashshop_actionplay.png", "actionPlayX", "actionPlayY", "actionPlayW", "actionPlayH");
        AddDisabledDim(root, "cashshop_petoff.png", "petOffX", "petOffY", "petOffW", "petOffH");
        if (_cart.Count > 0)
            AddStateButton(root, "cashshop_buyavatar", "buyAllX", "buyAllY", "buyAllW", "buyAllH", OpenBuyAll);
        else
            AddDisabled(root, "cashshop_buyavatar_disabled.png", "buyAllX", "buyAllY", "buyAllW", "buyAllH");
    }

    private void BuildNotice(GameObject root)
    {
        Art("wm_pop_top.png");
        Art("wm_pop_mid.png");
        Art("wm_pop_bottom.png");
        ButtonArt("wm_pop_yes");
        var notice = SysPopUi.BuildOk(new Rectangle(L("noticeX"), L("noticeY"), L("noticeW"), L("noticeH")),
            _game.Ui.Wrap(_noticeText, L("noticeW") - L("popTextPad")), () => { _noticeText = ""; Dirty = true; },
            L("popTextY"), L("popTextStep"), L("popTextPad"), L("noticeH") - L("popBottomH") + L("popBtnY"), 0, _lay);

        var blocker = new GameObject();
        blocker.Add(new Rect(new Rectangle(0, 0, L("w"), L("h"))));
        blocker.Add(new Button { Kind = ButtonKind.Silent, OnClick = () => { } });
        var modal = new GameObject { Modal = true };
        modal.AddChild(blocker);
        modal.AddChild(notice);
        root.AddChild(modal);
    }

    // The preview actor starts at the official feet point and can walk the
    // whole right side. The map is only the two lines in the art: the floor
    // and the ladder platform.
    private void ResetPreview()
    {
        ClearCartState();
        _previewWas = _game.ReadKeyboard();

        _previewMap = new MapData
        {
            Info = new MapInfo
            {
                VrLeft = L("previewLeft"),
                VrRight = L("previewRight"),
                VrTop = L("previewTop"),
                VrBottom = L("previewBottomLimit"),
                SpawnX = L("previewFeetX"),
                SpawnY = L("previewFeetY"),
            },
            Footholds = new List<FootholdItem>
            {
                new() { X1 = L("previewLeft"), Y1 = L("previewGroundY"), X2 = L("previewRight"), Y2 = L("previewGroundY") },
                new() { X1 = L("platformX1"), Y1 = L("platformY"), X2 = L("platformX2"), Y2 = L("platformY") },
            },
            Ladders = new List<LadderItem>
            {
                new() { X = L("ladderX"), Y1 = L("ladderY1"), Y2 = L("ladderY2"), Ladder = true },
            },
        };
        _preview.Map = _previewMap;
        _preview.X = L("previewFeetX");
        _preview.Y = L("previewFeetY");
        _preview.Reset();
        _preview.FacingRight = false;
        _preview.Action = "stand1";
        _preview.Ground = SceneMath.GroundBelow(_previewMap.Footholds, (int)_preview.X, (int)_preview.Y);
        RebuildPreviewChara();
    }

    public void PoseCart()
    {
        _page = CashShopPage.Fashion;
        _tab = 0;
        _selectedId = 0;
        AddPreview(1701000);
        AddPreview(1040001);
    }

    // The ladder shot poses the character on the top platform: the same
    // foothold the climb steps onto, not a hand-picked height.
    public void PoseLadder()
    {
        _page = CashShopPage.Fashion;
        _tab = 0;
        _selectedId = 0;
        var ground = PlayerMover.LadderTopPlatform(_previewMap!, _previewMap!.Ladders[0])!;
        _preview.X = L("ladderX");
        _preview.Y = SceneMath.FootholdY(ground, (int)_preview.X);
        _preview.Climb = null;
        _preview.Ground = ground;
        _preview.ClimbMoving = false;
        _preview.Action = "stand1";
        Dirty = true;
    }

    // The shot poses for the two CHECK OUT forms.
    public void PoseCheckout()
    {
        _page = CashShopPage.Utility;
        _tab = 2;
        _checkoutId = 5400000;
        _dialog = CashShopDialog.Single;
        _selectedId = 0;
        Dirty = true;
    }

    public void PoseNotice()
    {
        _noticeText = "The cart is full.";
        Dirty = true;
    }

    public void PoseBuyAll()
    {
        PoseCart();
        _dialog = CashShopDialog.Multi;
        _checkoutScroll = 0;
        Dirty = true;
    }

    public bool EscLayer()
    {
        if (_dialog != CashShopDialog.None)
        {
            _dialog = CashShopDialog.None;
            _checkoutId = 0;
            _checkoutScroll = 0;
            Dirty = true;
            return true;
        }
        if (_noticeText != "")
        {
            _noticeText = "";
            Dirty = true;
            return true;
        }
        return false;
    }

    private void OnCardClick(int id)
    {
        if (ConsumeDoubleClick(id))
        {
            TogglePreview(id);
            return;
        }
        _selectedId = id;
        _lastClickId = id;
        _lastClickMs = _game.TimeMs;
    }

    private bool ConsumeDoubleClick(int id)
    {
        if (_lastClickId != id || _game.TimeMs - _lastClickMs > L("doubleClickMs")) return false;
        _lastClickId = 0;
        return true;
    }

    private void TogglePreview(int id)
    {
        if (CatalogItem(id)?.Tab == "Pets")
        {
            TogglePet(id);
            return;
        }
        if (CatalogItem(id)?.Tab == "Pet Equip")
        {
            TogglePetGear(id);
            return;
        }
        if (_previewFashion.Contains(id))
        {
            _cart.Remove(id);
            _previewFashion.Remove(id);
            _noticeText = "";
            RebuildPreviewChara();
            Dirty = true;
            return;
        }
        AddPreview(id);
    }

    private void AddPreview(int id)
    {
        if (!_game.Items.TryGetValue(id, out var data) || data.Slot == null) return;
        int oldIndex = _cart.FindIndex(x => _game.Items.TryGetValue(x, out var d) && d.Slot != null && Progression.SameBodyArea(d.Slot, data.Slot));
        if (oldIndex >= 0)
        {
            int oldId = _cart[oldIndex];
            _cart[oldIndex] = id;
            int previewIndex = _previewFashion.IndexOf(oldId);
            if (previewIndex >= 0) _previewFashion[previewIndex] = id;
            else _previewFashion.Add(id);
        }
        else
        {
            if (_cart.Count >= L("cartSlots"))
            {
                _noticeText = "The cart is full.";
                Dirty = true;
                return;
            }
            _cart.Add(id);
            _previewFashion.Add(id);
        }
        RebuildPreviewChara();
        _selectedId = id;
        Dirty = true;
    }

    // A double click on a pet: the same pet again leaves the preview and the cart; another pet takes the old pet's place in both (the
    // cart row of the old pet, or a new row when it was bought already); the other rows stay.
    private void TogglePet(int id)
    {
        int oldIndex = _cart.FindIndex(x => CatalogItem(x)?.Tab == "Pets");
        if (_previewPet?.ItemId == id)
        {
            if (oldIndex >= 0 && _cart[oldIndex] == id) _cart.RemoveAt(oldIndex);
            _previewPet = null;
            DropGearPreview();
            _noticeText = "";
            Dirty = true;
            return;
        }
        if (oldIndex >= 0) _cart[oldIndex] = id;
        else if (_cart.Count >= L("cartSlots"))
        {
            _noticeText = "The cart is full.";
            Dirty = true;
            return;
        }
        else _cart.Add(id);
        _previewPet = _game.PreviewPet(id, PreviewOwner, () => _previewMap!);
        if (_previewGear != 0 && PetEquipment.PreviewOn(_game.Items[_previewGear], id) == GearPreview.Ok) _game.SetPetGear(_previewPet, _previewGear); // the piece fits the new pet too
        else DropGearPreview();
        _selectedId = id;
        Dirty = true;
    }

    // A double click on a pet equipment piece: it goes on the pet in preview. The same piece again takes it off (and out of the cart); another
    // piece takes the old one's place. No pet in preview, or a pet the piece does not fit, refuses with a notice and changes nothing.
    private void TogglePetGear(int id)
    {
        int oldIndex = _cart.FindIndex(x => CatalogItem(x)?.Tab == "Pet Equip");
        if (_previewGear == id)
        {
            if (oldIndex >= 0 && _cart[oldIndex] == id) _cart.RemoveAt(oldIndex);
            DropGearPreview();
            _noticeText = "";
            Dirty = true;
            return;
        }
        var fit = PetEquipment.PreviewOn(_game.Items[id], _previewPet?.ItemId ?? 0);
        if (fit != GearPreview.Ok)
        {
            _noticeText = fit == GearPreview.NoPet ? "Preview a pet first." : "This equipment does not fit the pet in preview.";
            Dirty = true;
            return;
        }
        if (oldIndex >= 0) _cart[oldIndex] = id;
        else if (_cart.Count >= L("cartSlots"))
        {
            _noticeText = "The cart is full.";
            Dirty = true;
            return;
        }
        else _cart.Add(id);
        _previewGear = id;
        _game.SetPetGear(_previewPet!, id);
        _selectedId = id;
        Dirty = true;
    }

    // The previewed pet loses its equipment (a bought piece leaves the cart on its own, so only a cart row of a still-previewed piece goes).
    private void DropGearPreview()
    {
        if (_previewGear == 0) return;
        _cart.Remove(_previewGear);
        _previewGear = 0;
        if (_previewPet != null) _game.SetPetGear(_previewPet, 0);
    }

    private PetOwner PreviewOwner() => new(_preview.X, _preview.Y, _preview.FacingRight, _preview.Ground, _preview.Climb != null);

    internal void RemoveAll()
    {
        _previewUndressed = true;
        _previewFashion.Clear();
        RebuildPreviewChara();
        Dirty = true;
    }

    internal void ClearPreview()
    {
        ClearCartState();
        _preview.Input.Locked = false;
        _preview.Action = "stand1";
        RebuildPreviewChara();
        Dirty = true;
    }

    private void ClearCartState()
    {
        _cart.Clear();
        _previewUndressed = false;
        _previewFashion.Clear();
        _previewSkin = null;
        _previewHair = 0;
        _previewFace = 0;
        _previewPet = null;
        _previewGear = 0;
        _noticeText = "";
        _dialog = CashShopDialog.None;
        _checkoutId = 0;
        _checkoutScroll = 0;
        _lastClickId = 0;
        _attackLeftMs = 0;
    }

    private CashShopItem? CatalogItem(int id)
    {
        if (ItemData.IsSkinItem(id) && id != ItemData.DefaultSkinItem)
            return new CashShopItem { Id = id, Price = CashShop.SkinPrice, Count = 1, Group = "Beauty", Tab = "Skin Tones" };
        var item = _game.CashShop.Items.FirstOrDefault(item => item.Id == id);
        if (item != null) return item;
        var look = _game.CashShop.Hairs.Concat(_game.CashShop.Faces).FirstOrDefault(look => look.ItemId == id);
        return look == null ? null : new CashShopItem { Id = look.ItemId, Price = look.Price, Count = 1, Group = "Beauty", Tab = "Look" };
    }

    private void OpenCheckout(CashShopItem item)
    {
        _dialog = CashShopDialog.Single;
        _checkoutId = item.Id;
        _checkoutScroll = 0;
        _noticeText = "";
        _selectedId = item.Id;
        Dirty = true;
    }

    private void OpenBuyAll()
    {
        if (_cart.Count == 0) return;
        _dialog = CashShopDialog.Multi;
        _checkoutScroll = 0;
        _noticeText = "";
        Dirty = true;
    }

    private void CloseCheckout()
    {
        _dialog = CashShopDialog.None;
        _checkoutId = 0;
        _checkoutScroll = 0;
        Dirty = true;
    }

    private void BuildCheckout(GameObject root)
    {
        bool multi = _dialog == CashShopDialog.Multi;
        var panel = new GameObject();
        panel.Add(new Rect(new Rectangle(
            L(multi ? "checkoutMultiX" : "checkoutSingleX"),
            L(multi ? "checkoutMultiY" : "checkoutSingleY"),
            L(multi ? "checkoutMultiW" : "checkoutSingleW"),
            L(multi ? "checkoutMultiH" : "checkoutSingleH"))));
        panel.Add(new Picture(Art(multi ? "cashshop_checkout_multi.png" : "cashshop_checkout_single.png")));
        panel.Add(new DragHandle()); // a click on the panel body (no button over it) carries it, like every system popup
        if (multi) BuildMultiRows(panel); else BuildSingleRow(panel);

        int closeX = L("checkoutCloseX"), closeY = L("checkoutCloseY");
        panel.AddChild(FixedButton(new Rectangle(closeX, closeY, L("checkoutCloseW"), L("checkoutCloseH")), "ui/cashshop_exit.png", CloseCheckout));

        if (multi)
        {
            CheckoutButton(panel, "cashshop_checkout_buy", L("checkoutBuyX"), L("checkoutMultiButtonY"),
                L("checkoutBuyW"), L("checkoutBuyH"), BuyAll);
            CheckoutButton(panel, "cashshop_checkout_cancel", L("checkoutCancelX"), L("checkoutMultiButtonY"),
                L("checkoutCancelW"), L("checkoutCancelH"), CloseCheckout);
            CheckoutButton(panel, "cashshop_checkout_gift", L("checkoutGiftX"), L("checkoutMultiButtonY"),
                L("checkoutGiftW"), L("checkoutGiftH"), null);
        }
        else
        {
            CheckoutButton(panel, "cashshop_checkout_buy", L("checkoutBuyX"), L("checkoutSingleButtonY"),
                L("checkoutBuyW"), L("checkoutBuyH"), BuySingle);
            CheckoutButton(panel, "cashshop_checkout_cancel", L("checkoutCancelX"), L("checkoutSingleButtonY"),
                L("checkoutCancelW"), L("checkoutCancelH"), CloseCheckout);
            CheckoutButton(panel, "cashshop_checkout_gift", L("checkoutGiftX"), L("checkoutSingleButtonY"),
                L("checkoutGiftW"), L("checkoutGiftH"), null);
        }

        var blocker = new GameObject();
        blocker.Add(new Rect(new Rectangle(0, 0, L("w"), L("h"))));
        blocker.Add(new Button { Kind = ButtonKind.Silent, OnClick = () => { } });
        var modal = new GameObject { Modal = true };
        modal.AddChild(blocker);
        modal.AddChild(panel);
        root.AddChild(modal);
    }

    private void BuildSingleRow(GameObject panel)
    {
        var item = CatalogItem(_checkoutId);
        if (item == null) return;
        CheckoutRow(panel, item, L("checkoutEntityY"));
        CheckoutPicture(panel, "cashshop_checkout_result.png", L("checkoutResultX"), L("checkoutResultY"),
            L("checkoutResultW"), L("checkoutResultH"));
        CheckoutValue(panel, () => _game.Meso.ToString("#,##0"), L("checkoutMesoValueX"), L("checkoutMesoValueY"));
        CheckoutValue(panel, () => ((long)item.Price * item.Count).ToString("#,##0"), L("checkoutCostValueX"), L("checkoutCostValueY"));
    }

    private void BuildMultiRows(GameObject panel)
    {
        int count = _cart.Count;
        int visible = L("checkoutMultiVisible");
        int max = Math.Max(0, count - visible);
        _checkoutScroll = Math.Clamp(_checkoutScroll, 0, max);
        long total = 0;
        foreach (int id in _cart)
        {
            var item = CatalogItem(id);
            if (item != null) total += (long)item.Price * item.Count;
        }
        for (int i = _checkoutScroll; i < count && i < _checkoutScroll + visible; i++)
        {
            var item = CatalogItem(_cart[i]);
            if (item == null) continue;
            CheckoutRow(panel, item, L("checkoutMultiRowY") + (i - _checkoutScroll) * L("checkoutMultiRowH"));
        }
        CheckoutPicture(panel, "cashshop_checkout_result.png", L("checkoutResultX"), L("checkoutMultiResultY"),
            L("checkoutResultW"), L("checkoutResultH"));
        CheckoutValue(panel, () => _game.Meso.ToString("#,##0"), L("checkoutMesoValueX"), L("checkoutMultiMesoValueY"));
        CheckoutValue(panel, () => total.ToString("#,##0"), L("checkoutCostValueX"), L("checkoutMultiCostValueY"));
        if (count > visible)
        {
            int scrollX = L("checkoutScrollX"), scrollY = L("checkoutScrollY");
            int scrollH = L("checkoutScrollH"), thumbH = L("checkoutScrollThumbH");
            CheckoutPicture(panel, "wm_scroll_base.png", scrollX, scrollY, L("checkoutScrollW"), scrollH);
            int travel = scrollH - thumbH;
            int top = scrollY + (int)((float)_checkoutScroll / max * travel);
            CheckoutPicture(panel, "wm_scroll_thumb.png", scrollX, top, L("checkoutScrollW"), thumbH);
        }
    }

    private void CheckoutRow(GameObject panel, CashShopItem item, int y)
    {
        // every row is priced in mesos (the user's call, T-20261212200505): the art's printed NX is cut off and "meso" written instead
        var art = new GameObject { NoHit = true };
        art.Add(new Rect(new Rectangle(L("checkoutEntityX"), y, L("checkoutEntityW"), L("checkoutEntityH"))));
        Art("cashshop_checkout_entity.png");
        art.Add(new CheckoutRowArt(L("checkoutEntityCutY"), L("checkoutEntityCutW")));
        panel.AddChild(art);
        CheckoutText(panel, () => "meso", L("checkoutUnitX"), y + L("checkoutUnitY"),
            L("checkoutUnitW"), L("checkoutUnitH"), TextInk, TextAlign.Left, L("checkoutUnitFont"));
        CheckoutPicture(panel, "cashshop_checkout_icon_bg.png", L("checkoutIconX"), y + L("checkoutIconY"),
            L("checkoutIconW"), L("checkoutIconH"));
        var icon = new GameObject { NoHit = true };
        icon.Add(new Rect(new Rectangle(L("checkoutIconX") + L("checkoutItemIconX"), y + L("checkoutItemIconY"),
            L("checkoutItemIconSize"), L("checkoutItemIconSize"))));
        if (ItemData.IsSkinItem(item.Id)) icon.Add(new LookBust(() => item.Id, _game.DrawLookBust));
        else icon.Add(new InvItem(() => _game.Items[item.Id].Image, fill: true));
        panel.AddChild(icon);
        CheckoutText(panel, () => _game.Items[item.Id].Name, L("checkoutNameX"), y + L("checkoutNameY"),
            L("checkoutNameW"), L("checkoutNameH"), TextInk, TextAlign.Left, L("checkoutNameFont"));
        CheckoutText(panel, () => $"{item.Count} x {item.Price:#,##0}", L("checkoutQtyX"), y + L("checkoutQtyY"),
            L("checkoutQtyW"), L("checkoutQtyH"), Color.White, TextAlign.Center, L("checkoutFont"));
        CheckoutText(panel, () => ((long)item.Price * item.Count).ToString("#,##0"), L("checkoutPriceX"),
            y + L("checkoutPriceY"), L("checkoutPriceW"), L("checkoutPriceH"), TextInk, TextAlign.Right, L("checkoutFont"));
    }

    private void CheckoutPicture(GameObject panel, string file, int x, int y, int w, int h)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Picture(Art(file)));
        panel.AddChild(o);
    }

    private static void CheckoutText(GameObject panel, Func<string> text, int x, int y, int w, int h,
        Color ink, TextAlign align, int font)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Text { Value = text, Ink = ink, X = 0, W = w, Align = align, Font = font >= 18 ? LabelFont.Large : font >= 14 ? LabelFont.Mid : LabelFont.Small });
        panel.AddChild(o);
    }

    private void CheckoutValue(GameObject panel, Func<string> text, int x, int y) =>
        CheckoutText(panel, text, x - L("checkoutValueW"), y, L("checkoutValueW"), L("checkoutValueH"), TextInk, TextAlign.Right, L("checkoutFont"));

    private void CheckoutButton(GameObject panel, string stem, int x, int y, int w, int h, Action? click)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Button
        {
            Kind = click == null ? ButtonKind.Silent : ButtonKind.Click,
            OnClick = click,
        });
        o.Add(new Image(ButtonArt(stem)));
        panel.AddChild(o);
    }

    private void BuySingle()
    {
        var item = CatalogItem(_checkoutId);
        var chara = _game.Chara;
        if (item == null || chara == null) return;
        var row = CashShop.Row(item, _game.Items[item.Id]);
        string tab = CashShop.Tab(row.Def, row.Decorative);
        if (!CashShop.Buy(chara, item.Id, item.Price, row.Def, item.Count, row.Decorative))
        {
            bool full = chara.Mesos >= item.Price * item.Count && !Inventory.CanAdd(chara, tab, item.Id, item.Count);
            CloseCheckout();
            _noticeText = ItemData.IsSkinItem(item.Id) && !CashShop.CanBuySkin(chara, item.Id)
                ? "You already own this skin." : full ? "Your bag is full." : "You don't have enough mesos.";
            Dirty = true;
            return;
        }
        _cart.Remove(item.Id);
        _game.CashShopLog($"bought {_game.Items[item.Id].Name} x{item.Count} for {(long)item.Price * item.Count:#,##0} mesos");
        _game.CashShopSave();
        CloseCheckout();
    }

    private void BuyAll()
    {
        var chara = _game.Chara;
        if (chara == null || _cart.Count == 0) return;
        // a pet (Utility) goes into CASH, fashion and hair / face coupons into DEC; all or nothing
        var items = _cart.Select(CatalogItem).OfType<CashShopItem>().ToList();
        var result = CashShop.BuyAll(chara, items.Select(i => CashShop.Row(i, _game.Items[i.Id])).ToList());
        if (result != CashShop.BuyResult.Ok)
        {
            CloseCheckout();
            _noticeText = result switch
            {
                CashShop.BuyResult.SkinOwned => "You already own this skin.",
                CashShop.BuyResult.BagFull => "Your bag is full.",
                _ => "You don't have enough mesos.",
            };
            Dirty = true;
            return;
        }
        foreach (var item in items)
            _game.CashShopLog($"bought {_game.Items[item.Id].Name} x{item.Count} for {(long)item.Price * item.Count:#,##0} mesos");
        _cart.Clear();
        _game.CashShopSave();
        CloseCheckout();
    }

    private void RebuildPreviewChara()
    {
        _previewChara = PreviewChara();
        if (_previewChara is { } c) // the previewed fashion / hair / face may not be worn: load its doll textures now
            _game.AddLookTextures(c.Skin, c.WornIds(), c.CashWorn, c.Hair, c.Face, Net.Actions);
    }

    // The temporary character: Remove All hides worn gear, previewed Fashion
    // replaces the same body slot, and a previewed hair/face replaces the
    // saved look. Nothing is written back to the save.
    private CharaSlot? PreviewChara(int? skin = null)
    {
        var chara = _game.Chara;
        if (chara == null) return null;
        var cash = _previewUndressed ? new List<int>() : new List<int>(chara.CashWorn ?? new List<int>());
        foreach (int id in _previewFashion)
        {
            if (!_game.Items.TryGetValue(id, out var data) || data.Slot == null) continue;
            cash.RemoveAll(w => _game.Items.TryGetValue(w, out var old) && old.Slot != null && Progression.SameBodyArea(old.Slot, data.Slot));
            cash.Add(id);
        }
        return new CharaSlot
        {
            Skin = skin ?? _previewSkin ?? chara.Skin,
            Hair = _previewHair != 0 ? _previewHair : chara.Hair,
            Face = _previewFace != 0 ? _previewFace : chara.Face,
            Gear = _previewUndressed ? null : chara.Gear,
            CashWorn = cash,
        };
    }

    // The preview uses its own mover, so the real map and the shop scene never
    // share feet. The shop update calls it every frame while the shop is open.
    internal void UpdatePreview(float dtMs)
    {
        var kb = _game.ReadKeyboard();
        if (_dialog != CashShopDialog.None || _noticeText != "")
        {
            _previewWas = kb;
            return;
        }
        if (_previewMap == null) return;
        if (_previewFeetRect == null) return;
        _attackLeftMs = Math.Max(0, _attackLeftMs - dtMs);
        if (SearchFocused)
        {
            if (_attackLeftMs == 0 && _preview.Action == _preview.AttackAction)
            {
                _preview.Input.Locked = false;
                _preview.Action = "stand1";
            }
            if (_previewPet != null) TreeUpdate.UpdateObject(_previewPet.Owner, dtMs / 1000f);
            AdvancePreviewFrame(dtMs, false);
            _previewWas = kb;
            return;
        }
        bool alt = kb.IsKeyDown(Keys.LeftAlt) || kb.IsKeyDown(Keys.RightAlt);
        bool up = kb.IsKeyDown(Keys.Up), down = kb.IsKeyDown(Keys.Down);
        bool wasAlt = _previewWas.IsKeyDown(Keys.LeftAlt) || _previewWas.IsKeyDown(Keys.RightAlt);
        bool ctrl = kb.IsKeyDown(Keys.LeftControl) || kb.IsKeyDown(Keys.RightControl);
        bool wasCtrl = _previewWas.IsKeyDown(Keys.LeftControl) || _previewWas.IsKeyDown(Keys.RightControl);
        bool jumpPressed = alt && !wasAlt;
        if (ctrl && !wasCtrl && _preview.Climb == null && _attackLeftMs <= 0)
        {
            var chara = _previewChara;
            string action = _swing.Roll(Progression.SwingPool(chara, _game.Items));
            _preview.AttackAction = action;
            _attackStartMs = _game.TimeMs;
            _attackLeftMs = _game.Delays(action, chara?.Skin ?? 0).Sum();
        }
        int dir = (kb.IsKeyDown(Keys.Right) ? 1 : 0) - (kb.IsKeyDown(Keys.Left) ? 1 : 0);
        _preview.Input = new PlayerInput
        {
            Dir = dir,
            Up = up,
            Down = down,
            JumpHeld = alt,
            JumpPressed = jumpPressed,
            UpPressed = up && !_previewWas.IsKeyDown(Keys.Up),
            Locked = _attackLeftMs > 0,
            Walk = PlayerMover.WalkSpeed,
            Jump = PlayerMover.JumpV0,
        };
        _preview.Update(dtMs / 1000f);
        if (_previewPet != null) TreeUpdate.UpdateObject(_previewPet.Owner, dtMs / 1000f); // after the actor: it follows this frame's feet
        AdvancePreviewFrame(dtMs, _preview.ClimbMoving);
        if (_preview.JumpSfx) _game.PlayJumpSfx();
        _previewWas = kb;
        _previewFeetRect!.Offset = new Point((int)_preview.X, (int)_preview.Y);
    }

    private void AdvancePreviewFrame(float dtMs, bool climbMoving)
    {
        string action = _preview.Action;
        if (action != _previewFrameAction)
        {
            _previewFrameAction = action;
            _previewFrame = 0;
            _previewFrameMs = 0;
        }
        // Same rule as the world player: a still climber holds the current
        // frame; only Up/Down slide advances the ladder animation.
        if (_preview.Climb == null || climbMoving)
        {
            _previewFrameMs += dtMs;
            _previewFrame = Idle.Frame(action, _game.Delays(action, _previewChara?.Skin ?? 0, _previewChara?.Hair ?? ItemData.DefaultHair), _previewFrameMs);
        }
    }

    private int PreviewFrame(string action, int skin)
    {
        if (_attackLeftMs > 0 && action == _preview.AttackAction)
        {
            int elapsed = Math.Max(0, (int)(_game.TimeMs - _attackStartMs));
            var delays = _game.Delays(action, skin);
            for (int i = 0; i < delays.Count; i++)
            {
                if (elapsed < delays[i]) return i;
                elapsed -= delays[i];
            }
            return Math.Max(0, delays.Count - 1);
        }
        return _previewFrame;
    }

    private bool Beauty => _page is CashShopPage.BeautyHair or CashShopPage.BeautyFace;

    private void BuildList(GameObject root)
    {
        if (Beauty)
            BuildBeauty(root);
        else
        {
            AddPicture(root, "cashshop_list_bg.png", "listBgX", "listBgY", "listBgW", "listBgH");
            AddPicture(root, "cashshop_bg_list.png", "bgListX", "bgListY", "bgListW", "bgListH");
        }
        root.AddChild(_cards);
        _noResult = new GameObject { NoHit = true };
        _noResult.Add(new Rect(new Rectangle(L("noResultX"), L("noResultY"), L("noResultW"), L("noResultH"))));
        _noResult.Add(new Picture(Art("cashshop_no_result.png")));
        root.AddChild(_noResult);
        ApplyFilter();
    }

    private void AddCard(GameObject root, CashShopItem item, Rectangle box)
    {
        var cell = new GameObject();
        cell.Add(new Rect(box));
        cell.Add(new CardBack(() => _selectedId == item.Id));
        cell.Add(new ItemTip(() => item.Id));
        cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => OnCardClick(item.Id) });

        var icon = new GameObject { NoHit = true };
        icon.Add(new Rect(new Rectangle(L("iconX"), L("iconBottom") - L("iconSize"), L("iconSize"), L("iconSize"))));
        icon.Add(new InvItem(() => _game.Items[item.Id].Image, fill: true));
        cell.AddChild(icon);

        var name = new GameObject { NoHit = true };
        name.Add(new Rect(new Rectangle(L("nameX"), L("nameY"), L("cardW"), L("textH"))));
        name.Add(new CenterText(() => _game.Items[item.Id].Name, TextInk, L("nameFont"), true, L("nameStep")));
        cell.AddChild(name);

        var price = new GameObject();
        price.Add(new Rect(new Rectangle(L("priceButtonX"), L("priceButtonY"), L("priceButtonW"), L("priceButtonH"))));
        price.Add(new ItemTip(() => item.Id));
        price.Add(new Button { Kind = ButtonKind.Click, OnClick = () => OpenCheckout(item) });
        price.Add(new Image("ui/cashshop_item_price"));
        price.Add(new CenterText(() => item.Price.ToString("#,##0"), TextInk, L("priceFont")));
        cell.AddChild(price);

        root.AddChild(cell);
    }

    private void BuildBeauty(GameObject root)
    {
        AddPicture(root, "cashshop_beauty_bg.png", "beautyBgX", "beautyBgY", "beautyBgW", "beautyBgH");
        AddPicture(root, "cashshop_beauty_list.png", "beautyListX", "beautyListY", "beautyListW", "beautyListH");

        var title = new GameObject { NoHit = true };
        title.Add(new Rect(new Rectangle(L("beautyTitleX"), L("beautyTitleY"), L("beautyTitleW"), L("beautyTitleH"))));
        string text = SkinPage ? "Skin Tones" : _tab == 1 ? "Royal Face Coupon" : "Royal Hair Coupon";
        title.Add(new LeftText(text, TextInk, L("beautyTitleFont")));
        root.AddChild(title);
    }

    private void AddListScrollBar()
    {
        string key = Beauty ? "beautyScroll" : "listScroll";
        for (int i = 0; i < 3; i++) Art($"cashshop_beauty_scroll_thumb{i}.png");
        var bar = new ScrollBar(
            () => (float)_firstRow / _maxRow,
            value => ScrollList((int)MathF.Round(value * _maxRow)),
            () => _maxRow > 0,
            Art("cashshop_beauty_scroll_base.png"), "ui/cashshop_beauty_scroll_thumb", L(key + "ThumbH"));
        _listBar = bar;
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(L(key + "X"), L(key + "Y"), L(key + "W"), L(key + "H"))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => bar.Grab(Scene.LastClick.Y) });
        o.Add(bar);
        _cards.Parent!.AddChild(o);
    }

    private bool Matches(string name) => _search.Length == 0 || name.Contains(_search, StringComparison.OrdinalIgnoreCase);

    private void AddBeautyCard(GameObject root, CashShopLook look, Rectangle box, bool face)
    {
        _game.LoadCosmeticStand1(look.Cosmetic, face); // this card's doll wears the look: load its stand1 art now
        var cell = new GameObject();
        cell.Add(new Rect(box));
        cell.Add(new CardBack(() => _selectedId == look.ItemId));
        cell.Add(new ItemTip(() => look.ItemId));
        cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => OnBeautyCardClick(look.ItemId, () => ToggleBeautyPreview(look, face)) });

        var price = AddBeautyContents(cell, () => BeautyChara(look, face), look.Name, look.Price.ToString("#,##0"));
        price.Add(new ItemTip(() => look.ItemId));
        price.Add(new Button { Kind = ButtonKind.Click, OnClick = () => OpenCheckout(CatalogItem(look.ItemId)!) });
        root.AddChild(cell);
    }

    private void PreviewSkin(int? skin)
    {
        int old = _cart.FindIndex(ItemData.IsSkinItem);
        int id = skin.HasValue ? ItemData.SkinItem(skin.Value) : 0;
        if (skin.HasValue && _game.Chara is { } chara && CashShop.CanBuySkin(chara, id))
        {
            if (!PutLookInCart(old, id)) return;
        }
        else if (old >= 0) _cart.RemoveAt(old);
        _previewSkin = skin;
        _selectedId = id;
        RebuildPreviewChara();
        Dirty = true;
    }

    private void AddSkinCard(int skin, Rectangle box)
    {
        _game.LoadSkinStand1(skin);
        var cell = new GameObject();
        cell.Add(new Rect(box));
        int id = ItemData.SkinItem(skin);
        cell.Add(new CardBack(() => _selectedId == id));
        cell.Add(new ItemTip(() => id));
        cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => OnBeautyCardClick(id, () => PreviewSkin(_previewSkin == skin ? null : skin)) });
        var price = AddBeautyContents(cell, () => PreviewChara(skin), ItemData.SkinName(skin),
            skin == 0 ? "Free" : CashShop.SkinPrice.ToString("#,##0"));
        price.Add(new ItemTip(() => id));
        price.Add(new Button
        {
            Kind = ButtonKind.Click,
            OnClick = () =>
        {
            if (skin == 0) PreviewSkin(0);
            else if (_game.Chara is { } chara && !CashShop.CanBuySkin(chara, id))
            {
                _noticeText = "You already own this skin.";
                Dirty = true;
            }
            else OpenCheckout(CatalogItem(id)!);
        }
        });
        _cards.AddChild(cell);
    }

    private GameObject AddBeautyContents(GameObject cell, Func<CharaSlot?> preview, string caption, string cost)
    {
        var doll = new GameObject { NoHit = true };
        doll.Add(new Rect(new Rectangle(L("beautyDollDx"), L("beautyDollDy"), 1, 1)));
        doll.Add(new AvatarPreview(_game, "stand1", false, () => 0, preview, L("beautyDollScale") / 100f));
        cell.AddChild(doll);

        var name = new GameObject { NoHit = true };
        name.Add(new Rect(new Rectangle(L("beautyNameX"), L("beautyNameY"), L("beautyNameW"), L("beautyNameH"))));
        name.Add(new CenterText(() => caption, TextInk, L("beautyNameFont")));
        cell.AddChild(name);

        var price = new GameObject();
        price.Add(new Rect(new Rectangle(L("beautyPriceButtonX"), L("beautyPriceButtonY"), L("beautyPriceButtonW"), L("beautyPriceButtonH"))));
        price.Add(new Image("ui/cashshop_item_price"));
        price.Add(new CenterText(() => cost, TextInk, L("beautyPriceFont")));
        cell.AddChild(price);
        return price;
    }

    private void OnBeautyCardClick(int id, Action toggle)
    {
        if (ConsumeDoubleClick(id))
        {
            toggle();
            return;
        }
        _selectedId = id;
        _lastClickId = id;
        _lastClickMs = _game.TimeMs;
    }

    private void ToggleBeautyPreview(CashShopLook look, bool face)
    {
        int oldIndex = LookCartIndex(face);
        if (oldIndex >= 0 && _cart[oldIndex] == look.ItemId)
        {
            _cart.RemoveAt(oldIndex);
            if (face) _previewFace = 0;
            else _previewHair = 0;
            RebuildPreviewChara();
            Dirty = true;
            return;
        }
        PreviewBeauty(look, face);
    }

    private bool PutLookInCart(int oldIndex, int id)
    {
        if (oldIndex >= 0) _cart[oldIndex] = id;
        else if (_cart.Count < L("cartSlots")) _cart.Add(id);
        else
        {
            _noticeText = "The cart is full.";
            Dirty = true;
            return false;
        }
        return true;
    }

    private void PreviewBeauty(CashShopLook look, bool face)
    {
        if (!PutLookInCart(LookCartIndex(face), look.ItemId)) return;
        if (face) _previewFace = look.Cosmetic;
        else _previewHair = look.Cosmetic;
        _selectedId = look.ItemId;
        RebuildPreviewChara();
        Dirty = true;
    }

    private int LookCartIndex(bool face)
    {
        var looks = face ? _game.CashShop.Faces : _game.CashShop.Hairs;
        return _cart.FindIndex(id => looks.Any(look => look.ItemId == id));
    }

    private CharaSlot? BeautyChara(CashShopLook look, bool face)
    {
        var chara = PreviewChara();
        if (chara == null) return null;
        if (face) chara.Face = look.Cosmetic;
        else chara.Hair = look.Cosmetic;
        return chara;
    }

    private void BuildTopBar(GameObject root)
    {
        AddPicture(root, "cashshop_bg_search.png", "bgSearchX", "bgSearchY", "bgSearchW", "bgSearchH");
        AddPicture(root, "cashshop_bg_cash.png", "bgCashX", "bgCashY", "bgCashW", "bgCashH");
        AddPicture(root, "cashshop_bg_maplepoint.png", "bgMaplePointX", "bgMaplePointY", "bgMaplePointW", "bgMaplePointH");
        AddPicture(root, "cashshop_bg_mileage.png", "bgMileageX", "bgMileageY", "bgMileageW", "bgMileageH");

        var field = new GameObject();
        _searchBox = new Rectangle(L("searchBoxX"), L("searchBoxY"), L("searchBoxW"), L("searchBoxH"));
        field.Add(new Rect(_searchBox));
        _searchField = new TextField(_lay) { Ink = TextInk };
        _searchField.SetText(_search);
        field.Add(_searchField);
        field.Add(new Button { Kind = ButtonKind.Silent, OnClick = () => _searchField.Focus(_game.ReadKeyboard()) });
        root.AddChild(field);

        AddButton(root, "cashshop_search.png", "searchButtonX", "searchButtonY", "searchButtonW", "searchButtonH",
            () => _searchField.Focus(_game.ReadKeyboard()));

        AddText(root, () => $"Mesos {_game.Meso:#,##0}", "cashValueX", "cashValueY", "cashValueW", "cashValueH");
        AddText(root, () => "0", "mapleValueX", "mapleValueY", "mapleValueW", "mapleValueH");
        AddText(root, () => "0", "mileageValueX", "mileageValueY", "mileageValueW", "mileageValueH");

        AddButton(root, "cashshop_exit.png", "exitX", "exitY", "exitW", "exitH", Close);
        AddDisabled(root, "cashshop_help_disabled.png", "helpX", "helpY", "helpW", "helpH");
        AddDisabled(root, "cashshop_probability_disabled.png", "probX", "probY", "probW", "probH");
        AddDisabled(root, "cashshop_coupon_disabled.png", "couponX", "couponY", "couponW", "couponH");
    }

    // Keep the original tab IDs when empty categories disappear. Search only filters the cards.
    private List<(int Id, string Name)> VisibleTabs()
    {
        if (Beauty)
        {
            var tabs = new List<(int, string)>();
            if (_game.CashShop.Hairs.Any(h => h.Price > 0)) tabs.Add((0, "Hair Styles"));
            if (_game.CashShop.Faces.Any(f => f.Price > 0)) tabs.Add((1, "Faces"));
            tabs.Add((SkinTab, "Skin Tones"));
            return tabs;
        }
        string group = _page == CashShopPage.Utility ? "Utility" : "Fashion";
        return _game.CashShop.Items.Where(i => i.Group == group).Select(i => i.Tab).Distinct()
            .Select(name => (Id: CashShopCatalog.TabIndex(group, name), Name: name)).OrderBy(t => t.Id).ToList();
    }

    private void BuildBottom(GameObject root, List<(int Id, string Name)> tabs)
    {
        AddPicture(root, $"cashshop_menu_{GroupId()}.png", "navBgX", "navBgY", "navBgW", "navBgH");

        foreach (int group in GroupIds)
        {
            bool current = group == GroupId();
            // WZ 的 menu/100/<组>/disabled 是 uol normal，和 normal 同像素；禁用分组只画图、不注册点击。
            bool live = group is 500 or 600 or 700;
            string suffix = current ? "_sel" : "";
            string xKey = current ? $"group{group}SelX"
                : group == 600 && GroupId() == 700 ? "group600XBeauty"
                : $"group{group}X";
            string yKey = current ? $"group{group}SelY" : $"group{group}Y";
            string wKey = current ? $"group{group}SelW" : $"group{group}W";
            string hKey = current ? $"group{group}SelH" : $"group{group}H";
            var tab = new GameObject();
            tab.Add(new Rect(new Rectangle(L(xKey), L(yKey), L(wKey), L(hKey))));
            if (live)
                tab.Add(new Button { Kind = ButtonKind.Click, OnClick = () => SetGroup(group) });
            tab.Add(new Picture(Art($"cashshop_group_{group}{suffix}.png")));
            root.AddChild(tab);
        }

        int x = L("subX");
        foreach (var (id, name) in tabs)
        {
            int width = L($"sub{GroupId()}W{id}");
            bool selected = _tab == id;
            var tab = new GameObject();
            tab.Add(new Rect(new Rectangle(x, L("subY"), width, L("subH"))));
            tab.Add(new Button { Kind = ButtonKind.Click, OnClick = () => SetTab(id) });
            tab.Add(new CenterText(() => name, selected ? new Color(132, 39, 255) : new Color(94, 113, 117),
                L("subFont"), bold: selected));
            root.AddChild(tab);
            x += width + L("subGap");
        }
    }

    private void SetGroup(int group)
    {
        _page = group switch
        {
            500 => CashShopPage.Utility,
            600 => CashShopPage.Fashion,
            _ => CashShopPage.BeautyHair,
        };
        _tab = group == 500 ? 2 : 0;
        _selectedId = 0;
        _firstRow = 0;
        Dirty = true;
    }

    private void SetTab(int tab)
    {
        SelectTab(tab);
        Dirty = true;
    }

    private void SelectTab(int tab)
    {
        _tab = tab;
        if (_page is CashShopPage.BeautyHair or CashShopPage.BeautyFace)
            _page = tab == 1 ? CashShopPage.BeautyFace : CashShopPage.BeautyHair;
        _selectedId = 0;
        _firstRow = 0;
    }

    private int GroupId() => _page switch
    {
        CashShopPage.Utility => 500,
        CashShopPage.Fashion => 600,
        _ => 700,
    };

    private int Columns => L(Beauty ? "beautyCols" : "gridCols");
    private int VisibleRows => L(Beauty ? "beautyRows" : "gridRows");
    private int MatchCount => SkinPage ? _skinMatches.Count : Beauty ? _beautyMatches.Count : _itemMatches.Count;

    private void ApplyFilter()
    {
        _skinMatches.Clear();
        _beautyMatches.Clear();
        _itemMatches.Clear();
        if (!Beauty)
        {
            string group = _page == CashShopPage.Utility ? "Utility" : "Fashion";
            foreach (var item in _game.CashShop.Items)
                if (item.Group == group && CashShopCatalog.TabIndex(group, item.Tab) == _tab && Matches(_game.Items[item.Id].Name))
                    _itemMatches.Add(item);
        }
        else if (SkinPage)
        {
            for (int skin = 0; skin < CharaSlot.SkinCount; skin++)
                if (Matches(ItemData.SkinName(skin))) _skinMatches.Add(skin);
        }
        else if (_tab < 2)
        {
            foreach (var look in _tab == 1 ? _game.CashShop.Faces : _game.CashShop.Hairs)
                if (look.Price > 0 && Matches(look.Name)) _beautyMatches.Add(look);
        }

        _maxRow = Math.Max(0, (MatchCount + Columns - 1) / Columns - VisibleRows);
        _firstRow = Math.Clamp(_firstRow, 0, _maxRow);
        if (_maxRow > 0 && _listBar == null) AddListScrollBar();
        if (_listBar != null)
        {
            _listBar.Release();
            _listBar.Owner.Enabled = _maxRow > 0;
        }
        _noResult!.Enabled = _search.Length > 0 && MatchCount == 0;
        if (MatchCount > 0) LoadCardArt();
        BuildRows();
    }

    private void ScrollList(int row)
    {
        if (row == _firstRow) return;
        _firstRow = row;
        BuildRows();
    }

    // Keep the focused search field and the dragged thumb alive when replacing cards.
    private void BuildRows()
    {
        _cards.Clear();
        int cols = Columns, first = _firstRow * cols;
        int count = Math.Min(MatchCount - first, cols * VisibleRows);
        int w = L(Beauty ? "beautyCardW" : "cardW"), h = L(Beauty ? "beautyCardH" : "cardH");
        int x = L(Beauty ? "beautyCardX" : "listX"), y = L(Beauty ? "beautyCardY" : "listY");
        int dx = w + L(Beauty ? "beautyCardGapX" : "gapX"), dy = h + L(Beauty ? "beautyCardGapY" : "gapY");
        for (int i = 0; i < count; i++)
        {
            var box = new Rectangle(x + i % cols * dx, y + i / cols * dy, w, h);
            if (SkinPage) AddSkinCard(_skinMatches[first + i], box);
            else if (Beauty) AddBeautyCard(_cards, _beautyMatches[first + i], box, _tab == 1);
            else AddCard(_cards, _itemMatches[first + i], box);
        }
    }

    private void AddPicture(GameObject root, string file, string x, string y, string w, string h) =>
        AddPictureAt(root, file, L(x), L(y), L(w), L(h));

    private void AddPictureAt(GameObject root, string file, int x, int y, int w, int h)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Picture(Art(file)));
        root.AddChild(o);
    }

    private void AddDisabled(GameObject root, string file, string x, string y, string w, string h) =>
        AddPicture(root, file, x, y, w, h);

    private void AddDisabledDim(GameObject root, string file, string x, string y, string w, string h)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(L(x), L(y), L(w), L(h))));
        var pic = new Picture(Art(file));
        pic.Tint = new Color(120, 120, 120);
        o.Add(pic);
        root.AddChild(o);
    }

    private void AddButton(GameObject root, string file, string x, string y, string w, string h, Action onClick)
    {
        root.AddChild(FixedButton(new Rectangle(L(x), L(y), L(w), L(h)), Art(file), onClick));
    }

    private void AddStateButton(GameObject root, string stem, string x, string y, string w, string h, Action onClick)
    {
        root.AddChild(ImageButton(new Rectangle(L(x), L(y), L(w), L(h)), ButtonArt(stem), onClick));
    }

    private void AddText(GameObject root, Func<string> text, string x, string y, string w, string h)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(L(x), L(y), L(w), L(h))));
        o.Add(new CenterText(text, TextInk, L("valueFont")));
        root.AddChild(o);
    }

    // The preview actor draws the live mover action and the temporary
    // character. Its owner rect top-left is the feet point, like AvatarPreview.
    private sealed class PreviewDoll : Component, IDrawable
    {
        private readonly CashShopWindow _owner;
        public PreviewDoll(CashShopWindow owner) => _owner = owner;

        public void Draw(UiGfx gfx)
        {
            var r = Owner.Get<Rect>()!.Screen;
            var chara = _owner._previewChara;
            string action = _owner._preview.Action;
            int skin = chara?.Skin ?? 0;
            var pet = _owner._previewPet;
            // the pet stands behind the actor, as in the world; on the back of a climbing actor it is drawn over him
            if (pet is { OnBack: false }) DrawPet(pet, r);
            _owner._game.DrawAvatarOnScreen(r.X, r.Y, action, _owner.PreviewFrame(action, skin),
                _owner._preview.FacingRight, chara);
            if (pet is { OnBack: true }) DrawPet(pet, r);
        }

        private void DrawPet(PetView pet, Rectangle feet) => _owner._game.DrawPetOnScreen(pet, feet.X, feet.Y, _owner._preview.X, _owner._preview.Y);
    }

    private sealed class CardBack : Component, IDrawable
    {
        private readonly Func<bool> _selected;
        public CardBack(Func<bool> selected) => _selected = selected;

        public void Draw(UiGfx gfx)
        {
            bool lit = _selected() || Inside(gfx.Hovered, Owner);
            gfx.Sb.Draw(gfx.Tex(lit ? "ui/cashshop_item_bg_main.png" : "ui/cashshop_item_bg.png"),
                Owner.Get<Rect>()!.Screen, Color.White);
        }

        private static bool Inside(GameObject? o, GameObject owner)
        {
            for (var p = o; p != null; p = p.Parent)
                if (p == owner) return true;
            return false;
        }
    }

    private sealed class CenterText : Component, IDrawable
    {
        private readonly Func<string> _text;
        private readonly Color _ink;
        private readonly int _font;
        private readonly bool _wrap;
        private readonly bool _bold;
        private readonly int _step;
        public CenterText(Func<string> text, Color ink, int font, bool wrap = false, int step = 0, bool bold = false)
        {
            _text = text;
            _ink = ink;
            _font = font;
            _wrap = wrap;
            _bold = bold;
            _step = step;
        }

        public void Draw(UiGfx gfx)
        {
            var r = Owner.Get<Rect>()!.Screen;
            if (!_wrap)
            {
                var tex = FitSized(gfx, _text(), r.Width, _font, _bold);
                gfx.Sb.Draw(tex, new Vector2(r.X + (r.Width - tex.Width) / 2, r.Y + (r.Height - tex.Height) / 2), _ink);
                return;
            }

            var lines = gfx.Ui.Wrap(_text(), r.Width, _font);
            int y = r.Y;
            foreach (string line in lines)
            {
                var tex = FitSized(gfx, line, r.Width, _font);
                gfx.Sb.Draw(tex, new Vector2(r.X + (r.Width - tex.Width) / 2, y), _ink);
                y += _step;
            }
        }
    }

    private sealed class LeftText : Component, IDrawable
    {
        private readonly Func<string> _text;
        private readonly Color _ink;
        private readonly int _font;
        public LeftText(string text, Color ink, int font) { _text = () => text; _ink = ink; _font = font; }

        public void Draw(UiGfx gfx)
        {
            var r = Owner.Get<Rect>()!.Screen;
            var tex = FitSized(gfx, _text(), r.Width, _font);
            gfx.Sb.Draw(tex, new Vector2(r.X, r.Y + (r.Height - tex.Height) / 2), _ink);
        }
    }

    private static Texture2D FitSized(UiGfx gfx, string text, int width, int font, bool bold = false)
    {
        var full = gfx.Ui.GetSized(text, font, bold);
        if (full.Width <= width) return full;
        while (text.Length > 0 && gfx.Ui.GetSized(text + "..", font, bold).Width > width) text = text[..^1];
        return gfx.Ui.GetSized(text + "..", font, bold);
    }
}

public partial class MushTownGame
{
    // The cash shop window is a separate class; these two writes stay behind
    // the game's own save and log rules.
    internal void CashShopLog(string line) => GameLog(line);
    internal void CashShopSave() => SaveChara();
}
