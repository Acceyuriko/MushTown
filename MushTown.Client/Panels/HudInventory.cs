using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

using CashShopData = MushTown.Shared.CashShop;

namespace MushTown.Client;

// The inventory window: the official MapleStory art (UIInventory.img).
// Two official forms: the small window (242x593) and the wide one
// (800x546) that the "+" button opens; the "-" button goes back.
public partial class MushTownGame
{
    private const int TabCount = 6;

    // Every number of this window lives in layouts/panel-inventory.json.
    private static readonly PanelLayout _invLay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-inventory.json"));
    // The Utility popup is a cash shop feature; its numbers live with the shop.
    private static readonly PanelLayout _cashLay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-cashshop.json"));
    private readonly TextField _cashUseField = new(_cashLay) { Limit = 12, Ink = new Color(48, 48, 48) };
    private int _cashUseId;
    private string _cashUseNotice = "";
    private int _craPieceId;
    private int _craPiecePicked;
    private string _craPieceNotice = "";
    // The one-modal notice of the pet paths: the three-pet limit, or a CASH bag with no room for a pet's equipment. Both the
    // drop and the sale of a pet say the same thing, so the text lives here.
    internal const string CashBagFullText = "Your CASH bag is full.";
    internal const string BagFullText = "Your bag is full."; // a worn piece or fashion has no room in EQUIP / DEC
    private const string PetSlotsFullText = "You can equip up to three pets.";
    private string _petNotice = "";

    // Player drop quantity: the hand's bag kind/id, or mesos, while the popup is open.
    private readonly TextField _dropQtyField = new(_shopLay) { DigitsOnly = true, Limit = 11, Ink = Color.Black };
    private int _dropQtyId;
    private bool _dropQtyMeso;
    private long _dropQtyPrice; // the own price of the stack being dropped (0 = an ordinary stack)
    private bool DropQtyOpen => _dropQtyMeso || _dropQtyId != 0;
    private bool CursorFree => (DropQtyOpen || _hand.Empty) && !Holding;

    // Something rides the mouse: a held bag cell, a worn piece or skin, or a picked-up target.
    private bool HandFull => !_hand.Empty || Holding;
    private string _dropQtyKind = "";
    private int _dropWheel;
    private bool _showHeldDropCell; // staging only: keep the held stack visible in the bag

    private bool _invWide; // the wide window is open
    private bool _invPlaced; // the window took the spot from the layout file

    private int InvW => _invWide ? _invLay.Get("wExpanded", 800) : _invLay.Get("w", 242);
    private int InvH => _invWide ? _invLay.Get("hExpanded", 546) : _invLay.Get("h", 593);
    private Rectangle InvRect() => new(0, 0, InvW, InvH);
    private Rectangle InvTitleRect() => new(0, 0, InvW, _invLay.Get("titleH", 28));

    // The official slot grid (UIInventory.img pos): 42px cells, pitch 46,
    // the first cell at (28,101). The small window shows 4 columns, the
    // wide one 16.
    private int InvCols => _invWide ? _invLay.Get("colsWide", 16) : _invLay.Get("cols", 4);
    private int InvPageCols => _invLay.Get("pageCols", 4);
    private int InvPageGapX => _invLay.Get("pageGapX", 2);
    private int InvRows => _invLay.Get("rows", 8);
    private Rectangle InvGridRect()
    {
        int pitch = _invLay.Get("cellPitch", 46);
        int size = _invLay.Get("cellSize", 42);
        var last = InvCell(InvCols - 1);
        return new Rectangle(_invLay.Get("gridX", 28), _invLay.Get("gridY", 101),
            last.Right, (InvRows - 1) * pitch + size);
    }
    private Rectangle InvCell(int cell)
    {
        int pitch = _invLay.Get("cellPitch", 46);
        int size = _invLay.Get("cellSize", 42);
        int col = cell % InvCols;
        int page = col / InvPageCols;
        int x = page * (InvPageCols * pitch + InvPageGapX) + (col % InvPageCols) * pitch;
        return new Rectangle(x, (cell / InvCols) * pitch, size, size);
    }

    // The visible cells: small 4x8, wide 16x8.
    private int InvVisible => InvCols * InvRows;

    // How many rows the tab actually uses: the last filled cell decides, so
    // the small window never scrolls past its last item into empty rows.
    private int InvUsedRows(string kind)
    {
        var chara = _save?.Slots[_slot];
        if (kind == "" || chara == null) return 0;
        return InventoryScroll.UsedRows(InvCols, i => Inventory.SlotId(chara, kind, i));
    }

    // The last row the small window may show first. The wide form shows all
    // 128 cells, so it never scrolls.
    private int InvScrollMax(string kind) =>
        _invWide ? 0 : InventoryScroll.MaxRow(InvUsedRows(kind), InvRows);

    // Keep the remembered row legal after the contents or the tab changed.
    private void InvClampScroll()
    {
        if (!_showInv || _invWide) return;
        int max = InvScrollMax(TabKind(_invTab));
        _invScroll[_invTab] = Math.Clamp(_invScroll[_invTab], 0, max);
    }

