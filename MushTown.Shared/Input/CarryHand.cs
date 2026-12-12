namespace MushTown.Shared;

// What one slot click did (the client maps this to sound + doll rebuild).
public enum HandAct
{
    None, // empty cell, mismatch, or a guarded drink: silent, nothing changed
    Moved, // pick, drop, or return: click
    Wore, // the worn set changed: click + doll rebuild
    Drank, // drank the held potion: silent (legacy drinks made no sound)
    Used, // cash-tab item: the client runs its Utility effect
    SkinChanged, // a damage skin coupon was used: the client saves and repaints the equip window
    VStoneOpen, // a V point item (a gemstone) was double-clicked: nothing is used yet, the client opens the Use Nodestones box
}

// One item in the hand (MapleStory pick-up/drop, not press-drag).
// The positional model moves the whole cell, so pick/return never changes
// a bag count. A double-click on the source cell drinks or wears the item.
public sealed class CarryHand
{
    public const double DoubleMs = 500; // two clicks inside this on the same cell = use
    public string? Kind; // null = empty hands; else use/equip/cash/dec
    public int Id; // the item id of the held cell
    public int Uid; // the piece held from the EQUIP tab (0 for the other tabs): the cell is the same piece while its Uid is
    public int Cell = -1; // source cell
    private string _lastKind = "";
    private int _lastId;
    private int _lastCell = -1;
    private double _lastMs = -DoubleMs * 2;

    public bool Empty => Kind == null;

    // The held cell still holds the held item. External bag changes (a sale,
    // a quick-slot drink, a reward) can invalidate the preview.
    public bool StillThere(CharaSlot chara) =>
        Kind != null && (Kind == "equip" ? Inventory.PieceAt(chara, Cell)?.Uid == Uid : Inventory.SlotId(chara, Kind, Cell) == Id);

    // One slot click. maxHp/maxMp feed the shared drink guard.
    public HandAct Click(CharaSlot chara, string tab, int id, IReadOnlyDictionary<int, ItemData> defs,
        long maxHp, long maxMp, double nowMs, int index)
    {
        if (tab == "cash" && Inventory.CashPieceAt(chara, index) != null) return HandAct.None; // interaction for individual pets is not implemented
        if (Kind == null)
        {
            if (id == 0 || Inventory.SlotId(chara, tab, index) != id) return HandAct.None;
            Kind = tab;
            Id = id;
            Uid = tab == "equip" ? Inventory.PieceAt(chara, index)!.Uid : 0; // the cell holds a piece: SlotId matched above
            Cell = index;
            Arm(tab, id, index, nowMs);
            return HandAct.Moved;
        }
        if (Kind != tab) { Disarm(); return HandAct.None; }
        if (!StillThere(chara))
        {
            // Something else removed or moved the cell (sell, drink, reward,
            // pickup): drop the stale preview and treat this as a fresh click.
            Return();
            return Click(chara, tab, id, defs, maxHp, maxMp, nowMs, index);
        }
        if (Cell == index)
        {
            if (_lastKind == tab && _lastId == Id && _lastCell == index && nowMs - _lastMs <= DoubleMs)
                return DoubleClickHeld(chara, defs, maxHp, maxMp);
            Kind = null;
            Cell = -1;
            Disarm();
            return HandAct.Moved;
        }
        if (!Inventory.Move(chara, tab, Cell, index)) return HandAct.None;
        Kind = null;
        Cell = -1;
        Disarm();
        return HandAct.Moved;
    }

    // Esc, right click, close, save: the hand is a cell preview, so clearing
    // it is lossless.
    public void Return()
    {
        Kind = null;
        Cell = -1;
    }

    private HandAct DoubleClickHeld(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs,
        long maxHp, long maxMp)
    {
        HandAct act = Kind switch
        {
            "use" => UseHeld(chara, defs, maxHp, maxMp),
            "equip" => WearHeld(chara, defs),
            "dec" => Progression.WearCash(chara, Id, defs) ? HandAct.Wore : HandAct.None,
            "cash" => HandAct.Used,
            _ => HandAct.None,
        };
        if (act == HandAct.None) return act;
        Kind = null;
        Cell = -1;
        Disarm();
        return act;
    }

    // A USE item is a potion, a damage skin coupon or a V point item. An Arcane Symbol is none of them: one picked up off the
    // ground goes into its slot by itself (T-20261208224304), so it never sits in the bag and a double click does nothing (an
    // old save that still holds one keeps it). The coupon path leaves the hand empty only when it really applied (a full
    // storage keeps the coupon in hand and in the bag).
    private HandAct UseHeld(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs,
        long maxHp, long maxMp)
    {
        var item = defs[Id];
        if (item.Arc != 0)
            return HandAct.None;
        if (item.DamageSkin != 0)
            return Progression.UseDamageSkinCoupon(chara, item) ? HandAct.SkinChanged : HandAct.None;
        if (item.VPoints != 0)
            return HandAct.VStoneOpen;
        Progression.UsePotion(chara, item, maxHp, maxMp);
        return HandAct.Drank;
    }

    private HandAct WearHeld(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (!Progression.WearPiece(chara, Uid, defs)) return HandAct.None;
        return HandAct.Wore;
    }

    private void Arm(string cell, int id, int index, double nowMs)
    {
        _lastKind = cell;
        _lastId = id;
        _lastCell = index;
        _lastMs = nowMs;
    }

    private void Disarm() { _lastMs = -DoubleMs * 2; _lastCell = -1; }
}
