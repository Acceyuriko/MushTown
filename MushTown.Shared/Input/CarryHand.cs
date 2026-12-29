namespace MushTown.Shared;

// Where a piece in hand came from. Carry writes it, so the drop and cancel branches never guess.
public enum HandOrigin
{
    Bag,
    PetBox,
    PetGear,
    PetPotion, // a registered auto-potion carried off its box; the box keeps it
    Worn, // a worn piece, a worn cash item or a damage skin taken off the Equipment window: its box keeps it (Kind worn / worndec / skin)
}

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
    CraPieceOpen, // a CRA piece (2434584..2434587) was double-clicked: nothing is used yet, the client opens the piece exchange box
    PetWore, // one pet moved from CASH to the Pet page
    PetFull, // all three pet slots are occupied
    PetGearWore, // pet equipment moved from CASH onto the first pet that fits it
    PetTakenBack, // the pet and the equipment it wore went back to CASH, a cell each
    PetBagFull, // no CASH room for the held pet or its equipment
    PetGearTakenBack, // the pet's equipment came off into the CASH cell that was clicked
    PetPotionCleared, // a carried auto-potion was dropped on the bag: registration cleared, the bottle count unchanged
    SitChair, // a chair in Set-up was double-clicked: sit down (or stand up if already sitting on it)
    WearDuplicate, // the same ItemId is already worn in another slot
}

// One item in the hand (MapleStory pick-up/drop, not press-drag).
// The positional model moves the whole cell, so pick/return never changes
// a bag count. A double-click on the source cell drinks or wears the item.
public sealed class CarryHand
{
    public const double DoubleMs = 500; // two clicks inside this on the same cell = use
    public string? Kind; // null = empty hands; else use/equip/cash/dec, or worn/worndec/skin (HandOrigin.Worn)
    public int Id; // the item id of the held cell
    public int Uid; // the individual equipment or CASH piece (0 for stacks)
    public int Cell = -1; // source cell
    public HandOrigin Origin { get; private set; }
    private string _lastKind = "";
    private int _lastId;
    private int _lastCell = -1;
    private double _lastMs = -DoubleMs * 2;
    public Func<CharaSlot, ItemData, long, long, bool> Drink = Progression.UsePotion; // how a double-clicked potion is drunk: the game holds it to the map's potion cooldown

    public bool Empty => Kind == null;

    // The pet this hand carries off the Pet page (0 = none): its box keeps it.
    public int PetUid => Kind == "cash" && Origin == HandOrigin.PetBox ? Uid : 0;

    // The pet equipment this hand carries off the Pet page (0 = none): its box keeps it.
    public int PetGearUid => Kind == "cash" && Origin == HandOrigin.PetGear ? Uid : 0;

    // A worn item, a worn cash item or a damage skin is in the hand (taken off the Equipment window): its box keeps it until a drop takes it off.
    public bool IsWorn => Kind != null && Origin == HandOrigin.Worn;

    // The worn piece in the hand (0 for a worn cash item or a damage skin: those are no pieces).
    public int WornUid => Kind == "worn" ? Uid : 0;

    // Takes a pet off the Pet page into the hand without a bag cell.
    public void CarryPet(int id, int uid) => Carry(HandOrigin.PetBox, "cash", id, uid);

    // Takes pet equipment off the Pet page into the hand without a bag cell.
    public void CarryGear(int id, int uid) => Carry(HandOrigin.PetGear, "cash", id, uid);

    // Takes a worn piece (kind "worn", uid = the piece), a worn cash item ("worndec") or a damage skin coupon ("skin") off the Equipment window into the hand without a bag cell.
    public void CarryWorn(string kind, int id, int uid = 0) => Carry(HandOrigin.Worn, kind, id, uid);

    // The auto-potion box this hand carries off the Pet page (0 = none, 1 = HP, 2 = MP).
    public int PetPotionBox { get; private set; }

    // Takes a registered auto-potion off its box: the registration and the bottles stay.
    public void CarryPotion(bool hp, int id)
    {
        Kind = "use";
        Id = id;
        Uid = 0;
        Cell = -1;
        Origin = HandOrigin.PetPotion;
        PetPotionBox = hp ? 1 : 2;
        Disarm();
    }

    private void Carry(HandOrigin origin, string kind, int id, int uid)
    {
        Kind = kind;
        Id = id;
        Uid = uid;
        Cell = -1;
        Origin = origin;
        Disarm();
    }