    // The official scrollbar: the small window's track at (214,99), the wide
    // one at (769,99). A disabled track draws no thumb.
    private GameObject InvScrollBar()
    {
        int tab = _invTab;
        string kind = TabKind(tab);
        string prefix = InvArtPrefix();
        int thumbH = _invLay.Get("scrollThumbH", 28);
        var bar = new ScrollBar(
            () => (float)_invScroll[tab] / InvScrollMax(kind),
            value => _invScroll[tab] = (int)MathF.Round(value * InvScrollMax(kind)),
            () => InvScrollMax(kind) > 0,
            $"ui/{prefix}_scroll_base.png", $"ui/{prefix}_scroll_thumb", thumbH);
        _invBar = bar;
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(
            _invWide ? _invLay.Get("scrollWideX", 769) : _invLay.Get("scrollX", 214),
            _invLay.Get("scrollY", 99),
            _invLay.Get("scrollW", 5),
            _invLay.Get("scrollH", 368))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => bar.Grab(_uiScene.LastClick.Y) });
        o.Add(bar);
        return o;
    }

    // The wheel scrolls the open inventory while the mouse is over its grid:
    // one notch is three rows.
    private void UpdateInvWheel(int gx, int gy)
    {
        int wheel = _hud.Input.Wheel;
        bool over = _showInv && RootOf(_uiScene.Hovered) == _invHost
            && InvGridScreenRect().Contains(gx, gy);
        if (!over) { _invWheel = wheel; return; }
        int notches = (wheel - _invWheel) / 120;
        _invWheel = wheel;
        if (notches == 0) return;
        int max = InvScrollMax(TabKind(_invTab));
        if (max == 0) return; // the wide form and short tabs keep their saved row
        _invScroll[_invTab] = InventoryScroll.WheelRow(_invScroll[_invTab], notches, max);
    }

    private Rectangle InvGridScreenRect()
    {
        var r = InvGridRect();
        return new Rectangle(_invPos.X + r.X, _invPos.Y + r.Y, r.Width, r.Height);
    }

    // A bag equip dropped on its matching equipment box goes on. The box must
    // be the front window: a covered slot does not take the drop.
    private bool DropBagOnEquip(int gx, int gy)
    {
        if (_hand.Empty || _hand.Kind != "equip") return false;
        if (WindowFor(HotkeyAction.Equip) is not EquipWindow window
            || !window.Show || !window.EquipmentPage) return false;
        if (RootOf(_uiScene.TopAt(gx, gy)) != window.Host) return false;
        if (window.SlotAt(gx, gy) is not { } slot
            || !EquipSlots.Accepts(slot, _hand.Id, _items)) return false;
        if (Chara is not { } chara) return false;
        int box = EquipSlots.BoxNumber(_items[_hand.Id].Slot, slot);
        if (!Progression.TryWearPiece(chara, _hand.Uid, _items, out var reason, box))
        {
            if (reason == Progression.DuplicateEquipText)
            {
                LogEvent(reason);
                _hand.Return();
                return true; // swallow the click so it does not pick up the worn item underneath
            }
            return false;
        }
        FinishWornDrop();
        return true;
    }

    // A DEC coupon or fashion dropped on its deco box goes on. The box must
    // be the front window and the item must fill that box.
    private bool DropBagOnCashSlot(int gx, int gy)
    {
        if (_hand.Empty || _hand.Kind != "dec") return false;
        if (WindowFor(HotkeyAction.Equip) is not EquipWindow window
            || !window.Show || !window.CashPage) return false;
        if (RootOf(_uiScene.TopAt(gx, gy)) != window.Host) return false;
        if (window.SlotAt(gx, gy) is not { } slot
            || EquipSlots.CashBox(_hand.Id, _items) != slot) return false;
        if (Chara is not { } chara || !Progression.WearCash(chara, _hand.Id, _items)) return false;
        FinishWornDrop();
        return true;
    }

    // A CASH bag pet dropped on an empty pet box of the Pet page goes there (the bag keeps its individual UID). A box that
    // already holds a pet refuses and the hand keeps the pet. The box must be the front window.
    private bool DropBagOnPetSlot(int gx, int gy)
    {
        if (_hand.Empty || _hand.Kind != "cash" || _hand.Uid == 0 || _hand.Id / 10000 != 500) return false;
        if (WindowFor(HotkeyAction.Equip) is not EquipWindow window || !window.Show) return false;
        if (RootOf(_uiScene.TopAt(gx, gy)) != window.Host) return false;
        if (window.PetSlotAt(gx, gy) is not { } slot) return false;
        if (Chara is not { } chara || !PetEquipment.WearAt(chara, _hand.Uid, slot)) return false;
        _hand.Return();
        SaveChara();
        window.Dirty = true;
        return true;
    }

    // Pet equipment dropped on a pet's equipment box goes on that pet (the export lists the pets the piece fits). What the pet
    // wore returns to the CASH bag, so the swap never needs a free cell. The box must be the front window.
    private bool DropBagOnPetGear(int gx, int gy)
    {
        if (_hand.Empty || _hand.Kind != "cash") return false;
        if (WindowFor(HotkeyAction.Equip) is not EquipWindow window || !window.Show) return false;
        if (RootOf(_uiScene.TopAt(gx, gy)) != window.Host) return false;
        if (window.PetGearSlotAt(gx, gy) is not { } slot) return false;
        if (Chara is not { } chara || !PetEquipment.WearGear(chara, slot, _hand.Uid, _items)) return false;
        FinishWornDrop();
        return true;
    }

    // A bag USE potion dropped on a pet page auto-potion box registers there (the pets drink it below their threshold).
    // The registration costs nothing: the bottle stays in the bag. A potion of the wrong pool refuses and the hand keeps it.
    // The box must be the front window.
    private bool DropBagOnPetPotion(int gx, int gy)
    {
        if (_hand.Empty || _hand.Kind != "use" || _hand.PetPotionBox != 0) return false; // a carried registration is not a bag drop
        if (WindowFor(HotkeyAction.Equip) is not EquipWindow window || !window.Show) return false;
        if (RootOf(_uiScene.TopAt(gx, gy)) != window.Host) return false;
        if (window.PetPotionAt(gx, gy) is not { } hp) return false;
        if (Chara is not { } chara || !_items.TryGetValue(_hand.Id, out var item) || !PetPotion.Register(chara, hp, item)) return false;
        _hand.Return();
        SaveChara();
        window.Dirty = true;
        return true;
    }

    // A carried auto-potion dropped outside its box or on the bag cancels the registration; the bottles stay in the bag.
    // A click on the equipment window stays with that window (its own box puts the potion back; X and a page switch return
    // it with the registration kept), and a bag cell is left to the hand click below.
    private bool DropPetPotion(int gx, int gy)
    {
        if (_hand.PetPotionBox == 0) return false;
        bool hp = _hand.PetPotionBox == 1;
        if (WindowFor(HotkeyAction.Equip) is EquipWindow window && window.Show
            && RootOf(_uiScene.TopAt(gx, gy)) == window.Host) return false;
        if (_showInv && InvGridScreenRect().Contains(gx, gy) && RootOf(_uiScene.TopAt(gx, gy)) == _invHost) return false;
        ClearPetPotion(hp);
        return true;
    }

    // What both bag drops end with: empty the hand, then the gear change.
    private void FinishWornDrop()
    {
        _hand.Return();
        GearChanged();
    }

    // A bag item clicked into the world leaves the bag. One copy drops at
    // once; a stack first asks how many through the shared NPC-shop box.
    private bool DropBagOnWorld()
    {
        if (_hand.Empty) return false;
        var chara = _save?.Slots[_slot];
        if (chara == null) return false;
        if (_hand.Kind == "equip" && Inventory.FindBagPiece(chara, _hand.Uid) is { IsTrace: true }) return false; // an equipment trace cannot be dropped: the hand keeps it
        var stack = Inventory.PricedAt(chara, _hand.Kind!, _hand.Cell); // the held ETC cell has its own price and count
        int count = stack?.Count ?? Inventory.Count(chara, _hand.Kind!, _hand.Id);
        if (count == 0) return false;
        if (count == 1 || _hand.Kind == "equip" || (_hand.Kind == "cash" && _hand.Uid != 0)) // equipment drops one piece at a time: the held one
        {
            DropFromBag(chara, _hand.Kind!, _hand.Id, 1, _hand.Uid, stack?.Price ?? 0);
            return true;
        }
        _dropQtyPrice = stack?.Price ?? 0;
        _dropQtyMeso = false;
        _dropQtyKind = _hand.Kind!;
        _dropQtyId = _hand.Id;
        _dropWheel = _hud.Input.Wheel;
        _dropQtyField.SetText("1");
        _dropQtyField.ReplaceOnType = true;
        _dropQtyField.Focus(_readKeyboard());
        BuildInvScene();
        _invBuilt = true;
        return true;
    }

    // The bag's coin button: the same popup as a held stack, with the meso
    // balance as its max.
    private void OpenMesoDrop()
    {
        if (Meso <= 0) return;
        if (!_hand.Empty) _hand.Return();
        _dropQtyMeso = true;
        _dropQtyId = 0;
        _dropQtyKind = "";
        _dropWheel = _hud.Input.Wheel;
        _dropQtyField.SetText("1");
        _dropQtyField.ReplaceOnType = true;
        _dropQtyField.Focus(_readKeyboard());
        BuildInvScene();
        _invBuilt = true;
    }

    // uid names the one equipment or CASH piece from the hand; stacks drop a count of id.
    internal void DropFromBag(CharaSlot chara, string kind, int id, int count, int uid = 0, long price = 0)
    {
        if (kind == "equip" && ((_items.TryGetValue(id, out var medalDef) && medalDef.Slot == "Me") || MedalCollection.IsMedalId(id)))
        {
            if (Inventory.FindBagPiece(chara, uid) is not { } bagMedal || bagMedal.ItemId != id) return;
            MedalCollection.RecordById(chara, id); // guarantee old/unopened-book medals can be reissued after discard
            if (!Inventory.RemovePiece(chara, uid)) return;
            _hand.Return();
            if (WindowFor(HotkeyAction.Medals) is { } medalWindow) medalWindow.Dirty = true;
            SaveChara();
            string mName = medalDef?.Name ?? id.ToString();
            LogEvent($"discarded {mName} (reissue anytime from the Medal window)");
            return;
        }
        bool online = _network.Client != null && _network.Client.Connected;
        if (!online && _mapSession.Local == null) return;
        var piece = kind == "equip" ? Inventory.FindBagPiece(chara, uid) : null;
        var cashPiece = kind == "cash" && Inventory.IsCashPiece(id) ? Inventory.FindCashPiece(chara, uid) : null;
        if (kind == "cash" && Inventory.IsCashPiece(id) && (cashPiece == null || cashPiece.ItemId != id)) return;
        if (cashPiece != null) count = 1;
        if (piece is { IsTrace: true }) return; // an equipment trace cannot be dropped (the online path too): bag and hand stay as they are
        if (cashPiece is { Gear: { } gear } && !Inventory.CanAdd(chara, "cash", gear.ItemId, 1)) // no room for the equipment
        {
            _hand.Return();
            _petNotice = CashBagFullText;
            BuildInvScene();
            PlaySfx("click");
            return;
        }
        bool eyeThrow = piece == null && cashPiece == null && AltarSacrificeLooks(kind, id, count);
        if (online && !eyeThrow && !_network.SendDropItem(id, count, kind, piece?.Enhance, sacrifice: true, price: price)) return; // send failed: bag stays
        bool removed = kind == "equip" ? Inventory.RemovePiece(chara, uid)
            : price > 0 ? Inventory.RemovePriced(chara, id, price, count)
            : cashPiece != null ? Inventory.RemoveCashPiece(chara, uid) : Inventory.Remove(chara, kind, id, count);
        if (!removed) return;
        if (kind == "setup" && _chairId == id && Inventory.Count(chara, "setup", id) == 0)
            StandUpFromChair();
        if (cashPiece != null) PetEquipment.TakeOffGear(chara, cashPiece); // the pet leaves alone: its equipment stays with the character
        _hand.Return();
        if (eyeThrow) StartEyeThrow(kind, id, count); // the normal throw plays first; judged on landing (GameDrops.ResolveEyeLanding)
        else if (!online)
        {
            if (cashPiece != null) DropCashToGround(cashPiece);
            else DropToGround(kind, id, count, piece, price);
        }
        SaveChara();
        LogEvent($"dropped {_items[id].Name} x{count}");
    }

    // Mesos leave the purse only after the drop goes out; the account itself
    // is client-owned, so the ground pile is the copy everyone can see.
    private void DropMesos(CharaSlot chara, long amount)
    {
        bool online = _network.Client != null && _network.Client.Connected;
        if (!online && _mapSession.Local == null) return;
        if (chara.Mesos < amount) return;
        if (online && !_network.SendDropMesos(amount)) return; // send failed: purse stays
        chara.Mesos -= amount;
        if (!online)
        {
            _mapSession.Local!.DropItem(_mapSession.Id, _mover.X, _mover.Y, "", DropKind.Mesos, 0, 0, amount);
            DrainDrops(_mapSession.Local);
        }
        SaveChara();
        LogEvent($"dropped {amount} mesos");
    }

    private long DropQuantityMax()
    {
        var chara = _save?.Slots[_slot];
        if (_dropQtyMeso) return chara == null ? 1 : Math.Max(1, chara.Mesos);
        if (chara == null) return 1;
        return Math.Max(1, _dropQtyPrice > 0 ? Inventory.FindPriced(chara, _dropQtyId, _dropQtyPrice)?.Count ?? 0 : Inventory.Count(chara, _dropQtyKind, _dropQtyId));
    }

    private long DropQuantityCount() =>
        Math.Clamp(long.TryParse(_dropQtyField.Text, out long n) ? n : 1, 1, DropQuantityMax());

    private void ClampDropQuantity()
    {
        string text = DropQuantityCount().ToString();
        if (_dropQtyField.Text == text) return;
        _dropQtyField.SetText(text);
        _dropQtyField.ReplaceOnType = true;
    }

    private void ConfirmDropQuantity()
    {
        string kind = _dropQtyKind;
        int id = _dropQtyId;
        long count = DropQuantityCount();
        bool mesos = _dropQtyMeso;
        CloseDropQuantity();
        var chara = _save?.Slots[_slot];
        if (chara == null) return;
        if (mesos) DropMesos(chara, count);
        else if (kind != "") DropFromBag(chara, kind, id, (int)count, price: _dropQtyPrice);
    }

    private void CloseDropQuantity()
    {
        _dropQtyMeso = false;
        _dropQtyId = 0;
        _dropQtyKind = "";
        _dropQtyField.Unfocus();
        BuildInvScene();
        _invBuilt = true;
    }

    private void UpdateDropPopupKeys(KeyboardState kb, float dtMs)
    {
        var key = _dropQtyField.Read(kb, dtMs);
        ClampDropQuantity();
        if (key == FieldKey.Leave) CloseDropQuantity();
        else if (key == FieldKey.Submit) ConfirmDropQuantity();
    }

    private Rectangle DropPopupRect()
    {
        int w = _shopLay.Get("qtyW", 318), h = _shopLay.Get("qtyH", 150);
        return new Rectangle((GameWidth - w) / 2 - _invPos.X, (GameHeight - h) / 2 - _invPos.Y, w, h);
    }

    private Rectangle DropQuantityFieldRect()
    {
        var popup = DropPopupRect();
        return new Rectangle(_invPos.X + popup.X + _shopLay.Get("qtyFieldX", 48),
            _invPos.Y + popup.Y + _shopLay.Get("qtyFieldY", 62),
            _shopLay.Get("qtyFieldW", 200), _shopLay.Get("qtyFieldH", 20));
    }

    private void UpdateDropPopupWheel()
    {
        int delta = _hud.Input.Wheel - _dropWheel;
        _dropWheel = _hud.Input.Wheel;
        if (delta == 0 || !DropQtyOpen) return;
        if (!DropQuantityFieldRect().Contains(_hud.Input.Mouse)) return;
        int step = delta / 120;
        if (step == 0) step = Math.Sign(delta);
        _dropQtyField.SetText(Math.Clamp(DropQuantityCount() + step, 1, DropQuantityMax()).ToString());
        _dropQtyField.ReplaceOnType = true;
    }

    private GameObject DropQuantityPopup()
    {
        var root = new GameObject { Modal = true };
        var block = new GameObject();
        block.Add(new Rect(new Rectangle(-_invPos.X, -_invPos.Y, GameWidth, GameHeight)));
        block.Add(new Button { Kind = ButtonKind.Silent, OnClick = () => { } });
        root.AddChild(block);
        root.AddChild(SysPopUi.BuildQuantity(DropPopupRect(), () => "How many do you want to drop?",
            _dropQtyField, DropQuantityMax, ConfirmDropQuantity, CloseDropQuantity, _shopLay, ReadKeyboard));
        return root;
    }

    private static GameObject PictureAt(string key, int x, int y, int w, int h)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Picture(key));
        return o;
    }

    // A worn item dropped on the bag grid comes off. A worn piece dropped on a cell of the EQUIP tab lands in that cell (a taken
    // cell refuses and the piece stays in hand); anywhere else on the grid it takes the first empty cell. A full bag shows the
    // notice and the item goes back to its box.
    private bool DropWornHeld(int gx, int gy)
    {
        if (!WornHeld) return false;
        if (!_showInv || !InvGridScreenRect().Contains(gx, gy)
            || RootOf(_uiScene.TopAt(gx, gy)) != _invHost) return false;
        DropWornOnCell(_hand.Kind == "worn" && TabKind(_invTab) == "equip" ? BagCellAt(gx, gy) : -1);
        return true;
    }

    // The held worn item comes off into that EQUIP cell (-1: the first empty cell). A taken cell refuses and keeps the item in the hand. A full bag shows the
    // notice and puts the item back (it never left the doll), like the double click in the equipment window: the notice closes with one click.
    private void DropWornOnCell(int cell)
    {
        if (!TakeOffWorn(cell))
        {
            if (WornBagFull())
            {
                _petNotice = BagFullText;
                RaisePanel(PanelId(Feature.Inventory)); // the notice is the bag's: it must not hide behind the equipment window
                BuildInvScene();
                PlaySfx("click");
                ClearWornHand();
            }
            return;
        }
        ClearWornHand();
    }

    // The bag cell (the real index, scroll included) under a screen point on the grid; -1 between cells.
    private int BagCellAt(int gx, int gy)
    {
        var grid = InvGridScreenRect();
        for (int s = 0; s < InvVisible; s++)
        {
            var c = InvCell(s);
            if (new Rectangle(grid.X + c.X, grid.Y + c.Y, c.Width, c.Height).Contains(gx, gy))
                return InventoryScroll.CellIndex(_invWide ? 0 : _invScroll[_invTab], InvCols, s);
        }
        return -1;
    }

    private static string TabKind(int tab) => tab switch
    {
        0 => "equip",
        1 => "use",
        2 => "etc",
        3 => "setup",
        4 => "cash",
        5 => "dec",
        _ => "",
    };

    private GameObject PanelSlot(Rectangle r, string itemKind, Func<int> index, Func<int> count)
    {
        var o = new GameObject();
        o.Add(new Rect(r));
        o.Add(new Slot { OnClick = () => ClickSlot(itemKind, index()) });
        o.Add(new ItemTip(() => count() == 0 ? 0 : ItemId(itemKind, index()), // the empty cell shows no tip
            itemKind == "equip" ? () => _save?.Slots[_slot] is { } chara ? Inventory.PieceAt(chara, index()) : null : null)); // an equip cell is one piece
        Func<int> liveId = () => count() == 0 ? 0 : ItemId(itemKind, index());
        if (itemKind == "dec")
        {
            o.Add(new LookBust(() => CouponBust(liveId()), (gfx, rect, cosmetic) => DrawLookBust(gfx, rect, cosmetic)));
            o.Add(new InvItem(() => CouponBust(liveId()) != 0 ? "" : ItemImage(liveId())));
        }
        else
        {
            // A destroyed piece's trace draws its item icon recoloured pale periwinkle (the same look as the Trace Restoration page).
            Func<UiGfx, string, Texture2D>? paint = itemKind == "equip"
                ? (gfx, path) => _save?.Slots[_slot] is { } chara && Inventory.PieceAt(chara, index()) is { IsTrace: true } ? TraceIcon.Get(gfx, path) : gfx.Tex(path)
                : null;
            o.Add(new InvItem(() => count() == 0 ? "" : ItemImage(ItemId(itemKind, index())), paint: paint));
        }
        if (itemKind == "use") o.Add(new CellTimer(() => ItemImage(liveId()), () => PotionTimer(liveId()))); // the potion cooldown over a potion
        var number = new GameObject { NoHit = true }; // always added: the cell content and the scroll row are read when it draws
        number.Add(new Rect(new Rectangle(
            _invLay.Get("countItemX", 0), _invLay.Get("countItemY", 28),
            _invLay.Get("countItemW", 42), _invLay.Get("countItemH", 11))));
        // 0 draws nothing: an equip cell, and an individual pet or pet equipment in CASH, show no count
        number.Add(new InvNumber(() => itemKind == "equip" || (itemKind == "cash" && CashPieceId(index()) != 0) ? 0 : count(), false, "ui/item_num"));
        o.AddChild(number);
        return o;
    }

    // The icon of an item id; "" for an id this build has no data for
    // (a save may carry an item that was removed from the export).
    private string ItemImage(int id) => _items.TryGetValue(id, out var data) ? data.Image : "";

    // The official gray pill in the small/wide header: used cells / 128. The
    // used number is the white slotNum0 set; the total is the dark slotNum1
    // set, right-aligned to its vector on the right of the baked slash.
    private GameObject InvCount()
    {
        var r = _invWide
            ? new Rectangle(_invLay.Get("countWideX", 710), _invLay.Get("countWideY", 70),
                _invLay.Get("countWideW", 70), _invLay.Get("countWideH", 15))
            : new Rectangle(_invLay.Get("countX", 152), _invLay.Get("countY", 70),
                _invLay.Get("countW", 70), _invLay.Get("countH", 15));
        int usedRight = (_invWide ? _invLay.Get("countUsedWideX", 741) : _invLay.Get("countUsedX", 184)) - r.X;
        int totalRight = (_invWide ? _invLay.Get("countTotalWideX", 768) : _invLay.Get("countTotalX", 210)) - r.X;
        int numH = _invLay.Get("countNumH", 8);
        int gap = _invLay.Get("countGap", 2);
        int top = _invLay.Get("countNumY", 81) - r.Y - numH;
        string kind = TabKind(_invTab);
        var root = new GameObject();
        root.Add(new Rect(r));
        var used = new GameObject { NoHit = true };
        used.Add(new Rect(new Rectangle(0, top, usedRight, numH)));
        used.Add(new InvNumber(() =>
        {
            var chara = _save?.Slots[_slot];
            return chara == null || kind == "" ? 0 : Inventory.Used(chara, kind);
        }, true, zero: true));
        root.AddChild(used);
        var total = new GameObject { NoHit = true };
        total.Add(new Rect(new Rectangle(usedRight + gap, top, totalRight - usedRight - gap, numH)));
        total.Add(new InvNumber(() => Inventory.Capacity, true, "ui/inv_num_total"));
        root.AddChild(total);
        return root;
    }

    // The item a cell stands for: the positional order list of its tab.
    // 0 when the build has no data for that id.
    private int ItemId(string kind, int index)
    {
        var chara = _save?.Slots[_slot];
        if (kind == "" || chara == null) return 0;
        int id = Inventory.SlotId(chara, kind, index);
        return _items.ContainsKey(id) ? id : 0;
    }

    // The pet or pet equipment in that CASH cell (0 = none): an individual piece carries no count.
    private int CashPieceId(int index) => _save?.Slots[_slot] is { } chara ? Inventory.CashPieceAt(chara, index)?.ItemId ?? 0 : 0;

    private void BuildInvScene()
    {
        LoadInvArt();
        InvPlaceFirst();
        InvClampScroll();
        _invPos = ClampPanel(_invPos, InvW, InvH); // keep the window on screen (the wide form is wider)
        _invHost.Clear();
        var body = new GameObject();
        body.Add(new Rect(InvRect())); // no Button: the body swallows, like the legacy fallthrough
        body.Add(new Picture(_invWide ? "ui/invw_backgrnd.png" : "ui/inv_backgrnd.png"));
        string shotName = Path.GetFileNameWithoutExtension(_shot.Path) ?? "";
        if (shotName.StartsWith("cashpets-", StringComparison.Ordinal) || shotName.StartsWith("pet-gear", StringComparison.Ordinal)
            || shotName.StartsWith("pet-labels", StringComparison.Ordinal) || shotName.StartsWith("pet-potion", StringComparison.Ordinal) || shotName.StartsWith("pet-pickup", StringComparison.Ordinal)
            || shotName is "worn-bagfull" or "pet-slots" or "pet-slots-full" or "pet-slots-bagfull" or "shop-pet-bag")
            body.Add(new Label("DEMO DATA", _invLay.Get("demoLabelX", 0), _invLay.Get("demoLabelY", 0), _invLay.Get("demoLabelPx", 0)) { Tint = Color.Yellow });
        string kind = TabKind(_invTab);
        var grid = new GameObject(); // the official slot grid: cell rects are local to it
        grid.Add(new Rect(InvGridRect()));
        body.AddChild(grid);
        for (int s = 0; s < InvVisible; s++)
        {
            int cell = s; // the screen row; the bag index is read live from the scroll row
            Func<int> index = () => InventoryScroll.CellIndex(
                _invWide ? 0 : _invScroll[_invTab], InvCols, cell);
            grid.AddChild(PanelSlot(InvCell(s), kind, index, () =>
            {
                int i = index();
                var chara = _save?.Slots[_slot];
                return kind == "" || chara == null || (!_showHeldDropCell && _hand.Kind == kind && _hand.Cell == i)
                    ? 0
                    : kind == "cash" && Inventory.CashPieceAt(chara, i) != null ? 1
                    : ItemId(kind, i) == 0 ? 0 : Inventory.CountAt(chara, kind, i);
            }));
        }
        body.AddChild(InvScrollBar());
        for (int t = 0; t < TabCount; t++)
        {
            int i = t; // for-loop variables capture shared: copy per tab
            var tab = new GameObject();
            tab.Add(new Rect(TabRect(i)));
            tab.Add(new Button
            {
                LegacyId = "invtab" + i,
                Kind = ButtonKind.Click,
                OnClick = () =>
                {
                    if (!_hand.Empty) _hand.Return(); // the held preview points at the old tab's cells
                    _invTab = i;
                },
            });
            tab.Add(new Picture($"ui/{InvArtPrefix()}_tab_{(i == _invTab ? "s" : "n")}{i}.png", 0, 0));
            body.AddChild(tab);
        }
        body.AddChild(InvCount());
        body.AddChild(PanelButton(InvTitleRect(), "", () => _dragInv = _uiScene.LastClick - _invPos)); // silent, like legacy
        body.AddChild(InvExpandButton()); // the "+" (small) or the "-" (wide)
        body.AddChild(InvSortButton());
        body.AddChild(InvCloseButton());
        var coin = new GameObject(); // purse draws last (bag rows can reach it when the roster grows)
        var coinButton = new GameObject();
        coinButton.Add(new Rect(new Rectangle(_invLay.Get("coinX", 25), _invLay.Get("coinY", 485), 12, 13)));
        coinButton.Add(new Button { Kind = ButtonKind.Click, OnClick = OpenMesoDrop });
        coinButton.Add(new Image($"ui/{InvArtPrefix()}_coin"));
        coin.AddChild(coinButton);
        var meso = new GameObject { NoHit = true };
        meso.Add(new Rect(InvRect()));
        meso.Add(new RightLabel((ui, s) => ui.GetMeso(s),
            () => (_save?.Slots[_slot]?.Mesos ?? 0).ToString("#,##0"),
            _invWide ? _invLay.Get("mesoWideX", 185) : _invLay.Get("mesoX", 213),
            _invWide ? _invLay.Get("mesoWideY", 484) : _invLay.Get("mesoY", 484),
            () => new Color(96, 104, 113)));
        coin.AddChild(meso);
        body.AddChild(coin);
        _invHost.AddChild(body);
        if (_cashUseId != 0) _invHost.AddChild(CashUsePopup());
        if (_craPieceId != 0) _invHost.AddChild(CraPiecePopup());
        if (DropQtyOpen) _invHost.AddChild(DropQuantityPopup());
        if (_petNotice != "") _invHost.AddChild(PetNotice());
        _invBuiltTab = _invTab;
    }

    // The art file prefix: the small window or the wide one.
    private string InvArtPrefix() => _invWide ? "invw" : "inv";

    // The inventory art: loaded once, then the texture cache answers.
    private void LoadInvArt()
    {
        LoadTexture("ui/inv_backgrnd.png");
        LoadTexture("ui/invw_backgrnd.png");
        foreach (string f in new[]
        {
            "talk_dlg_top.png", "talk_dlg_mid.png", "talk_dlg_bottom.png",
            "talk_dlg_nameplate.png", "talk_dlg_dot0.png", "talk_dlg_dot1.png",
            "talk_dlg_btyes_n.png", "talk_dlg_btyes_h.png", "talk_dlg_btyes_p.png",
            "talk_dlg_btno_n.png", "talk_dlg_btno_h.png", "talk_dlg_btno_p.png",
            "talk_dlg_btok_n.png", "talk_dlg_btok_h.png", "talk_dlg_btok_p.png",
            "talk_dlg_btclose_n.png", "talk_dlg_btclose_h.png", "talk_dlg_btclose_p.png",
        })
            LoadTexture("ui/" + f);
        LoadTexture("npc/9010000.png");
        foreach (string p in new[] { "inv", "invw" })
        {
            foreach (string s in new[] { "n", "h", "p" })
                LoadTexture($"ui/{p}_coin_{s}.png");
            // The X, and the expand button: the "+" in the small window, the "-" in the wide one.
            foreach (string b in new[] { "close", p == "inv" ? "plus" : "minus" })
                foreach (string s in new[] { "n", "h", "p" })
                    LoadTexture($"ui/{p}_{b}_{s}.png");
            foreach (string s in new[] { "n", "h", "p" })
                LoadTexture($"ui/{p}_sort_{s}.png");
            LoadTexture($"ui/{p}_scroll_base.png");
            for (int d = 0; d < 3; d++)
                LoadTexture($"ui/{p}_scroll_thumb{d}.png");
            for (int t = 0; t < TabCount; t++)
            {
                LoadTexture($"ui/{p}_tab_s{t}.png");
                LoadTexture($"ui/{p}_tab_n{t}.png");
            }
        }
        for (int d = 0; d < 10; d++)
        {
            LoadTexture($"ui/inv_num{d}.png"); // SLOT used: white slotNum0
            LoadTexture($"ui/inv_num_total{d}.png"); // SLOT total: dark slotNum1
            LoadTexture($"ui/item_num{d}.png"); // item count: black-outlined ItemNo
        }
        foreach (string side in new[] { "nw", "ne", "sw", "se", "n", "s", "w", "e", "c" })
            LoadTexture($"ui/tip_{side}.png"); // the tooltip frame: the stat window loads it too, this one must not depend on that
        foreach (string pop in new[] { "wm_pop_top.png", "wm_pop_mid.png", "wm_pop_bottom.png", "wm_pop_textbox.png" })
            LoadTexture("ui/" + pop);
        foreach (string b in new[] { "wm_pop_yes", "wm_pop_no", "shop_max" })
            foreach (string s in new[] { "n", "h", "p" })
                LoadTexture($"ui/{b}_{s}.png");
    }

    // The official expand button: "+" opens the wide window, "-" goes back.
    private GameObject InvExpandButton()
    {
        int dx = _invWide ? _invLay.Get("minusX", 729) : _invLay.Get("plusX", 193);
        int dy = _invWide ? _invLay.Get("minusY", 8) : _invLay.Get("plusY", 8);
        int w = _invWide ? _invLay.Get("minusW", 19) : _invLay.Get("plusW", 19);
        int h = _invWide ? _invLay.Get("minusH", 19) : _invLay.Get("plusH", 19);
        var o = ArtButton(new Rectangle(dx, dy, w, h),
            $"ui/{InvArtPrefix()}_{(_invWide ? "minus" : "plus")}", ToggleInvWide);
        o.Get<Button>()!.LegacyId = _invWide ? "invmin" : "invplus"; // the hover tick
        return o;
    }

    // The official X (close) button.
    private GameObject InvCloseButton()
    {
        int dx = _invWide ? _invLay.Get("closeWideX", 769) : _invLay.Get("closeX", 211);
        var o = ArtButton(new Rectangle(dx, _invLay.Get("closeY", 4),
                _invLay.Get("closeW", 27), _invLay.Get("closeH", 27)),
            $"ui/{InvArtPrefix()}_close", () =>
            {
                if (!_hand.Empty) _hand.Return();
                _showInv = false;
            });
        o.Get<Button>()!.LegacyId = "x0"; // the hover tick
        return o;
    }

    // The official sort button: sorts only the open tab, from the first cell.
    private GameObject InvSortButton()
    {
        var r = new Rectangle(
            _invWide ? _invLay.Get("sortWideX", 21) : _invLay.Get("sortX", 19),
            _invWide ? _invLay.Get("sortWideY", 67) : _invLay.Get("sortY", 66),
            _invWide ? _invLay.Get("sortWideW", 68) : _invLay.Get("sortW", 22),
            _invWide ? _invLay.Get("sortWideH", 22) : _invLay.Get("sortH", 23));
        var o = ArtButton(r, $"ui/{InvArtPrefix()}_sort", SortInv);
        o.Get<Button>()!.LegacyId = "invsort";
        return o;
    }

    private void SortInv()
    {
        var chara = _save?.Slots[_slot];
        string kind = TabKind(_invTab);
        if (chara == null || kind == "") return;
        if (!_hand.Empty) _hand.Return(); // sorting moves the cells: the held preview must not keep an old index
        Inventory.Sort(chara, kind, _items);
        _invScroll[_invTab] = 0; // the new order starts at the top
    }

    // The window opens at the spot in the layout file; the drag moves it.
    // "wide" in the layout file starts the wide window (the + button opens it too).
    private void InvPlaceFirst()
    {
        if (_invPlaced) return;
        _invPlaced = true;
        if (!HasSavedPanelState(StateInventoryWide))
            _invWide = _invLay.Get("wide", 0) == 1;
        _invPos = new Point(
            _invWide ? _invLay.Get("xExpanded", 283) : _invLay.Get("x", 1114),
            _invWide ? _invLay.Get("yExpanded", 111) : _invLay.Get("y", 45));
    }

    // The "+" opens the wide window, the "-" puts the small one back.
    // The window keeps the spot the player dragged it to.
    private void ToggleInvWide()
    {
        if (!_hand.Empty) _hand.Return(); // the small form hides cells above 31
        _invWide = !_invWide;
        SavePanelState(StateInventoryWide, _invWide);
        BuildInvScene();
        _invBuilt = true;
    }

    // Official tabs: 35x22 art at pitch 37 (small), 128x22 at pitch 130 (wide).
    private Rectangle TabRect(int t)
    {
        int step = _invWide ? _invLay.Get("tabWideStep", 130) : _invLay.Get("tabStep", 37);
        int w = _invWide ? _invLay.Get("tabWideW", 128) : _invLay.Get("tabW", 35);
        return new Rectangle(_invLay.Get("tabX", 11) + step * t, _invLay.Get("tabY", 31),
            w, _invLay.Get("tabH", 22));
    }

    // One inventory slot click, through the hand (pick, drop, wear,
    // swap, double-click drink). Conditional sounds stay explicit here.
    private void ClickSlot(string kind, int index)
    {
        var chara = _save?.Slots[_slot];
        if (chara == null || (kind == "" && _hand.PetPotionBox == 0)) return; // CLI sessions carry no bag; a carried potion still reaches its hand branch
        int id = ItemId(kind, index);
        var act = _hand.Click(chara, kind, id, _items, MaxHpNow(), MaxMpNow(), _timeMs, index);
        if (act == HandAct.Wore)
        {
            SaveChara();
            if (WindowFor(HotkeyAction.Equip) is { } equipWindow) equipWindow.Dirty = true;
            PushBuild();
            PushName();
            PushAppearance();
            PlaySfx("click");
        }
        else if (act == HandAct.Moved)
        {
            PlaySfx("click");
        }
        else if (act == HandAct.Used)
        {
            PlaySfx("click");
            OpenCashUse(id);
        }
        else if (act == HandAct.VStoneOpen)
        {
            PlaySfx("click");
            _vstoneWindow.Open(id);
        }
        else if (act == HandAct.CraPieceOpen)
        {
            PlaySfx("click");
            OpenCraPiece(id);
        }
        else if (act == HandAct.SkinChanged)
        {
            SaveChara();
            if (WindowFor(HotkeyAction.Equip) is { } equipWindow) equipWindow.Dirty = true;
            PlaySfx("click");
        }
        else if (act is HandAct.PetWore or HandAct.PetGearWore or HandAct.PetTakenBack or HandAct.PetGearTakenBack or HandAct.PetPotionCleared)
        {
            SaveChara();
            if (WindowFor(HotkeyAction.Equip) is { } equipWindow) equipWindow.Dirty = true;
            PlaySfx("click");
        }
        else if (act == HandAct.PetBagFull)
        {
            _petNotice = CashBagFullText;
            BuildInvScene();
            PlaySfx("click");
        }
        else if (act == HandAct.PetFull)
        {
            _petNotice = PetSlotsFullText;
            BuildInvScene();
            PlaySfx("click");
        }
        else if (act == HandAct.SitChair)
        {
            SitOnChair(id);
            PlaySfx("click");
        }
        else if (act == HandAct.WearDuplicate)
        {
            LogEvent(Progression.DuplicateEquipText);
            PlaySfx("click");
        }
    }

    private GameObject PetNotice()
    {
        int w = _invLay.Get("petNoticeW", 318), h = _invLay.Get("petNoticeH", 160);
        var box = new Rectangle((GameWidth - w) / 2 - _invPos.X, (GameHeight - h) / 2 - _invPos.Y, w, h);
        var popup = SysPopUi.BuildOk(box, Ui.Wrap(_petNotice, _invLay.Get("petNoticeTextW", 286)),
            ClosePetNotice, _invLay.Get("petNoticeTextY", 34), _invLay.Get("petNoticeLineStep", 17),
            _invLay.Get("petNoticeTextPad", 32), _invLay.Get("petNoticeOkY", 115), _invLay.Get("petNoticeFontPx", 12), _invLay);
        var root = new GameObject { Modal = true };
        root.AddChild(PanelButton(new Rectangle(-_invPos.X, -_invPos.Y, GameWidth, GameHeight), "petnoticeblock", () => { }, ButtonKind.Silent));
        root.AddChild(popup);
        return root;
    }

    private void ClosePetNotice()
    {
        _petNotice = "";
        BuildInvScene();
    }

    // CASH tab double-click: Character Name Change opens the input popup.
    // Every other cash item has no use in this week.
    private void OpenCashUse(int id)
    {
        if (id != 5400000) return;
        _cashUseId = id;
        _cashUseNotice = "";
        _cashUseField.SetText(_save?.Slots[_slot]?.Name ?? "");
        _cashUseField.Focus(_readKeyboard());
        BuildInvScene();
        _invBuilt = true;
    }

    private void CloseCashUse()
    {
        _cashUseId = 0;
        _cashUseNotice = "";
        _cashUseField.Unfocus();
        BuildInvScene();
        _invBuilt = true;
    }

    private GameObject CashUsePopup()
    {
        int w = _cashLay.Get("utilityPopW", 318), h = _cashLay.Get("utilityPopH", 160);
        var box = new Rectangle((GameWidth - w) / 2 - _invPos.X, (GameHeight - h) / 2 - _invPos.Y, w, h);
        var lines = new[] { _cashUseNotice != "" ? _cashUseNotice : "Enter a new character name." };
        var popup = SysPopUi.Build(box, lines, ConfirmCashName, CloseCashUse, _cashLay,
            _cashLay.Get("utilityPopTextY", 34));
        popup.AddChild(PictureAt("ui/wm_pop_textbox.png", 0, _cashLay.Get("utilityTextBoxY", 47), w,
            _cashLay.Get("utilityTextBoxH", 44)));
        var input = new GameObject();
        input.Add(new Rect(new Rectangle(
            _cashLay.Get("utilityNameFieldX", 48), _cashLay.Get("utilityNameFieldY", 62),
            _cashLay.Get("utilityNameFieldW", 200), _cashLay.Get("utilityNameFieldH", 20))));
        input.Add(_cashUseField);
        popup.AddChild(input);
        var root = new GameObject { Modal = true };
        root.AddChild(PanelButton(new Rectangle(-_invPos.X, -_invPos.Y, GameWidth, GameHeight), "cashuseblock", () => { }, ButtonKind.Silent));
        root.AddChild(popup);
        return root;
    }

    // The full-bag take-off shot (T-20261213205906): the EQUIP bag at 128 of 128 (DEMO DATA), and the notice a refused drop (DropWornOnCell) shows. The piece stays worn and the hand is empty.
    internal void PoseWornBagFull()
    {
        var chara = _save!.Slots[_slot]!;
        while (Inventory.AddPiece(chara, chara.NewPlainPiece(1072968))) { }
        _showInv = true;
        _invTab = 0;
        InvPlaceFirst();
        _invBuilt = false;
        RaisePanel(PanelId(Feature.Inventory));
        _petNotice = BagFullText; // the state a refused drop leaves (the scene is built after the pose: the text box needs the UI font, so the bag is built again later)
        _shot.Hover ??= (640, 620);
    }

    // --screen cashuserename: open the popup over the CASH tab.
    internal void PoseCashUse(int id)
    {
        _invTab = 4; // 0 Equip, 1 Use, 2 Etc, 3 Set-up, 4 Cash, 5 Dec
        OpenCashUse(id);
    }

    // --screen dropqty/dropqtymax: show five Red Potions in the bag and one held,
    // then open the real drop quantity popup. dropqtymax also fills MAX.
    internal void PoseDropQuantity(bool fillMax = false)
    {
        var chara = _save!.Slots[_slot]!;
        const int id = ItemData.RedPotion;
        chara.Use = new Dictionary<int, int> { [id] = 5 };
        chara.UseOrder = new List<int>(new int[Inventory.Capacity]);
        chara.UseOrder[1] = id; // the held stack sits at cell 1; cell 0 stays empty
        _showHeldDropCell = true;
        _invTab = 1;
        _hand.Return();
        _hand.Click(chara, "use", id, _items, MaxHpNow(), MaxMpNow(), _timeMs, 1);
        if (!DropBagOnWorld()) throw new InvalidDataException("dropqty needs a held potion");
        if (fillMax)
        {
            _dropQtyField.SetText(DropQuantityMax().ToString());
            _dropQtyField.ReplaceOnType = true;
        }
    }

    private void ConfirmCashName()
    {
        var chara = _save?.Slots[_slot];
        if (chara == null) return;
        string name = _cashUseField.Text;
        if (name == chara.Name)
        {
            _cashUseNotice = "The name is unchanged.";
            BuildInvScene();
            _invBuilt = true;
            return;
        }
        if (Inventory.Count(chara, "cash", _cashUseId) <= 0 || !CashShopData.Rename(_store, _saveSlot, _slot, name))
        {
            _cashUseNotice = "That name is not valid.";
            BuildInvScene();
            _invBuilt = true;
            return;
        }
        Inventory.Remove(chara, "cash", _cashUseId, 1);
        SaveChara();
        PushName();
        SyncCharaPlate();
        CloseCashUse();
    }

    private void UpdateCashUseKeys(KeyboardState kb, float dtMs)
    {
        if (_cashUseField.Read(kb, dtMs) == FieldKey.Submit) ConfirmCashName();
    }

    private void EscCashUse()
    {
        if (_cashUseId != 0) CloseCashUse();
    }

    internal void OpenCraPiece(int id)
    {
        if (!CraData.IsPiece(id) || _save?.Slots[_slot] is not { }) return;
        _craPieceId = id;
        _craPiecePicked = 0; // no pre-selected row; clicking an item opens the confirm page
        _craPieceNotice = "";
        BuildInvScene();
        _invBuilt = true;
    }

    internal void PickCraPiece(int rewardId)
    {
        _craPiecePicked = rewardId;
        _craPieceNotice = "";
        BuildInvScene();
        _invBuilt = true;
    }

    private void CloseCraPiece()
    {
        _craPieceId = 0;
        _craPiecePicked = 0;
        _craPieceNotice = "";
        BuildInvScene();
        _invBuilt = true;
    }

    private void ConfirmCraPiece()
    {
        if (_save?.Slots[_slot] is not { } chara) return;
        if (!CraData.TryExchangePiece(chara, _craPieceId, _craPiecePicked, _items, _rng, out string err))
        {
            _craPieceNotice = err;
            BuildInvScene();
            _invBuilt = true;
            return;
        }
        SaveChara();
        if (WindowFor(HotkeyAction.Equip) is { } equipWindow) equipWindow.Dirty = true;
        PlaySfx("click");
        CloseCraPiece();
    }

    // Official UtilDlgEx blue-white NPC item-exchange dialog (WZ 271: all CRA/Cygnus pieces map to spec/npc 9010000 Maple Administrator).
    // Reuses the exact bottom-bar button placement from HudQuest (_talkLay endX/btnY/actionGap/actionRight/whiteRight).
    // Two views inside the same dialog:
    //   _craPiecePicked == 0 -> list view (no blue selection fill; hover shows red arrow dot1 + underline; icon-only ItemTip).
    //   _craPiecePicked != 0 -> confirm view (icon + name + cost, icon-only ItemTip, OK exchanges / NO returns to list).
    private GameObject CraPiecePopup()
    {
        var chara = _save!.Slots[_slot]!;
        var rewards = CraData.PieceRewards(_craPieceId, chara.Job);
        int w = _invLay.Get("craDlgW", 519);
        int topH = _invLay.Get("craDlgTopH", 28);
        int botH = _invLay.Get("craDlgBottomH", 44);
        int minMidH = _invLay.Get("craDlgMinMidH", 128);
        int npcW = _invLay.Get("craDlgNpcW", 44);
        int npcH = _invLay.Get("craDlgNpcH", 75);
        int plateW = _invLay.Get("craDlgPlateW", 109);
        int plateH = _invLay.Get("craDlgPlateH", 19);
        int plateGap = _invLay.Get("craDlgPlateGap", 4);
        int rightX = _invLay.Get("craDlgRightX", 160);
        int rightW = _invLay.Get("craDlgRightW", 340);
        int titleY = _invLay.Get("craDlgTitleY", 24);
        int subY = _invLay.Get("craDlgSubY", 44);
        int promptY = _invLay.Get("craDlgPromptY", 62);
        int listY = _invLay.Get("craDlgListY", 84);
        int listPadBot = _invLay.Get("craDlgListPadBot", 16);
        int rowH = _invLay.Get("craDlgRowH", 34);
        int rowGap = _invLay.Get("craDlgRowGap", 4);
        int dotX = _invLay.Get("craDlgDotX", 6);
        int dotW = _invLay.Get("craDlgDotW", 6);
        int dotH = _invLay.Get("craDlgDotH", 7);
        int iconX = _invLay.Get("craDlgIconX", 18);
        int iconSize = _invLay.Get("craDlgIconSize", 30);
        int labelX = _invLay.Get("craDlgLabelX", 54);

        bool confirmView = _craPiecePicked != 0;
        int rowCount = confirmView ? 1 : rewards.Length;
        int rowsH = rowCount * rowH + Math.Max(0, rowCount - 1) * rowGap;
        int contentH = listY + rowsH + listPadBot;
        int bodyH = Math.Max(topH + minMidH, contentH);
        int midH = ((bodyH - topH) + 12) / 13 * 13;
        int h = topH + midH + botH;

        var box = new Rectangle((GameWidth - w) / 2 - _invPos.X, (GameHeight - h) / 2 - _invPos.Y, w, h);
        var popup = new GameObject();
        popup.Add(new Rect(box));
        popup.Add(new TalkFrame());

        // Left pane: Maple Administrator (9010000) portrait + official nameplate aligned to panel-talk.json.
        int npcCenterX = _talkLay.Get("npcPortraitX", 76);
        int plateX = _talkLay.Get("namePlateX", 24);
        int leftBlockH = npcH + plateGap + plateH;
        int leftTop = topH + Math.Max(8, (midH - leftBlockH) / 2);
        var npcObj = new GameObject { NoHit = true };
        npcObj.Add(new Rect(new Rectangle(npcCenterX - npcW / 2, leftTop, npcW, npcH)));
        npcObj.Add(new Picture("npc/9010000.png"));
        popup.AddChild(npcObj);

        var plate = new GameObject { NoHit = true };
        plate.Add(new Rect(new Rectangle(plateX, leftTop + npcH + plateGap, plateW, plateH)));
        plate.Add(new Picture("ui/talk_dlg_nameplate.png", 0, 0));
        plate.Add(new Text { Value = () => "Maple Admin", Ink = Color.White, Align = TextAlign.Center, Line = TextLine.Middle, Font = LabelFont.Small });
        popup.AddChild(plate);

        string pieceName = _items.TryGetValue(_craPieceId, out var pd) ? pd.Name : _craPieceId.ToString();
        int have = Inventory.Count(chara, "use", _craPieceId);
        int cost = CraData.PieceCost(_craPieceId);

        var titleObj = new GameObject { NoHit = true };
        titleObj.Add(new Rect(new Rectangle(rightX, titleY, rightW, 18)));
        titleObj.Add(new Text
        {
            Value = () => _craPieceNotice != "" ? _craPieceNotice : pieceName,
            Ink = _craPieceNotice != "" ? new Color(180, 32, 32) : new Color(24, 52, 92),
            Line = TextLine.Middle,
            Font = LabelFont.Mid,
        });
        popup.AddChild(titleObj);

        var subObj = new GameObject { NoHit = true };
        subObj.Add(new Rect(new Rectangle(rightX, subY, rightW, 16)));
        subObj.Add(new Text
        {
            Value = () => confirmView ? $"Cost: {cost} {pieceName} (Have: {have})" : $"Have: {have} / Need: {cost}",
            Ink = have >= cost ? new Color(28, 112, 48) : new Color(172, 48, 36),
            Line = TextLine.Middle,
            Font = LabelFont.Small,
        });
        popup.AddChild(subObj);

        var promptObj = new GameObject { NoHit = true };
        promptObj.Add(new Rect(new Rectangle(rightX, promptY, rightW, 16)));
        promptObj.Add(new Text
        {
            Value = () => confirmView ? "Are you sure you want to receive this item?" : "Select the equipment you would like to receive:",
            Ink = new Color(40, 40, 48),
            Line = TextLine.Middle,
            Font = LabelFont.Small,
        });
        popup.AddChild(promptObj);

        var linkInk = new Color(47, 109, 181);
        if (!confirmView)
        {
            for (int i = 0; i < rewards.Length; i++)
            {
                int rid = rewards[i];
                string rName = _items.TryGetValue(rid, out var rd) ? rd.Name : rid.ToString();
                if (!CraData.IsMagicianJob(chara.Job)) rName += " (placeholder)";

                var rowObj = new GameObject();
                rowObj.Add(new Rect(new Rectangle(rightX, listY + i * (rowH + rowGap), rightW, rowH)));
                rowObj.Add(new Button
                {
                    LegacyId = $"crapiece_{rid}",
                    Kind = ButtonKind.Click,
                    OnClick = () => PickCraPiece(rid),
                });

                // Tooltip triggers ONLY over the left equipment icon well; clicks still bubble up to rowObj Button.
                GameObject? ico = null;
                if (rd != null)
                {
                    ico = new GameObject();
                    ico.Add(new Rect(new Rectangle(iconX, (rowH - iconSize) / 2, iconSize, iconSize)));
                    ico.Add(new Picture(rd.Image));
                    ico.Add(new ItemTip(() => rid));
                    rowObj.AddChild(ico);
                }

                var rowRef = rowObj;
                var icoRef = ico;
                bool IsRowHovered() => HoverId == $"crapiece_{rid}" || icoRef != null && _uiScene.Hovered == icoRef || _uiScene.Hovered == rowRef;

                var dot = new GameObject { NoHit = true };
                dot.Add(new Rect(new Rectangle(dotX, (rowH - dotH) / 2, dotW, dotH)));
                dot.Add(new CraPieceDot(IsRowHovered));
                rowObj.AddChild(dot);

                var lbl = new GameObject { NoHit = true };
                lbl.Add(new Rect(new Rectangle(labelX, 0, rightW - labelX - 6, rowH)));
                lbl.Add(new CraPieceLinkLabel(() => rName, linkInk, IsRowHovered));
                rowObj.AddChild(lbl);
                popup.AddChild(rowObj);
            }
        }
        else
        {
            int rid = _craPiecePicked;
            string rName = _items.TryGetValue(rid, out var rd) ? rd.Name : rid.ToString();
            if (!CraData.IsMagicianJob(chara.Job)) rName += " (placeholder)";

            var rowObj = new GameObject();
            rowObj.Add(new Rect(new Rectangle(rightX, listY, rightW, rowH)));
            if (rd != null)
            {
                var ico = new GameObject();
                ico.Add(new Rect(new Rectangle(iconX, (rowH - iconSize) / 2, iconSize, iconSize)));
                ico.Add(new Picture(rd.Image));
                ico.Add(new ItemTip(() => rid));
                rowObj.AddChild(ico);
            }
            var lbl = new GameObject { NoHit = true };
            lbl.Add(new Rect(new Rectangle(labelX, 0, rightW - labelX - 6, rowH)));
            lbl.Add(new Text { Value = () => rName, Ink = new Color(32, 32, 38), Line = TextLine.Middle, Font = LabelFont.Small });
            rowObj.AddChild(lbl);
            popup.AddChild(rowObj);
        }

        // Bottom blue bar: reuse HudQuest's exact TalkBtnRect vertical centering (h - TalkBtnH - _talkLay.btnY).
        int barBtnY = h - TalkBtnH - _talkLay.Get("btnY", 7);
        int endX = _talkLay.Get("endX", 10);
        int gap = _talkLay.Get("actionGap", 8);
        int whiteRight = w - _talkLay.Get("whiteRight", 10);
        int actionRight = _talkLay.Get("actionRight", 8);

        var closeBtn = new GameObject();
        closeBtn.Add(new Rect(new Rectangle(endX, barBtnY, TalkBtnWidth("End Chat"), TalkBtnH)));
        closeBtn.Add(new Button { LegacyId = "crapiece_close", Kind = ButtonKind.Click, OnClick = CloseCraPiece });
        closeBtn.Add(new TalkButton("talk_dlg_btclose", "crapiece_close", () => HoverId));
        popup.AddChild(closeBtn);

        if (confirmView)
        {
            int noW = TalkBtnWidth("No");
            int yesW = TalkBtnWidth("Yes");
            int noX = whiteRight - actionRight - noW;
            int yesX = noX - gap - yesW;

            var yesBtn = new GameObject();
            yesBtn.Add(new Rect(new Rectangle(yesX, barBtnY, yesW, TalkBtnH)));
            yesBtn.Add(new Button { LegacyId = "crapiece_yes", Kind = ButtonKind.Click, OnClick = ConfirmCraPiece });
            yesBtn.Add(new TalkButton("talk_dlg_btyes", "crapiece_yes", () => HoverId));
            popup.AddChild(yesBtn);

            var noBtn = new GameObject();
            noBtn.Add(new Rect(new Rectangle(noX, barBtnY, noW, TalkBtnH)));
            noBtn.Add(new Button { LegacyId = "crapiece_no", Kind = ButtonKind.Click, OnClick = () => PickCraPiece(0) });
            noBtn.Add(new TalkButton("talk_dlg_btno", "crapiece_no", () => HoverId));
            popup.AddChild(noBtn);
        }

        var root = new GameObject { Modal = true };
        root.AddChild(PanelButton(new Rectangle(-_invPos.X, -_invPos.Y, GameWidth, GameHeight), "crapieceblock", () => { }, ButtonKind.Silent));
        root.AddChild(popup);
        return root;
    }
}

// List bullet: grey arrow (dot0) at rest, red arrow (dot1) while hovering the row/text/icon.
internal sealed class CraPieceDot : Component, IDrawable
{
    private readonly Func<bool> _hovered;
    public CraPieceDot(Func<bool> hovered) => _hovered = hovered;
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        gfx.Sb.Draw(gfx.Tex(_hovered() ? "ui/talk_dlg_dot1.png" : "ui/talk_dlg_dot0.png"), new Vector2(r.X, r.Y), Color.White);
    }
}

// Piece-exchange option text: #2F6DB5 link blue (darker when selected) with a 1px underline on hover.
internal sealed class CraPieceLinkLabel : Component, IDrawable
{
    private readonly Func<string> _text;
    private readonly Color _ink;
    private readonly Func<bool> _hovered;
    public CraPieceLinkLabel(Func<string> text, Color ink, Func<bool> hovered)
    { _text = text; _ink = ink; _hovered = hovered; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var tex = gfx.Ui.GetSmall(_text());
        int y = r.Y + (r.Height - tex.Height) / 2;
        gfx.Sb.Draw(tex, new Vector2(r.X, y), _ink);
        if (_hovered())
            gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, y + gfx.Ui.SmallInk.Top + gfx.Ui.SmallInk.Height + 1, tex.Width, 1), _ink);
    }
}