    // The held cell still holds the held item. External bag changes (a sale,
    // a quick-slot drink, a reward) can invalidate the preview.
    public bool StillThere(CharaSlot chara) =>
        Kind != null && (PetPotionBox != 0 ? PetPotion.Of(chara, PetPotionBox == 1) == Id
            : Origin == HandOrigin.Worn ? WornThere(chara)
            : Kind == "equip" ? Inventory.PieceAt(chara, Cell)?.Uid == Uid
            : PetUid != 0 ? PetEquipment.SlotOf(chara, Uid) != null
            : PetGearUid != 0 ? PetEquipment.SlotOfGear(chara, Uid) != null
            : Kind == "cash" && Uid != 0 ? Inventory.CashPieceAt(chara, Cell)?.Uid == Uid
            : Inventory.SlotId(chara, Kind, Cell) == Id);

    // A worn piece is still on the character, a worn cash item still worn; a damage skin coupon has no bag cell to lose.
    private bool WornThere(CharaSlot chara) => Kind switch
    {
        "worn" => chara.FindPiece(Uid) != null,
        "worndec" => chara.CashWorn?.Contains(Id) == true,
        _ => true,
    };

    // One slot click. maxHp/maxMp feed the shared drink guard.
    public HandAct Click(CharaSlot chara, string tab, int id, IReadOnlyDictionary<int, ItemData> defs,
        long maxHp, long maxMp, double nowMs, int index)
    {
        if (Kind == null)
        {
            if (id == 0 || Inventory.SlotId(chara, tab, index) != id) return HandAct.None;
            Kind = tab;
            Id = id;
            Uid = tab == "equip" ? Inventory.PieceAt(chara, index)!.Uid : tab == "cash" ? Inventory.CashPieceAt(chara, index)?.Uid ?? 0 : 0;
            Cell = index;
            Origin = HandOrigin.Bag;
            Arm(tab, id, index, nowMs);
            return HandAct.Moved;
        }
        if (PetPotionBox != 0) // a carried auto-potion dropped on the bag clears its registration, not a bottle
        {
            PetPotion.Clear(chara, PetPotionBox == 1);
            Return();
            Disarm();
            return HandAct.PetPotionCleared;
        }
        if (PetUid != 0) // a pet carried off the Pet page: a click on a CASH cell puts it there
        {
            if (tab != "cash") { Disarm(); return HandAct.None; }
            if (PetEquipment.SlotOf(chara, Uid) is not { } slot) { Return(); return HandAct.None; }
            if (!PetEquipment.CanTakeOff(chara, slot)) return HandAct.PetBagFull;
            if (!PetEquipment.TakeOffTo(chara, slot, index)) return HandAct.None; // that cell holds something
            Return();
            Disarm();
            return HandAct.PetTakenBack;
        }
        if (PetGearUid != 0) // pet equipment carried off the Pet page: a click on a CASH cell takes it off into that cell
        {
            if (tab != "cash") { Disarm(); return HandAct.None; }
            if (PetEquipment.SlotOfGear(chara, Uid) is not { } slot) { Return(); return HandAct.None; }
            if (!PetEquipment.CanTakeOffGear(chara, slot)) return HandAct.PetBagFull;
            if (!PetEquipment.TakeOffGearTo(chara, slot, index)) return HandAct.None; // that cell holds something
            Return();
            Disarm();
            return HandAct.PetGearTakenBack;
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
        PetPotionBox = 0;
        Origin = HandOrigin.Bag;
    }

    private HandAct DoubleClickHeld(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs,
        long maxHp, long maxMp)
    {
        HandAct act = Kind switch
        {
            "use" => UseHeld(chara, defs, maxHp, maxMp),
            "equip" => WearHeld(chara, defs),
            "dec" => Progression.WearCash(chara, Id, defs) ? HandAct.Wore : HandAct.None,
            "cash" => Uid == 0 ? HandAct.Used : Id / 10000 == 500
                ? PetEquipment.Full(chara) ? HandAct.PetFull : PetEquipment.Wear(chara, Uid) ? HandAct.PetWore : HandAct.None
                : PetEquipment.WearGearFirst(chara, Uid, defs) ? HandAct.PetGearWore : HandAct.None,
            "setup" => ItemData.IsChairId(Id) ? HandAct.SitChair : HandAct.None,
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
        if (CraData.IsPiece(Id))
            return HandAct.CraPieceOpen;
        Drink(chara, item, maxHp, maxMp);
        return HandAct.Drank;
    }

    private HandAct WearHeld(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (Progression.TryWearPiece(chara, Uid, defs, out var reason)) return HandAct.Wore;
        return reason == Progression.DuplicateEquipText ? HandAct.WearDuplicate : HandAct.None;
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
